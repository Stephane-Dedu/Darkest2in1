using DarkestDungeon3.Core.Dungeon;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class HallSightTests
{
    [Theory]
    [InlineData(HallContent.Curio, false, false, true)]
    [InlineData(HallContent.Curio, false, true, true)]       // an opened curio stays where it is
    [InlineData(HallContent.Obstacle, false, false, true)]
    [InlineData(HallContent.Obstacle, false, true, false)]   // cleared away
    [InlineData(HallContent.Trap, false, false, false)]
    [InlineData(HallContent.Trap, true, false, true)]
    [InlineData(HallContent.Trap, true, true, false)]
    [InlineData(HallContent.Battle, true, false, false)]
    [InlineData(HallContent.Hunger, true, false, false)]
    [InlineData(HallContent.Empty, true, false, false)]
    public void WhatStandsInTheHallIsSeenBeforeItIsReached(HallContent content, bool scouted, bool resolved, bool seen)
    {
        var tile = new HallTile { Content = content, Scouted = scouted, Resolved = resolved };
        Assert.Equal(seen, tile.InPlainSight());
    }
}
