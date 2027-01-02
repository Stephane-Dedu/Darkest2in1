using DarkestDungeon3.Core.Presentation;

namespace DarkestDungeon3.Core.Tests;

/// <summary>The corner of the road's page that shows the map or the pack.</summary>
public class MapOrPackTests
{
    [Fact]
    public void APageThatNeedsThePackOpensItAndTheMapComesBackAfterwards()
    {
        var corner = new MapOrPack();
        corner.Needs("curio");
        Assert.True(corner.Pack);
        corner.Needs("what lay in it");   // one page follows the other
        Assert.True(corner.Pack);
        corner.Needs(null);
        Assert.False(corner.Pack);
    }

    [Fact]
    public void AnOpenPackStaysOpen()
    {
        var corner = new MapOrPack();
        corner.Choose(pack: true);
        corner.Needs("curio");
        corner.Needs(null);
        Assert.True(corner.Pack);
    }

    [Fact]
    public void WhatThePlayerTurnsToHolds()
    {
        var corner = new MapOrPack();
        corner.Needs("rubble");
        corner.Choose(pack: false);
        corner.Needs("rubble");
        Assert.False(corner.Pack);
        corner.Needs(null);
        Assert.False(corner.Pack);

        corner.Needs("curio");
        corner.Choose(pack: true);
        corner.Needs(null);
        Assert.True(corner.Pack);
    }

    [Fact]
    public void TheNextPageOpensThePackAgain()
    {
        var corner = new MapOrPack();
        corner.Needs("curio");
        corner.Choose(pack: false);
        corner.Needs("what lay in it");
        Assert.True(corner.Pack);
        corner.Needs(null);
        Assert.False(corner.Pack);
    }
}
