using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>When DD1's Ancestor speaks, by DD1's own tables.</summary>
public class NarrationTests
{
    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly Narration Ancestor = Narration.Load(Install);
    private static readonly string[] None = Array.Empty<string>();

    private static NarrationMemory Memory(Dictionary<string, int>? raid = null, Dictionary<string, int>? visit = null, Dictionary<string, int>? campaign = null) =>
        new(raid ?? new(), visit ?? new(), campaign ?? new());

    /// <summary>What he says over many tries, and how often (null: he keeps quiet).</summary>
    private static Dictionary<string, double> Heard(string occasion, string[] tags, string? quest = null, NarrationMemory? memory = null,
                                                   Func<NarrationLine, bool>? suits = null, int tries = 4000)
    {
        var rng = new Rng(11);
        memory ??= Memory();
        return Enumerable.Range(0, tries).Select(_ => Ancestor.Pick(occasion, tags, quest, memory, rng, suits)?.Event ?? "")
            .GroupBy(e => e).ToDictionary(g => g.Key, g => g.Count() / (double)tries);
    }

    [Fact]
    public void AGoalHasItsOwnWordsInEachZone()
    {
        Assert.Equal("/vo/neutral/weald_gather", Assert.Single(Heard("quest_start", new[] { "weald", "gather" })).Key);
        Assert.Equal("/vo/neutral/crypts_activate", Assert.Single(Heard("quest_start", new[] { "crypts", "inventory_activate" })).Key);
        Assert.Equal("/vo/load/crypts_01", Assert.Single(Heard("loading_screen_start", new[] { "plot_kill_necromancer_1" })).Key);
        Assert.Equal("", Assert.Single(Heard("loading_screen_start", new[] { "crypts", "explore" })).Key);
        Assert.Equal("", Assert.Single(Heard("no such occasion", None)).Key);
    }

    [Fact]
    public void WeightsThatAddUpToLessThanOneLeaveHimSilent()
    {
        // The occasion's chance of .4, then seven lines of .12.
        var loot = Heard("loot", None);
        Assert.Equal(8, loot.Count);
        Assert.InRange(loot[""], .60, .72);
        // Two of three retreats: the occasion's .85, and lines that add up to more than one.
        Assert.InRange(Heard("battle_retreat", None)[""], .12, .18);
        // DD1 gives his silence a line of its own among the traps' eight.
        Assert.InRange(Heard("trap", None)[""], .06, .12);
    }

    [Fact]
    public void WhatHeSaidIsNotSaidAgainOnTheSameExpedition()
    {
        var raid = new Dictionary<string, int>();
        var memory = Memory(raid);
        var rng = new Rng(3);
        var said = new HashSet<string>();
        for (int i = 0; i < 200; i++)
            if (Ancestor.Pick("camp", None, null, memory, rng) is { } line) { Assert.True(said.Add(line.Event)); memory.Said(line); }
        Assert.Equal(5, said.Count);
        Assert.Equal(5, raid.Count);
        // The next expedition begins afresh.
        Assert.NotNull(Ancestor.Pick("camp", None, null, Memory(), rng));
    }

    [Fact]
    public void AnObstacleIsAlwaysRemarkedOnTheFirstTimeAndSometimesTheSecond()
    {
        var raid = new Dictionary<string, int>();
        var memory = Memory(raid);
        var first = Ancestor.Pick("obstacle", new[] { "weald" }, null, memory, new Rng(5));
        Assert.Equal("/vo/bad/obstacle_weald", first.Event);
        memory.Said(first);
        var again = Heard("obstacle", new[] { "weald" }, null, memory);
        Assert.InRange(again["/vo/bad/obstacle_weald"], .28, .38);
        for (int i = 0; ; i++)
            if (Ancestor.Pick("obstacle", new[] { "weald" }, null, memory, new Rng(i)) is { } second) { Assert.NotEqual(first.Id, second.Id); memory.Said(second); break; }
        Assert.Equal(1, Heard("obstacle", new[] { "weald" }, null, memory)[""]);
    }

    [Fact]
    public void AnAfflictionIsNamedBeforeHeSpeaksOfAfflictionsAtAll()
    {
        var fearful = Heard("afflicted", new[] { "fearful" });
        Assert.InRange(fearful["/vo/bad/afflicted_fearful"], .7, .8);
        Assert.Equal(2, fearful.Count);
        Assert.Equal(9, Heard("afflicted", new[] { "hopeless" }).Count);
    }

    [Fact]
    public void AnyOfABossSkinsBringsItsWords()
    {
        Assert.Equal("/vo/bad/warrens_boss_alt", Assert.Single(Heard("combat_start", new[] { "formless_melee", "formless_guard" }, memory: Fought())).Key);
        Assert.Equal("/vo/bad/crypts_boss_alt", Assert.Single(Heard("combat_start", new[] { "prophet" }, memory: Fought())).Key);
        Assert.Equal("", Assert.Single(Heard("combat_start", new[] { "bone_rabble" }, memory: Fought())).Key);
        // The shambler comes with the later table.
        Assert.StartsWith("/vo/crimson_court/shared/", Heard("combat_start", new[] { "shambler" }, memory: Fought()).Keys.First(k => k != ""));

        // The Old Road's two fights have been fought.
        NarrationMemory Fought()
        {
            var campaign = new Dictionary<string, int>();
            foreach (var line in Ancestor.Lines("combat_start").Where(l => l.PerCampaign > 0)) campaign[line.Id] = 1;
            return Memory(campaign: campaign);
        }
    }

    [Fact]
    public void EveryBossOfTheFourPlacesIsGreetedAndBuried()
    {
        Assert.Equal("necromancer", Narration.BossClass("necromancer_B"));
        Assert.Equal("swine_prince", Narration.BossClass("swine_prince"));
        Assert.Null(Narration.BossClass(null));
        var goals = Dd1Campaign.Load(Install).Goals;
        var bosses = goals.Plot.Where(p => p.Type == "kill_boss" && ZoneBase.Of(p.Dungeon) is "crypts" or "warrens" or "weald" or "cove")
            .SelectMany(p => p.GoalIds).Select(g => goals.Goals[g].MonsterClasses.First())
            .Where(b => !b.StartsWith("crow_")).ToList();       // DD1 gives the Shrieker no words
        Assert.True(bosses.Count >= 24, $"{bosses.Count} bosses");
        var beginner = Ancestor.Lines("combat_start").Where(l => l.PerCampaign > 0).ToDictionary(l => l.Id, _ => 1);
        foreach (string boss in bosses)
            foreach (string occasion in new[] { "combat_start", "kill_monster" })
                Assert.True(Heard(occasion, new[] { Narration.BossClass(boss) }, memory: Memory(campaign: beginner), tries: 50).Keys.Any(k => k != ""), occasion + " " + boss);
    }

    [Fact]
    public void HisFirstLessonsAreNotGivenLate()
    {
        // Every line of the tutorial is one he may hold back.
        var lessons = Ancestor.Occasions.SelectMany(Ancestor.Lines).Select(l => l.Event).Where(e => e?.StartsWith("/vo/tutorial/") == true).Distinct().ToList();
        Assert.Contains("/vo/tutorial/first_dungeon", lessons);
        Assert.Contains("/vo/tutorial/first_town", lessons);
        Assert.True(Narration.InTime("/vo/tutorial/first_battle", oldRoad: true, week: 0));
        Assert.False(Narration.InTime("/vo/tutorial/first_battle", oldRoad: false, week: 0));
        Assert.True(Narration.InTime("/vo/tutorial/first_town", oldRoad: false, week: 1));
        Assert.False(Narration.InTime("/vo/tutorial/first_town", oldRoad: false, week: 12));
        // The first visit to a building is told whenever it comes.
        Assert.True(Narration.InTime("/vo/tutorial/first_guild", oldRoad: false, week: 12));
    }

    [Fact]
    public void TheLastQuestHasNoOtherWordsThanItsOwn()
    {
        const string last = "plot_darkest_dungeon_4";
        Assert.Equal("", Assert.Single(Heard("victory", None, last)).Key);
        Assert.NotEqual("", Heard("victory", None, "plot_darkest_dungeon_3").Keys.First(k => k != ""));
        Assert.Equal("/vo/bad/darkest_boss_01", Assert.Single(Heard("combat_start", new[] { "ancestor_small" }, last)).Key);
        // His images in the hall, and one form of his after the other.
        Assert.Equal(new[] { "/vo/neutral/darkest_04_obstacle_02", "/vo/neutral/darkest_04_obstacle_01", "/vo/neutral/darkest_04_obstacle_03" },
            Enumerable.Range(0, 3).Select(n => Assert.Single(Heard("ancestor_talk", new[] { "ancestor_talk_" + n }, last)).Key));
        Assert.Equal(new[] { "/vo/bad/darkest_boss_02", "/vo/bad/darkest_boss_03", "/vo/bad/darkest_boss_04" },
            new[] { ("ancestor_small_D", "ancestor_big_D"), ("ancestor_big_D", "ancestor_pod_D"), ("ancestor_pod_D", "ancestor_heart_D") }
                .Select(f => Assert.Single(Heard("change_monster_class", new[] { Narration.BossClass(f.Item1), Narration.BossClass(f.Item2) }, last)).Key));
    }

    [Fact]
    public void AStayAtTheHamletBeginsWithOneOfHisStories()
    {
        var campaign = Ancestor.Lines("town_visit_start").Where(l => l.PerCampaign > 0).ToDictionary(l => l.Id, _ => 1);
        var stories = Heard("town_visit_start", None, memory: Memory(campaign: campaign));
        Assert.All(stories.Keys, s => Assert.StartsWith("/vo/town/backstory_", s));
        Assert.Equal(21, stories.Count);
        // An event in town goes first.
        Assert.Equal("/vo/town_event/provision_supply_free",
            Assert.Single(Heard("town_visit_start", new[] { "provision_supply_free" }, memory: Memory(campaign: campaign))).Key);
    }

    [Fact]
    public void EveryLineHasARecordingAndNearlyEveryLineItsText()
    {
        string strings = Install.PathOf("audio", "master_banks", "master_bank.strings.bank");
        var banks = new[] { "voiceover.bank", "voiceover_shared_courtyard.bank" }.Select(b => Install.PathOf("audio", "secondary_banks", b)).ToArray();
        var recordings = Fsb5Index.Load(banks);
        var events = FmodEvents.Load(strings, banks, recordings);
        var lore = Dd1Lore.Load(Install);
        var lines = Ancestor.Occasions.SelectMany(Ancestor.Lines).Where(l => l.Event != null).Select(l => l.Event).Distinct().ToList();
        Assert.True(lines.Count > 380, lines.Count.ToString());

        var silent = lines.Where(l => !events.TryGetValue(l, out var e) || !e.Samples.Any()).ToList();
        Assert.True(silent.Count == 0, string.Join(" ", silent));
        var wordless = lines.Where(l => NarrationLine.Text(l, 0, lore.Text) == null).ToList();
        Assert.True(wordless.Count <= 4, string.Join(" ", wordless));
        Assert.Equal("Cruel machinations spring to life with a singular purpose!", NarrationLine.Text("/vo/bad/trap_01", 0, lore.Text));
        Assert.DoesNotContain("  ", NarrationLine.Text("/vo/neutral/warrens_cleanse", 0, lore.Text));
    }

    [Fact]
    public void Dd2RegionsAreSpokenOfInWordsThatAreTrueOfThem()
    {
        // The Sprawl borrows the Ruins' tables, but has neither halls of the family's nor bones.
        bool Suits(NarrationLine line) => RegionNarration.Suits("dd2_city", line.Event);
        Assert.Equal("", Assert.Single(Heard("quest_start", new[] { "crypts", "explore" }, suits: Suits)).Key);
        Assert.Equal("/vo/neutral/crypts_gather", Assert.Single(Heard("quest_start", new[] { "crypts", "gather" }, suits: Suits)).Key);
        var events = Ancestor.Occasions.SelectMany(Ancestor.Lines).Select(l => l.Event).ToHashSet();
        foreach (string zone in ZoneBase.ExtraZones)
        {
            var untrue = events.Where(e => !RegionNarration.Suits(zone, e)).ToList();
            Assert.All(untrue, e => Assert.Contains(ZoneBase.Of(zone), e));
            // Whatever the goal, there is something to say about it on arrival.
            foreach (string goal in new[] { "explore", "cleanse", "gather", "activate" })
                Assert.True(RegionNarration.Lines(zone, goal).Count > 0
                    || Heard("quest_start", new[] { ZoneBase.Of(zone), goal == "activate" ? "inventory_activate" : goal },
                        suits: l => RegionNarration.Suits(zone, l.Event), tries: 20).Keys.Any(k => k != ""), zone + " " + goal);
        }
        Assert.Empty(RegionNarration.Lines("crypts", RegionNarration.SettingOut));
        Assert.True(RegionNarration.Suits("crypts", "/vo/neutral/crypts_explore"));
        Assert.True(RegionNarration.Suits(null, "/vo/neutral/crypts_explore"));
    }

    [Fact]
    public void Dd2HasEveryLineAboutItsRegions()
    {
        string tables = Path.Combine(Dd2TestInstall.StreamingAssets(), "Excel");
        var entries = Directory.GetFiles(tables, "narration_entry_*.csv").SelectMany(File.ReadLines)
            .Where(l => l.StartsWith("element_start,")).Select(l => l.Split(',')[1].Trim()).ToHashSet();
        var missing = RegionNarration.All.Where(l => !entries.Contains(l)).ToList();
        Assert.True(missing.Count == 0, string.Join(" ", missing));
        // The two of DD2's first heroes whom DD1's stagecoach never brought.
        Assert.NotNull(RegionNarration.Newcomer("runaway"));
        Assert.NotNull(RegionNarration.Newcomer("flagellant"));
        Assert.Null(RegionNarration.Newcomer("highwayman"));
    }

    [Fact]
    public void ARegionsLinesTakeTurns()
    {
        var said = new Dictionary<string, int>();
        var rng = new Rng(9);
        string? last = null;
        for (int i = 0; i < 30; i++)
        {
            string line = RegionNarration.Next("dd2_city", RegionNarration.SettingOut, said, rng);
            if (i == 0) Assert.Equal("biome_start_city_01", line);
            said[line] = said.TryGetValue(line, out int times) ? times + 1 : 1;
            last = line;
            Assert.True(said.Values.Max() - (said.Count == 3 ? said.Values.Min() : 0) <= 1);
        }
        Assert.NotNull(last);
        Assert.Equal(3, said.Count);
        Assert.Null(RegionNarration.Next("weald", RegionNarration.SettingOut, said, rng));
    }

    [Fact]
    public void ComingHomeBeginsANewStay()
    {
        var estate = new Estate { NarratedThisVisit = { ["town_visit_start:/vo/town/backstory_01"] = 1 }, Narrated = { ["x"] = 1 } };
        Homecoming.Report(estate, Dd1Campaign.Load(Install),
            new Expedition.ExpeditionState { Quest = new QuestOffer { Dungeon = "crypts", Type = "explore", Length = 1, Difficulty = 1 } }, Array.Empty<HeroOutcome>());
        Assert.Empty(estate.NarratedThisVisit);
        Assert.Single(estate.Narrated);
    }
}
