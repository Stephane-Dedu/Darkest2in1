using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class PngImageTests
{
    private const int Width = 7, Height = 11;
    private static readonly byte[] Palette = Enumerable.Range(0, 16 * 3).Select(i => (byte)(i * 37 + 11)).ToArray();

    private static int Channels(int kind) => kind switch { 2 => 3, 4 => 2, 6 => 4, _ => 1 };

    /// <summary>A picture whose lines go through all five filters in turn, its packed bytes cut into pieces.</summary>
    private static byte[] Write(int kind, byte[] samples, byte[] clear = null, int pieces = 1)
    {
        int step = Channels(kind), stride = Width * step;
        var lines = new MemoryStream();
        for (int y = 0; y < Height; y++)
        {
            int filter = y % 5;
            lines.WriteByte((byte)filter);
            for (int x = 0; x < stride; x++)
            {
                int left = x >= step ? samples[y * stride + x - step] : 0, up = y > 0 ? samples[(y - 1) * stride + x] : 0;
                int corner = x >= step && y > 0 ? samples[(y - 1) * stride + x - step] : 0;
                int p = left + up - corner, a = Math.Abs(p - left), b = Math.Abs(p - up), c = Math.Abs(p - corner);
                int guess = filter switch { 1 => left, 2 => up, 3 => (left + up) / 2, 4 => a <= b && a <= c ? left : b <= c ? up : corner, _ => 0 };
                lines.WriteByte((byte)(samples[y * stride + x] - guess));
            }
        }
        var packed = new MemoryStream();
        packed.Write(new byte[] { 0x78, 0x9c });
        using (var deflate = new DeflateStream(packed, CompressionLevel.Optimal, leaveOpen: true)) deflate.Write(lines.ToArray());
        packed.Write(new byte[4]);          // the check sum: nobody looks at it
        var file = new MemoryStream();
        file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        Chunk("IHDR", Number(Width).Concat(Number(Height)).Concat(new byte[] { 8, (byte)kind, 0, 0, 0 }).ToArray());
        Chunk("gAMA", new byte[4]);
        if (kind == 3) Chunk("PLTE", Palette);
        if (clear != null) Chunk("tRNS", clear);
        var all = packed.ToArray();
        for (int i = 0; i < pieces; i++) Chunk("IDAT", all[(all.Length * i / pieces)..(all.Length * (i + 1) / pieces)]);
        Chunk("IEND", Array.Empty<byte>());
        return file.ToArray();

        static byte[] Number(int value) => BitConverter.GetBytes(value).Reverse().ToArray();

        void Chunk(string name, byte[] body)
        {
            file.Write(Number(body.Length));
            file.Write(Encoding.ASCII.GetBytes(name));
            file.Write(body);
            file.Write(new byte[4]);
        }
    }

    private static byte[] Samples(int kind)
    {
        var chance = new Random(5 + kind);
        var samples = new byte[Width * Height * Channels(kind)];
        for (int i = 0; i < samples.Length; i++) samples[i] = (byte)(kind == 3 ? chance.Next(16) : (i * 3 + chance.Next(40)) & 255);
        return samples;
    }

    private static byte[] Rgba(int kind, byte[] samples, byte[] clear)
    {
        int step = Channels(kind);
        var rgba = new List<byte>();
        for (int i = 0; i < samples.Length; i += step)
            rgba.AddRange(kind switch
            {
                6 => samples[i..(i + 4)],
                2 => new[] { samples[i], samples[i + 1], samples[i + 2], clear != null && clear[1] == samples[i] && clear[3] == samples[i + 1] && clear[5] == samples[i + 2] ? (byte)0 : (byte)255 },
                3 => new[] { Palette[samples[i] * 3], Palette[samples[i] * 3 + 1], Palette[samples[i] * 3 + 2], clear != null && samples[i] < clear.Length ? clear[samples[i]] : (byte)255 },
                4 => new[] { samples[i], samples[i], samples[i], samples[i + 1] },
                _ => new[] { samples[i], samples[i], samples[i], clear != null && clear[1] == samples[i] ? (byte)0 : (byte)255 },
            });
        return rgba.ToArray();
    }

    [Theory, InlineData(0), InlineData(2), InlineData(3), InlineData(4), InlineData(6)]
    public void Every_kind_comes_out_as_it_went_in(int kind)
    {
        var samples = Samples(kind);
        foreach (var clear in new[] { null, kind switch { 0 => new byte[] { 0, samples[4] }, 2 => new byte[] { 0, samples[3], 0, samples[4], 0, samples[5] }, 3 => new byte[] { 0, 90, 200 }, _ => null } })
            foreach (int pieces in new[] { 1, 2, 9 })
            {
                var file = Write(kind, samples, clear, pieces);
                var wanted = Rgba(kind, samples, clear);
                var upright = PngImage.Decode(file, topDown: true);
                Assert.Equal((Width, Height), (upright.Width, upright.Height));
                Assert.Equal(wanted, upright.Rgba);
                var turned = PngImage.Decode(file).Rgba;
                for (int y = 0; y < Height; y++)
                    Assert.Equal(wanted[(y * Width * 4)..((y + 1) * Width * 4)], turned[((Height - 1 - y) * Width * 4)..((Height - y) * Width * 4)]);
            }
    }

    [Fact]
    public void It_is_unpacked_into_the_memory_it_is_given_and_nowhere_else()
    {
        var file = Write(6, Samples(6), pieces: 3);
        var longer = file.Concat(new byte[500]).ToArray();        // the array of a reader that had a larger file before
        int bytes = Width * Height * 4;
        using var room = NativeBytes.AtLeast(null, bytes + 64);
        for (int i = 0; i < room.Length; i++) Marshal.WriteByte(room.Address, i, 77);
        var size = PngImage.Unpack(longer, file.Length, topDown: false, asked =>
        {
            Assert.Equal(bytes, asked);
            return room.Address + 32;
        });
        Assert.Equal((Width, Height), size);
        var all = new byte[room.Length];
        Marshal.Copy(room.Address, all, 0, all.Length);
        Assert.Equal(PngImage.Decode(file).Rgba, all[32..(32 + bytes)]);
        Assert.All(all[..32].Concat(all[(32 + bytes)..]), b => Assert.Equal(77, b));
    }

    [Fact]
    public void A_damaged_file_is_refused()
    {
        var file = Write(6, Samples(6));
        Assert.Throws<InvalidDataException>(() => PngImage.Decode(null));
        Assert.Throws<InvalidDataException>(() => PngImage.Decode(Array.Empty<byte>()));
        Assert.Throws<InvalidDataException>(() => PngImage.Decode(file[..(file.Length / 2)]));
        Assert.Throws<InvalidDataException>(() => PngImage.Decode(file.Select((b, i) => i == 2 ? (byte)0 : b).ToArray()));
        Assert.Throws<NotSupportedException>(() => PngImage.Decode(file.Select((b, i) => i == 24 ? (byte)16 : b).ToArray()));
        var palette = Write(3, Samples(3).Select((b, i) => i == 30 ? (byte)200 : b).ToArray());
        Assert.Throws<InvalidDataException>(() => PngImage.Decode(palette));
    }

    [Fact]
    public void Its_first_bytes_tell_what_it_is()
    {
        var file = Write(6, Samples(6));
        Assert.Equal((Width, Height, 8, PngImage.RgbAndClear), PngImage.Head(file));
        Assert.Equal((Width, Height, 8, PngImage.Rgb), PngImage.Head(Write(2, Samples(2))));
        Assert.Equal(default, PngImage.Head(null));
        Assert.Equal(default, PngImage.Head(file[..32]));
        foreach (int at in new[] { 1, 5, 11, 13, 16 })        // the signature, the first chunk's length and name, and a width no picture has
            Assert.Equal(default, PngImage.Head(file.Select((b, i) => i == at ? (byte)200 : b).ToArray()));
        Assert.Equal(default, PngImage.Head(file.Select((b, i) => i is >= 20 and < 24 ? (byte)0 : b).ToArray()));
    }

    [Fact]
    public void The_size_alone_is_read_from_the_file()
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(file, Write(2, Samples(2)));
            Assert.Equal((Width, Height), PngImage.Size(file));
            File.WriteAllBytes(file, new byte[200]);
            Assert.Throws<InvalidDataException>(() => PngImage.Size(file));
            File.WriteAllBytes(file, new byte[5]);
            Assert.Throws<InvalidDataException>(() => PngImage.Size(file));
        }
        finally { File.Delete(file); }
    }
}
