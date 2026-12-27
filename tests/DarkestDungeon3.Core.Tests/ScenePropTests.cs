using System.IO.Compression;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;

namespace DarkestDungeon3.Core.Tests;

public class ScenePropTests
{
    /// <summary>A flat board, two units wide and high, that faces the viewer; its left half is reached by the left lamp,
    /// its right half by the right one, and the sky reaches all of it.</summary>
    private static byte[] Board(bool cut = false, Action<int[]> spoil = null, byte paint = 128)
    {
        const int size = 8;
        using var body = new MemoryStream();
        using (var write = new BinaryWriter(body, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            foreach (float n in new float[] { -1, 0, 0, -1, 2, 0, 1, 2, 0, 1, 0, 0 }) write.Write(n);
            foreach (ushort n in new ushort[] { 0, 0, 0, 65535, 65535, 65535, 65535, 0 }) write.Write(n);
            foreach (int n in new[] { 0, 1, 2, 0, 2, 3 }) write.Write(n);
            // Rows are written as the difference to the one before: the first says it all.
            void Plane(int side, Func<int, byte> first) =>
                write.Write(Enumerable.Range(0, side * side).Select(i => i < side ? first(i) : (byte)0).ToArray());
            for (int c = 0; c < 3; c++) Plane(size, _ => paint);
            Plane(size / 2, _ => 255);
            Plane(size / 2, x => x < 2 ? (byte)255 : (byte)0);
            Plane(size / 2, x => x < 2 ? (byte)0 : (byte)255);
            Plane(size / 2, _ => 0);
            if (cut) write.Write(Enumerable.Range(0, size * size).Select(i => (byte)(i % size < 4 ? 0 : 255)).ToArray());
            write.Write(new byte[] { 0, 100, 200, 0 });
        }
        using var file = new MemoryStream();
        using (var write = new BinaryWriter(file, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            write.Write("DD3P"u8);
            var head = new[] { 1, 4, cut ? 0 : 6, cut ? 6 : 0, size, size, size / 2, size / 2, 2, 2, (int)body.Length };
            spoil?.Invoke(head);
            foreach (int n in head) write.Write(n);
            foreach (float n in new float[] { -1.5f, -1, 1.5f, 1, -1, 0, 0, 1, 2, 0 }) write.Write(n);
        }
        body.Position = 0;
        using (var pack = new DeflateStream(file, CompressionLevel.Fastest, leaveOpen: true)) body.CopyTo(pack);
        return file.ToArray();
    }

    private static HeroLight Lamps(float tint, HeroLight.Lamp right, HeroLight.Lamp left) => new(tint, tint, tint, right, left);
    private static readonly HeroLight.Lamp Off = new(0, 0, 0, 1, 0, 0);

    private static byte[] Lit(SceneProp prop, HeroLight light, float sky = 1f, float lamps = 1f)
    {
        var picture = new byte[prop.PictureBytes];
        prop.Light(light, sky, lamps, picture);
        return picture;
    }

    [Fact]
    public void PaintInPlainLightKeepsItsColour()
    {
        var prop = SceneProp.Read(Board(paint: 64));
        Assert.Equal(new[] { -1f, 0, 0, 1, 2, 0 }, prop.Low.Concat(prop.High));
        // 64 of 127.5 is half the brightness of white paint, 128 out of 255.
        var picture = Lit(prop, Lamps(1f, Off, Off));
        Assert.All(Enumerable.Range(0, 64), i => Assert.InRange(picture[i * 4], (byte)126, (byte)130));
        Assert.Equal(255, picture[3]);
        // Every smaller picture follows, down to a single point of the same colour.
        Assert.Equal((64 + 16 + 4 + 1) * 4, prop.PictureBytes);
        Assert.InRange(picture[prop.PictureBytes - 4], (byte)126, (byte)130);
    }

    [Fact]
    public void EachLampLightsItsOwnSideAndWhiteIsTheMost()
    {
        var prop = SceneProp.Read(Board(paint: 64));
        var fire = new HeroLight.Lamp(3f, 1f, .2f, -1, 0, 0);
        var picture = Lit(prop, Lamps(.3f, Off, fire));
        (byte R, byte G, byte B) At(int x) => (picture[x * 4], picture[x * 4 + 1], picture[x * 4 + 2]);
        Assert.True(At(0).R > At(7).R + 60);
        Assert.True(At(0).R > At(0).B + 60);
        Assert.Equal(At(7).R, At(7).B);
        var mirrored = Lit(prop, Lamps(.3f, Off, fire).Mirrored());
        Assert.Equal(At(0).R, mirrored[7 * 4]);
        // Far too much light ends in white and not in something dark.
        Assert.True(Lit(prop, Lamps(50f, fire, fire))[0] >= 254);
    }

    [Fact]
    public void ALineOfSightMeetsTheBoardAndNotTheAirBesideIt()
    {
        var prop = SceneProp.Read(Board());
        Assert.True(prop.Hit(0, 4.5f, -23, 0, -3.5f, 23));
        Assert.False(prop.Hit(0, 4.5f, -23, 0, -1f, 23));
        Assert.False(prop.Hit(0, 4.5f, -23, 1.5f, -3.5f, 23));
        Assert.False(prop.Hit(0, 1, 5, 0, 0, 1));   // behind the viewer's back
        prop.GiveBackPaint();
        Assert.True(prop.Hit(.9f, 1.9f, -1, 0, 0, 1));
        Assert.Throws<InvalidOperationException>(() => Lit(prop, HeroLight.None));
    }

    [Fact]
    public void HolesStayHoles()
    {
        var picture = Lit(SceneProp.Read(Board(cut: true)), HeroLight.None);
        Assert.Equal(0, picture[3]);
        Assert.Equal(255, picture[7 * 4 + 3]);
    }

    [Fact]
    public void AFileThatDoesNotAddUpIsRefused()
    {
        Assert.Throws<InvalidDataException>(() => SceneProp.Read(null));
        Assert.Throws<InvalidDataException>(() => SceneProp.Read(new byte[200]));
        Assert.Throws<InvalidDataException>(() => SceneProp.Read(Board(spoil: head => head[0] = 2)));
        Assert.Throws<InvalidDataException>(() => SceneProp.Read(Board(spoil: head => head[4] = 9)));
        Assert.Throws<InvalidDataException>(() => SceneProp.Read(Board(spoil: head => head[1] = int.MaxValue)));
        Assert.Throws<InvalidDataException>(() => SceneProp.Read(Board()[..^12]));
    }
}
