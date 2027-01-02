using System;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class CloseUpFrameTests
{
    // DD2's close-up of a blow: 18 degrees wide, the eye .6 above the ground and 6.7 before whoever is struck, looking up a little.
    private const float Slope = .1584f, Eye = .6f, Away = 6.7f, Tilt = 3.3f * (float)Math.PI / 180f;

    private static (float Up, float Ahead) Seen(float high, float back = 0f, float up = 0f)
    {
        float y = high - Eye, c = (float)Math.Cos(Tilt), s = (float)Math.Sin(Tilt);
        return (y * c - Away * s - up, Away * c + y * s + back);
    }

    // Where it is in the picture: 1 the upper edge, -1 the lower one.
    private static float On((float Up, float Ahead) at) => at.Up / (at.Ahead * Slope);

    private static (float Back, float Up) Room(float tall)
    {
        var (feet, head) = (Seen(0f), Seen(tall));
        return CloseUpFrame.Room(Slope, feet.Up, feet.Ahead, head.Up, head.Ahead);
    }

    [Fact]
    public void WhereAManStandsDd2sPictureIsLeftAlone() => Assert.Equal((0f, 0f), Room(1.85f));

    [Theory]
    [InlineData(2.2f)]
    [InlineData(2.86f)]
    [InlineData(3.3f)]
    public void ABossIsSeenFromHeadToFoot(float tall)
    {
        var (back, up) = Room(tall);
        Assert.True(back > 0f);
        Assert.Equal(1f - CloseUpFrame.Above, On(Seen(tall, back, up)), 3);
        float feet = On(Seen(0f, back, up));
        Assert.InRange(feet, On(Seen(0f)) - .001f, CloseUpFrame.Below - 1f + .001f);      // the ground is there, and no lower than DD2 had it
    }

    [Fact]
    public void ItSetsOffWithoutAJump()
    {
        var last = Room(1.8f);
        for (float tall = 1.8f; tall < 3.6f; tall += .01f)
        {
            var now = Room(tall);
            Assert.InRange(now.Back - last.Back, -.001f, .11f);
            Assert.InRange(now.Up - last.Up, -.02f, .03f);
            last = now;
        }
    }

    private static (float Back, float Up) OwnRoom(float tall)
    {
        var (feet, head) = (Seen(0f), Seen(tall));
        return CloseUpFrame.Room(Slope, feet.Up, feet.Ahead, head.Up, head.Ahead, CloseUpFrame.AboveOwn(Slope, head.Up, head.Ahead));
    }

    [Fact]
    public void WhoeverFitsIntoDd2sPictureIsFilmedAsDd2DoesIt()
    {
        float fits = 1.5f;
        while (On(Seen(fits + .01f)) < 1f) fits += .01f;
        Assert.InRange(fits, 1.9f, 2.2f);                                   // most of DD2's own are no taller
        for (float tall = 1.2f; tall <= fits; tall += .05f) Assert.Equal((0f, 0f), OwnRoom(tall));
    }

    [Fact]
    public void Dd2sOwnGiantsGetTheRoomOfABoss()
    {
        var last = OwnRoom(1.8f);
        for (float tall = 1.8f; tall < 3.6f; tall += .01f)
        {
            var now = OwnRoom(tall);
            Assert.InRange(now.Back - last.Back, -.001f, .2f);              // no size at which the picture jumps
            last = now;
        }
        foreach (float tall in new[] { 2.5f, 2.99f, 3.4f }) Assert.Equal(Room(tall), OwnRoom(tall));
        Assert.Equal(0f, CloseUpFrame.AboveOwn(Slope, 1f, -1f));
        Assert.Equal(0f, CloseUpFrame.AboveOwn(Slope, float.NaN, 5f));
    }

    [Theory]
    [InlineData(1.85f, 0f)]          // all of him is seen already
    [InlineData(2.6f, .71f)]         // pushed out to the right: the camera follows until his edge is in the picture again
    [InlineData(6f, .91f)]           // but never leaves the hero on the left behind
    public void TheCameraFollowsWhoeverABlowPushesOutOfThePicture(float right, float goes)
    {
        const float wide = .39f, away = 5f;
        float aside = CloseUpFrame.Aside(wide, -.98f, away, right, away);
        Assert.Equal(goes, aside, 2);
        Assert.True(aside == 0f || right - aside >= wide * away * (1f - CloseUpFrame.Beside) - .001f);
        Assert.True(-.98f - aside >= -wide * away * (1f - CloseUpFrame.Beside) - .001f);
    }

    [Fact]
    public void WhoeverIsBehindTheCameraMovesNothing()
    {
        Assert.Equal((0f, 0f), CloseUpFrame.Room(Slope, -1f, -.5f, 2f, -.5f));
        Assert.Equal((0f, 0f), CloseUpFrame.Room(0f, -1f, 5f, 2f, 5f));
        Assert.Equal((0f, 0f), CloseUpFrame.Room(Slope, float.NaN, 5f, 2f, 5f));
        Assert.Equal(0f, CloseUpFrame.Aside(.28f, -1f, -2f, 3f, 5f));
        Assert.Equal(0f, CloseUpFrame.Aside(.28f, -9f, 5f, 3f, 5f));
        Assert.Equal(0f, CloseUpFrame.Aside(.28f, -1f, 5f, float.NaN, 5f));
    }
}
