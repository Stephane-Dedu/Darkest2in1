using System; // woven
using System.IO; // woven
using System.IO.Compression; // woven

namespace DarkestDungeon3.Core.Presentation;

public sealed class PaintedPicture
{
    public const int MaxSide = 4096, MaxMips = 13, HeaderBytes = 28;
    public const long MaxFileBytes = 33554432L;
    public int Width { get; private set; }
    public int Height { get; private set; }
    public int Mips { get; private set; }
    public byte[] Blocks { get; private set; }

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

    public static PaintedPicture Read(Stream file, Func<int, byte[]> buffer = null)
    {
        var head = new byte[HeaderBytes];
        Fill(file, head, "header");
        if (head[0] != 68 || head[1] != 68 || head[2] != 51 || head[3] != 84 || BitConverter.ToInt32(head, 4) != 1)
            throw new InvalidDataException("Not a painted scenery picture");
        var picture = new PaintedPicture { Width = BitConverter.ToInt32(head, 8), Height = BitConverter.ToInt32(head, 12),
            Mips = BitConverter.ToInt32(head, 16) };
        if (picture.Width < 4 || picture.Width > MaxSide || picture.Height < 4 || picture.Height > MaxSide
            || picture.Width % 4 != 0 || picture.Height % 4 != 0 || picture.Mips < 1 || picture.Mips > 13
            || BitConverter.ToInt32(head, 20) != 1)
            throw new InvalidDataException("Painted scenery picture has an unknown size or format");
        int length = BlockBytes(picture.Width, picture.Height, picture.Mips);
        if (BitConverter.ToUInt32(head, 24) != (uint)length)
            throw new InvalidDataException("Painted scenery picture has the wrong length");
        picture.Blocks = buffer?.Invoke(length) ?? new byte[length];
        if (picture.Blocks.Length != length)
            throw new ArgumentException("The lent buffer has the wrong length", "buffer");
        using var unpack = new DeflateStream(file, CompressionMode.Decompress, leaveOpen: true);
        Fill(unpack, picture.Blocks, "blocks");
        return picture;
    }

    private static void Fill(Stream from, byte[] to, string what)
    {
        int read;
        for (int at = 0; at < to.Length; at += read)
        {
            read = from.Read(to, at, to.Length - at);
            if (read <= 0) throw new EndOfStreamException("Painted scenery picture ends inside its " + what);
        }
    }
}
