using System; // woven
using System.IO; // woven
using System.IO.Compression; // woven
using System.Text; // woven

namespace DarkestDungeon3.Core.Presentation;

public sealed class PngImage
{
    public const int MaxPixels = 16777216;
    private static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };
    public int Width { get; private set; }
    public int Height { get; private set; }
    public byte[] Rgba { get; private set; }

    public static PngImage Decode(byte[] png, bool topDown = false, byte[] spare = null)
    {
        if (png == null || png.Length < 45) throw new InvalidDataException("Not a PNG");
        for (int i = 0; i < Signature.Length; i++)
            if (png[i] != Signature[i]) throw new InvalidDataException("Not a PNG");
        int width = 0;
        int height = 0;
        int kind = -1;
        byte[] palette = null;
        byte[] clear = null;
        using var packed = new MemoryStream(png.Length);
        int length;
        int body;
        for (int at = 8; at + 12 <= png.Length; at = body + length + 4)
        {
            length = Number(png, at);
            if (length < 0 || length > png.Length - at - 12)
                throw new InvalidDataException("A PNG chunk runs past the end of the file");
            body = at + 8;
            switch (Encoding.ASCII.GetString(png, at + 4, 4))
            {
                case "IHDR":
                    if (length != 13) throw new InvalidDataException("Bad PNG header");
                    width = Number(png, body);
                    height = Number(png, body + 4);
                    kind = png[body + 9];
                    if (width <= 0 || height <= 0 || (long)width * (long)height > MaxPixels)
                        throw new InvalidDataException("PNG size out of range");
                    if (png[body + 8] == 8 && png[body + 10] == 0 && png[body + 11] == 0 && png[body + 12] == 0)
                        continue;
                    throw new NotSupportedException("Only plain PNGs with 8 bits a channel");
                case "PLTE": palette = Slice(png, body, length); continue;
                case "tRNS": clear = Slice(png, body, length); continue;
                case "IDAT": packed.Write(png, body, length); continue;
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
        packed.Position = 2L;
        using var stream = new DeflateStream(packed, CompressionMode.Decompress);
        int stride = width * channels;
        var above = new byte[stride];
        var line = new byte[stride];
        var filter = new byte[1];
        var pixels = spare != null && spare.Length >= width * height * 4 ? spare : new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            Fill(stream, filter, 1);
            Fill(stream, line, stride);
            Restore(filter[0], line, above, channels);
            Spread(kind, line, pixels, (topDown ? y : (height - 1 - y)) * width * 4, width, palette, clear);
            var array = line;
            line = above;
            above = array;
        }
        return new PngImage { Width = width, Height = height, Rgba = pixels };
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

    private static void Spread(int kind, byte[] line, byte[] pixels, int to, int width, byte[] palette, byte[] clear)
    {
        int num;
        switch (kind)
        {
            case 6: Buffer.BlockCopy(line, 0, pixels, to, width * 4); return;
            case 2:
            {
                int x2 = 0;
                int i2 = 0;
                while (x2 < width)
                {
                    pixels[to] = line[i2];
                    pixels[to + 1] = line[i2 + 1];
                    pixels[to + 2] = line[i2 + 2];
                    pixels[to + 3] = (byte)(clear == null || clear.Length != 6 || clear[1] != line[i2]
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
                    pixels[to] = palette[i * 3];
                    pixels[to + 1] = palette[i * 3 + 1];
                    pixels[to + 2] = palette[i * 3 + 2];
                    pixels[to + 3] = clear != null && i < clear.Length ? clear[i] : byte.MaxValue;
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
            pixels[to] = (pixels[to + 1] = (pixels[to + 2] = line[i3]));
            pixels[to + 3] = (byte)(kind == 4 ? line[i3 + 1]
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
