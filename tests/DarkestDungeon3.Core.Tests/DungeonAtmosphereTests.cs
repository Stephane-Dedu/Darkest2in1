using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public sealed class DungeonAtmosphereTests
{
    [Theory]
    [InlineData("dd2_city", 24, "smoke")]
    [InlineData("dd2_farm", 9, "gas")]
    [InlineData("dd2_forest", 9, "forest")]
    [InlineData("dd2_coast", 9, "mist")]
    [InlineData("crypts", 0, null)]
    public void RegionalMotionIsBoundedRepeatableAndIndependentOfGameplayRandom(string region, int count, string effect)
    {
        var first = new List<DungeonAtmosphere.Particle>();
        var second = new List<DungeonAtmosphere.Particle>();
        DungeonAtmosphere.Fill(first, region, int.MinValue, 12.5f, 100);
        DungeonAtmosphere.Fill(second, region, int.MinValue, 12.5f, 100);
        Assert.Equal(count, first.Count);
        Assert.Equal(first, second);
        if (count == 0) return;
        Assert.Equal(effect, first[0].Effect);
        Assert.All(first, p => { Assert.InRange(p.Alpha,0,1); Assert.True(p.Width > 0 && p.Height > 0); });
        DungeonAtmosphere.Fill(second, region, int.MinValue, 13, 100);
        Assert.NotEqual(first, second);
        DungeonAtmosphere.Fill(second, region, int.MinValue, 12.5f, 0);
        for (int i = 0; i < first.Count; i++)
        { Assert.Equal(first[i].X, second[i].X); Assert.Equal(first[i].Y, second[i].Y); Assert.Equal(first[i].Alpha*.35f,second[i].Alpha,5); }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(.5f)]
    [InlineData(1)]
    public void EffectsFollowTheSamePanWithoutMirroringOrEnteringTheHud(float progress)
    {
        var particles = new List<DungeonAtmosphere.Particle>();
        DungeonAtmosphere.Fill(particles,"dd2_city",7,10,100);
        var crop = CorridorPanoramaLayout.Crop(2880,1080,progress);
        foreach (var p in particles)
            if (DungeonAtmosphere.Project(p,crop,new ExpeditionMap3D.MapRect(.25f,.375f,.125f,.125f),out var r,out var uv))
            {
                Assert.InRange(r.X,0,1920); Assert.InRange(r.Y,0,720);
                Assert.InRange(r.X+r.Width,0,1920.001f); Assert.InRange(r.Y+r.Height,0,720.001f);
                Assert.InRange(uv.X,.25f,.375f); Assert.InRange(uv.Y,.375f,.5f);
                Assert.True(uv.Width > 0 && uv.Height > 0);
                Assert.True(uv.X+uv.Width <= .37501f && uv.Y+uv.Height <= .50001f);
            }
    }

    [Theory]
    [InlineData(.64f, .08f)]   // the Shroud's mist
    [InlineData(.42f, .16f)]   // the Sprawl's smoke
    [InlineData(1f, .59f)]     // a brazier's flames
    [InlineData(1f, 1f)]
    [InlineData(.25f, .3f)]    // no brighter than the wall
    [InlineData(.1f, .5f)]
    public void MistBehindAFightIsAsThickAsOnTheRoad(float value, float alpha)
    {
        const float wall = .25f;
        float road = wall + (value - wall) * alpha;
        var fight = DungeonAtmosphere.InLinearLight(value, value * .9f, value * .5f, alpha);
        float mixed = Light(wall) + (fight.R - Light(wall)) * fight.Alpha;
        Assert.InRange(mixed, Light(road) - .0005f, Light(road) + .0005f);
        Assert.True(fight.G < fight.R && fight.B < fight.G);
        Assert.InRange(fight.Alpha, 0f, 1f);
        Assert.Equal(0f, DungeonAtmosphere.InLinearLight(value, value, value, 0f).Alpha, 5);

        static float Light(float x) => x <= .04045f ? x / 12.92f : (float)Math.Pow((x + .055) / 1.055, 2.4);
    }

    [Fact]
    public void SprawlCanvasAtmosphereKeepsEmbersButLeavesPaintedFiresWithTheirPanorama()
    {
        const string region = "dd2_city";
        var fullFrame = DungeonAtmosphere.Scene.For3D(region, 196, 70);
        var panorama = new DungeonAtmosphere.Scene(region, 196, 70,
            CorridorPanoramaLayout.Crop(4096, 768, .75f, 6), .8f, "sprawl.png");
        var particles = new List<DungeonAtmosphere.Particle>();
        var fires = new[] { new ExpeditionMap3D.MapRect(500, 570, 50, 60) };

        fullFrame.Fill(particles, 12, fires);
        Assert.Equal(24, particles.Count);
        Assert.Contains(particles, p => p.Effect == "ember");
        Assert.DoesNotContain(particles, p => p.Effect == "fire");
        Assert.Equal(0, fullFrame.Crop.X);
        Assert.Equal(1, fullFrame.Crop.Width);

        panorama.Fill(particles, 12, fires);
        Assert.Equal(26, particles.Count);
        Assert.Single(particles, p => p.Effect == "fire");
        Assert.True(panorama.Crop.Width < fullFrame.Crop.Width);

        fullFrame.Fill(particles, 17, fires);
        Assert.Equal(24, particles.Count);
        Assert.DoesNotContain(particles, p => p.Effect == "fire");
    }

    [Fact]
    public void ClippingTheTopAndBottomSelectsTheCorrectPartOfTheAtlas()
    {
        var crop = new PanoramaCrop(0,0,1,1);
        var atlas = new ExpeditionMap3D.MapRect(.25f,.5f,.25f,.25f);
        var p = new DungeonAtmosphere.Particle("mist",960,0,400,100,0,1,1,1,1);
        Assert.True(DungeonAtmosphere.Project(p,crop,atlas,out var rect,out var uv));
        Assert.Equal(0,rect.Y,3); Assert.Equal(50,rect.Height,3);
        Assert.Equal(.5f,uv.Y,6); Assert.Equal(.125f,uv.Height,6);
        p = new DungeonAtmosphere.Particle("mist",960,720,400,100,0,1,1,1,1);
        Assert.True(DungeonAtmosphere.Project(p,crop,atlas,out rect,out uv));
        Assert.Equal(670,rect.Y,3); Assert.Equal(50,rect.Height,3);
        Assert.Equal(.625f,uv.Y,6); Assert.Equal(.125f,uv.Height,6);
    }
}
