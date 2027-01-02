using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>DD1's "Wolves at the Door": brigands come down on the Hamlet, and somebody has to stand in their way that very week.</summary>
public class BrigandIncursionTests
{
    private const string Event = "plot_quest_town_invasion_0", Plot = "plot_town_invasion_0";
    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Install);
    private static readonly Buildings B = Buildings.Load(Install);
    private static readonly CrawlContent Content = CrawlContent.Load(Install);
    private static readonly FakeCatalog Catalog = new();

    private static Hamlet Town(int seed = 3)
    {
        var town = new Hamlet(Hamlet.NewEstate(seed, Dd1, B, Catalog), Dd1, B, Catalog);
        town.Estate.QuestsCompleted = 20;
        town.Estate.OpeningRaidPending = false;
        while (town.Estate.Roster.Count < 6) town.Estate.Roster.Add(new HeroRecord { Id = "h" + town.Estate.Roster.Count, Name = "Hero", ClassId = "vestal" });
        foreach (var hero in town.Estate.Roster) (hero.ResolveLevel, hero.Stress) = (5, 0);
        foreach (var level in B.Trees.Trees.Values.SelectMany(t => t)) town.Estate.Upgrades.Add(level.Key);
        return town;
    }

    private static QuestOffer Attack(Hamlet town)
    {
        town.Estate.TownEventId = Event;
        town.StartTownEvent(new Rng(1));
        return town.Estate.Quests.Single(q => q.PlotId == Plot);
    }

    [Fact]
    public void They_come_late_in_the_campaign_and_never_again_once_they_are_beaten()
    {
        var town = Town();
        var estate = town.Estate;
        var ev = Dd1.TownEvents.Get(Event);
        estate.Week = 39;
        Assert.False(Dd1.TownEvents.Eligible(ev, estate));
        estate.Week = 40;
        Assert.True(Dd1.TownEvents.Eligible(ev, estate));
        foreach (var hero in estate.Roster.Skip(3)) hero.ResolveLevel = 4;
        Assert.False(Dd1.TownEvents.Eligible(ev, estate));                       // it takes four who can face them
        foreach (var hero in estate.Roster) hero.ResolveLevel = 5;
        estate.TownEventLastWeek[Event] = 40;
        estate.Week = 44;
        Assert.False(Dd1.TownEvents.Eligible(ev, estate));
        estate.Week = 45;
        Assert.True(Dd1.TownEvents.Eligible(ev, estate));                        // who was let be comes back
        estate.CompletedPlotQuests.Add(Plot);
        Assert.False(Dd1.TownEvents.Eligible(ev, estate));
        // The crow has more to lose than one trinket.
        estate.CompletedPlotQuests.Add("plot_crow_trinket");
        estate.Week = 90;
        var crow = Dd1.TownEvents.Get("plot_quest_crow_trinket");
        Assert.Equal(crow.HeroLevelCounts.All(r => estate.Roster.Count(h => h.ResolveLevel >= r.Level) >= r.Count), Dd1.TownEvents.Eligible(crow, estate));
    }

    [Fact]
    public void Their_letter_lies_on_the_board()
    {
        var quest = Attack(Town());
        Assert.Equal((QuestBoard.Town, "kill_boss", 6, 1, "town_invasion_0", "brigand_sapper_D"), (quest.Dungeon, quest.Type, quest.Difficulty, quest.Length, quest.MapName, quest.BossId));
        Assert.Equal("dd3_dd1_boss_tassle", Assert.Single(quest.Rewards).Id);
        Assert.Equal((16, true, 1, false, false), (quest.ResolveXp, quest.CanRetreat, quest.RetreatKillCount, quest.SurpriseEnabled, quest.ScoutingEnabled));
        Assert.Equal("Wolves at the Door", QuestText.Name(quest, id => Dd1Lore.Load(Install).Text(id)));
        Assert.Equal(("Brigand Vvulf", "Darkest"), (QuestText.Target(quest), quest.DifficultyName));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void Whoever_lets_them_be_loses_three_upgrades(int seed)
    {
        var town = Town(seed);
        Attack(town);
        var before = town.Estate.Upgrades.ToList();
        var log = town.EndWeek();
        var gone = before.Except(town.Estate.Upgrades).ToList();
        Assert.Equal(3, gone.Count);
        Assert.Empty(town.Estate.Upgrades.Except(before));
        // No tree has a hole in it: everything that is left still stands on what it was built on.
        Assert.All(town.Estate.Upgrades, key => Assert.All(B.Trees.Find(key.Split(':')[0], key.Split(':')[1]).Prerequisites, p => Assert.Contains(p, town.Estate.Upgrades)));
        Assert.DoesNotContain(town.Estate.Quests, q => q.PlotId == Plot);
        // The caretaker has it in his log of the new week, each loss with its building.
        var week = town.Estate.ActivityLog.Single(w => w.Week == town.Estate.Week);
        var lost = week.BuildingUpgrades.Where(b => b.Lost).ToList();
        Assert.Equal(gone.OrderBy(k => k), lost.Select(b => b.Tree + ":" + b.Code).OrderBy(k => k));
        Assert.All(lost, b => { Assert.Equal(b.Tree.Split('.')[0], b.Building); Assert.Contains("destroyed", week.Town[b.MessageIndex]); });
        Assert.Contains(log, line => line.Contains("Quest failed"));
        // And next week nothing burns any more.
        before = town.Estate.Upgrades.ToList();
        town.Estate.TownEventId = null;
        town.Estate.Quests.RemoveAll(q => q.PlotId == Plot);
        town.EndWeek();
        Assert.Equal(before.Count, town.Estate.Upgrades.Count);
    }

    [Fact]
    public void There_may_be_less_to_burn()
    {
        var town = Town();
        Attack(town);
        town.Estate.Upgrades.Clear();
        town.Estate.Upgrades.UnionWith(new[] { "abbey.prayer:a", "abbey.prayer:b" });
        town.EndWeek();
        Assert.Empty(town.Estate.Upgrades);
        town = Town();
        Attack(town);
        town.Estate.Upgrades.Clear();
        town.EndWeek();                                                           // nothing was built yet
        Assert.Empty(town.Estate.Upgrades);
    }

    [Fact]
    public void Whoever_goes_to_meet_them_loses_nothing()
    {
        var town = Town();
        var quest = Attack(town);
        int built = town.Estate.Upgrades.Count;
        var save = new SaveFile { Estate = town.Estate };
        var party = town.Estate.Roster.Take(4).ToList();
        Assert.Null(Embark.PrepareDeparture(save, town, quest, party, new Inventory(), null, Content.Items, () => true));
        Assert.Equal(built, town.Estate.Upgrades.Count);
        Assert.DoesNotContain(town.Estate.ActivityLog.SelectMany(w => w.BuildingUpgrades), b => b.Lost);
        // Another quest of that week, and the brigands do as they like. Called off at the gate, nothing has happened.
        town = Town();
        Attack(town);
        save = new SaveFile { Estate = town.Estate };
        var other = town.Estate.Quests.First(q => !q.IsPlot);
        foreach (var hero in town.Estate.Roster) hero.ResolveLevel = 0;
        Assert.Null(Embark.PrepareDeparture(save, town, other, town.Estate.Roster.Take(4).ToList(), new Inventory(), null, Content.Items, () => true));
        Assert.Equal(built - 3, save.Estate.Upgrades.Count);
        Assert.True(ExpeditionRecovery.CancelDeparture(save));
        Assert.Equal(built, save.Estate.Upgrades.Count);
        Assert.Contains(save.Estate.Quests, q => q.PlotId == Plot);
    }

    [Fact]
    public void They_are_met_in_the_Hamlets_own_streets()
    {
        var town = Town();
        var quest = Attack(town);
        var save = new SaveFile { Estate = town.Estate };
        var party = town.Estate.Roster.Take(4).ToList();
        Assert.Null(Embark.PrepareDeparture(save, town, quest, party, new Inventory(), null, Content.Items, () => true));
        var heroes = new FakeParty(party.Select(h => h.Id).ToArray());
        var crawl = new Crawl(save.Expedition, CrawlRules.FromDd1(Dd1.Rules), heroes, Content);
        var walk = new QuestWalk(crawl, values: Content.Items).Play();
        Assert.InRange(walk.Fights, 3, 9);
        var report = Homecoming.Report(town.Estate, Dd1, save.Expedition, party.Select(h => new HeroOutcome { HeroId = h.Id }).ToList(), Content.Items, _ => null, catalog: Catalog);
        Assert.Equal("complete", report.Result);
        Assert.Contains(Plot, town.Estate.CompletedPlotQuests);
        Assert.Contains("dd3_dd1_boss_tassle", town.Estate.Trinkets);
        Assert.False(town.Estate.ZoneXp.ContainsKey(QuestBoard.Town));             // the Hamlet is no region that could be mastered
    }

    [Fact]
    public void The_Hamlet_is_a_place_of_the_story_and_no_region()
    {
        ZoneEncounters.Load(System.IO.Path.Combine(System.AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "zones.json"));
        Assert.DoesNotContain(QuestBoard.Town, CampaignRegions.Options);
        Assert.DoesNotContain(QuestBoard.DarkestDungeon, CampaignRegions.Options);
        Assert.False(CampaignRegions.IsRegion(QuestBoard.Town));
        Assert.True(CampaignRegions.IsRegion("dd2_city"));
        Assert.True(ZoneBase.OnDd2sStage(QuestBoard.Town));
        var town = Town();
        Assert.Empty(CampaignRegions.AtLocation(town.Estate, QuestBoard.Town));     // nothing is to be seen of it in other weeks
        Assert.Equal(new[] { QuestBoard.DarkestDungeon }, CampaignRegions.AtLocation(town.Estate, QuestBoard.DarkestDungeon));
        var quest = Attack(town);
        Assert.Equal(new[] { QuestBoard.Town }, CampaignRegions.AtLocation(town.Estate, QuestBoard.Town));
        // A campaign from before the regions were laid out keeps the quest.
        town.Estate.RegionLayoutVersion = 0;
        Assert.True(CampaignRegions.Migrate(town.Estate, Dd1));
        Assert.Contains(town.Estate.Quests, q => q.PlotId == Plot && q.Dungeon == QuestBoard.Town);
        // It looks like the burning Sprawl and sounds like DD1's town under attack.
        Assert.Equal("dd2_city", RegionalScenery.Of(quest));
        Assert.Equal(QuestBoard.Town, Soundscape.Of(quest));
        Assert.Equal(Soundscape.Perch, Soundscape.Of(new QuestOffer { Dungeon = "dd2_forest", PlotId = "plot_crow_trinket" }));
        Assert.Null(Soundscape.Of(new QuestOffer { Dungeon = "dd2_city", PlotId = "plot_tutorial_crypts" }));
        Assert.Null(Soundscape.Of(null));
        Assert.Contains(Soundscape.Dungeon(QuestBoard.Town).Beds, b => b.Sample == "amb_dun_town_base");
        Assert.Equal("town", Score.Battle(QuestBoard.Town, hall: false, fierce: true).Set);
    }
}
