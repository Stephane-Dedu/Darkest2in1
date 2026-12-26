using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class HomecomingTallyTests
{
    private static readonly int[] Thresholds = { 0, 2, 8, 14, 24, 36, 48 };

    private static HomecomingTally Tally(HomecomingReport report) => new(report, gem => gem == "ruby" ? 1000 : 250);

    [Fact]
    public void TreasureIsCountedFirstThenTheHeirlooms()
    {
        var tally = Tally(new HomecomingReport
        {
            Loot = new Dictionary<string, int> { ["gold"] = 1750, ["deed"] = 3, ["bust"] = 2 },
            Gems = new Dictionary<string, int> { ["jade"] = 2, ["ruby"] = 1 },
        });
        Assert.Equal(new[] { "gold", "ruby", "jade" }, tally.Treasure.Select(t => t.Key));
        Assert.Equal(2, tally.Heirlooms.Count);
        var all = tally.Treasure.Concat(tally.Heirlooms).ToList();
        for (int i = 0; i < all.Count; i++) Assert.Equal((i + 1) * HomecomingTally.Wait, all[i].Lands, 3);
        Assert.Equal(0, tally.GoldAt(0f));
        Assert.Equal(1750, tally.GoldAt(HomecomingTally.Wait));
        Assert.Equal(3250, tally.GoldAt(tally.Seconds));
        Assert.Equal(0, tally.HeirloomsAt(3f * HomecomingTally.Wait));
        Assert.Equal(5, tally.HeirloomsAt(tally.Seconds + .01f));
    }

    [Fact]
    public void ARewardedTrinketIsNotCountedAgainWithWhatWasFound()
    {
        var tally = Tally(new HomecomingReport
        {
            Rewards = new List<Reward> { new("trinket", 1, "focus_ring") },
            Trinkets = new List<string> { "focus_ring", "sun_ring", "focus_ring" },
            JournalPages = new List<int> { 4 },
        });
        Assert.Equal(new[] { "trinket:sun_ring", "trinket:focus_ring", JournalPages.Key(4) }, tally.Treasure.Select(t => t.Key));
        Assert.Equal(0, tally.GoldAt(100f));
    }

    [Fact]
    public void AnEmptyPackCountsNothing()
    {
        var tally = Tally(new HomecomingReport());
        Assert.Empty(tally.Treasure);
        Assert.Empty(tally.Heirlooms);
        Assert.Equal(0f, tally.Seconds);
    }

    [Fact]
    public void ResolveClimbsThroughItsLevels()
    {
        var hero = new HeroResult { ResolveXp = 10, XpGained = 4, ResolveBefore = 1, ResolveAfter = 2 };
        Assert.Equal((1, 4f / 6f), HomecomingTally.ResolveAt(Thresholds, hero, 0f));
        Assert.Equal(1, HomecomingTally.ResolveAt(Thresholds, hero, .49f).Level);
        Assert.Equal((2, 0f), HomecomingTally.ResolveAt(Thresholds, hero, .5f));
        Assert.Equal((2, 2f / 6f), HomecomingTally.ResolveAt(Thresholds, hero, 1f));
        var veteran = new HeroResult { ResolveXp = 60, XpGained = 6, ResolveBefore = 6, ResolveAfter = 6 };
        Assert.Equal((6, 1f), HomecomingTally.ResolveAt(Thresholds, veteran, .3f));
    }
}
