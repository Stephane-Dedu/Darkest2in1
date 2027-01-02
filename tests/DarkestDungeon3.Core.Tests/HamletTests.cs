using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Expedition;
using Xunit;
using Xunit.Abstractions;

namespace DarkestDungeon3.Core.Tests;

public class FakeCatalog : IHeroCatalog
{
    public bool TrinketFits(string trinketId, string classId) => trinketId != "jester_only" || classId == "jester";
    public int TrinketEquipLimit(string trinketId) => trinketId == "unlimited" ? 0 : 1;
    public IReadOnlyList<string> RecruitableClasses { get; } =
        new[] { "highwayman", "plague_doctor", "grave_robber", "leper", "man_at_arms", "hellion", "jester", "occultist", "runaway", "flagellant", "vestal" };

    public string RandomName(string classId, Rng rng) => classId + "_" + rng.Next(1000);
    public IReadOnlyList<string> StartingQuirks(string classId, Rng rng, int positives, int negatives) =>
        Enumerable.Range(0, positives).Select(i => "pos_" + rng.Next(5)).Concat(Enumerable.Range(0, negatives).Select(i => "neg_" + rng.Next(5))).Distinct().ToList();
    public string MapDd1Quirk(string dd1QuirkId, string classId = null) => dd1QuirkId == null ? null : "dd2_" + dd1QuirkId;
    public string QuirkFromQuest(bool positive, bool disease, string classId, IReadOnlyCollection<string> held, Rng rng) =>
        Enumerable.Range(0, 40).Select(i => (disease ? "disease_" : positive ? "pos_" : "neg_") + "quest_" + i).First(q => !held.Contains(q));
    public bool IsDisease(string q) => q.StartsWith("disease_");
    public bool IsPositive(string q) => q.StartsWith("pos_");
    public virtual string RandomTrinket(string rarity, Rng rng, string forClass = null) => rarity + "_trinket_" + rng.Next(3);
    public virtual int TrinketPrice(string trinketId) => 1000;
    public string TrinketRarity(string trinketId) => trinketId.Contains("_trinket_") ? trinketId.Substring(0, trinketId.IndexOf("_trinket_")) : "common";
}

public class HamletTests
{
    private readonly ITestOutputHelper _out;
    public HamletTests(ITestOutputHelper output) => _out = output;

    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Install);
    private static readonly Buildings B = Buildings.Load(Install);
    private static readonly FakeCatalog Catalog = new();

    private static Hamlet NewHamlet(int seed = 1)
    {
        var estate = Hamlet.NewEstate(seed, Dd1, B, Catalog);
        return new Hamlet(estate, Dd1, B, Catalog);
    }

    [Fact]
    public void LoadsDd1BuildingsAndTrees()
    {
        Assert.Equal(6, B.Activities.Count); // abbey x3 + tavern x3
        Assert.Contains(B.Activities, a => a.Key == "abbey.prayer");
        Assert.Contains(B.Activities, a => a.Key == "tavern.bar");
        Assert.True(B.Trees.Trees.ContainsKey("stage_coach.rostersize"));
        Assert.True(B.Trees.Trees.Count >= 20);
    }

    [Fact]
    public void BuildingUpgradesStandInDd1sOrder()
    {
        Assert.Equal(new[] { "blacksmith.weapon", "blacksmith.armour", "blacksmith.cost" }, B.Trees.Of(Buildings.Blacksmith));
        Assert.Equal(new[] { "stage_coach.numrecruits", "stage_coach.rostersize", "stage_coach.upgraded_recruits" }, B.Trees.Of(Buildings.StageCoach));
        Assert.Empty(B.Trees.Of(Buildings.Graveyard));
    }

    [Fact]
    public void FromBeyondOffersThreeFallenHeroesAndOnlyOneReturns()
    {
        var h = NewHamlet(41);
        Assert.NotNull(Dd1.TownEvents.Get("dead_recruit"));                    // DD1 "From Beyond" is rolled now
        for (int i = 0; i < 4; i++)
            h.Estate.Graveyard.Add(new HeroRecord { Id = "dead" + i, Name = "Dead " + i, ClassId = "highwayman", IsDead = true, CauseOfDeath = "a blade" });
        int before = h.Estate.Recruits.Count;
        h.Estate.TownEventId = "dead_recruit";
        h.StartTownEvent(new Rng(1));
        var fallen = h.Estate.Recruits.Where(r => r.FromGraveyard).ToList();
        Assert.Equal(3, fallen.Count);                                          // number_data 3
        Assert.Equal(before + 3, h.Estate.Recruits.Count);

        Assert.True(h.Recruit(fallen[0].Id));
        var back = h.Estate.Hero(fallen[0].Id);
        Assert.NotNull(back);
        Assert.False(back.IsDead);
        Assert.DoesNotContain(back, h.Estate.Graveyard);
        Assert.DoesNotContain(h.Estate.Recruits, r => r.FromGraveyard);        // only ONE returns
        Assert.Equal(3, h.Estate.Graveyard.Count);                              // the others stay dead
    }

    [Fact]
    public void ANewEstateOpensWithDd1sHeroesAndWallet()
    {
        var h = NewHamlet(7);
        // scripts/starting_save/persist.roster.json: Reynauld and Dismas, stress 10 (of 100) = 1 pip.
        Assert.Equal(new[] { "Reynauld", "Dismas" }, h.Estate.Roster.Select(r => r.Name));
        var reynauld = h.Estate.Roster[0];
        Assert.Equal("man_at_arms", reynauld.ClassId);                 // the Crusader's DD2 stand-in
        Assert.Equal("highwayman", h.Estate.Roster[1].ClassId);
        Assert.Equal(1, reynauld.Stress);
        Assert.Equal(new[] { "dd2_warrior_of_light", "dd2_kleptomaniac", "dd2_god_fearing" }, reynauld.Quirks);
        Assert.Equal(new[] { "dd2_hard_noggin", "dd2_known_cheat", "dd2_quick_reflexes" }, h.Estate.Roster[1].Quirks);
        // persist.estate.json wallet: 10 busts, 10 portraits, 10 deeds, 20 crests, no gold (the opening raid pays 5000).
        Assert.Equal(10, h.Estate.Get("bust"));
        Assert.Equal(20, h.Estate.Get("crest"));
        Assert.Equal(0, h.Estate.Get(Currency.Gold));
        // The Ruins tutorial waits on the board (plot_tutorial_crypts, Ruins level 0) on DD1's own map.
        var tutorial = Assert.Single(h.Estate.Quests, q => q.PlotId == "plot_tutorial_crypts");
        Assert.Equal(("dd2_city", "explore", "tutorial_crypts"), (tutorial.Dungeon, tutorial.Type, tutorial.MapName));
        Assert.DoesNotContain("plot_tutorial_crypts", h.Estate.CompletedPlotQuests);
        // The first coach: stage_coach.building.json first_hero_classes.
        Assert.Equal(new[] { "plague_doctor", "vestal" }, h.Estate.Recruits.Take(2).Select(r => r.ClassId));

        // Then the opening raid on the road (persist.raid.json): Reynauld in front, Dismas behind, 2 provisions.
        Assert.True(h.Estate.OpeningRaidPending);
        var opening = h.OpeningRaid().Value;
        Assert.Equal(("dd2_forest", "tutorial_final_room"), (opening.Quest.Dungeon, opening.Quest.GoalId));
        Assert.Equal(new[] { "Reynauld", "Dismas" }, opening.Party.Select(p => p.Name));
        Assert.Equal(2, opening.Pack.Count(Supply.Food));
        // With DD2's region closed the road runs through DD1's Weald, as it did.
        h.Estate.Toggles["zone.dd2_forest"] = false;
        Assert.Equal("weald", h.OpeningRaid().Value.Quest.Dungeon);
        h.Estate.OpeningRaidPending = false;
        Assert.Null(h.OpeningRaid());
    }

    [Fact]
    public void TheCrowsEventPutsItsQuestOnTheBoard()
    {
        var h = NewHamlet(9);
        Assert.NotNull(Dd1.TownEvents.Get("plot_quest_crow_trinket"));
        Assert.NotNull(Dd1.TownEvents.Get("plot_quest_town_invasion_0"));     // BrigandIncursionTests
        h.Estate.TownEventId = "plot_quest_crow_trinket";
        h.StartTownEvent(new Rng(2));
        var crow = Assert.Single(h.Estate.Quests, q => q.PlotId == "plot_crow_trinket");
        Assert.Equal(("dd2_forest", "kill_boss", 5, "crow_map1", "crow_C"), (crow.Dungeon, crow.Type, crow.Difficulty, crow.MapName, crow.BossId));
        Assert.False(crow.CanRetreat);
        Assert.StartsWith("crow_trinket_", Assert.Single(crow.Rewards, r => r.Type == "trinket").Id);   // one of the crow's, and the letter says which
        h.StartTownEvent(new Rng(3));
        Assert.Single(h.Estate.Quests, q => q.PlotId == "plot_crow_trinket");   // once on the board
    }

    [Fact]
    public void TheWagonOffersRaritiesWithDd1sWeights()
    {
        var h = NewHamlet();
        var table = h.Buildings.WagonRarities();
        // nomad_wagon.building.json rarity_generation_table
        Assert.Equal(new[] { ("very_common", 6f), ("common", 5f), ("uncommon", 4f), ("rare", 2f), ("very_rare", 1f) }, table);
        var rng = new Rng(3);
        var counts = Enumerable.Range(0, 18000).Select(_ => Hamlet.WagonRarity(table, rng)).GroupBy(r => r).ToDictionary(g => g.Key, g => g.Count());
        Assert.InRange(counts["very_rare"], 800, 1200);    // 1 in 18 (the old list gave 1 in 7: ~2570)
        Assert.InRange(counts["very_common"], 5600, 6400);
        Assert.Equal(2, h.Buildings.WagonStock(h.Estate));  // number_of_trinkets_upgrades base
    }

    [Fact]
    public void AtMostThreeLockedPositiveQuirks()
    {
        var h = NewHamlet();
        var hero = h.Estate.Roster[0];
        hero.Quirks.AddRange(new[] { "pos_a", "pos_b", "pos_c", "pos_d" });
        hero.LockedQuirks.AddRange(new[] { "pos_a", "pos_b", "pos_c" });
        Assert.Equal(3, h.Dd1.QuirkLimits.MaxLockedPositive);                 // DD1 quirks_max_locked_positive
        Assert.NotNull(h.WhyCantLock(hero, "pos_d"));
        Assert.False(h.StartTreatment(hero.Id, "pos_d"));                     // the Sanitarium refuses a fourth
        hero.LockedQuirks.Remove("pos_c");
        Assert.Null(h.WhyCantLock(hero, "pos_d"));
    }

    [Fact]
    public void TrinketsSellForFifteenPercentAndCanAllBeUnequipped()
    {
        var h = NewHamlet();
        h.Estate.Trinkets.Add("t1");
        int gold = h.Estate.Get(Currency.Gold);
        Assert.Equal(150, h.TrinketSellValue("t1"));          // DD1: price 1000 less the wagon's 85% sell discount
        Assert.True(h.SellTrinket("t1"));
        Assert.Equal(gold + 150, h.Estate.Get(Currency.Gold));
        Assert.False(h.SellTrinket("t1"));

        h.Estate.Roster[0].Trinkets.Add("a");
        h.Estate.Roster[1].Trinkets.Add("b");
        Assert.Equal(2, h.UnequipAllTrinkets());
        Assert.Contains("a", h.Estate.Trinkets);
        Assert.Empty(h.Estate.Roster[0].Trinkets);
    }

    [Fact]
    public void NewEstateHasDd1sHeroesRecruitsAndQuests()
    {
        var h = NewHamlet();
        Assert.Equal(2, h.Estate.Roster.Count);              // DD1's opening: Reynauld and Dismas
        Assert.Equal(2, h.Estate.Recruits.Count);           // DD1: 2 recruits before upgrades
        Assert.Equal(9, B.RosterSize(h.Estate));            // DD1: roster of 9 before upgrades
        Assert.Equal(2, h.Estate.WagonStock.Count);
        Assert.NotEmpty(h.Estate.Quests);
        Assert.All(h.Estate.Roster, hero => Assert.NotEmpty(hero.Quirks));
        // DD1's starting save has no gold and 20 crests (the opening raid and the Ruins tutorial pay later).
        Assert.Equal(0, h.Estate.Get(Currency.Gold));
        Assert.Equal(20, h.Estate.Get(Currency.Crest));
    }

    [Fact]
    public void AbbeyAndTavernOpenAfterTwoQuests()
    {
        var h = NewHamlet();
        Assert.False(B.IsOpen(Buildings.Abbey, h.Estate));  // QuestsCompleted starts at 1
        h.Estate.QuestsCompleted = 2;
        Assert.True(B.IsOpen(Buildings.Abbey, h.Estate));
        Assert.True(B.IsOpen(Buildings.Tavern, h.Estate));
        Assert.False(B.IsOpen(Buildings.Sanitarium, h.Estate));
    }

    [Fact]
    public void PrayerCostsGoldUsesSlotsAndRelievesStress()
    {
        var h = NewHamlet();
        h.Estate.QuestsCompleted = 5;
        h.Estate.Add(Currency.Gold, 10000);
        var prayer = B.Activity("abbey.prayer");
        Assert.Equal(1250, prayer.Cost(h.Estate).Amount);
        Assert.Equal(1, prayer.Slots(h.Estate));
        Assert.Equal((55, 55), prayer.StressHeal(h.Estate));

        var a = h.Estate.Roster[0];
        var b = h.Estate.Roster[1];
        a.Stress = 8;
        int gold = h.Estate.Get(Currency.Gold);
        Assert.True(h.StartActivity(a.Id, "abbey.prayer"));
        Assert.Equal(gold - 1250, h.Estate.Get(Currency.Gold));
        Assert.False(h.StartActivity(b.Id, "abbey.prayer"));       // one slot
        Assert.Equal("No free slot.", h.WhyCantDo(b, prayer));
        Assert.False(a.IsAvailable);

        var log = h.EndWeek();
        foreach (var l in log) _out.WriteLine(l);
        Assert.InRange(a.Stress, 2, 3);                              // 55 DD1 = 5.5 DD2 points
        Assert.Equal(1, h.Estate.Week);
    }

    [Fact]
    public void UpgradesRaiseTiers()
    {
        var h = NewHamlet();
        h.Estate.QuestsCompleted = 5;
        h.Estate.Add(Currency.Bust, 100);
        h.Estate.Add(Currency.Portrait, 100);
        h.Estate.Add(Currency.Deed, 100);
        h.Estate.Add(Currency.Crest, 100);
        h.Estate.Add(Currency.Gold, 100000);

        Assert.Equal(9, B.RosterSize(h.Estate));
        Assert.False(h.BuyUpgrade("stage_coach.rostersize", "b"));  // needs "a" first
        Assert.True(h.BuyUpgrade("stage_coach.rostersize", "a"));
        Assert.Equal(12, B.RosterSize(h.Estate));

        Assert.True(h.BuyUpgrade("abbey.prayer", "a"));
        Assert.Equal((69, 69), B.Activity("abbey.prayer").StressHeal(h.Estate));
    }

    [Fact]
    public void ABuildingThatIsNotOpenYetSellsNothing()
    {
        var h = NewHamlet();
        foreach (string heirloom in new[] { Currency.Bust, Currency.Portrait, Currency.Deed, Currency.Crest }) h.Estate.Add(heirloom, 100);
        Assert.Equal(2, B.QuestsToOpen(Buildings.Abbey));
        Assert.Equal(3, B.QuestsToOpen(Buildings.Guild));
        Assert.Equal(3, B.QuestsToOpen(Buildings.Academy));   // next door to the Guild, and open with it
        Assert.Equal(0, B.QuestsToOpen(Buildings.StageCoach));

        h.Estate.QuestsCompleted = 1;
        int crests = h.Estate.Get(Currency.Crest);
        Assert.False(B.IsOpen(Buildings.Abbey, h.Estate));
        Assert.False(h.BuyUpgrade("abbey.prayer", "a"));
        Assert.Equal(crests, h.Estate.Get(Currency.Crest));
        Assert.Empty(h.Estate.Upgrades);

        h.Estate.QuestsCompleted = 3;
        Assert.True(B.IsOpen(Buildings.Academy, h.Estate));
        Assert.True(h.BuyUpgrade("abbey.prayer", "a"));
    }

    [Fact]
    public void ALevelNamesWhatHasToBeBuiltBeforeIt()
    {
        var h = NewHamlet();
        List<string> Missing(string tree, string code) => B.Trees.Missing(h.Estate, B.Trees.Find(tree, code)).Select(l => l.Key).ToList();
        Assert.Empty(Missing("stage_coach.rostersize", "a"));
        Assert.Equal(new[] { "stage_coach.rostersize:a" }, Missing("stage_coach.rostersize", "b"));
        // DD1 holds Experienced Recruits back until the Guild and the Blacksmith can teach and arm them.
        Assert.Equal(new[] { "guild.skill_levels:b", "blacksmith.weapon:b", "blacksmith.armour:b" }, Missing("stage_coach.upgraded_recruits", "a"));
        h.Estate.Upgrades.UnionWith(new[] { "guild.skill_levels:b", "blacksmith.weapon:b", "blacksmith.armour:b" });
        Assert.Empty(Missing("stage_coach.upgraded_recruits", "a"));
    }

    [Fact]
    public void TheWeeksLogSpeaksInDd1sPointsAndPlaces()
    {
        var h = NewHamlet(3);
        h.Estate.QuestsCompleted = 5;
        h.Estate.Add(Currency.Gold, 10000);
        var hero = h.Estate.Roster[1];
        hero.Stress = ResolveStress.Units(120);
        Assert.True(h.StartActivity(hero.Id, "tavern.bar"));
        string line = Assert.Single(h.EndWeek(), l => l.Contains("spent the week"));
        Assert.Equal($"{hero.Name} spent the week in the Bar: stress 120 → {ResolveStress.Dd1(hero.Stress):0}.", line);
    }

    [Fact]
    public void SideEffectsHappenAtRoughlyDd1Rates()
    {
        int weeks = 0, effects = 0;
        for (int seed = 0; seed < 400; seed++)
        {
            var h = NewHamlet(seed);
            h.Estate.QuestsCompleted = 5;
            h.Estate.Add(Currency.Gold, 10000);
            var hero = h.Estate.Roster[1]; // Dismas can visit the bar; Reynauld's God Fearing forbids it.
            Assert.True(h.StartActivity(hero.Id, "tavern.bar"));
            var log = h.EndWeek();
            weeks++;
            if (log.Count(line => !line.Contains("rested in the Hamlet")) > 1) effects++;
        }
        double rate = effects / (double)weeks;
        _out.WriteLine($"bar side-effect rate: {rate:P1}");
        Assert.InRange(rate, 0.2, 0.55);   // DD1 tavern side-effect chance is ~0.375
    }

    [Fact]
    public void SanitariumCuresANegativeQuirk()
    {
        var h = NewHamlet();
        h.Estate.QuestsCompleted = 5;
        h.Estate.Add(Currency.Gold, 50000);
        var hero = h.Estate.Roster[0];
        hero.Quirks.Add("neg_test");
        Assert.True(h.StartTreatment(hero.Id, "neg_test"));
        h.EndWeek();
        Assert.DoesNotContain("neg_test", hero.Quirks);
        Assert.True(hero.IsAvailable);
    }

    [Fact]
    public void RecruitAndDismiss()
    {
        var h = NewHamlet();
        var recruit = h.Estate.Recruits[0];
        Assert.True(h.Recruit(recruit.Id));
        Assert.Equal(3, h.Estate.Roster.Count);
        Assert.True(h.Dismiss(recruit.Id));
        Assert.Equal(2, h.Estate.Roster.Count);
    }

    [Fact]
    public void BusyMissingAndLastHeroesCannotBeDismissed()
    {
        var h = NewHamlet();
        var (a, b) = (h.Estate.Roster[0], h.Estate.Roster[1]);
        Assert.True(h.DismissLeavesTooFew(a));                      // DD1 warns: fewer than four would be left

        a.Activity = "tavern.bar";
        Assert.NotNull(h.WhyCantDismiss(a));
        Assert.False(h.Dismiss(a.Id));                              // the stay's gold is not lost with the hero
        a.Activity = null;
        a.MissingWeeks = 1;
        Assert.Equal("Missing.", h.WhyCantDismiss(a));
        a.MissingWeeks = 0;

        Assert.True(h.Dismiss(a.Id));
        Assert.Equal("LastHero", h.WhyCantDismiss(b));
        Assert.False(h.Dismiss(b.Id));
        Assert.Same(b, Assert.Single(h.Estate.Roster));
    }

    [Fact]
    public void NoWarningWhileFourHeroesStay()
    {
        var h = NewHamlet();
        for (int i = h.Estate.Roster.Count; i < 5; i++) h.Estate.Roster.Add(new HeroRecord { Id = "extra" + i, ClassId = "crusader" });
        Assert.False(h.DismissLeavesTooFew(h.Estate.Roster[4]));
        h.Estate.Roster[0].MissingWeeks = 2;                        // a missing hero can't embark either
        Assert.True(h.DismissLeavesTooFew(h.Estate.Roster[4]));
    }
    [Fact]
    public void Blacksmith_sells_dd1_weapon_ranks_behind_its_own_upgrades_and_resolve()
    {
        var h = NewHamlet(5);
        var hero = h.Estate.Roster[0];
        hero.ClassId = "highwayman";
        h.Estate.Add(Currency.Gold, 20000);
        var next = h.NextEquipment(hero, Hamlet.Weapon);
        Assert.Equal(750, next.Gold);                                    // DD1 highwayman.weapon level 0
        Assert.NotNull(h.WhyCantUpgradeEquipment(hero, Hamlet.Weapon));  // the Blacksmith isn't open / upgraded yet

        h.Estate.QuestsCompleted = 10;                                   // opens the Blacksmith
        h.Estate.Upgrades.Add("blacksmith.weapon:a");
        hero.ResolveLevel = 0;
        Assert.Equal("Needs resolve 1", h.WhyCantUpgradeEquipment(hero, Hamlet.Weapon));
        hero.ResolveLevel = 1;
        int gold = h.Estate.Get(Currency.Gold);
        Assert.True(h.UpgradeEquipment(hero.Id, Hamlet.Weapon));
        Assert.Equal(1, hero.WeaponRank);
        Assert.Equal(gold - 750, h.Estate.Get(Currency.Gold));
        Assert.Equal("Needs a Blacksmith upgrade", h.WhyCantUpgradeEquipment(hero, Hamlet.Weapon));

        // Classes DD1 never had use a stand-in's costs.
        hero.ClassId = "runaway";
        Assert.NotNull(h.NextEquipment(hero, Hamlet.Armour));
    }
    [Fact]
    public void Survivalist_teaches_unknown_class_skills_for_gold()
    {
        var camping = DarkestDungeon3.Core.Expedition.CampingSkills.Load(Install);
        var estate = Hamlet.NewEstate(9, Dd1, B, Catalog, camping);
        var h = new Hamlet(estate, Dd1, B, Catalog, camping);
        var hero = estate.Roster[0];
        hero.ClassId = "highwayman";
        hero.CampingSkills = camping.Starting("highwayman", new Rng(2));
        string unknown = camping.ForClass("highwayman").First(id => !hero.CampingSkills.Contains(id));
        estate.QuestsCompleted = 10;
        estate.Add(Currency.Gold, 5000);
        int cost = h.CampSkillCost(camping.Get(unknown));
        Assert.True(cost > 0);
        Assert.Null(h.WhyCantLearnCampSkill(hero, unknown));
        Assert.True(h.LearnCampSkill(hero.Id, unknown));
        Assert.Contains(unknown, hero.CampingSkills);
        Assert.Equal("Known", h.WhyCantLearnCampSkill(hero, unknown));

        // DD1's camping buffs read as words; damage low/high pairs merge.
        var damageSkill = camping.ForClass("highwayman").Select(camping.Get)
            .First(sk => sk.Effects.Any(e => e.Type == "buff" && e.SubType != null && e.SubType.Contains("DMGLow")));
        var finesse = camping.DescribeAll(damageSkill);
        Assert.Contains(finesse, l => l.StartsWith("Self Only: ") && l.Contains("DMG"));
        Assert.Equal(finesse.Count, finesse.Distinct().Count());
        Assert.Contains("One Companion: -15 Stress", camping.DescribeAll(camping.Get("encourage")));
    }
    [Fact]
    public void Guild_prices_dd2_skills_like_their_dd1_trees()
    {
        var h = NewHamlet(11);
        var hero = h.Estate.Roster[0];
        hero.ClassId = "highwayman";
        Assert.NotNull(Dd1.HeroUpgrades.SkillTree("highwayman", "hwm_wicked_slice"));
        Assert.NotNull(Dd1.HeroUpgrades.SkillTree("highwayman", "hwm_duelists_advance"));   // DD1: duelist_advance
        Assert.NotNull(Dd1.HeroUpgrades.SkillTree("highwayman", "hwm_grapeshot_blast"));    // DD1: grape_shot_blast
        Assert.Null(Dd1.HeroUpgrades.SkillTree("highwayman", "hwm_highway_robbery"));       // DD2 only
        Assert.Equal(1000, h.SkillCost(hero, "hwm_open_vein", known: false));
        Assert.Equal(1000, h.SkillCost(hero, "hwm_highway_robbery", known: false));

        h.Estate.QuestsCompleted = 10;
        h.Estate.Add(Currency.Gold, 20000);
        Assert.True(h.TrainSkill(hero.Id, "hwm_highway_robbery", known: false));
        Assert.Contains("hwm_highway_robbery", hero.LearnedSkills);

        // DD1's tree: 250, 750, 1250 and 2500 gold, each behind the Guild's next upgrade and a resolve of 1, 2, 3 and 5.
        foreach (string skill in new[] { "hwm_wicked_slice", "hwm_highway_robbery" })
        {
            hero.ResolveLevel = 0;
            h.Estate.Upgrades.RemoveWhere(u => u.StartsWith("guild."));
            foreach (var (level, gold, resolve) in new[] { (2, 250, 1), (3, 750, 2), (4, 1250, 3), (5, 2500, 5) })
            {
                Assert.Equal($"Needs Instructor Mastery {level - 1}", h.WhyCantTrainSkill(hero, skill, known: true));
                h.Estate.Upgrades.Add("guild.skill_levels:" + "abcd"[level - 2]);
                Assert.Equal($"Needs resolve {resolve}", h.WhyCantTrainSkill(hero, skill, known: true));
                hero.ResolveLevel = resolve;
                int purse = h.Estate.Get(Currency.Gold);
                Assert.True(h.TrainSkill(hero.Id, skill, known: true));
                Assert.Equal(purse - gold, h.Estate.Get(Currency.Gold));
                Assert.Equal(level, SkillLevels.Of(hero, skill, known: true));
                Assert.Equal(level >= SkillLevels.Mastered, hero.MasteredSkills.Contains(skill));
            }
            Assert.Equal("Nothing left to teach", h.WhyCantTrainSkill(hero, skill, known: true));
            Assert.False(h.TrainSkill(hero.Id, skill, known: true));
        }
        Assert.Single(hero.MasteredSkills, "hwm_wicked_slice");
    }
    [Fact]
    public void A_skill_mastered_in_an_older_save_has_the_third_level()
    {
        var h = NewHamlet(12);
        var hero = h.Estate.Roster[0];
        hero.ClassId = "highwayman";
        Assert.Equal(0, SkillLevels.Of(hero, "hwm_open_vein", known: false));
        Assert.Equal(1, SkillLevels.Of(hero, "hwm_open_vein", known: true));
        hero.MasteredSkills.Add("hwm_open_vein");
        Assert.Equal(3, SkillLevels.Of(hero, "hwm_open_vein", known: true));
        Assert.Equal(1250, h.SkillCost(hero, "hwm_open_vein", known: true));
    }
    [Fact]
    public void Town_events_happen_and_change_the_week()
    {
        Assert.True(Dd1.TownEvents.Events.Count > 30);
        var h = NewHamlet(21);
        h.Estate.Week = 20;
        int events = 0;
        for (int week = 0; week < 40; week++)
        {
            h.EndWeek();
            if (h.Estate.TownEventId != null) events++;
        }
        Assert.InRange(events, 10, 40);                 // DD1: at least every fourth visit

        // A free Abbey week: meditation costs nothing.
        h.Estate.TownEventId = "free_abbey";
        var meditation = B.Activities.First(a => a.Id == "meditation");
        Assert.Equal(0, h.ActivityCost(meditation).Amount);
        var (low, high) = h.StressRelief(meditation);
        h.Estate.TownEventId = "in_activity_buff_stress_heal_buff";         // "A Ray of Sunlight": a third more restful
        Assert.Equal(((int)System.Math.Round(low * 1.33), (int)System.Math.Round(high * 1.33)), h.StressRelief(meditation));
        h.Estate.TownEventId = "lock_meditation_discount_abbey";
        Assert.True(h.Locked(meditation));
        // The resolve limit lifted for the week.
        h.Estate.TownEventId = "remove_quest_hero_level_restriction";
        Assert.True(h.AnyResolveCanEmbark);
        var veteran = h.Estate.Roster[0];
        veteran.ResolveLevel = 6;
        Assert.True(Homecoming.WillEmbark(veteran, new QuestOffer { Difficulty = 1 }, h.AnyResolveCanEmbark));
    }
    [Fact]
    public void Homecoming_sells_gems_keeps_trinkets_and_reports_the_heroes()
    {
        var items = DarkestDungeon3.Core.Expedition.ItemCatalog.Load(Install);
        var h = NewHamlet(31);
        var hero = h.Estate.Roster[0];
        var exp = new DarkestDungeon3.Core.Expedition.ExpeditionState
        {
            Quest = new QuestOffer { Id = "q", Dungeon = "crypts", Type = "explore", Length = 1, Difficulty = 1 },
            Party = { hero.Id },
            QuestComplete = true,
        };
        exp.Pack.Add("gold", 500);
        exp.Pack.Add("citrine", 2);
        exp.Pack.Add("trinket:common", 1);
        int gold = h.Estate.Get(Currency.Gold), trinkets = h.Estate.Trinkets.Count;
        var report = Homecoming.Report(h.Estate, Dd1, exp, new[] { new HeroOutcome { HeroId = hero.Id, Stress = 3 } }, items, _ => "sun_ring");
        Assert.Equal("complete", report.Result);
        Assert.True(report.GemGold > 0);
        Assert.Equal(gold + 500 + report.GemGold, h.Estate.Get(Currency.Gold));
        Assert.Equal(trinkets + 1, h.Estate.Trinkets.Count);
        var r = Assert.Single(report.Heroes);
        Assert.Equal(2, r.XpGained);
        Assert.Equal(3, r.Stress);
    }

    [Fact]
    public void AbandoningAQuestCostsTheStressOfDefeat()
    {
        var h = NewHamlet(32);
        var hero = h.Estate.Roster[0];
        var exp = new DarkestDungeon3.Core.Expedition.ExpeditionState
        {
            Quest = new QuestOffer { Id = "q", Dungeon = "crypts", Type = "explore", Length = 1, Difficulty = 1 },
            Party = { hero.Id },
            Retreated = true,
        };
        Assert.Equal(20f, Dd1.AbandonStressDd1);                  // DD1 quest.exit_penalty.json fail_penalty
        var report = Homecoming.Report(h.Estate, Dd1, exp, new[] { new HeroOutcome { HeroId = hero.Id, Stress = 3 } });
        Assert.Equal(5, Assert.Single(report.Heroes).Stress);     // 3 + 20/10
        Assert.Equal(5, hero.Stress);
        var exp2 = new DarkestDungeon3.Core.Expedition.ExpeditionState { Quest = exp.Quest, Party = { hero.Id }, Retreated = true };
        Homecoming.Report(h.Estate, Dd1, exp2, new[] { new HeroOutcome { HeroId = hero.Id, Stress = 9 } });
        Assert.Equal(10, hero.Stress);                            // capped at DD2's 10
    }
}
