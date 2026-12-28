using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>DD1's great crow: what the dead leave on the road lies in its nest until somebody goes and gets it.</summary>
public class ShriekerTests
{
    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Install);
    private static readonly CrawlContent Content = CrawlContent.Load(Install);
    private static readonly Buildings B = Buildings.Load(Install);
    private static readonly FakeCatalog Catalog = new();

    private static List<string> Trinkets(string rarity, int count) => Enumerable.Range(0, count).Select(i => $"{rarity}_trinket_{i}").ToList();
    private static List<string> Sorted(params IEnumerable<string>[] lists) => lists.SelectMany(l => l).OrderBy(t => t, System.StringComparer.Ordinal).ToList();

    private static Hamlet Town(params string[] nest)
    {
        var town = new Hamlet(Hamlet.NewEstate(3, Dd1, B, Catalog), Dd1, B, Catalog);
        town.Estate.QuestsCompleted = 20;       // every region is open
        town.Estate.Nest.AddRange(nest);
        return town;
    }

    private static QuestOffer Perch(Estate estate) => estate.Quests.SingleOrDefault(q => q.Stolen.Count > 0);

    [Theory]
    [InlineData("common", null)]
    [InlineData("uncommon", "plot_trinket_retention_0")]
    [InlineData("rare", "plot_trinket_retention_1")]
    [InlineData("very_rare", "plot_trinket_retention_2")]
    [InlineData("ancestral", "plot_trinket_retention_2")]
    public void The_best_piece_of_eight_decides_how_hard_it_is(string best, string plot)
    {
        var town = Town(Trinkets("common", 7).ToArray());
        town.RefreshWeek();
        Assert.Null(Perch(town.Estate));                                        // seven are not enough
        town.Estate.Nest.Add(best + "_trinket_x");
        town.RefreshWeek();
        var quest = Perch(town.Estate);
        Assert.Equal(plot, quest?.PlotId);
        if (plot == null) return;
        Assert.Equal(plot switch { "plot_trinket_retention_0" => 1, "plot_trinket_retention_1" => 3, _ => 5 }, quest.Difficulty);
        Assert.Equal("dd2_forest", quest.Dungeon);                              // the Tangle stands where DD1 has its Weald
        Assert.Equal("crow_map1", quest.MapName);
        Assert.False(quest.CanRetreat);
        Assert.True(quest.RetreatEnds);
        Assert.Equal(quest.Stolen, quest.Rewards.Where(r => r.Type == "trinket").Select(r => r.Id));   // the letter shows what it pays
        Assert.Empty(town.Estate.Nest);
    }

    [Fact]
    public void It_shows_off_its_rarest_and_nothing_is_lost_while_nobody_goes()
    {
        var all = Trinkets("common", 6).Concat(Trinkets("rare", 5)).Concat(Trinkets("very_rare", 2)).ToArray();
        var town = Town(all);
        for (int week = 0; week < 4; week++)
        {
            town.EndWeek();
            var quest = Perch(town.Estate);
            Assert.Equal(8, quest.Stolen.Count);
            Assert.Equal(Trinkets("very_rare", 2), quest.Stolen.Take(2));
            Assert.Equal(1, quest.Stolen.Count(t => t.StartsWith("common")));
            Assert.Equal(Sorted(all), Sorted(town.Estate.Nest, quest.Stolen));
        }
        town.SetZoneToggle("dd2_forest", false);                                // the region closes: the bird moves to DD1's own Weald
        Assert.DoesNotContain(town.Estate.Quests, q => q.Dungeon == "dd2_forest");
        Assert.Equal(Sorted(all), Sorted(town.Estate.Nest, Perch(town.Estate)?.Stolen ?? new List<string>()));
    }

    [Fact]
    public void It_waits_where_people_can_go()
    {
        var town = Town(Trinkets("rare", 8).ToArray());
        town.Estate.QuestsCompleted = 0;
        town.RefreshWeek();
        bool open = CampaignRegions.Unlocked(town.Estate, Dd1, "dd2_forest");
        Assert.Equal(open, Perch(town.Estate) != null);
        Assert.Equal(8, town.Estate.Nest.Count + (Perch(town.Estate)?.Stolen.Count ?? 0));
    }

    private static (Hamlet Town, ExpeditionState Quest) AtThePerch()
    {
        var town = Town(Trinkets("rare", 8).ToArray());
        town.Estate.Roster.Clear();
        foreach (string id in new[] { "a", "b", "c", "d" })
            town.Estate.Roster.Add(new HeroRecord { Id = id, Name = id, ClassId = "highwayman", ResolveLevel = 3, Trinkets = { "common_trinket_" + id, null } });
        town.RefreshWeek();
        var save = new SaveFile { Estate = town.Estate };
        var party = town.Estate.Roster.Take(4).ToList();
        Assert.Null(Embark.PrepareDeparture(save, town, Perch(town.Estate), party, new Inventory(), null, Content.Items, () => true));
        Assert.Null(Perch(town.Estate));                                        // on its way: not on the new board as well
        Assert.Empty(town.Estate.Nest);
        return (town, SaveFile.FromJson(save.ToJson()).Expedition);
    }

    private static HomecomingReport Home(Hamlet town, ExpeditionState quest, params string[] dead) =>
        Homecoming.Report(town.Estate, Dd1, quest, quest.Party.Select(id => new HeroOutcome
        {
            HeroId = id, Died = dead.Contains(id), CauseOfDeath = dead.Contains(id) ? "a beak" : null, Trinkets = new List<string> { "common_trinket_" + id }
        }), Content.Items, null, null, Catalog);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Whoever_comes_back_has_the_trinkets_with_him(bool won)
    {
        var (town, quest) = AtThePerch();
        quest.QuestComplete = won;
        quest.Retreated = !won;
        town.Estate.Trinkets.Clear();
        var report = Home(town, quest, "d");
        Assert.Equal(won ? "complete" : "retreat", report.Result);
        Assert.Equal(Trinkets("rare", 8), Sorted(town.Estate.Trinkets));
        Assert.Equal(Trinkets("rare", 8), Sorted(report.Rewards.Where(r => r.Type == "trinket").Select(r => r.Id)));
        Assert.Equal(new[] { "common_trinket_d" }, town.Estate.Nest);           // the dead man's own is the bird's now
        Assert.Equal(1, report.Stolen);
        // Everybody it has seen carries a mark of the corvids.
        foreach (var hero in report.Heroes.Where(h => !h.Died))
            Assert.Single(hero.NewQuirks, q => q.StartsWith("dd2_corvids_"));
        Assert.Empty(town.Estate.Graveyard.Single().Trinkets);
    }

    [Fact]
    public void A_lost_party_feeds_the_nest_and_the_bird_shows_itself_again()
    {
        var (town, quest) = AtThePerch();
        quest.Ended = true;
        quest.Pack.Add("trinket:very_rare_trinket_9", 1);
        town.Estate.Trinkets.Clear();
        var report = Home(town, quest, "a", "b", "c", "d");
        Assert.Equal("defeat", report.Result);
        Assert.Empty(town.Estate.Trinkets);
        Assert.Equal(13, report.Stolen);                                        // eight, four worn, one in the pack
        var next = Perch(town.Estate);
        Assert.Equal("plot_trinket_retention_2", next.PlotId);                  // harder: a better piece is among them
        Assert.Equal(13, town.Estate.Nest.Count + next.Stolen.Count);
        Assert.Contains("very_rare_trinket_9", next.Stolen);
    }

    [Fact]
    public void Running_from_the_perch_is_going_home()
    {
        var (_, quest) = AtThePerch();
        var crawl = new Crawl(quest, CrawlRules.FromDd1(Dd1.Rules), new FakeParty("a", "b", "c", "d"), Content);
        crawl.Begin();
        Assert.True(crawl.IsBlocked);                                           // it sits on its nest
        Assert.Contains(crawl.FleeBattle(), e => e.Type == CrawlEventType.Retreated);
        Assert.True(quest.Ended);
        Assert.True(quest.Retreated);
        Assert.False(quest.QuestComplete);
        Assert.Null(quest.FightCheckpoint);
    }

    private static ExpeditionState Fight(params string[] fallen)
    {
        var state = new ExpeditionState
        {
            Seed = 17, Started = true, Party = { "a", "b", "c" }, Quest = new QuestOffer { Dungeon = "crypts", Difficulty = 1, Type = "explore" },
            Map = new DungeonMap { Rooms = { new Room { Id = 0, Content = RoomContent.Battle }, new Room { Id = 1 } } }
        };
        ExpeditionHeroState Hero(string id, bool died) => new()
        {
            Hp = died ? 0 : 10, HpMax = 10, Outcome = new HeroOutcome { HeroId = id, Died = died, Trinkets = new List<string> { "ring_" + id, null } }
        };
        state.PartyStates = state.Party.ToDictionary(id => id, id => Hero(id, id == "c"));          // c fell long ago, into a trap
        Assert.True(ExpeditionFight.Record(state, new FightPlan(), "battle", null, false, false));
        foreach (string id in fallen) state.PartyStates[id] = Hero(id, true);
        return state;
    }

    [Fact]
    public void The_living_take_up_what_their_dead_wore()
    {
        var state = Fight("b");
        var estate = new Estate();
        Assert.Equal(new[] { "b" }, ExpeditionParty.Fallen(state));
        var crawl = new Crawl(state, CrawlRules.FromDd1(Dd1.Rules), new FakeParty("a"), Content);
        crawl.ResolveBattle(ExpeditionParty.Strip(state, estate, ExpeditionParty.Fallen(state)));
        Assert.Contains(crawl.LastSpoils.Taken, d => d.Type == "trinket" && d.Id == "ring_b");
        Assert.Equal(1, state.Pack.Count("trinket:ring_b"));
        Assert.Empty(ExpeditionParty.Strip(state, estate, new[] { "b" }));      // once
        Assert.Equal(new[] { "ring_c" }, ExpeditionParty.Strip(state, estate, new[] { "b", "c" }));
    }

    [Fact]
    public void What_a_full_pack_leaves_lying_is_the_birds()
    {
        var state = Fight("b");
        for (int i = 0; i < Inventory.Slots; i++) state.Pack.Add("filler" + i, 1);
        var estate = new Estate { Roster = { new HeroRecord { Id = "a", Name = "a", Trinkets = { "ring_a" } }, new HeroRecord { Id = "b", Name = "b" }, new HeroRecord { Id = "c", Name = "c" } } };
        var crawl = new Crawl(state, CrawlRules.FromDd1(Dd1.Rules), new FakeParty("a"), Content);
        crawl.ResolveBattle(ExpeditionParty.Strip(state, estate, ExpeditionParty.Fallen(state)));
        Assert.Contains(crawl.LastSpoils.LeftBehind, d => d.Id == "ring_b");
        Assert.True(crawl.DismissSpoils(crawl.LastSpoils));
        Assert.Contains("ring_b", state.LeftTrinkets);
        state = SaveFile.FromJson(new SaveFile { Expedition = state }.ToJson()).Expedition;
        state.QuestComplete = true;
        var report = Homecoming.Report(estate, Dd1, state, ExpeditionParty.Outcomes(state, estate), Content.Items, null, null, Catalog);
        Assert.Equal(new[] { "ring_b", "ring_c" }, estate.Nest.Where(t => t.StartsWith("ring_")).OrderBy(t => t));
        Assert.Equal(estate.Nest.Count, report.Stolen);
        Assert.Contains("ring_a", estate.Hero("a").Trinkets);
    }

    [Fact]
    public void A_thief_in_the_night_takes_eight_from_the_store()
    {
        var thief = Dd1.TownEvents.Get("trinket_retention_add_from_storage");
        Assert.NotNull(thief);
        var town = Town();
        town.Estate.Trinkets.Clear();
        town.Estate.Trinkets.AddRange(Trinkets("rare", 7));
        town.Estate.Week = 60;
        Assert.False(Dd1.TownEvents.Eligible(thief, town.Estate));              // too little to steal
        town.Estate.Trinkets.AddRange(Trinkets("uncommon", 5));
        Assert.True(Dd1.TownEvents.Eligible(thief, town.Estate));
        town.Estate.Week = 41;
        Assert.False(Dd1.TownEvents.Eligible(thief, town.Estate));
        town.Estate.TownEventId = thief.Id;
        town.StartTownEvent(new Rng(4));
        Assert.Equal(4, town.Estate.Trinkets.Count);
        Assert.Equal(8, Perch(town.Estate).Stolen.Count);
        Assert.Equal(Sorted(Trinkets("rare", 7), Trinkets("uncommon", 5)), Sorted(town.Estate.Trinkets, Perch(town.Estate).Stolen));
    }

    [Fact]
    public void Its_letter_says_what_can_be_won_back()
    {
        var town = Town(Trinkets("rare", 8).ToArray());
        town.RefreshWeek();
        var texts = new Dictionary<string, string>
        {
            ["town_quest_description_plot_trinket_retention_1"] = "It hoards.",
            ["town_quest_trinket_retention_description_format"] = "Win back %d of them.",
            ["town_quest_progress_plot_trinket_retention_1"] = "Go up there!",
        };
        string Text(string id) => texts.TryGetValue(id, out var words) ? words : null;
        var quest = Perch(town.Estate);
        Assert.Equal("It hoards.\n\nWin back 8 of them.", QuestText.Description(quest, Text));
        Assert.Equal("Go up there!", QuestProgress.Goal(quest, Dd1.Goals.For(quest), Text));
    }
}
