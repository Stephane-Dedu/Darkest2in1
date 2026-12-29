using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>The debug keys that call any boss: which key calls whom, and what such a fight may not touch.</summary>
public class BossTrialTests
{
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Dd1TestInstall.Find());
    private static readonly CrawlContent Content = CrawlContent.Load(Dd1TestInstall.Find());
    private static readonly ZoneEncounters Zones = ZoneEncounters.Load(Path.GetFullPath(Path.Combine(System.AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "zones.json")));

    [Fact]
    public void EachKeyHasItsBoss()
    {
        Assert.Equal(new[] { "necromancer", "prophet", "swine_prince", "formless_flesh", "hag", "brigand_cannon", "siren", "drowned_crew" },
            BossTrial.All(Zones, dd1s: true).Select(t => t.Boss.Key));
        Assert.Equal(new[] { "librarian", "exemplar", "harvest_child", "meat_hook", "dreaming_general", "mother_of_threads", "leviathan", "archduke" },
            BossTrial.All(Zones, dd1s: false).Select(t => t.Boss.Key));
    }

    [Theory]
    [InlineData(1, "_A")]
    [InlineData(3, "_B")]
    [InlineData(5, "_C")]
    public void Dd1sBossesComeWithTheirOwnGroupAtTheQuestsStrength(int difficulty, string tier)
    {
        foreach (var trial in BossTrial.All(Zones, dd1s: true))
        {
            var group = trial.Monsters(Content.Battles, difficulty, new Rng(difficulty));
            Assert.True(group is { Count: > 0 }, trial.Boss.Key);
            Assert.Contains(group, monster => monster.EndsWith(tier));
            var plan = trial.Plan(Zones, difficulty, new Rng(difficulty));
            Assert.Equal(FightKind.Boss, plan.Kind);
            Assert.True(plan.NativePresentation && plan.ArenaIsScenery, trial.Boss.Key);
        }
    }

    [Fact]
    public void Dd2sBossesBringTheirOwnBattle()
    {
        foreach (var trial in BossTrial.All(Zones, dd1s: false))
        {
            Assert.Null(trial.Monsters(Content.Battles, 1, new Rng(1)));
            Assert.StartsWith("config:", trial.Plan(Zones, 1, new Rng(1)).Battle);
        }
    }

    [Theory]
    [InlineData("estate_1.json", false)]
    [InlineData("estate_2.json", true)]
    [InlineData("estate_3.json", false)]
    [InlineData("estate_4.json", false)]
    [InlineData("estate_9.json", true)]
    [InlineData("estate_10.json", true)]
    [InlineData("estate_12.json", false)]
    [InlineData(null, false)]
    public void OnlyTestEstates(string? file, bool allowed) => Assert.Equal(allowed, BossTrial.Allowed(file == null ? null : Path.Combine("saves", file)));

    [Fact]
    public void TheExpeditionDoesNotCountTheFight()
    {
        var estate = new Estate { Seed = 5, LairPlan = LairLine.Version };
        estate.ZoneXp["dd2_city"] = Dd1.ZoneLevelThresholds[2];
        var quest = QuestBoard.PlotOffers(estate, Dd1, new[] { "dd2_city" }).Single(q => q.PlotId.StartsWith("region_"));
        var heroes = new[] { "a", "b", "c", "d" }.Select(id => new HeroRecord { Id = id, ClassId = "highwayman" }).ToList();
        var state = Embark.Create(Dd1, quest, heroes, new Inventory());
        var crawl = new Crawl(state, CrawlRules.FromDd1(Dd1.Rules), new FakeParty("a", "b", "c", "d"), Content);
        crawl.Begin();
        state.RoomId = state.Map.BossRoomId;
        state.CorridorId = state.TileIndex = state.HeadingRoomId = -1;
        var room = state.Map.Room(state.RoomId);
        int won = state.BattlesWon, carried = state.Pack.Items.Values.Sum();

        crawl.EndTrial();

        Assert.False(room.Cleared || room.CurioTaken || state.QuestComplete);
        Assert.True(crawl.AltarHere);
        Assert.Equal((won, carried), (state.BattlesWon, state.Pack.Items.Values.Sum()));
        Assert.Null(crawl.LastSpoils);
        Assert.Null(state.FightCheckpoint);
    }
}
