using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class CaretakerWordsTests
{
    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Install);
    private static readonly Buildings Buildings = Buildings.Load(Install);
    private static readonly Dd1Lore Lore = Dd1Lore.Load(Install);
    private static readonly ZoneEncounters Zones = ZoneEncounters.Load(System.IO.Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "zones.json"));

    private static string Called(string kind, string id) => kind == "region" ? Zones.ZoneName(id) : kind == "class" ? "Highwayman" : $"<{id}>";

    private static ActivityRaid Raid(QuestOffer quest, string result, params string[] fallen)
    {
        var (story, words) = CaretakerWords.Of(quest, result, quest.Stolen.Count > 0);
        return new ActivityRaid
        {
            Region = quest.Dungeon, Result = result, Story = story, Words = words,
            Heroes = new[] { "Reynauld", "Dismas", "Junia", "Paracelsus" }.Select(n => new ActivityHero { Name = n, Died = fallen.Contains(n) }).ToList(),
        };
    }

    private static string Told(ActivityRaid raid) => CaretakerWords.Raid(raid, Lore.Text, Called);
    private static string Told(QuestOffer quest, string result, params string[] fallen) => Told(Raid(quest, result, fallen));

    private static QuestOffer Quest(string zone, string type, int length = 1, int difficulty = 1) =>
        new() { Dungeon = zone, Type = type, Length = length, Difficulty = difficulty };

    private static void IsWhole(string sentence, string what)
    {
        Assert.False(string.IsNullOrEmpty(sentence), what + " has no sentence");
        Assert.DoesNotMatch(@"[%{}]|\(\s|\s\)|  |\b(dd2|plot|region|text)_", sentence);
        Assert.StartsWith("Reynauld, Dismas, Junia and Paracelsus ", sentence);
    }

    [Fact]
    public void EveryQuestTheCampaignCanOfferHasItsSentences()
    {
        var quests = new List<QuestOffer>();
        foreach (string zone in CampaignRegions.Options)
        foreach (string type in new[] { "explore", "cleanse", "gather", "inventory_activate" })
        foreach (int difficulty in new[] { 1, 3, 5 })
            quests.Add(Quest(zone, type, 1 + difficulty / 2, difficulty));
        var estate = new Estate { Week = 50, QuestsCompleted = 50 };
        foreach (string zone in CampaignRegions.Options) { estate.ZoneXp[zone] = 1000; estate.Toggles["zone." + zone] = true; }
        quests.AddRange(Dd1.Goals.Plot.Select(p => QuestBoard.PlotOffer(estate, Dd1, p)));
        List<QuestOffer> board;
        while ((board = QuestBoard.PlotOffers(estate, Dd1, CampaignRegions.Options).ToList()).Count > 0)
        {
            quests.AddRange(board);
            estate.CompletedPlotQuests.UnionWith(board.Select(q => q.PlotId));
        }
        Assert.True(quests.Count(q => q.Tale != null) >= 8 && quests.Count(q => q.Type == "kill_boss" && q.Tale == null) >= 8 && quests.Select(Confessions.Of).Where(c => c != null).Distinct().Count() == 5);
        foreach (var quest in quests)
        foreach (string result in new[] { "embark", "complete", "retreat" })
            IsWhole(Told(quest, result), $"{quest.PlotId ?? quest.Type} in {quest.Dungeon}, {result}");
    }

    [Fact]
    public void APartySetsOutAndComesHomeInDd1sWords()
    {
        // DD1's own table for its own regions, with the level and the length it puts behind.
        Assert.Equal("Reynauld, Dismas, Junia and Paracelsus set forth to explore the Ruins. (Lvl. 3 Medium)", Told(Quest("crypts", "explore", 2, 3), "embark"));
        Assert.Equal("Reynauld, Dismas, Junia and Paracelsus lost their way in the smoke of the Sprawl. (Lvl. 1 Short)", Told(Quest("dd2_city", "explore"), "retreat"));
        // Who did not come back is missing from the first sentence and named in the second.
        Assert.Equal("Reynauld, Junia and Paracelsus left many a Fanatic slain among the pyres of the Sprawl. (Lvl. 1 Short)\nDismas met their final fate during the quest.",
            Told(Quest("dd2_city", "cleanse"), "complete", "Dismas"));
        Assert.Equal("Reynauld, Dismas, Junia and Paracelsus joined each other in a heroic demise. There were no survivors.",
            Told(Quest("dd2_city", "cleanse"), "defeat", "Reynauld", "Dismas", "Junia", "Paracelsus"));
    }

    [Fact]
    public void StoryQuestsTellTheirOwnStory()
    {
        var invasion = QuestBoard.PlotOffer(new Estate(), Dd1, Dd1.Goals.Plot.Single(p => p.Id == "plot_town_invasion_0"));
        Assert.Equal("Reynauld, Dismas, Junia and Paracelsus deployed to stop the Brigand raiders!", Told(invasion, "embark"));
        var raid = Raid(invasion, "retreat", "Junia");
        raid.Heroes[2].Covered = true;
        Assert.Equal("Reynauld, Dismas and Paracelsus skirmished with the Brigands, at great cost.\nJunia died ensuring the Bandit raiders were delayed.", Told(raid));

        var road = new QuestOffer { MapName = PlotMap.Opening, Dungeon = "weald", PlotId = "tutorial", IsPlot = true, Type = "explore", Length = 1, Difficulty = 1 };
        Assert.Equal("Reynauld, Dismas, Junia and Paracelsus successfully escorted you to the Hamlet.", Told(road, "complete"));
        Assert.StartsWith("Reynauld, Junia and Paracelsus successfully escorted you to the Hamlet, but Dismas met ", Told(road, "complete", "Dismas"));

        // The black stone calls back whom DD1 knows: it tells of his end in DD1's words. DD2's own bosses are told of in ours.
        var altar = new QuestOffer { Dungeon = "dd2_city", Type = "kill_boss", PlotId = "region_dd2_city_altar_1", BossId = "necromancer_A", Tale = "plot_kill_necromancer_1", IsPlot = true, Length = 2, Difficulty = 1 };
        Assert.Equal("Reynauld, Dismas, Junia and Paracelsus went to the black stone in the Sprawl, to bury the Necromancer once more. (Lvl. 1 Medium)", Told(altar, "embark"));
        Assert.Equal("Reynauld, Dismas, Junia and Paracelsus disposed of the terrible Necromancer Apprentice! (Lvl. 1 Medium)", Told(altar, "complete"));

        // Whoever comes home from the perch has the trinkets, whether the bird lives or not.
        var perch = QuestBoard.PlotOffer(new Estate(), Dd1, Dd1.Goals.Plot.First(p => p.Id == "plot_trinket_retention_0"));
        Assert.Contains("empty-handed", Told(perch, "retreat"));
        perch.Stolen.Add("focus_ring");
        Assert.Contains("successful in retrieving their trinkets", Told(perch, "retreat"));
    }

    [Fact]
    public void EveryTownEntryHasASentenceOfDd1s()
    {
        var told = new Dictionary<string, string>();
        string[] activities = { "tavern.bar", "tavern.gambling", "tavern.brothel", "abbey.meditation", "abbey.prayer", "abbey.flagellation", "sanitarium.disease_treatment", "sanitarium.treatment" };
        for (int seed = 0; seed < 120; seed++)
        {
            var estate = Hamlet.NewEstate(seed, Dd1, Buildings, new FakeCatalog());
            for (int i = 0; i < activities.Length; i++)
                estate.Roster.Add(new HeroRecord
                {
                    Id = "h" + i, Name = "Junia", ClassId = "vestal", Stress = seed % 3 == 0 ? 1 : 8, Activity = activities[i], Quirks = { "disease_a", "disease_b", "neg_1", "pos_1" },
                    ActivityTarget = i == 6 ? "disease_a" : i == 7 ? seed % 2 == 0 ? "neg_1" : "pos_1" : null, Resolve = new ResolveState { TraitId = "fearful" }, Trinkets = { "focus_ring" },
                });
            estate.Roster.Add(new HeroRecord { Id = "lost", Name = "Junia", ClassId = "vestal", MissingWeeks = 1 + seed % 2, MissingFrom = activities[seed % 6] });
            var hamlet = new Hamlet(estate, Dd1, Buildings, new FakeCatalog());
            for (int week = 0; week < 3; week++) hamlet.EndWeek();
            foreach (var entry in SaveFile.FromJson(new SaveFile { Estate = estate }.ToJson()).Estate.ActivityLog.SelectMany(w => w.TownActors).Where(a => a.HeroName is "Junia" && a.Story != null))
            {
                string line = CaretakerWords.Entry(entry, Lore.Text, Called);
                Assert.True(line != null, "DD1 has no " + entry.Story);
                Assert.Matches(@"^(Tavern|Abbey|Sanitarium): .*Junia", line);
                Assert.DoesNotMatch(@"[%{}]|  |\b(text|quirk|trinket):\S|<>", line);
                told[entry.Story] = line;
            }
        }
        foreach (string activity in activities.Take(6).Select(a => a.Split('.')[1]))
        foreach (string what in new[] { "stress_relief", "stress_relief_affliction_cured", "activity_lock", "go_missing", "go_missing_found" })
            Assert.Contains($"{activity}_{what}_story", told.Keys);
        Assert.Equal("Tavern: Junia has developed a reliance on spirits. New Quirk: <dd2_alcoholism>", told["bar_add_quirk_alcoholism_story"]);
        Assert.Equal("Tavern: Junia is experiencing double vision after a long night of drinking.", told["bar_add_buff_townHungoverAccDebuff_story"]);
        Assert.EndsWith("and is no longer Fearful.", told["prayer_stress_relief_affliction_cured_story"]);
        Assert.Equal("Sanitarium: Junia underwent effective disease treatment: Diseases Cured. <disease_a>, <disease_b>", told["disease_treatment_removed_diseases_crit_story"]);
        Assert.Contains("lock_quirk_story", told.Keys);
        Assert.Contains("still_missing", told.Keys);
        Assert.Contains("gambling_currency_gained_story", told.Keys);
    }

    [Fact]
    public void AGamblerCanWin()
    {
        int won = 0, lost = 0;
        for (int seed = 0; seed < 300; seed++)
        {
            var estate = Hamlet.NewEstate(seed, Dd1, Buildings, new FakeCatalog());
            estate.Roster.Add(new HeroRecord { Id = "g", Name = "Junia", ClassId = "vestal", Stress = 5, Activity = "tavern.gambling" });
            estate.Currencies[Currency.Gold] = 5000;
            new Hamlet(estate, Dd1, Buildings, new FakeCatalog()).EndWeek();
            var entry = estate.ActivityLog.SelectMany(w => w.TownActors).FirstOrDefault(a => a.Story?.StartsWith("gambling_currency") == true);
            if (entry?.Story == "gambling_currency_gained_story") { won++; Assert.Equal(7000, estate.Get(Currency.Gold)); Assert.Equal("Tavern: Junia gained 2000 gold while gambling.", CaretakerWords.Entry(entry, Lore.Text, Called)); }
            else if (entry != null) { lost++; Assert.Equal(4000, estate.Get(Currency.Gold)); }
        }
        Assert.InRange(won, 1, lost * 2);       // DD1: 1.2 to win and 1.8 to lose
        Assert.InRange(lost, 1, won * 4);
    }

    [Fact]
    public void LevelsEventsAndRegionsAreWrittenDownToo()
    {
        var estate = new Estate { Week = 3, Seed = 11 };
        estate.Roster.Add(new HeroRecord { Id = "a", Name = "Dismas", ClassId = "highwayman" });
        var quest = Quest("dd2_city", "explore");
        quest.Rewards.Add(new Reward("gold", 3000));
        quest.Rewards.Add(new Reward("trinket", 1, "focus_ring"));
        var exp = new ExpeditionState { Quest = quest, QuestComplete = true };
        exp.Pack.Add(Currency.Gold, 2763);
        exp.Pack.Add("bust", 1);
        exp.Pack.Add("crest", 4);
        Homecoming.Report(estate, Dd1, exp, new[] { new HeroOutcome { HeroId = "a" } }, trinketOfRarity: _ => "focus_ring");
        var raid = Assert.Single(Assert.Single(estate.ActivityLog).Raids);
        Assert.Equal("Brought home 5,763 gold, 1 bust, 4 crests and <focus_ring>.", CaretakerWords.Spoils(raid, Called));
        Assert.Equal(new[] { "The Sprawl: Advanced to Mastery 1.", "Dismas is now Apprentice Highwayman (Lvl. 1)." },
            raid.MessageActors.Select(a => CaretakerWords.Entry(a, Lore.Text, Called)));
        Assert.Equal(new[] { ActivityEntryKind.Region, ActivityEntryKind.LevelUp }, raid.MessageActors.Select(a => a.Kind));

        // The week's event heads DD1's week; a year of them, and every one has its title.
        int events = 0;
        var hamlet = new Hamlet(Hamlet.NewEstate(5, Dd1, Buildings, new FakeCatalog()), Dd1, Buildings, new FakeCatalog());
        for (int week = 0; week < 60; week++)
        {
            hamlet.EndWeek();
            var entry = hamlet.Estate.ActivityLog.Single(w => w.Week == hamlet.Estate.Week).TownActors.SingleOrDefault(a => a.Story == "town_event_started");
            Assert.Equal(hamlet.Estate.TownEventId != null, entry != null);
            if (entry == null) continue;
            events++;
            string line = CaretakerWords.Entry(entry, Lore.Text, Called);
            Assert.Equal("Town Event: " + Lore.Text("town_event_title_" + hamlet.Estate.TownEventId), line);
        }
        Assert.InRange(events, 5, 60);
    }

    [Fact]
    public void WhatHasNoSentenceKeepsItsPlainLine()
    {
        Assert.Null(CaretakerWords.Raid(new ActivityRaid { Quest = "Apprentice short explore in dd2_city" }, Lore.Text, Called));
        Assert.Null(CaretakerWords.Entry(new ActivityTownActor { HeroName = "Junia" }, Lore.Text, Called));
        Assert.Null(CaretakerWords.Entry(new ActivityTownActor { Story = "no_such_story" }, Lore.Text, Called));
        Assert.Null(CaretakerWords.Entry(null, Lore.Text, Called));
        Assert.Null(CaretakerWords.Spoils(new ActivityRaid(), Called));
        Assert.Equal("Junia 35 → 30", CaretakerWords.Resting(CaretakerWords.Rested("Junia", 35, 30)));
        Assert.Null(CaretakerWords.Resting("Junia refuses to leave the Bar."));
    }
}
