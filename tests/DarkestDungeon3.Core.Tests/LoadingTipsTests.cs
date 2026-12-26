using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dungeon;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class LoadingTipsTests
{
    [Fact]
    public void AJourneyKeepsItsTip()
    {
        foreach (int seed in new[] { 0, 7, -7, int.MinValue, int.MaxValue })
            Assert.Equal(LoadingTips.For("dd2_city", seed), LoadingTips.For("dd2_city", seed));
    }

    [Fact]
    public void EveryRegionHasItsOwnTipsAndTheGeneralOnes()
    {
        var general = Enumerable.Range(0, 200).Select(i => LoadingTips.For("nowhere", i)).ToHashSet();
        foreach (string region in new[] { "dd2_city", "dd2_farm", "dd2_forest", "dd2_coast", "dd2_cave" })
        {
            Assert.True(ZoneBase.IsExtra(region));
            var tips = Enumerable.Range(0, 200).Select(i => LoadingTips.For(region, i)).ToHashSet();
            Assert.Equal(2, tips.Except(general).Count());
            Assert.Equal(general.Count, tips.Intersect(general).Count());
        }
    }

    /// <summary>The plate at the bottom of DD1's loading screen holds four short lines.</summary>
    [Fact]
    public void TipsFitThePlate()
    {
        foreach (string region in new[] { "dd2_city", "dd2_farm", "dd2_forest", "dd2_coast", "dd2_cave" })
            for (int i = 0; i < 40; i++)
                Assert.InRange(LoadingTips.For(region, i).Length, 20, 130);
    }

    [Fact]
    public void TheWayHomeHasItsOwnTips()
    {
        var home = Enumerable.Range(0, 20).Select(LoadingTips.ForHamlet).ToHashSet();
        Assert.Equal(5, home.Count);
        Assert.All(home, tip => Assert.InRange(tip.Length, 20, 130));
    }

    [Fact]
    public void Dd1sTipsArePickedByTheJourneyToo()
    {
        var tips = new[] { "a", "b", "c" };
        Assert.Equal("b", LoadingTips.Pick(tips, 4));
        Assert.Contains(LoadingTips.Pick(tips, int.MinValue), tips);
        Assert.Null(LoadingTips.Pick(null, 1));
        Assert.Null(LoadingTips.Pick(System.Array.Empty<string>(), 1));
    }
}
