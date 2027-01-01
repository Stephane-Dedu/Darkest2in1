using System;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>A painted page (.dd3t): the graphics card's own blocks with all their smaller sizes, packed. It is let go of once the card has it.</summary>
public sealed class PaintedPicture : IDisposable
{
    public const int MaxSide = 4096, MaxMips = 13, HeaderBytes = 28;
    public const long MaxFileBytes = 33554432L;
    private const int Gulp = 1 << 17;
    [ThreadStatic] private static byte[] _gulp;

    public int Width { get; private set; }
    public int Height { get; private set; }
    public int Mips { get; private set; }
    public NativeBytes Blocks { get; private set; }

    public static int BlockBytes(int width, int height, int mips)
    {
        int total = 0;
        for (int mip = 0; mip < mips; mip++)
        {
            total += Math.Max(1, (width + 3) / 4) * Math.Max(1, (height + 3) / 4) * 16;
            width = Math.Max(1, width / 2);
            height = Math.Max(1, height / 2);
        }
        return total;
    }

    /// <summary>A page from the disk, by itself or in a pack.</summary>
    public static PaintedPicture Load(string path)
    {
        using var file = new BufferedStream(PackFiles.OpenRead(path), Gulp);
        return Read(file);
    }

    public static PaintedPicture Read(Stream file)
    {
        var head = new byte[HeaderBytes];
        for (int at = 0, read; at < head.Length; at += read)
            if ((read = file.Read(head, at, head.Length - at)) <= 0) throw new EndOfStreamException("Painted scenery picture ends inside its header");
        if (head[0] != 68 || head[1] != 68 || head[2] != 51 || head[3] != 84 || BitConverter.ToInt32(head, 4) != 1)
            throw new InvalidDataException("Not a painted scenery picture");
        var picture = new PaintedPicture { Width = BitConverter.ToInt32(head, 8), Height = BitConverter.ToInt32(head, 12),
            Mips = BitConverter.ToInt32(head, 16) };
        if (picture.Width < 4 || picture.Width > MaxSide || picture.Height < 4 || picture.Height > MaxSide
            || picture.Width % 4 != 0 || picture.Height % 4 != 0 || picture.Mips < 1 || picture.Mips > MaxMips
            || BitConverter.ToInt32(head, 20) != 1)
            throw new InvalidDataException("Painted scenery picture has an unknown size or format");
        int length = BlockBytes(picture.Width, picture.Height, picture.Mips);
        if (BitConverter.ToUInt32(head, 24) != (uint)length)
            throw new InvalidDataException("Painted scenery picture has the wrong length");
        picture.Blocks = new NativeBytes(length);
        try { Unpack(file, picture.Blocks); }
        catch { picture.Dispose(); throw; }
        return picture;
    }

    private static void Unpack(Stream file, NativeBytes blocks)
    {
        var gulp = _gulp ??= new byte[Gulp];
        using var unpack = new DeflateStream(file, CompressionMode.Decompress, leaveOpen: true);
        for (int at = 0, read; at < blocks.Length; at += read)
        {
            read = unpack.Read(gulp, 0, Math.Min(gulp.Length, blocks.Length - at));
            if (read <= 0) throw new EndOfStreamException("Painted scenery picture ends inside its blocks");
            Marshal.Copy(gulp, 0, blocks.Address + at, read);
        }
    }

    public void Dispose()
    {
        Blocks?.Dispose();
        Blocks = null;
    }
}
