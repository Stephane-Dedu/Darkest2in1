using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dd2Data;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>DD1's wandering bosses: the Shambler, met in total darkness or called up at his altar, and the Collector,
/// who comes for a full pack.</summary>
public class VisitorTests
{
    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Install);
    private static readonly CrawlContent Content = CrawlContent.Load(Install);
    private static readonly BattleLoot Battles = Content.Battles;
    private static readonly ZoneEncounters Zones = ZoneEncounters.Load(Path.GetFullPath(Path.Combine(
        System.AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "zones.json")));

    private const float Full = 13f / Inventory.Slots, NotFull = 12f / Inventory.Slots;

    private static int Visits(string who, float light, float pack, int difficulty = 1, string kind = "hall", string zone = "crypts",
                              params string[] met) =>
        Enumerable.Range(1, 2000).Count(seed => Battles.Visitor(zone, difficulty, kind, light, pack, met, new Rng(seed)) == who);

    [Fact]
    public void TheShamblerWantsTotalDarkness()
    {
        Assert.InRange(Visits("shambler_A", light: 0, pack: 0), 5, 45);                      // DD1: 1 in 100
        Assert.InRange(Visits("shambler_C", light: 0, pack: 0, difficulty: 5), 180, 300);     // 12 in 100 for champions
        Assert.Equal(0, Visits("shambler_A", light: 1, pack: 0));
        Assert.Equal(0, Visits("shambler_A", light: 0, pack: 0, kind: "room"));
    }

    [Fact]
    public void TheCollectorWantsAPackThatIsNearlyFull()
    {
        Assert.InRange(Visits("collector_A", light: 75, pack: Full), 35, 90);                // 3 in 100
        Assert.Equal(0, Visits("collector_A", light: 75, pack: NotFull));
    }

    [Fact]
    public void EachComesOnceInAnExpedition()
    {
        Assert.Equal(0, Visits("shambler_C", light: 0, pack: 0, difficulty: 5, met: "shambler_C"));
        Assert.NotEqual(0, Visits("collector_C", light: 0, pack: 1, difficulty: 5, met: "shambler_C"));
    }

    [Fact]
    public void Dd2RegionsHaveTheVisitorsOfTheZoneTheyBorrow()
    {
        Assert.NotNull(Zones);
        Assert.Equal(Visits("shambler_C", 0, 0, 5), Visits("shambler_C", 0, 0, 5, zone: "dd2_city"));
        Assert.NotEqual(0, Visits("shambler_C", 0, 0, 5, zone: "dd2_coast"));
    }

    [Fact]
    public void WhoIsNearIsKnownBeforeTheyCome()
    {
        List<string> Near(float light, float pack) => Battles.VisitorsNear("weald", 3, "hall", light, pack, new string[0]);
        Assert.Empty(Near(75, 0));
        Assert.Equal(new[] { "shambler_B" }, Near(15, 0));
        Assert.Equal(new[] { "collector_B" }, Near(75, 11f / Inventory.Slots));
        Assert.Equal(new[] { "shambler_B", "collector_B" }, Near(0, 1));
    }

    [Fact]
    public void MonstersBendTheSurpriseRollAsTheirFilesSay()
    {
        var shambler = Battles.SurpriseOf(new[] { "shambler_A" });
        Assert.True(shambler.AlwaysSurprises);
        Assert.False(shambler.CanBeSurprised);
        var boss = Battles.SurpriseOf(new[] { "necromancer_A" });
        Assert.False(boss.CanSurprise || boss.CanBeSurprised || boss.AlwaysSurprises);
        foreach (var ordinary in new[] { Battles.SurpriseOf(new[] { "collector_A" }), Battles.SurpriseOf(new[] { "skeleton_common_A", "madman_A" }),
                                         Battles.SurpriseOf(new[] { "nobody" }), Battles.SurpriseOf(null) })
            Assert.True(ordinary.CanSurprise && ordinary.CanBeSurprised && !ordinary.AlwaysSurprises);
    }

    [Theory]
    [InlineData(1, "shambler_A")]
    [InlineData(5, "shambler_C")]
    public void ATorchOnTheAltarCallsTheShamblerUp(int difficulty, string who)
    {
        var state = Hall(HallContent.Curio, "shamblers_altar", difficulty);
        var crawl = Crawl(state);
        Assert.Equal(new[] { who }, crawl.VisitorsNear());
        var report = crawl.InteractCurio("a", Supply.Torch, out _);
        Assert.Equal("summon_mash_shambler", report.Summoned);
        Assert.Equal(1, state.Pack.Count(Supply.Torch));
        Assert.Null(crawl.LastCurio);                                                         // the fight is the answer, not a scroll
        Assert.Equal(0f, state.Light);
        Assert.Equal(who, crawl.Visitor);
        Assert.True(crawl.FightWaiting);
        Assert.True(state.PendingEncounter.HeroesSurprised);
        Assert.False(state.PendingEncounter.MonstersSurprised);

        // The game may be closed right there.
        crawl = Crawl(SaveFile.FromJson(new SaveFile { Expedition = state }.ToJson()).Expedition);
        Assert.Equal(who, crawl.Visitor);
        Assert.True(crawl.FightWaiting);

        // Nobody asked who was here: his battle is his own. What he leaves is still his.
        crawl.TrinketOfRarity = (rarity, _) => "of_" + rarity;
        crawl.ResolveBattle();
        Assert.Equal(new[] { who }, crawl.LastSpoils.Dd1Monsters);
        Assert.Contains(crawl.LastSpoils.Taken, d => d.Type == "trinket" && d.Id == "of_ancestral_shambler");
        Assert.Null(crawl.Visitor);
        Assert.False(crawl.FightWaiting);
    }

    [Fact]
    public void ByHandTheAltarIsOnlyStone()
    {
        var state = Hall(HallContent.Curio, "shamblers_altar");
        var crawl = Crawl(state);
        var report = crawl.InteractCurio("a", null, out _);
        Assert.Null(report.Summoned);
        Assert.Null(crawl.Visitor);
        Assert.Equal(75f, state.Light);
    }

    [Fact]
    public void OneWhoWasCalledUpIsGoneOnceThePartyFlees()
    {
        var state = Hall(HallContent.Curio, "shamblers_altar");
        var crawl = Crawl(state);
        crawl.InteractCurio("a", Supply.Torch, out _);
        crawl.FleeBattle();
        Assert.All(state.Map.Corridors[0].Tiles, t => Assert.Null(t.Visitor));
        Assert.Null(state.FightMonsters);
        Assert.True(state.Map.Corridors[0].Tiles[1].Resolved);
        Assert.DoesNotContain(crawl.Step(forward: true), e => e.Type == CrawlEventType.Curio);
    }

    [Fact]
    public void AVisitorTakesAHallFightOverAndWaitsThereAfterARetreat()
    {
        bool came = false;
        for (int seed = 1; seed <= 200 && !came; seed++)
        {
            var state = Hall(HallContent.Battle, null, difficulty: 5, seed);
            state.TileIndex = 0;
            state.Light = 0;
            var crawl = Crawl(state);
            crawl.Step(forward: true);
            Assert.True(crawl.FightWaiting);
            if (crawl.Visitor == null) { Assert.Empty(state.VisitorsMet); continue; }
            came = true;
            Assert.Equal("shambler_C", crawl.Visitor);
            Assert.Equal(new[] { "shambler_C" }, state.VisitorsMet);
            Assert.True(state.PendingEncounter.HeroesSurprised);
            Assert.Equal(new[] { "shambler_C" }, crawl.FightMonsters("hall"));
            crawl.FleeBattle();
            crawl.Step(forward: true);
            Assert.Equal("shambler_C", crawl.Visitor);
            Assert.Equal(new[] { "shambler_C" }, crawl.FightMonsters("hall"));
            Assert.Single(state.VisitorsMet);
            crawl.ResolveBattle();
            Assert.Null(crawl.Visitor);
        }
        Assert.True(came);
    }

    [Fact]
    public void Dd2sOwnBattlesStandInForThem()
    {
        foreach (string zone in new[] { "crypts", "dd2_city", "dd2_farm", "dd2_forest", "dd2_coast" })
        {
            var plan = Zones.VisitorPlan(zone, 3, "shambler_B", new Rng(1));
            Assert.Equal("config:shambler", plan.Battle);
            Assert.NotEmpty(plan.Arenas);
        }
        Assert.Equal("config:collector_region_1", Zones.VisitorPlan("dd2_farm", 1, "collector_A", new Rng(1)).Battle);
        Assert.Null(Zones.VisitorPlan("dd2_farm", 1, "skeleton_common_A", new Rng(1)));
        Assert.Null(Zones.VisitorPlan("dd2_farm", 1, null, new Rng(1)));
        Assert.True(Zones.BringsStars("shambler_C"));
        Assert.False(Zones.BringsStars("collector_C"));
        Assert.False(Zones.BringsStars(null));
    }

    private static ExpeditionState Hall(HallContent content, string id, int difficulty = 1, int seed = 47)
    {
        var state = new ExpeditionState
        {
            Started = true, Seed = seed, RandomCounter = 9, Light = 75, Party = { "a" },
            Quest = new QuestOffer { Dungeon = "crypts", Difficulty = difficulty, Type = "explore" },
            RoomId = -1, CorridorId = 0, TileIndex = 1, HeadingRoomId = 1,
            Map = new DungeonMap
            {
                Rooms = { new Room { Id = 0 }, new Room { Id = 1 } },
                Corridors = { new Corridor { Id = 0, RoomA = 0, RoomB = 1, Tiles =
                {
                    new HallTile { Index = 0, Visited = true, Resolved = true },
                    new HallTile { Index = 1, Content = content, ContentId = id },
                    new HallTile { Index = 2 },
                } } },
            },
        };
        state.Pack.Add(Supply.Torch, 2);
        return state;
    }

    private static Crawl Crawl(ExpeditionState state) => new(state, CrawlRules.FromDd1(Dd1.Rules), new FakeParty("a"), Content);
}

/// <summary>Which DD2 trinkets DD1's rarities turn into.</summary>
public class TrinketPoolTests
{
    private static readonly IEnumerable<Dd2Trinket> Trinkets =
        Dd2Tables.Load(Path.Combine(Dd2TestInstall.StreamingAssets(), "Excel")).Trinkets.Values;

    private static string[] Ids(string rarity, string forClass = null) => TrinketPool.For(Trinkets, rarity, forClass).Select(t => t.Id).ToArray();

    [Fact]
    public void SomeTrinketsHaveAnOwnerAndNobodyElseLeavesThem()
    {
        Assert.Equal(4, Ids("ancestral_shambler").Length);
        Assert.All(Ids("ancestral_shambler"), id => Assert.StartsWith("trinket_shambler_", id));
        Assert.Equal(3, Ids("collector").Length);
        Assert.All(Ids("collector"), id => Assert.StartsWith("trinket_collector_", id));
        foreach (string rarity in new[] { "very_common", "common", "uncommon", "rare", "very_rare", "ancestral", null, "no_such_rarity" })
        {
            Assert.NotEmpty(Ids(rarity));
            Assert.DoesNotContain(Ids(rarity), TrinketPool.HasOwner);
        }
    }

    /// <summary>Every rarity DD1's loot and quests can name is known as one: an unknown one would end as a trinket called "madman".</summary>
    [Fact]
    public void EveryRarityDd1LeavesIsARarityHere()
    {
        var dd1 = Dd1TestInstall.Find();
        var files = new[] { dd1.PathOf("loot", "loot.json"), dd1.PathOf("campaign", "quest", "quest.plot_quests.json"), dd1.PathOf("campaign", "quest", "quest.generation.json") };
        var named = files.SelectMany(f => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), "\"rarity\"\\s*:\\s*\"([^\"]+)\"").Cast<System.Text.RegularExpressions.Match>())
            .Select(m => m.Groups[1].Value).Distinct().ToList();
        Assert.Contains("madman", named);
        Assert.Contains("crow", named);
        Assert.All(named, r => Assert.True(LootDrop.IsTrinketRarity(r), r));
        Assert.All(Dd1Campaign.Load(dd1).TrinketRarities, r => Assert.True(LootDrop.IsTrinketRarity(r), r));
    }

    /// <summary>The crow's, the Madman's and the Bone Courtier's trinkets exist only in DD1: all of them work here, and DD2's stand in only when none is left.</summary>
    [Fact]
    public void WhoHasTrinketsInDd1OnlyLeavesThose()
    {
        var dd1 = Dd1TestInstall.Find();
        var content = CrawlContent.Load(dd1);
        var trinkets = Dd1Trinkets.LoadBase(dd1);
        foreach (var (rarity, count) in new[] { ("crow", 4), ("madman", 3), ("courtier", 1) })
        {
            Assert.True(TrinketPool.OnlyInDd1(rarity));
            Assert.Equal(count, trinkets.Finds(rarity, content.Buffs.Get, new[] { "vestal" }).Count);
            Assert.NotEmpty(Ids(rarity));
            Assert.DoesNotContain(Ids(rarity), TrinketPool.HasOwner);
        }
        Assert.False(TrinketPool.OnlyInDd1("collector"));       // DD2's Collector has his own
        Assert.False(TrinketPool.OnlyInDd1("rare"));
    }

    [Fact]
    public void RarityAndHeroNarrowThePool()
    {
        Assert.All(TrinketPool.For(Trinkets, "very_rare"), t => Assert.Equal("epic", t.Rarity));
        Assert.All(TrinketPool.For(Trinkets, "very_rare"), t => Assert.Null(t.HeroClass));
        Assert.Contains(TrinketPool.For(Trinkets, "very_rare", "jester"), t => t.HeroClass == "jester");
        Assert.DoesNotContain(TrinketPool.For(Trinkets, "very_rare", "jester"), t => t.HeroClass != null && t.HeroClass != "jester");
        Assert.Equal(Ids("rare"), Ids("rare"));                                               // the same order each time
    }

    [Fact]
    public void ARegionsMasterLeavesOneOfItsOwnAtItsStrongest()
    {
        ZoneEncounters.Load(Path.GetFullPath(Path.Combine(System.AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "zones.json")));
        var dd1 = Dd1Campaign.Load(Dd1TestInstall.Find());
        var known = new HashSet<string>(Trinkets.Select(t => t.Id));
        foreach (string zone in new[] { "dd2_city", "dd2_farm", "dd2_forest", "dd2_coast" })
        {
            var master = ZoneBase.BossesOf(zone).Single(b => b.Trophy != null);
            Assert.Equal(2, master.Trinkets.Count);
            Assert.All(master.Trinkets, id => Assert.True(known.Contains(id) && TrinketPool.HasOwner(id), id));
            var estate = new Estate { Seed = 3 };
            estate.ZoneXp[zone] = dd1.ZoneLevelThresholds.Last();
            estate.CompletedPlotQuests.Add($"region_{zone}_boss_1");
            estate.CompletedPlotQuests.Add($"region_{zone}_boss_2");
            var strongest = QuestBoard.PlotOffers(estate, dd1, new[] { zone }).Single(q => q.Dungeon == zone && q.BossId == master.Key);
            Assert.Equal(5, strongest.Difficulty);
            Assert.Contains(Assert.Single(strongest.Rewards, r => r.Type == "trinket" && r.Id != null && r.Id.StartsWith("trinket_")).Id, master.Trinkets);
        }
        Assert.Empty(ZoneBase.BossesOf("crypts"));
        Assert.Empty(ZoneBase.BossesOf(null));
    }

    [Fact]
    public void ADd1ChampionBossLeavesDd1sOwnTrophy()
    {
        var dd1 = Dd1Campaign.Load(Dd1TestInstall.Find());
        var items = Dd1Trinkets.LoadBase(Dd1TestInstall.Find());
        var bosses = dd1.Goals.Plot.Where(p => p.Type == "kill_boss" && p.Progression && p.Difficulty == 5 && p.Dungeon != "darkestdungeon").ToList();
        Assert.Equal(8, bosses.Count);
        foreach (var boss in bosses)
        {
            var trophy = Assert.Single(boss.Rewards, r => r.Type == "trinket" && !LootDrop.IsTrinketRarity(r.Id));
            Assert.StartsWith(FadedMemory.TrinketPrefix + "boss_", trophy.Id);
            Assert.Equal("trophy", items.Get(trophy.Id.Substring(FadedMemory.TrinketPrefix.Length)).Rarity);
        }
        Assert.All(dd1.Goals.Plot.SelectMany(p => p.Rewards).Where(r => r.Type == "trinket"), r => Assert.NotNull(r.Id));
    }
}
