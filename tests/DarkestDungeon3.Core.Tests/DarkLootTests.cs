using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>What a fight, a chest and a finished quest pay.</summary>
public class DarkLootTests
{
    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Install);
    private static readonly CrawlContent Content = CrawlContent.Load(Install);

    private static double Share(string kind, float light, string codes) =>
        Enumerable.Range(0, 2000).Count(seed => string.Concat(Content.Dark.Bonus(kind, light, new Rng(seed))) == codes) / 2000.0;

    [Theory]
    [InlineData(DarkLoot.Battle, 100, "B", 0)]
    [InlineData(DarkLoot.Battle, 76, "B", 0)]
    [InlineData(DarkLoot.Battle, 75, "B", .25)]
    [InlineData(DarkLoot.Battle, 50, "B", .5)]
    [InlineData(DarkLoot.Battle, 24, "B", .75)]
    [InlineData(DarkLoot.Battle, 0, "BB", .75)]
    [InlineData(DarkLoot.Chest, 60, "A", .25)]
    [InlineData(DarkLoot.Chest, 0, "A", .95)]
    public void TheDarkIsWorthAnotherDraw(string kind, float light, string codes, double chance) =>
        Assert.InRange(Share(kind, light, codes), chance - .04, chance + .04);

    [Fact]
    public void AFightAlwaysPaysGoldOrAGem()
    {
        for (int seed = 0; seed < 100; seed++)
            Assert.Contains(Content.Dark.AfterFight(Content.Loot, 4, 100f, 1, "weald", new Rng(seed)), d => d.Type is "gold" or "gem");
        Assert.Empty(Content.Dark.AfterFight(Content.Loot, 1, 100f, 1, "weald", new Rng(1)));   // one cutthroat on the Old Road
    }

    private static List<LootDrop> Won(float light, int seed)
    {
        var state = new ExpeditionState
        {
            Seed = seed, Party = { "a" }, RoomId = 0, Light = light, FightAt = "room:0", FightMonsters = new List<string> { "maggot_A", "maggot_A" },
            Quest = new QuestOffer { Dungeon = "weald", Type = "cleanse", Difficulty = 1 },
            Map = new DungeonMap { Rooms = { new Room { Id = 0, Content = RoomContent.Battle } } },
        };
        var crawl = new Crawl(state, CrawlRules.FromDd1(Dd1.Rules), new FakeParty("a"), Content);
        crawl.ResolveBattle();
        return crawl.LastSpoils.Taken;
    }

    [Fact]
    public void MonstersThatCarryNothingStillLeaveAPurse() =>
        Assert.All(Enumerable.Range(0, 40), seed => Assert.Contains(Won(100f, seed), d => d.Type is "gold" or "gem"));

    [Fact]
    public void GoldFoundInTheDarkIsMore()
    {
        double Average(float light) => Enumerable.Range(0, 1500).Average(seed => Won(light, seed).Where(d => d.Type == Currency.Gold).Sum(d => d.Amount));
        double bright = Average(100f), black = Average(0f);
        // One purse in the light. In the dark three quarters of the fights hold two more, and every coin counts for 1.3.
        Assert.InRange(black / bright, 2.9, 3.6);
    }

    [Fact]
    public void TwoTrinketsOfARarityStayTwo()
    {
        var drops = LootDrop.Merge(new[]
        {
            new LootDrop { Type = "trinket", Id = "common", Amount = 1 }, new LootDrop { Type = "trinket", Id = "common", Amount = 1 },
            new LootDrop { Type = "gold", Id = "", Amount = 100 }, new LootDrop { Type = "gold", Id = "", Amount = 25 },
        });
        Assert.Equal(2, drops.Count(d => d.Type == "trinket"));
        Assert.Equal(125, Assert.Single(drops, d => d.Type == "gold").Amount);
    }

    [Theory]
    [InlineData(1, 1, "common")]
    [InlineData(1, 2, "uncommon")]
    [InlineData(1, 3, "rare")]
    [InlineData(3, 1, "uncommon")]
    [InlineData(3, 3, "very_rare")]
    [InlineData(5, 1, "rare")]
    [InlineData(5, 3, "ancestral")]
    public void EveryQuestPaysATrinketAsInDd1(int difficulty, int length, string rarity)
    {
        var estate = new Estate { Seed = 4 };
        QuestOffer Offer(System.Func<string, Rng, string> pick) => QuestBoard.Build(estate, Dd1, "dd2_city", "cleanse", length, difficulty, new Rng(7), pick);
        Assert.Equal(rarity, Assert.Single(Offer(null).Rewards, r => r.Type == "trinket").Id);
        // The board says which one it is, and that very one comes home.
        Assert.Equal("the " + rarity + " one", Assert.Single(Offer((r, _) => "the " + r + " one").Rewards, r => r.Type == "trinket").Id);
        Assert.Contains(Offer(null).Rewards, r => r.Type == Currency.Gold && r.Amount > 0);
    }

    [Fact]
    public void OnlyTrinketsThatWorkHereAreFoundAndHeroesFindTheirOwn()
    {
        var items = Dd1Trinkets.LoadBase(Install);
        var classes = new[] { "crusader", "highwayman" };
        foreach (string rarity in new[] { "very_common", "common", "uncommon", "rare", "very_rare", "ancestral" })
        {
            var finds = items.Finds(rarity, Content.Buffs.Get, classes);
            Assert.True(finds.Count >= 9, rarity);
            Assert.All(finds, t => Assert.True(t.HeroClasses.Count == 0 || t.HeroClasses.Any(classes.Contains), t.Id));
            Assert.All(finds, t => Assert.All(t.BuffIds.Select(Content.Buffs.Get).Select(Dd1TrinketEffect.Adapt).Where(e => e != null), e => Assert.False(e.Idle)));
        }
        Assert.DoesNotContain(items.Finds("rare", Content.Buffs.Get, classes), t => t.Id == "fasting_seal");   // nobody eats less here
        Assert.Contains(items.Finds("common", Content.Buffs.Get, classes), t => t.HeroClasses.Contains("highwayman"));
    }

    [Fact]
    public void ATooltipSaysTheSameThingOnce()
    {
        var items = Dd1Trinkets.LoadBase(Install);
        var lines = Dd1TrinketEffect.Lines(items.Get("focus_ring").BuffIds.Select(id => Dd1TrinketEffect.Adapt(Content.Buffs.Get(id))).Where(e => e != null)).ToList();
        Assert.Equal(new[] { "+8.33% CRIT", "+8% Damage Taken" }, lines);   // DD1: +10 ACC, +5% CRIT, -8 DODGE
    }

    [Fact]
    public void TheEstateKnowsEveryTrinketItOwns()
    {
        var estate = new Estate { Trinkets = { "a", "a" }, Roster = { new HeroRecord { Id = "h", Trinkets = { "b", null } } } };
        var pack = new Inventory();
        pack.Items["trinket:c"] = 2;
        pack.Items["gold"] = 50;
        Assert.Equal(new[] { "a", "a", "b", "c", "c" }, estate.OwnedTrinkets(pack));
        Assert.Equal(new[] { "a", "a", "b" }, estate.OwnedTrinkets(null));
    }
}
