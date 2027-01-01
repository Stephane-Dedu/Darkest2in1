using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class PaintedPictureTests
{
    private static byte[] Page(int width, int height, int mips, byte[] blocks, int? told = null)
    {
        var file = new MemoryStream();
        file.Write(new byte[] { 68, 68, 51, 84 });
        foreach (int number in new[] { 1, width, height, mips, 1, told ?? blocks.Length }) file.Write(BitConverter.GetBytes(number));
        using (var pack = new DeflateStream(file, CompressionLevel.Fastest, leaveOpen: true)) pack.Write(blocks);
        return file.ToArray();
    }

    private static byte[] Blocks(int width, int height, int mips)
    {
        var blocks = new byte[PaintedPicture.BlockBytes(width, height, mips)];
        new Random(9).NextBytes(blocks);
        return blocks;
    }

    [Fact]
    public void A_page_is_read_with_all_its_smaller_sizes_and_goes_when_it_is_let_go_of()
    {
        var blocks = Blocks(512, 256, 10);
        Assert.Equal(128 * 64 * 16 + 64 * 32 * 16 + 32 * 16 * 16 + 16 * 8 * 16 + 8 * 4 * 16 + 4 * 2 * 16 + 2 * 16 + 3 * 16, blocks.Length);
        var picture = PaintedPicture.Read(new Drop(Page(512, 256, 10, blocks)));
        Assert.Equal((512, 256, 10), (picture.Width, picture.Height, picture.Mips));
        Assert.Equal(blocks.Length, picture.Blocks.Length);
        var read = new byte[blocks.Length];
        Marshal.Copy(picture.Blocks.Address, read, 0, read.Length);
        Assert.Equal(blocks, read);
        picture.Dispose();
        Assert.Null(picture.Blocks);
        picture.Dispose();
    }

    [Fact]
    public void A_page_that_is_not_one_is_refused()
    {
        var blocks = Blocks(64, 64, 1);
        var good = Page(64, 64, 1, blocks);
        Assert.Throws<EndOfStreamException>(() => PaintedPicture.Read(new MemoryStream(good[..20])));
        Assert.ThrowsAny<Exception>(() => PaintedPicture.Read(new MemoryStream(good[..(good.Length / 2)])));
        Assert.Throws<InvalidDataException>(() => PaintedPicture.Read(new MemoryStream(good.Select((b, i) => i == 0 ? (byte)1 : b).ToArray())));
        Assert.Throws<InvalidDataException>(() => PaintedPicture.Read(new MemoryStream(Page(66, 64, 1, blocks))));
        Assert.Throws<InvalidDataException>(() => PaintedPicture.Read(new MemoryStream(Page(8192, 64, 1, blocks))));
        Assert.Throws<InvalidDataException>(() => PaintedPicture.Read(new MemoryStream(Page(64, 64, 14, blocks))));
        Assert.Throws<InvalidDataException>(() => PaintedPicture.Read(new MemoryStream(Page(64, 64, 1, blocks, told: 12))));
        Assert.Throws<EndOfStreamException>(() => PaintedPicture.Read(new MemoryStream(Page(64, 64, 1, blocks[..100], told: blocks.Length))));
    }

    [Fact]
    public void Memory_is_used_again_where_it_is_large_enough()
    {
        var first = NativeBytes.AtLeast(null, 1000);
        Assert.Same(first, NativeBytes.AtLeast(first, 400));
        var larger = NativeBytes.AtLeast(first, 2000);
        Assert.NotSame(first, larger);
        Assert.Equal((IntPtr.Zero, 0), (first.Address, first.Length));
        Assert.Equal(2000, larger.Length);
        larger.Dispose();
        larger.Dispose();
        Assert.Equal(300, NativeBytes.AtLeast(larger, 300).Length);
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeBytes(0));
    }

    // A file that gives a few bytes at a time, as a slow disk does.
    private sealed class Drop : MemoryStream
    {
        public Drop(byte[] bytes) : base(bytes) { }
        public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(count, 7));
    }
}
