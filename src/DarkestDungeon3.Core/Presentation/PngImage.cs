using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>A plain PNG, unpacked without Unity: on any thread, while the game goes on.</summary>
public sealed class PngImage
{
    public const int MaxPixels = 16777216;
    private static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };
    public int Width { get; private set; }
    public int Height { get; private set; }
    public byte[] Rgba { get; private set; }

    public const int HeadBytes = 33;
    /// <summary>Kinds of picture: three colours, or three and how much of it is seen.</summary>
    public const int Rgb = 2, RgbAndClear = 6;

    /// <summary>What a picture's first bytes say of it, before anything is unpacked. Its size is 0 by 0 where that is no picture.</summary>
    public static (int Width, int Height, int Bits, int Kind) Head(byte[] png)
    {
        if (png == null || png.Length < HeadBytes) return default;
        for (int i = 0; i < Signature.Length; i++)
            if (png[i] != Signature[i]) return default;
        if (Number(png, 8) != 13 || png[12] != 'I' || png[13] != 'H' || png[14] != 'D' || png[15] != 'R') return default;
        int width = Number(png, 16), height = Number(png, 20);
        return width > 0 && height > 0 ? (width, height, png[24], png[25]) : default;
    }

    /// <summary>How large the picture in a file is. Throws where the file is none.</summary>
    public static (int Width, int Height) Size(string file)
    {
        var bytes = new byte[HeadBytes];
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 256);
        Fill(stream, bytes, bytes.Length);
        var head = Head(bytes);
        return head.Width > 0 ? (head.Width, head.Height) : throw new InvalidDataException("Not a PNG");
    }

    public static PngImage Decode(byte[] png, bool topDown = false)
    {
        byte[] pixels = null;
        var pinned = default(GCHandle);
        try
        {
            var (width, height) = Unpack(png, png?.Length ?? 0, topDown, bytes =>
            {
                pinned = GCHandle.Alloc(pixels = new byte[bytes], GCHandleType.Pinned);
                return pinned.AddrOfPinnedObject();
            });
            return new PngImage { Width = width, Height = height, Rgba = pixels };
        }
        finally { if (pinned.IsAllocated) pinned.Free(); }
    }

    /// <summary>Unpacks a file into memory of the caller's, four bytes a point.</summary>
    /// <param name="length">So much of the array is the file.</param>
    /// <param name="topDown">The uppermost line comes first. Unity wants the lowest.</param>
    /// <param name="room">Is asked for this many bytes once the size is known.</param>
    public static unsafe (int Width, int Height) Unpack(byte[] png, int length, bool topDown, Func<int, IntPtr> room)
    {
        if (png == null || length < 45) throw new InvalidDataException("Not a PNG");
        for (int i = 0; i < Signature.Length; i++)
            if (png[i] != Signature[i]) throw new InvalidDataException("Not a PNG");
        int width = 0;
        int height = 0;
        int kind = -1;
        byte[] palette = null;
        byte[] clear = null;
        var packed = new Parts(png);
        int size;
        int body;
        for (int at = 8; at + 12 <= length; at = body + size + 4)
        {
            size = Number(png, at);
            if (size < 0 || size > length - at - 12)
                throw new InvalidDataException("A PNG chunk runs past the end of the file");
            body = at + 8;
            switch (Encoding.ASCII.GetString(png, at + 4, 4))
            {
                case "IHDR":
                    if (size != 13) throw new InvalidDataException("Bad PNG header");
                    width = Number(png, body);
                    height = Number(png, body + 4);
                    kind = png[body + 9];
                    if (width <= 0 || height <= 0 || (long)width * (long)height > MaxPixels)
                        throw new InvalidDataException("PNG size out of range");
                    if (png[body + 8] == 8 && png[body + 10] == 0 && png[body + 11] == 0 && png[body + 12] == 0)
                        continue;
                    throw new NotSupportedException("Only plain PNGs with 8 bits a channel");
                case "PLTE": palette = Slice(png, body, size); continue;
                case "tRNS": clear = Slice(png, body, size); continue;
                case "IDAT": packed.Add(body, size); continue;
                default: continue;
                case "IEND": break;
            }
            break;
        }
        int channels = kind switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, 6 => 4,
            _ => throw new InvalidDataException("Unknown PNG colour type") };
        if (kind == 3 && (palette == null || palette.Length % 3 != 0))
            throw new InvalidDataException("A PNG lost its palette");
        if (packed.Length < 3) throw new InvalidDataException("A PNG without a picture");
        packed.Skip(2);
        using var stream = new DeflateStream(packed, CompressionMode.Decompress);
        int stride = width * channels;
        var above = new byte[stride];
        var line = new byte[stride];
        var filter = new byte[1];
        var pixels = (byte*)room(width * height * 4);
        for (int y = 0; y < height; y++)
        {
            Fill(stream, filter, 1);
            Fill(stream, line, stride);
            Restore(filter[0], line, above, channels);
            Spread(kind, line, pixels + (topDown ? y : height - 1 - y) * width * 4, width, palette, clear);
            (line, above) = (above, line);
        }
        return (width, height);
    }

    /// <summary>The pieces of the packed picture one after the other, where they lie in the file.</summary>
    private sealed class Parts : Stream
    {
        private readonly byte[] _file;
        private readonly List<(int At, int Length)> _parts = new();
        private int _part, _read;
        private long _all;

        public Parts(byte[] file) => _file = file;
        public void Add(int at, int length) { _parts.Add((at, length)); _all += length; }
        public void Skip(int bytes) { while (bytes-- > 0) ReadByte(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            while (_part < _parts.Count && _read == _parts[_part].Length) (_part, _read) = (_part + 1, 0);
            if (_part == _parts.Count) return 0;
            int n = Math.Min(count, _parts[_part].Length - _read);
            Buffer.BlockCopy(_file, _parts[_part].At + _read, buffer, offset, n);
            _read += n;
            return n;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => _all;
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private static void Fill(Stream from, byte[] into, int count)
    {
        int n;
        for (int got = 0; got < count; got += n)
        {
            n = from.Read(into, got, count - got);
            if (n <= 0) throw new InvalidDataException("A PNG ends before its picture does");
        }
    }

    private static void Restore(int filter, byte[] line, byte[] above, int step)
    {
        switch (filter)
        {
            case 0: break;
            case 1:
            {
                for (int l = step; l < line.Length; l++) line[l] += line[l - step];
                break;
            }
            case 2:
            {
                for (int j = 0; j < line.Length; j++) line[j] += above[j];
                break;
            }
            case 3:
            {
                for (int k = 0; k < line.Length; k++)
                    line[k] = (byte)(line[k] + ((k >= step ? line[k - step] : 0) + above[k]) / 2);
                break;
            }
            case 4:
            {
                for (int i = 0; i < line.Length; i++)
                {
                    int left = i >= step ? line[i - step] : 0;
                    int up = above[i];
                    int corner = i >= step ? above[i - step] : 0;
                    int num = left + up - corner;
                    int a = Math.Abs(num - left);
                    int b = Math.Abs(num - up);
                    int c = Math.Abs(num - corner);
                    line[i] = (byte)(line[i] + (a <= b && a <= c ? left : (b <= c ? up : corner)));
                }
                break;
            }
            default: throw new InvalidDataException("Unknown PNG filter");
        }
    }

    private static unsafe void Spread(int kind, byte[] line, byte* to, int width, byte[] palette, byte[] clear)
    {
        int num;
        switch (kind)
        {
            case 6: Marshal.Copy(line, 0, (IntPtr)to, width * 4); return;
            case 2:
            {
                int x2 = 0;
                int i2 = 0;
                while (x2 < width)
                {
                    to[0] = line[i2];
                    to[1] = line[i2 + 1];
                    to[2] = line[i2 + 2];
                    to[3] = (byte)(clear == null || clear.Length != 6 || clear[1] != line[i2]
                        || clear[3] != line[i2 + 1] || clear[5] != line[i2 + 2] ? byte.MaxValue : 0);
                    x2++;
                    i2 += 3;
                    to += 4;
                }
                return;
            }
            case 3:
            {
                int x = 0;
                while (x < width)
                {
                    int i = line[x];
                    if (i * 3 + 2 >= palette.Length) throw new InvalidDataException("A PNG points past its palette");
                    to[0] = palette[i * 3];
                    to[1] = palette[i * 3 + 1];
                    to[2] = palette[i * 3 + 2];
                    to[3] = clear != null && i < clear.Length ? clear[i] : byte.MaxValue;
                    x++;
                    to += 4;
                }
                return;
            }
            default: num = 1; break;
            case 4: num = 2; break;
        }
        int step = num;
        int x3 = 0;
        int i3 = 0;
        while (x3 < width)
        {
            to[0] = (to[1] = (to[2] = line[i3]));
            to[3] = (byte)(kind == 4 ? line[i3 + 1]
                : (clear == null || clear.Length != 2 || clear[1] != line[i3] ? byte.MaxValue : 0));
            x3++;
            i3 += step;
            to += 4;
        }
    }

    private static int Number(byte[] data, int at) =>
        (data[at] << 24) | (data[at + 1] << 16) | (data[at + 2] << 8) | data[at + 3];

    private static byte[] Slice(byte[] data, int from, int length)
    {
        var part = new byte[length];
        Buffer.BlockCopy(data, from, part, 0, length);
        return part;
    }
}
