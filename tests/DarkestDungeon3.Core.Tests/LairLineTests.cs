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

/// <summary>A region's bosses: one line of three quests, DD1's old ones at an altar first and its own master last; one more
/// beside the line; and the masters' trophies, which open the Darkest Dungeon.</summary>
public class LairLineTests
{
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Dd1TestInstall.Find());
    private static readonly string Data = Path.GetFullPath(Path.Combine(System.AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data"));
    private static readonly ZoneEncounters Zones = ZoneEncounters.Load(Path.Combine(Data, "zones.json"));
    private static readonly Dd1FoeBodies Bodies = Dd1FoeBodies.Load(Path.Combine(Data, "foes.json"));
    private static readonly string[] All = { "dd2_city", "dd2_farm", "dd2_forest", "dd2_coast" };
    public static TheoryData<string> Regions => new() { "dd2_city", "dd2_farm", "dd2_forest", "dd2_coast" };

    private static QuestOffer[] Lairs(Estate estate, string zone) =>
        QuestBoard.PlotOffers(estate, Dd1, new[] { zone }).Where(q => q.Dungeon == zone && q.PlotId.StartsWith("region_")).ToArray();

    private static Estate At(string zone, int level)
    {
        var estate = new Estate { Seed = 5 };
        estate.ZoneXp[zone] = Dd1.ZoneLevelThresholds[level];
        return estate;
    }

    private static string Mountain(Estate estate, IEnumerable<string> open) =>
        QuestBoard.PlotOffers(estate, Dd1, open).SingleOrDefault(q => q.Dungeon == QuestBoard.DarkestDungeon)?.PlotId;

    [Theory]
    [MemberData(nameof(Regions))]
    public void ThreeBossesComeOneAfterTheOtherAndThenTheOneBesideThem(string zone)
    {
        var estate = At(zone, 1);
        Assert.Empty(Lairs(estate, zone));
        var met = new List<QuestOffer>();
        foreach (int tier in new[] { 1, 2, 3 })
        {
            estate.ZoneXp[zone] = Dd1.ZoneLevelThresholds[tier * 2 - 1];
            Assert.Empty(Lairs(estate, zone));
            estate.ZoneXp[zone] = Dd1.ZoneLevelThresholds[tier * 2];
            var quest = Assert.Single(Lairs(estate, zone));
            Assert.Equal((new[] { 1, 3, 5 }[tier - 1], 2, "kill_boss", true), (quest.Difficulty, quest.Length, quest.Type, quest.IsPlot));
            Assert.False(LairLine.Won(estate, zone, tier));
            estate.CompletedPlotQuests.Add(quest.PlotId);
            Assert.True(LairLine.Won(estate, zone, tier));
            met.Add(quest);
        }
        var master = ZoneBase.BossOf(met[2]);
        Assert.NotNull(master.Trophy);
        Assert.False(master.Altar);
        // Nobody of the four comes before the master is dead, however far the region has come.
        var beside = Assert.Single(Lairs(estate, zone));
        Assert.True(ZoneBase.BossOf(beside).Second);
        Assert.Equal(5, beside.Difficulty);
        Assert.DoesNotContain(beside.BossId, met.Select(q => q.BossId));
        estate.CompletedPlotQuests.Add(beside.PlotId);
        Assert.Empty(Lairs(estate, zone));

        var far = At(zone, Dd1.ZoneLevelThresholds.Count - 1);
        Assert.Equal(met[0].PlotId, Assert.Single(Lairs(far, zone)).PlotId);
    }

    [Theory]
    [MemberData(nameof(Regions))]
    public void TheyPayWhatDd1sBossesPayAndLeaveATrinketOfTheirOwn(string zone)
    {
        var dd1 = Dd1Trinkets.LoadBase(Dd1TestInstall.Find());
        var dd2 = Dd2Trinkets();
        var estate = At(zone, 7);
        for (var quest = Lairs(estate, zone).FirstOrDefault(); quest != null; quest = Lairs(estate, zone).FirstOrDefault())
        {
            var boss = ZoneBase.BossOf(quest);
            var models = Dd1.Goals.Plot.Where(p => p.Dungeon == ZoneBase.Of(zone) && p.Type == "kill_boss" && p.Progression && p.Difficulty == quest.Difficulty).ToList();
            Assert.Contains(models, m => m.ResolveXp == quest.ResolveXp && m.Rewards.Where(r => r.Type != "trinket").All(r => quest.Rewards.Any(q => q.Type == r.Type && q.Amount == r.Amount)));
            string[] own = quest.Rewards.Where(r => r.Id != null && boss.Trinkets.Contains(r.Id)).Select(r => r.Id).ToArray();
            Assert.NotEmpty(boss.Trinkets);
            Assert.Equal(boss.Altar || quest.Difficulty == 5 ? 1 : 0, own.Length);
            Assert.All(boss.Trinkets, id => Assert.True(id.StartsWith(FadedMemory.TrinketPrefix) ? dd1.Get(id.Substring(FadedMemory.TrinketPrefix.Length)) != null : dd2.Contains(id), id));
            // DD1's bosses leave what they left at their strongest, whatever the level.
            if (boss.Altar) Assert.Equal("trophy", dd1.Get(own[0].Substring(FadedMemory.TrinketPrefix.Length)).Rarity);
            estate.CompletedPlotQuests.Add(quest.PlotId);
        }
    }

    private static HashSet<string> Dd2Trinkets() => Directory.GetFiles(Path.Combine(Dd2TestInstall.StreamingAssets(), "Excel"), "*.csv", SearchOption.AllDirectories)
        .SelectMany(Dd2Tables.BlockLines).Where(b => b.Item2 == "Item" && b.Item1.StartsWith("trinket_")).Select(b => b.Item1).ToHashSet();

    [Fact]
    public void EveryTrophyOpensTheNextQuestOfTheMountainWhereverItComesFrom()
    {
        var estate = new Estate { Seed = 5, LairPlan = LairLine.Version };
        foreach (string zone in All) estate.ZoneXp[zone] = Dd1.ZoneLevelThresholds[7];
        Assert.Null(Mountain(estate, All));
        int part = 0;
        string[] quests = Confessions.All.Select(c => c.Plot).ToArray();
        foreach (string zone in new[] { "dd2_coast", "dd2_city", "dd2_forest", "dd2_farm" })
        {
            estate.CompletedPlotQuests.Add($"region_{zone}_boss_3");
            Assert.Equal(++part, LairLine.Trophies(estate).Count);
            Assert.Equal(quests[part - 1], Mountain(estate, All));
            estate.CompletedPlotQuests.Add(quests[part - 1]);
            if (part < 4) Assert.Null(Mountain(estate, All));
        }
        // There is no fifth trophy: the fourth quest itself opens the last.
        Assert.Equal(quests[4], Mountain(estate, All));
        estate.CompletedPlotQuests.Add(quests[4]);
        Assert.Null(Mountain(estate, All));
        Assert.Equal(All.OrderBy(z => z), LairLine.Trophies(estate).Select(t => t.Zone).OrderBy(z => z));
        Assert.Equal(4, LairLine.Trophies(estate).Select(t => t.Item).Distinct().Count());
        // Two trophies at once wait for one another: the Mountain still sends one quest at a time.
        var rich = new Estate { Seed = 5, LairPlan = LairLine.Version };
        rich.CompletedPlotQuests.UnionWith(new[] { "region_dd2_city_boss_3", "region_dd2_farm_boss_3" });
        Assert.Equal("plot_darkest_dungeon_1", Mountain(rich, All));
        rich.CompletedPlotQuests.Add("plot_darkest_dungeon_1");
        Assert.Equal("plot_darkest_dungeon_2", Mountain(rich, All));
    }

    [Fact]
    public void Dd1sOwnDungeonsOpenTheMountainAsInDd1()
    {
        var estate = new Estate { Seed = 5, LairPlan = LairLine.Version };
        estate.ZoneXp["weald"] = Dd1.ZoneLevelThresholds[5];
        Assert.Null(Mountain(estate, new[] { "weald" }));
        estate.ZoneXp["weald"] = Dd1.ZoneLevelThresholds[6];
        Assert.Equal("plot_darkest_dungeon_1", Mountain(estate, new[] { "weald" }));
        Assert.Null(Mountain(estate, All));
    }

    [Fact]
    public void ACampaignFromBeforeTheAltarsLosesNothing()
    {
        // It has met the master twice, and the boss beside him once.
        var estate = new Estate { Seed = 5, QuestsCompleted = 30, RegionLayoutVersion = CampaignRegions.LayoutVersion };
        estate.ZoneXp["dd2_city"] = Dd1.ZoneLevelThresholds[6];
        estate.CompletedPlotQuests.UnionWith(new[] { "region_dd2_city_boss_1", "region_dd2_city_boss_2", "region_dd2_city_second_1" });
        estate.Quests.Add(new QuestOffer { Id = "plot:region_dd2_city_second_2", PlotId = "region_dd2_city_second_2", IsPlot = true, Dungeon = "dd2_city", Type = "kill_boss", BossId = "exemplar" });
        estate.Quests.Add(new QuestOffer { Id = "plain", Dungeon = "dd2_city", Type = "explore" });
        int xp = estate.ZoneXp["dd2_city"];
        Assert.True(LairLine.Migrate(estate, Dd1));
        Assert.False(LairLine.Migrate(estate, Dd1));
        Assert.Equal(3, estate.CompletedPlotQuests.Count);
        Assert.Equal(xp, estate.ZoneXp["dd2_city"]);
        // The master at his strongest is still to be had, and so are the old bosses it never met; the Mountain stays open.
        var now = estate.Quests.Where(q => q.PlotId?.StartsWith("region_dd2_city") == true).ToList();
        Assert.Contains(now, q => q.PlotId == "region_dd2_city_boss_3");
        Assert.Contains(now, q => q.PlotId == "region_dd2_city_altar_1");
        Assert.DoesNotContain(now, q => q.PlotId.Contains("second"));
        Assert.Contains(estate.Quests, q => q.Id == "plain");
        Assert.True(estate.MountainOpen);
        Assert.Equal("plot_darkest_dungeon_1", Mountain(estate, All));
        Assert.Contains(CaretakerGoals.Quests(estate, Dd1), g => g.Id == "region_dd2_city_boss_1" && g.Complete);

        // One that has beaten him at his strongest has his trophy.
        estate.CompletedPlotQuests.Add("region_dd2_city_boss_3");
        Assert.Equal("dd2_city", Assert.Single(LairLine.Trophies(estate)).Zone);
        // One that had not come so far waits for trophies like a new one.
        var young = new Estate { Seed = 5, QuestsCompleted = 9 };
        young.ZoneXp["dd2_city"] = Dd1.ZoneLevelThresholds[5];
        LairLine.Migrate(young, Dd1);
        Assert.False(young.MountainOpen);
        young.ZoneXp["dd2_city"] = Dd1.ZoneLevelThresholds[7];
        Assert.Null(Mountain(young, All));
    }

    [Theory]
    [MemberData(nameof(Regions))]
    public void AnAltarCallsTheGroupDd1HasForThatLevel(string zone)
    {
        var battles = BattleLoot.Load(Dd1TestInstall.Find());
        foreach (var boss in ZoneBase.BossesOf(zone).Where(b => b.Altar))
            foreach (int tier in boss.Tiers)
            {
                int difficulty = new[] { 1, 3, 5 }[tier - 1];
                var group = battles.BossEncounter(zone, difficulty, boss.Monster, new Rng(1));
                Assert.NotNull(group);
                Assert.All(group, m => Assert.Equal("ABC"[tier - 1], m[m.Length - 1]));
                Assert.All(group, m => Assert.NotNull(Bodies.Of(Bodies.Family(Dd1Bestiary.Split(m).Family))));
                var estate = At(zone, 7);
                for (int before = 1; before < tier; before++) estate.CompletedPlotQuests.Add($"region_{zone}_altar_{before}");
                var quest = Lairs(estate, zone).Single(q => q.BossId == boss.Key);
                // The Ancestor tells the tale DD1 has of it, from the beginning.
                var tale = Dd1.Goals.Plot.Single(p => p.Id == quest.Tale);
                Assert.Equal(1, tale.Difficulty);
                Assert.Contains(tale.GoalIds, g => Dd1.Goals.Goals[g].MonsterClasses.Any(m => group.Any(n => Dd1Bestiary.Split(n).Family == Dd1Bestiary.Split(m).Family)));
                // Other tests reload the shared ZoneBase while this test builds encounters.
                Assert.Equivalent(boss, Altar.Boss(quest), strict: true);
            }
    }

    [Theory]
    [MemberData(nameof(Regions))]
    public void Dd2KnowsTheBattlesOfItsOwnAndTheyAreAsStrongAsTheQuestAsks(string zone)
    {
        string tables = Path.Combine(Dd2TestInstall.StreamingAssets(), "Excel");
        var battles = Directory.GetFiles(tables, "*battle_configuration_data_export*.csv").SelectMany(Dd2Tables.BlockLines)
            .Where(b => b.Item2 == "BattleConfiguration").GroupBy(b => b.Item1).ToDictionary(g => g.Key, g => g.First().Item4);
        // The Cult's great ones are in the tables of an ordinary run.
        var actors = Directory.GetFiles(tables, "*.csv").Concat(Directory.GetFiles(Path.Combine(tables, "expedition"), "*.csv"))
            .SelectMany(Dd2Tables.BlockLines).Where(b => b.Item2 == "ActorDataClass").Select(b => b.Item1).ToHashSet();
        foreach (var boss in ZoneBase.BossesOf(zone).Where(b => !b.Altar))
        {
            FoeStrength? before = null;
            foreach (int difficulty in new[] { 1, 3, 5 })
            {
                var plan = Zones.Plan(zone, difficulty, FightKind.Boss, new Rng(1), boss.Key);
                Assert.True(battles.TryGetValue(plan.BattleId, out var lines), plan.BattleId);
                Assert.All(lines.Single(l => l[0] == "m_EnemyActors").Skip(1).Where(a => a.Length > 0), a => Assert.Contains(a, actors));
                Assert.True(plan.NativePresentation);
                // Nothing in the arenas of those beside the line takes part in the fight: the party stays in the room it stands in.
                Assert.Equal(boss.Second, plan.ArenaIsScenery);
                Assert.Equal(boss.Second ? FightPlan.BareArena : plan.Arenas[0], plan.ArenasToLoad(inPlace: true).First());
                var strength = Assert.NotNull(Zones.StrengthOf(plan, difficulty));
                Assert.True(before == null || strength.Health > before.Value.Health && strength.Damage > before.Value.Damage);
                before = strength;
                Assert.Contains(Zones.PrewarmPlans(zone, difficulty, boss.Key), p => p.Kind == FightKind.Boss && p.Battle == plan.Battle && p.ArenaIsScenery == boss.Second);
            }
        }
    }

    [Fact]
    public void EachHasAPlaceANameAndALetterOfItsOwn()
    {
        string none(string id) => null;
        var letters = new HashSet<string>();
        foreach (string zone in All)
        {
            var bosses = ZoneBase.BossesOf(zone);
            Assert.Equal(bosses.Count, bosses.Select(b => b.Key).Distinct().Count());
            Assert.Single(bosses, b => b.Second);
            var master = Assert.Single(bosses, b => b.Trophy != null);
            Assert.Equal(new[] { 1, 2, 3 }, bosses.Where(b => !b.Second).SelectMany(b => b.Tiers));
            foreach (var boss in bosses)
            {
                var quest = new QuestOffer { Dungeon = zone, Type = "kill_boss", IsPlot = true, PlotId = boss.QuestId(zone, boss.Tiers[0]), BossId = boss.Key };
                Assert.StartsWith("room-", boss.Place);
                Assert.Equivalent(boss, ZoneBase.BossOf(quest), strict: true);
                Assert.StartsWith("Kill the ", QuestText.Name(quest, none));
                Assert.True(letters.Add(QuestText.Description(quest, none)), boss.Key);
                Assert.DoesNotContain("_", QuestText.Boss(boss.Key));
                // What DD2's narrator says of the master is true of nobody else.
                foreach (string occasion in new[] { RegionNarration.Lair, RegionNarration.LairBattle })
                    if (boss == master) Assert.Equal(RegionNarration.Lines(zone, occasion), RegionNarration.Lines(zone, occasion, boss.Key));
                    else Assert.Empty(RegionNarration.Lines(zone, occasion).Intersect(RegionNarration.Lines(zone, occasion, boss.Key)));
            }
            Assert.NotEmpty(RegionNarration.Lines(zone, RegionNarration.Lair, master.Key));
        }
        Assert.Equal("Mother of Threads", QuestText.Boss("mother_of_threads"));
        Assert.Equal("Necromancer", QuestText.Boss("necromancer_A"));
        Assert.Equal("Shuffling Horror", QuestText.Boss("shuffler_D"));
        Assert.Equal("Heart of Darkness", QuestText.Boss("ancestor_heart_D"));
        Assert.NotEmpty(RegionNarration.Lines("dd2_farm", RegionNarration.LairBattle, "meat_hook"));
    }
}
