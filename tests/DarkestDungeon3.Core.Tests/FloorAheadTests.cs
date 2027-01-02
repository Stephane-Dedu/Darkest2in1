using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class FloorAheadTests
{
    [Fact]
    public void TheFloorGoesOnAtTheEdgeWithoutAJump()
    {
        Assert.Equal((0f, 1f), FloorAhead.At(0f));
        var (above, wider) = FloorAhead.At(1f);
        Assert.InRange(above, .98f, 1f);            // as large there as just above the edge
        Assert.InRange(wider, 1f, 1.01f);
        Assert.Equal(1f, FloorAhead.Light(0f));
    }

    [Fact]
    public void WhatIsNearerIsLargerAndNoWallComesIntoIt()
    {
        float above = 0f, wider = 1f, light = 1f;
        for (float below = 20f; below <= FloorAhead.Deep; below += 20f)
        {
            var now = FloorAhead.At(below);
            Assert.True(now.Above > above && now.Above < below && now.Wider > wider);
            Assert.True(FloorAhead.Light(below) < light);
            (above, wider, light) = (now.Above, now.Wider, FloorAhead.Light(below));
        }
        Assert.True(FloorAhead.At(150f).Above < 95f);      // three units behind the party the first walls stand
        Assert.InRange(wider, 2f, 2.4f);
        Assert.Equal(0f, light);
    }

    [Fact]
    public void AboveThePictureItGrowsDarkWithoutAnEdge()
    {
        Assert.Equal(1f, FloorAhead.LightAbove(0f));
        Assert.InRange(FloorAhead.LightAbove(10f), .98f, 1f);
        for (float above = 20f; above <= 280f; above += 20f) Assert.True(FloorAhead.LightAbove(above) < FloorAhead.LightAbove(above - 20f));
        Assert.InRange(FloorAhead.LightAbove(400f), .02f, .1f);
    }

    [Fact]
    public void ItIsTheSameFloorMirroredInTheWorld()
    {
        // one over the rows below the horizon is the distance: as far before the edge as what is seen there lies behind it
        foreach (float below in new[] { 30f, 110f, 280f })
        {
            float edge = 1f / FloorAhead.Horizon, near = 1f / (FloorAhead.Horizon + below), far = 1f / (FloorAhead.Horizon - FloorAhead.At(below).Above);
            Assert.Equal(edge - near, far - edge, 6);
        }
    }
}
