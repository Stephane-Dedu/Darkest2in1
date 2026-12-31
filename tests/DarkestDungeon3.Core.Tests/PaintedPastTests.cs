using System;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class PaintedPastTests
{
    private const string Two = "{\"version\":1,\"pasts\":[{\"boss\":\"necromancer\",\"file\":\"necromancer.gltf\",\"width\":19.2},{\"boss\":\"hag\",\"file\":\"hag.gltf\",\"width\":19.2}]}";

    [Fact]
    public void EveryBossHasARoomOfHisOwn()
    {
        var rooms = PaintedPasts.Parse(Two, "/packs/past");
        Assert.Equal(new[] { "hag", "necromancer" }, rooms.Keys.OrderBy(k => k));
        var room = rooms["necromancer"];
        Assert.Equal(Path.Combine("/packs/past", "necromancer.gltf"), room.File);
        Assert.True(room.Painted);
        Assert.False(room.IsHall);
        Assert.Equal(19.2f, room.Width);
    }

    [Theory]
    [InlineData("{\"version\":2,\"pasts\":[]}")]
    [InlineData("{\"version\":1}")]
    [InlineData("{\"version\":1,\"pasts\":[{\"boss\":\"hag\",\"file\":\"../hag.gltf\",\"width\":19.2}]}")]
    [InlineData("{\"version\":1,\"pasts\":[{\"boss\":\"hag\",\"file\":\"hag.gltf\",\"width\":99}]}")]
    [InlineData("{\"version\":1,\"pasts\":[{\"file\":\"hag.gltf\",\"width\":19.2}]}")]
    [InlineData("{\"version\":1,\"pasts\":[{\"boss\":\"hag\",\"file\":\"a.gltf\",\"width\":19.2},{\"boss\":\"hag\",\"file\":\"b.gltf\",\"width\":19.2}]}")]
    public void ABadManifestIsRefused(string json) => Assert.Throws<InvalidDataException>(() => PaintedPasts.Parse(json, "/packs/past"));

    [Fact]
    public void WithoutThePackThereIsNoRoom()
    {
        Assert.Empty(PaintedPasts.Load(null));
        Assert.Empty(PaintedPasts.Load(Path.Combine(Path.GetTempPath(), "dd3-no-such-pack")));
    }

    [Fact]
    public void ThePackIsReadWithItsLight()
    {
        string packs = Path.Combine(Path.GetTempPath(), "dd3-past-" + Guid.NewGuid().ToString("N")), folder = Path.Combine(packs, PaintedPasts.Folder);
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllText(Path.Combine(folder, PaintedPasts.Manifest), Two);
            Assert.All(PaintedPasts.Load(packs).Values, room => Assert.False(room.HasLight));
        }
        finally { Directory.Delete(packs, recursive: true); }
    }

    private static float Area(BurningPicture picture)
    {
        double area = 0;
        for (int i = 0; i < picture.Triangles.Count; i += 3)
        {
            var (a, b, c) = (picture.Points[picture.Triangles[i]], picture.Points[picture.Triangles[i + 1]], picture.Points[picture.Triangles[i + 2]]);
            double twice = (c.X - a.X) * (double)(b.Y - a.Y) - (b.X - a.X) * (double)(c.Y - a.Y);
            Assert.True(twice >= -.01, "every triangle looks the same way");
            area += twice / 2;
        }
        return (float)(area / (BurningPicture.Width * (double)BurningPicture.Height));
    }

    [Fact]
    public void ThePictureIsWholeAndThenGone()
    {
        var picture = new BurningPicture(960, 380, 7);
        picture.Cut(-.01f);
        Assert.Equal(1f, Area(picture), 3);
        Assert.Empty(picture.Rim);
        picture.Cut(1f);
        Assert.Empty(picture.Points);
        Assert.Empty(picture.Rim);
    }

    [Theory]
    [InlineData(960f, 380f, 1)]
    [InlineData(420f, 300f, 2)]
    [InlineData(1700f, 560f, 3)]
    public void ItBurnsFromTheEyeOutwardsAndNeverComesBack(float x, float y, int seed)
    {
        var picture = new BurningPicture(x, y, seed);
        float left = 1f;
        for (float time = 0f; time <= 1f; time += .05f)
        {
            picture.Cut(time);
            float now = Area(picture);
            Assert.True(now <= left + 1e-4f, $"at {time}");
            left = now;
        }
        picture.Cut(.12f);
        Assert.NotEmpty(picture.Rim);
        Assert.All(picture.Rim, point => Assert.True(Math.Abs(point.X - x) + Math.Abs(point.Y - y) < 1200f));
        Assert.True(picture.When((int)(x / BurningPicture.Cell), (int)(y / BurningPicture.Cell)) < .08f, "the eye goes first");
        Assert.True(Area(picture) > .7f);
    }

    [Fact]
    public void ItsRimIsClosedAndPointsToWhatIsLeft()
    {
        var picture = new BurningPicture(960, 380, 11);
        picture.Cut(.4f);
        Assert.Equal(0, picture.Rim.Count % 2);
        // Every piece ends where another begins, but at the picture's own edge.
        var ends = picture.Rim.GroupBy(p => (Math.Round(p.X, 2), Math.Round(p.Y, 2))).Where(g => g.Count() == 1).Select(g => g.First());
        Assert.All(ends, p => Assert.True(p.X < .1f || p.Y < .1f || p.X > BurningPicture.Width - .1f || p.Y > BurningPicture.Height - .1f, $"{p.X} {p.Y}"));
        Assert.All(picture.Rim, p => Assert.Equal(1f, p.TowardsX * p.TowardsX + p.TowardsY * p.TowardsY, 2));
        int right = 0;
        foreach (var p in picture.Rim)
        {
            int column = (int)Math.Round((p.X + p.TowardsX * 9f) / BurningPicture.Cell), row = (int)Math.Round((p.Y + p.TowardsY * 9f) / BurningPicture.Cell);
            if (column < 0 || row < 0 || column > BurningPicture.Across || row > BurningPicture.Down || picture.When(column, row) > .4f) right++;
        }
        Assert.True(right > picture.Rim.Count * .85, $"{right} of {picture.Rim.Count}");
    }

    [Fact]
    public void TheSameSeedBurnsTheSameWay()
    {
        var (a, b, c) = (new BurningPicture(960, 380, 5), new BurningPicture(960, 380, 5), new BurningPicture(960, 380, 6));
        foreach (var picture in new[] { a, b, c }) picture.Cut(.5f);
        Assert.Equal(a.Points, b.Points);
        Assert.NotEqual(a.Points, c.Points);
    }
}
