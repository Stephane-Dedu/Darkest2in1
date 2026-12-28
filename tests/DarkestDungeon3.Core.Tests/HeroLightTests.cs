using System;
using DarkestDungeon3.Core.Dungeon;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class HeroLightTests
{
    // a street in flames: a warm wall glow, a strong fire on the right, a blue lamp on the left
    private static readonly HeroLight Street = new(1f, .8f, .55f,
        new HeroLight.Lamp(2.4f, 1.1f, .35f, .8f, -.3f, -.5f), new HeroLight.Lamp(.2f, .45f, 1.1f, -.9f, .1f, -.4f));

    private static float Grey(float r, float g, float b) => .2126f * r + .7152f * g + .0722f * b;

    [Fact]
    public void ACalmerLightIsAsBrightAndShinesFromTheSameSide()
    {
        var calm = Street.Calm(.6f, .75f);

        Assert.Equal(Grey(Street.R, Street.G, Street.B), Grey(calm.R, calm.G, calm.B), 4);
        Assert.Equal(Grey(Street.Right.R, Street.Right.G, Street.Right.B), Grey(calm.Right.R, calm.Right.G, calm.Right.B), 4);
        Assert.Equal(Grey(Street.Left.R, Street.Left.G, Street.Left.B), Grey(calm.Left.R, calm.Left.G, calm.Left.B), 4);
        Assert.Equal((Street.Right.X, Street.Right.Y, Street.Right.Z), (calm.Right.X, calm.Right.Y, calm.Right.Z));
        Assert.Equal((Street.Left.X, Street.Left.Y, Street.Left.Z), (calm.Left.X, calm.Left.Y, calm.Left.Z));
    }

    [Fact]
    public void ACalmerLightKeepsItsHueWithLessOfIt()
    {
        var calm = Street.Calm(.6f, .75f);

        Assert.True(calm.R > calm.G && calm.G > calm.B, "still a warm place");
        Assert.True(calm.Left.B > calm.Left.G && calm.Left.G > calm.Left.R, "still a blue lamp");
        Assert.Equal(.6f, (calm.R - calm.B) / (Street.R - Street.B), 4);
        Assert.Equal(.75f, (calm.Right.R - calm.Right.B) / (Street.Right.R - Street.Right.B), 4);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(0f)]
    public void AllOrNothingOfTheColour(float left)
    {
        var light = Street.Calm(left, left);
        if (left == 1f) Assert.True(light.Near(in Street));
        else Assert.Equal((light.R, light.Right.R), (light.B, light.Right.B));
    }

    [Fact]
    public void AMirroredPlaceSwapsItsLamps()
    {
        var turned = Street.Mirrored();
        Assert.Equal(Street.Left.B, turned.Right.B);
        Assert.Equal(-Street.Left.X, turned.Right.X);
        Assert.True(turned.Mirrored().Near(in Street));
    }

    [Fact]
    public void ColouredGlassTouchesOnlyTheLamps()
    {
        var seen = Street.Through(1f, .5f, 0f);
        Assert.Equal((Street.R, Street.G, Street.B), (seen.R, seen.G, seen.B));
        Assert.Equal(Street.Right.G * .5f, seen.Right.G, 5);
        Assert.Equal(0f, seen.Left.B);
    }

    [Fact]
    public void LampsGoOutWithoutTurning()
    {
        var dark = Street.Unlit();
        Assert.Equal((0f, 0f), (dark.Right.Strength, dark.Left.Strength));
        Assert.Equal(Street.Right.X, dark.Right.X);
        Assert.Equal(Street.Left.X, dark.Left.X);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(.5f)]
    [InlineData(2f)]
    public void AStrongerLightHasStrongerLamps(float strength)
    {
        var light = Street.Scaled(strength);
        Assert.Equal(Street.Right.R * strength, light.Right.R, 4);
        // below full strength the place's own colour fades towards plain white as well, above it only the lamps grow
        Assert.Equal(strength >= 1f ? Street.B : 1f + (Street.B - 1f) * strength, light.B, 4);
    }

    [Fact]
    public void ACampfireLightsTheSideItStandsOnAndFadesWithTheDistance()
    {
        var near = HeroLight.Campfire(1f, 1f);
        var far = HeroLight.Campfire(4f, 1f);
        var behind = HeroLight.Campfire(-1f, 1f);

        Assert.True(near.Right.Strength > far.Right.Strength);
        Assert.Equal(0f, near.Left.Strength);
        Assert.Equal(near.Right.Strength, behind.Left.Strength, 4);
        Assert.True(near.Right.X > 0f && behind.Left.X < 0f);
        Assert.True(HeroLight.Campfire(1f, 1f, night: true).R < near.R, "darker at night");
        Assert.InRange(Math.Abs(HeroLight.Flicker(3.3f) - 1f), 0f, .1f);
    }

    [Fact]
    public void ASmallThingInAStrongLightKeepsTheColourOfThatLight()
    {
        var fire = new HeroLight(3f, 1.5f, .6f, new HeroLight.Lamp(2f, 1f, .4f, 1f, 0f, 0f), new HeroLight.Lamp(0f, 0f, 0f, -1f, 0f, 0f));

        var (r, g, b) = fire.Even(.5f, .25f, 0f, 1f);

        Assert.Equal((1f, .5f, .2f), (r, (float)Math.Round(g, 3), (float)Math.Round(b, 3)));
        Assert.Equal((.5f, .5f, .5f), HeroLight.None.Even(.5f, .25f, 0f, 1f));             // a weak one is left as it is
        Assert.Equal((.1f, .1f, .1f), HeroLight.None.Dimmed(0f).Even(1f, 1f, .1f, 1f));    // and nothing is quite black
    }
}
