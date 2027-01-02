using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dd2Data;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>DD1's quirks that DD2 has no counterpart for, where DD1's rules decide what they do.</summary>
public class CampaignQuirksTests
{
    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Install);
    private static readonly Dd1Lore Lore = Dd1Lore.Load(Install);
    private static readonly Buildings B = Buildings.Load(Install);
    private static readonly CrawlContent Content = CrawlContent.Load(Install);
    private static readonly CampaignQuirks Quirks = Load();

    private static CampaignQuirks Load()
    {
        var dd2 = Dd2Tables.Load(Path.Combine(Dd2TestInstall.StreamingAssets(), "Excel"));
        var minded = B.Activities.SelectMany(a => a.ForbiddenQuirks).ToList();
        QuirkCompatibility.AllowCampaignEffects(dd2, minded);
        return Dd1.Quirks = CampaignQuirks.Of(Lore, Dd1.Buffs, dd2.Quirks, minded);
    }

    [Fact]
    public void Dd1sQuirksOfTheHamletTheCuriosAndTheMindKeepTheirNames()
    {
        foreach (string id in new[] { "god_fearing", "known_cheat", "alcoholism", "gambler", "bad_gambler", "kleptomaniac", "curious", "ruins_explorer",
                     "cove_phobe", "weapons_haggler", "fast_healer", "claustrophobia", "back_tracker", "stress_eater", "corvids_curiosity" })
            Assert.True(Quirks.Has(id), id);
        // DD2 has these itself, or they change a fight's numbers, or they are diseases, or nothing says what they do.
        foreach (string id in new[] { "resolution", "bloodthirsty", "tough", "warrior_of_light", "syphilis", "tapeworm", "fated", "quirk_tough_pos", null })
            Assert.False(Quirks.Has(id), id);
        Assert.InRange(Quirks.Ids.Count(), 50, 70);
        Assert.Equal("God Fearing", Quirks.Name("god_fearing"));
        Assert.Null(Quirks.Name("resolution"));
    }

    [Fact]
    public void EveryOneOfThemTellsWhatItDoes()
    {
        foreach (string id in Quirks.Ids)
        {
            var words = Quirks.Words(id);
            bool onlyTheHamlet = B.Activities.Any(a => a.ForbiddenQuirks.Contains(id));
            Assert.True(words.Effects != null || onlyTheHamlet, id + " says nothing of what it does");
            Assert.False(words.Effects?.Contains("no effect here") == true, id + ": " + words.Effects);
        }
        Assert.Equal("+10% Scouting Chance (in the Ruins and the Sprawl)", Quirks.Words("ruins_explorer").Effects);
        Assert.Equal("35% chance to lay hands on chests and other treasure unasked\nKeeps what they find that way", Quirks.Words("kleptomaniac").Effects);
        Assert.Equal("-20% Weapon Upgrade Cost", Quirks.Words("weapons_haggler").Effects);
        Assert.Equal("Increased chance of losing money while Gambling.", Quirks.Words("bad_gambler").Effects);
        Assert.Equal("In town, will only Pray for stress relief.", Quirks.Words("god_fearing").Story);
        Assert.Equal(new[] { "35% chance to lay hands on instruments of torture unasked" }, Quirks.Compelled("quirk_bloodthirsty_neg"));
        Assert.Empty(Quirks.Compelled("kleptomaniac"));   // its own words say so already
    }

    [Fact]
    public void TheyComeUpAsOftenAsInDd1AndNeverAgainstEachOther()
    {
        var rng = new Rng(5);
        foreach (bool positive in new[] { true, false })
        {
            var drawn = Enumerable.Range(0, 2000).Select(_ => Quirks.Draw(positive, new string[0], rng)).ToList();
            var all = Lore.Quirks.Values.Where(q => q.Positive == positive && !q.Disease && !q.OnlyGiven).ToList();
            float share = all.Count(q => Quirks.Has(q.Id)) / (float)all.Count;
            Assert.InRange(drawn.Count(q => q != null) / 2000f, share - .05f, share + .05f);
            Assert.All(drawn.Where(q => q != null), q => Assert.Equal(positive, Quirks.Get(q).Positive));
            Assert.DoesNotContain("corvids_curiosity", drawn);   // only the Shrieker leaves that one
        }
        var fearful = Enumerable.Range(0, 2000).Select(_ => Quirks.Draw(true, new[] { "ruins_phobe", "ruins_scrounger" }, rng)).ToList();
        Assert.DoesNotContain("ruins_scrounger", fearful);
        foreach (string foe in Lore.QuirkFoes.Where(f => f.Value.Contains("ruins_phobe")).Select(f => f.Key)) Assert.DoesNotContain(foe, fearful);
        Assert.Null(CampaignQuirks.None.Draw(true, new string[0], rng));
    }

    // ---- who cannot resist a curio ----

    private static Urge Feels(string hero, string tag, float chance = 1f, bool affliction = false, string id = "x") =>
        new() { HeroId = hero, Id = id, Tag = tag, Chance = chance, Affliction = affliction };

    private static readonly string[] Chest = { "All", "Treasure" };

    [Fact]
    public void AnAfflictedHeroGivesInBeforeAnybodyElse()
    {
        var party = new[] { new[] { Feels("a", "Treasure") }, new[] { Feels("b", "All", affliction: true) }, new[] { Feels("c", "Treasure") } };
        for (int seed = 0; seed < 30; seed++) Assert.Equal("b", Compulsion.Decide(party, Chest, new Rng(seed)).HeroId);
        // Without one of those chance decides among the rest.
        var plain = new[] { party[0], party[2] };
        Assert.Equal(new[] { "a", "c" }, Enumerable.Range(0, 60).Select(s => Compulsion.Decide(plain, Chest, new Rng(s)).HeroId).Distinct().OrderBy(h => h));
    }

    [Fact]
    public void WhoeverFightsDownAnAfflictionIsNotAskedAboutTheirQuirks()
    {
        var torn = new[] { new[] { Feels("a", "Treasure"), Feels("a", "All", chance: 0f, affliction: true) } };
        Assert.Null(Compulsion.Decide(torn, Chest, new Rng(1)));
        // An affliction that has no eyes for this leaves the quirks their turn, and the first of them that wins is the one.
        var other = new[] { new[] { Feels("a", "Worship", affliction: true), Feels("a", "Body"), Feels("a", "Treasure", 0f), Feels("a", "All", id: "curious") } };
        Assert.Equal("curious", Compulsion.Decide(other, Chest, new Rng(1)).Id);
        Assert.Null(Compulsion.Decide(other, new[] { "Fountain" }, new Rng(1)));
    }

    private static (Crawl Crawl, ExpeditionState State, FakeParty Party) AtACurio(string curio = "heirloom_chest", bool goal = false)
    {
        var map = new DungeonMap { EntranceRoomId = 0 };
        map.Rooms.Add(new Room { Id = 0, Content = RoomContent.Entrance, Visited = true, Scouted = true });
        map.Rooms.Add(new Room { Id = 1, Content = RoomContent.Curio, CurioId = curio, IsQuestGoal = goal });
        map.Corridors.Add(new Corridor { Id = 0, RoomA = 0, RoomB = 1, Tiles = Enumerable.Range(0, 4).Select(i => new HallTile { Index = i }).ToList() });
        map.Corridors[0].Tiles[2].Content = HallContent.Curio;
        map.Corridors[0].Tiles[2].ContentId = curio;
        var state = new ExpeditionState { Quest = new QuestOffer { Dungeon = "crypts", Type = "explore", Length = 1, Difficulty = 1 }, Map = map, Seed = 9, Party = { "a", "b" } };
        var party = new FakeParty("a", "b");
        return (new Crawl(state, CrawlRules.FromDd1(Dd1.Rules), party, Content), state, party);
    }

    private static List<CrawlEvent> Walk(Crawl crawl, int steps)
    {
        var events = new List<CrawlEvent>();
        if (crawl.State.InRoom) events.AddRange(crawl.Travel(1));
        for (; steps > 0; steps--) events.AddRange(crawl.Step(true));
        return events;
    }

    private static void ToTheRoom(Crawl crawl)
    {
        for (int i = 0; i < 3; i++) { Walk(crawl, 1); crawl.HoldBack(); }
        crawl.EnterDoor(1);
        Assert.Equal(1, crawl.State.RoomId);
    }

    [Fact]
    public void AThiefAtAChestKeepsWhatIsInIt()
    {
        var (crawl, state, _) = AtACurio();
        crawl.Urges = h => h == "b" ? new[] { Urge.Of(h, Lore.Quirks["kleptomaniac"]) } : new Urge[0];
        CrawlEvent asked = null;
        // Every time they pass it, until the day it happens.
        Walk(crawl, 0);
        for (int i = 0; i < 200 && asked == null; i++)
            asked = crawl.Step(forward: state.TileIndex < 2).FirstOrDefault(e => e.Type == CrawlEventType.Compelled);
        Assert.NotNull(asked);
        Assert.Equal("b", asked.HeroId);
        Assert.Equal("kleptomaniac", crawl.Drawn.Id);
        int at = state.TileIndex;
        Assert.False(crawl.CanNavigate);                   // nobody goes on, and nobody else lays hands on it
        crawl.Step(forward: true);
        Assert.Equal(at, state.TileIndex);
        Assert.Null(crawl.InteractCurio("a", null, out _));
        int pack = state.Pack.Items.Count;
        var report = crawl.GiveIn(out var overflow);
        Assert.NotNull(report);
        Assert.Null(crawl.Drawn);
        Assert.Null(crawl.GiveIn(out _));
        Assert.Empty(report.Loot);
        Assert.Empty(overflow);
        Assert.Equal(pack, state.Pack.Items.Count);
        Assert.Equal("kleptomaniac", report.Urge.Id);
        Assert.Null(crawl.CurioHere);                      // it is done with, for everybody
        state.PendingCurio = null;
        Assert.True(crawl.CanNavigate);
    }

    [Fact]
    public void AHungryPartyEatsFirst()
    {
        var (crawl, state, _) = AtACurio();
        crawl.Urges = h => new[] { Feels(h, "Treasure") };
        Walk(crawl, 2);
        Assert.True(crawl.MayGiveIn);
        state.Hungry = true;
        Assert.False(crawl.MayGiveIn);
        Assert.Null(crawl.GiveIn(out _));
        Assert.NotNull(crawl.Drawn);
        state.Hungry = false;
        Assert.NotNull(crawl.GiveIn(out _));
    }

    [Fact]
    public void WhoeverOnlyCannotResistSharesWhatTheyFind()
    {
        var (crawl, state, _) = AtACurio();
        crawl.Urges = h => new[] { Feels(h, "Treasure") };
        var events = Walk(crawl, 4);
        Assert.Contains(events, e => e.Type == CrawlEventType.Compelled && e.TileIndex == 2);
        var (room, _, _) = AtACurio();
        room.Urges = crawl.Urges;
        ToTheRoom(room);
        Assert.NotNull(room.Drawn);
        var found = Enumerable.Range(0, 40).Select(seed =>
        {
            var (again, s, _) = AtACurio();
            s.Seed = seed;
            again.Urges = crawl.Urges;
            ToTheRoom(again);
            return again.GiveIn(out _);
        }).ToList();
        Assert.Contains(found, r => r.Loot.Count > 0);
        Assert.All(found, r => Assert.Empty(r.Kept));
    }

    [Fact]
    public void NobodyTouchesAQuestsGoalUnaskedAndNobodyIsAskedForNothing()
    {
        var (goal, state, _) = AtACurio(goal: true);
        state.Map.Corridors[0].Tiles[2].Content = HallContent.Empty;
        goal.Urges = h => new[] { Feels(h, "All") };
        ToTheRoom(goal);
        Assert.Null(goal.Drawn);

        // A party without such quirks draws the same lots as ever: their road does not change.
        var (plain, one, _) = AtACurio();
        var (asked, two, _) = AtACurio();
        asked.Urges = h => new[] { Feels(h, "Food") };
        Walk(plain, 3);
        Walk(asked, 3);
        Assert.Equal(one.RandomCounter, two.RandomCounter);
    }

    // ---- what a curio's table calls a quirk ----

    [Fact]
    public void ABooksGoodQuirkIsAGoodOne()
    {
        var catalog = new FakeCatalog();
        string Meant(string word, int seed = 1) => CurioResolver.Meant(word, catalog, "leper", new[] { "pos_quest_0" }, new Rng(seed));
        Assert.Equal("pos_quest_1", Meant(CurioResolver.AnyGood));
        Assert.Equal("neg_quest_0", Meant(CurioResolver.AnyBad));
        Assert.Equal("disease_quest_0", Meant(CurioResolver.AnyDisease));
        Assert.Equal("dd2_syphilis", Meant("syphilis"));
        Assert.InRange(Enumerable.Range(0, 1000).Count(s => Meant(CurioResolver.Curse, s) != null), 250, 350);
        // Every word the tables use is one of these, or one of DD1's own ids.
        var named = CurioLibrary.Load(Install, includeDlc: true).Curios.Values.SelectMany(c => c.Outcomes.Concat(c.Items.Select(i => i.Outcome)))
            .Where(o => o?.Type is "Quirk" or "Disease").SelectMany(o => o.Results).Select(r => r.Name).Distinct().ToList();
        Assert.NotEmpty(named);
        foreach (string word in named)
            Assert.True(word is CurioResolver.AnyGood or CurioResolver.AnyBad or CurioResolver.AnyDisease or CurioResolver.Curse || Lore.Quirks.ContainsKey(word), word);
    }

    // ---- the Hamlet ----

    private static Hamlet Town(out HeroRecord hero, params string[] quirks)
    {
        Assert.NotSame(CampaignQuirks.None, Dd1.Quirks);
        var catalog = new FakeCatalog();
        var hamlet = new Hamlet(Hamlet.NewEstate(7, Dd1, B, catalog), Dd1, B, catalog);
        hero = hamlet.Estate.Roster[0];
        hero.Quirks.Clear();
        hero.Quirks.AddRange(quirks);
        return hamlet;
    }

    [Fact]
    public void AHagglerPaysAFifthLessForTheirWeapon()
    {
        var plain = Town(out var one);
        var cheap = Town(out var two, "weapons_haggler");
        int full = plain.EquipmentCost(one, plain.NextEquipment(one, Hamlet.Weapon));
        Assert.Equal((int)System.Math.Round(full * .8), cheap.EquipmentCost(two, cheap.NextEquipment(two, Hamlet.Weapon)));
        Assert.Equal(plain.EquipmentCost(one, plain.NextEquipment(one, Hamlet.Armour)), cheap.EquipmentCost(two, cheap.NextEquipment(two, Hamlet.Armour)));
    }

    [Fact]
    public void GamblersLoseAndWinAsTheyAreMade()
    {
        var town = Town(out var hero);
        var table = B.Activity("tavern.gambling");
        float Weighs(string effect, params string[] quirks)
        {
            hero.Quirks = quirks.ToList();
            return town.Likely(table, table.SideEffects.Cast<Newtonsoft.Json.Linq.JObject>().First(e => (string)e["type"] == effect), hero);
        }
        foreach (string loss in new[] { "remove_currency", "remove_trinket" })
        {
            Assert.Equal(Weighs(loss) + 3f, Weighs(loss, "bad_gambler"), 3);
            Assert.Equal(Weighs(loss), Weighs(loss, "skilled_gambler"), 3);
        }
        foreach (string gain in new[] { "add_currency", "add_trinket" }) Assert.Equal(Weighs(gain) + 3f, Weighs(gain, "skilled_gambler"), 3);
        // Nothing of that in the bar.
        var bar = B.Activity("tavern.bar");
        hero.Quirks = new() { "bad_gambler", "skilled_gambler" };
        Assert.All(bar.SideEffects.Cast<Newtonsoft.Json.Linq.JObject>(), e => Assert.Equal((float)e["chance"], town.Likely(bar, e, hero), 3));
    }

    [Fact]
    public void SomeRestBetterInOnePlaceThanOthers()
    {
        int Relief(string activity, params string[] quirks)
        {
            var town = Town(out var hero, quirks);
            hero.Stress = ResolveStress.Units(150);
            hero.Activity = activity;
            town.EndWeek();
            return (int)System.Math.Round(150 - ResolveStress.Dd1(hero.Stress));
        }
        Assert.InRange(Relief("abbey.meditation", "meditator") / (float)Relief("abbey.meditation"), 1.1f, 1.3f);
        Assert.Equal(Relief("abbey.prayer"), Relief("abbey.prayer", "meditator"));
        Assert.True(Relief("abbey.prayer", "ruminator") < Relief("abbey.prayer"));
    }

    [Fact]
    public void QuirksCountAtTheCamp()
    {
        float Healed(params string[] quirks)
        {
            var quest = new QuestOffer { Dungeon = "crypts", Type = "explore", Length = 1, Difficulty = 1 };
            var state = new ExpeditionState { Quest = quest, Map = MapGenerator.Generate(Dd1.MapGen.Find("crypts", "short", "explore"), 3, Dd1.Props("crypts")), Seed = 3, Party = { "a", "b" } };
            state.CampSkills["a"] = new() { "first_aid" };
            state.Pack.Add(Supply.Firewood, 1);
            state.Pack.Add(Supply.Food, 8);
            var party = new FakeParty("a", "b");
            var crawl = new Crawl(state, CrawlRules.FromDd1(Dd1.Rules), party, Content) { EquipmentBuffs = h => h == "a" ? Quirks.Buffs(quirks) : new Dd1Buff[0] };
            crawl.Begin();
            party.Hp["b"] = .2f;
            crawl.MakeCamp();
            Assert.True(crawl.EatMeal(Meal.None) || crawl.EatMeal(Meal.Full));
            party.Hp["b"] = .2f;
            Assert.True(crawl.UseCampSkill("a", "first_aid", "b"));
            return party.Hp["b"] - .2f;
        }
        Assert.Equal(Healed() * 1.2f, Healed("gift_of_the_healer"), 3);
        Assert.Equal(Healed() * 1.3f, Healed("gift_of_the_healer", "fast_healer"), 3);
    }
}
