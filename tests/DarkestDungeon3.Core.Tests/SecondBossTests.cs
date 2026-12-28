using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dd2Data;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using Newtonsoft.Json.Linq;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>Every region has two bosses, as in DD1: the second one's quests come one zone level after the first one's.</summary>
public class SecondBossTests
{
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Dd1TestInstall.Find());
    private static readonly string Data = Path.GetFullPath(Path.Combine(System.AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "zones.json"));
    private static readonly ZoneEncounters Zones = ZoneEncounters.Load(Data);
    public static TheoryData<string> Regions => new() { "dd2_city", "dd2_farm", "dd2_forest", "dd2_coast" };

    private static QuestOffer[] Lairs(Estate estate, string zone) =>
        QuestBoard.PlotOffers(estate, Dd1, new[] { zone }).Where(q => q.Dungeon == zone && q.PlotId.StartsWith("region_")).ToArray();

    [Theory]
    [MemberData(nameof(Regions))]
    public void TheirQuestsComeAtDd1sZoneLevelsWhateverBecameOfTheOther(string zone)
    {
        var (first, second) = (ZoneBase.BossesOf(zone)[0], ZoneBase.BossesOf(zone)[1]);
        var estate = new Estate { Seed = 5 };
        // How many tiers of each are out by the zone's level, if none was ever beaten: one letter each at most.
        for (int level = 0; level <= 7; level++)
        {
            estate.ZoneXp[zone] = Dd1.ZoneLevelThresholds[level];
            Assert.Equal(level, Dd1.ZoneLevel(estate.ZoneXp[zone]));
            Assert.Equal(level >= 2, Lairs(estate, zone).Any(q => q.BossId == first.Key));
            Assert.Equal(level >= 3, Lairs(estate, zone).Any(q => q.BossId == second.Key));
        }
        foreach (int tier in new[] { 1, 2, 3 })
        {
            var quest = Lairs(estate, zone).Single(q => q.BossId == second.Key);
            Assert.Equal($"region_{zone}_second_{tier}", quest.PlotId);
            Assert.Equal((new[] { 1, 3, 5 }[tier - 1], 2, "kill_boss", true), (quest.Difficulty, quest.Length, quest.Type, quest.IsPlot));
            // It pays what the second boss of the DD1 zone pays, and that boss's quest asks for the same zone level.
            var model = Dd1.Goals.Plot.Single(p => p.Dungeon == ZoneBase.Of(zone) && p.Type == "kill_boss" && p.Progression && p.ZoneLevel == second.ZoneLevel(tier));
            Assert.Equal(model.Difficulty, quest.Difficulty);
            Assert.Equal(model.ResolveXp, quest.ResolveXp);
            Assert.Equal(model.Rewards.Select(r => (r.Type, r.Amount)), quest.Rewards.Select(r => (r.Type, r.Amount)));
            estate.CompletedPlotQuests.Add(quest.PlotId);
            Assert.Single(Lairs(estate, zone), q => q.BossId == first.Key && q.PlotId.EndsWith("_1"));
        }
        Assert.DoesNotContain(Lairs(estate, zone), q => q.BossId == second.Key);
    }

    [Theory]
    [MemberData(nameof(Regions))]
    public void AtItsStrongestItLeavesATrinketOfDd1sBosses(string zone)
    {
        var second = ZoneBase.BossesOf(zone)[1];
        var dd1 = Dd1Trinkets.LoadBase(Dd1TestInstall.Find());
        Assert.NotEmpty(second.Trophies);
        Assert.All(second.Trophies, id => Assert.Equal("trophy", dd1.Get(id.Substring(FadedMemory.TrinketPrefix.Length)).Rarity));
        var estate = new Estate { Seed = 5 };
        estate.ZoneXp[zone] = Dd1.ZoneLevelThresholds.Last();
        estate.CompletedPlotQuests.UnionWith(new[] { second.QuestId(zone, 1), second.QuestId(zone, 2) });
        var quest = Lairs(estate, zone).Single(q => q.BossId == second.Key);
        Assert.Contains(Assert.Single(quest.Rewards, r => r.Id != null && r.Id.StartsWith(FadedMemory.TrinketPrefix)).Id, second.Trophies);
    }

    [Theory]
    [MemberData(nameof(Regions))]
    public void Dd2KnowsTheirBattlesAndTheyAreAsStrongAsTheQuestAsks(string zone)
    {
        string tables = Path.Combine(Dd2TestInstall.StreamingAssets(), "Excel");
        var battles = Directory.GetFiles(tables, "*battle_configuration_data_export*.csv").SelectMany(Dd2Tables.BlockLines)
            .Where(b => b.Item2 == "BattleConfiguration").GroupBy(b => b.Item1).ToDictionary(g => g.Key, g => g.First().Item4);
        // The Cult's great ones are in the tables of an ordinary run.
        var actors = Directory.GetFiles(tables, "*.csv").Concat(Directory.GetFiles(Path.Combine(tables, "expedition"), "*.csv"))
            .SelectMany(Dd2Tables.BlockLines).Where(b => b.Item2 == "ActorDataClass").Select(b => b.Item1).ToHashSet();
        foreach (var boss in ZoneBase.BossesOf(zone))
        {
            FoeStrength? before = null;
            foreach (int difficulty in new[] { 1, 3, 5 })
            {
                var plan = Zones.Plan(zone, difficulty, FightKind.Boss, new Rng(1), boss.Key);
                Assert.True(battles.TryGetValue(plan.BattleId, out var lines), plan.BattleId);
                Assert.All(lines.Single(l => l[0] == "m_EnemyActors").Skip(1).Where(a => a.Length > 0), a => Assert.Contains(a, actors));
                Assert.True(plan.NativePresentation);
                // Nothing in the arenas of the second ones takes part in the fight: the party stays in the room it stands in.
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
    public void EachHasANameALetterAndNoWordsThatBelongToTheOther()
    {
        string none(string id) => null;
        var letters = new System.Collections.Generic.HashSet<string>();
        foreach (string zone in new[] { "dd2_city", "dd2_farm", "dd2_forest", "dd2_coast" })
        {
            var bosses = ZoneBase.BossesOf(zone);
            Assert.Equal(2, bosses.Count);
            Assert.NotEqual(bosses[0].Place, bosses[1].Place);
            foreach (var boss in bosses)
            {
                var quest = new QuestOffer { Dungeon = zone, Type = "kill_boss", IsPlot = true, PlotId = boss.QuestId(zone, 1), BossId = boss.Key };
                Assert.StartsWith("room-", boss.Place);
                Assert.Same(ZoneBase.BossOf(quest), boss);
                Assert.StartsWith("Kill the ", QuestText.Name(quest, none));
                Assert.True(letters.Add(QuestText.Description(quest, none)));
                Assert.DoesNotContain("_", QuestText.Boss(boss.Key));
            }
            foreach (string occasion in new[] { RegionNarration.Lair, RegionNarration.LairBattle })
            {
                var first = RegionNarration.Lines(zone, occasion, bosses[0].Key);
                Assert.NotEmpty(first);
                Assert.Equal(first, RegionNarration.Lines(zone, occasion));
                Assert.Empty(first.Intersect(RegionNarration.Lines(zone, occasion, bosses[1].Key)));
            }
        }
        Assert.Equal("Mother of Threads", QuestText.Boss("mother_of_threads"));
        Assert.Equal("Necromancer", QuestText.Boss("necromancer_A"));
        Assert.NotEmpty(RegionNarration.Lines("dd2_farm", RegionNarration.LairBattle, "meat_hook"));
    }
}
