using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dd2Data;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class AfterQuestTests
{
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Dd1TestInstall.Find());
    private static readonly FakeCatalog Catalog = new();
    private static AfterQuest Rules => Dd1.AfterQuest;

    private static HeroRecord Hero(params string[] quirks) =>
        new() { Id = "h", Name = "Reynauld", ClassId = "vestal", Quirks = quirks.ToList() };

    private static (float Good, float Bad, float Ill) Share(bool won, float stress, int level, float resistance = 0f)
    {
        var rng = new Rng(5);
        int good = 0, bad = 0, ill = 0;
        const int Quests = 6000;
        for (int i = 0; i < Quests; i++)
            foreach (string quirk in Rules.Gains(Hero("pos_x"), new HeroOutcome { Stress = stress, DiseaseResistance = resistance }, won, level, Catalog, rng))
                if (Catalog.IsDisease(quirk)) ill++;
                else if (Catalog.IsPositive(quirk)) good++;
                else bad++;
        return (good / (float)Quests, bad / (float)Quests, ill / (float)Quests);
    }

    [Fact]
    public void Stress_and_defeat_bring_bad_quirks()
    {
        var calm = Share(won: true, stress: 0f, level: 0);
        Assert.InRange(calm.Good, .48f, .52f);
        Assert.InRange(calm.Bad, .28f, .32f);
        Assert.Equal(0f, calm.Ill);
        var strained = Share(won: true, stress: 10f, level: 0);
        Assert.InRange(strained.Good, .38f, .42f);
        Assert.InRange(strained.Bad, .48f, .52f);
        var beaten = Share(won: false, stress: 17f, level: 0);        // no more than at DD1's 100
        Assert.InRange(beaten.Good, .23f, .27f);
        Assert.InRange(beaten.Bad, .68f, .72f);
        var half = Share(won: false, stress: 5f, level: 0);
        Assert.InRange(half.Good, .305f, .345f);
        Assert.InRange(half.Bad, .53f, .57f);
    }

    [Fact]
    public void Seasoned_heroes_fall_ill()
    {
        Assert.Equal(0f, Share(won: true, stress: 0f, level: 1).Ill);
        Assert.InRange(Share(won: true, stress: 0f, level: 2).Ill, .30f, .34f);
        Assert.InRange(Share(won: true, stress: 0f, level: 2, resistance: .5f).Ill, .135f, .175f);
        Assert.InRange(Share(won: true, stress: 0f, level: 6, resistance: 1.2f).Ill, .035f, .065f);
    }

    [Fact]
    public void Turning_back_at_the_door_leaves_no_mark()
    {
        var map = new DungeonMap();
        for (int i = 0; i < 6; i++) map.Rooms.Add(new Room { Id = i, Visited = i == 0 });
        var quest = new ExpeditionState { Map = map };
        var party = new[] { new HeroOutcome { HeroId = "h" } };
        Assert.False(Rules.Counts(quest, won: false, party));
        Assert.True(Rules.Counts(quest, won: true, party));
        map.Rooms[1].Visited = map.Rooms[2].Visited = true;
        Assert.True(Rules.Counts(quest, won: false, party));
        map.Rooms[2].Visited = false;
        quest.BattlesWon = 1;
        Assert.False(Rules.Counts(quest, won: false, party));
        quest.BattlesWon = 2;
        Assert.True(Rules.Counts(quest, won: false, party));
        quest.BattlesWon = 0;
        Assert.True(Rules.Counts(quest, won: false, new[] { new HeroOutcome { Resolve = new ResolveState { TraitId = "fearful" } } }));
        Assert.False(Rules.Counts(quest, won: false, new[] { new HeroOutcome { Resolve = new ResolveState { TraitId = "powerful", Virtuous = true } } }));
    }

    [Fact]
    public void Bad_habits_set_after_two_quests_and_never_more_than_three()
    {
        var hero = Hero("neg_a", "pos_b", "disease_c", "neg_d", "neg_e", "neg_f", "neg_g");
        var rng = new Rng(3);
        Assert.Empty(Rules.Grow(hero, Catalog, 3, rng));
        Assert.All(hero.Quirks, q => Assert.Equal(1, hero.QuirkAges[q]));
        var set = new List<string>();
        for (int i = 0; i < 60; i++) set.AddRange(Rules.Grow(hero, Catalog, 3, rng));
        Assert.Equal(3, set.Distinct().Count());
        Assert.Equal(set, hero.LockedQuirks);
        Assert.All(set, q => Assert.StartsWith("neg_", q));
    }

    [Fact]
    public void One_quest_in_four_sets_a_bad_habit_and_a_new_one_starts_young()
    {
        int set = 0;
        var rng = new Rng(8);
        for (int i = 0; i < 4000; i++)
        {
            var hero = Hero("neg_a");
            Assert.Empty(Rules.Grow(hero, Catalog, 3, rng));
            if (Rules.Grow(hero, Catalog, 3, rng).Count > 0) set++;
        }
        Assert.InRange(set / 4000f, .23f, .27f);
        var other = Hero("neg_a");
        Rules.Grow(other, Catalog, 3, rng);
        other.Quirks = new List<string> { "neg_b" };          // cured at the Sanitarium, then a new one
        Rules.Grow(other, Catalog, 3, rng);
        Assert.Equal(new[] { "neg_b" }, other.QuirkAges.Keys);
        Assert.Equal(1, other.QuirkAges["neg_b"]);
    }

    [Fact]
    public void The_way_home_brings_quirks_within_the_limits()
    {
        int gained = 0, homes = 0;
        for (int seed = 1; seed <= 40; seed++)
        {
            var estate = new Estate { Seed = seed };
            var hero = Hero("neg_1", "neg_2", "neg_3", "neg_4", "neg_5");
            hero.Id = "h" + seed;
            estate.Roster.Add(hero);
            var quest = new QuestOffer { Id = "q", Dungeon = "crypts", Type = "explore", Difficulty = 1, Length = 1 };
            var exp = new ExpeditionState { Quest = quest, QuestComplete = true, Seed = seed };
            var report = Homecoming.Report(estate, Dd1, exp, new[] { new HeroOutcome { HeroId = hero.Id, Stress = 10f } }, catalog: Catalog);
            Assert.True(hero.Quirks.Count(q => q.StartsWith("neg_")) <= 5);
            Assert.Equal(report.Heroes[0].NewQuirks.OrderBy(q => q), hero.Quirks.Where(q => q.Contains("quest")).OrderBy(q => q));
            gained += report.Heroes[0].NewQuirks.Count;
            homes++;
        }
        Assert.InRange(gained / (float)homes, .6f, 1.2f);
    }

    [Fact]
    public void Nobody_brings_home_what_contradicts_them()
    {
        var lore = Dd1Lore.Load(Dd1TestInstall.Find());
        Assert.True(QuirkPool.Contradict("quirk_tough_pos", "quirk_fragile_neg", lore.QuirkFoes));
        Assert.True(QuirkPool.Contradict("quirk_slayer_of_gaunts_pos", "quirk_fear_of_gaunt_neg", lore.QuirkFoes));
        Assert.False(QuirkPool.Contradict("quirk_hatred_of_swine_pos", "quirk_fear_of_gaunt_neg", lore.QuirkFoes));
        Assert.False(QuirkPool.Contradict("quirk_tough_pos", "quirk_nervous_neg", lore.QuirkFoes));

        var tables = Dd2Tables.Load(System.IO.Path.Combine(Dd2TestInstall.StreamingAssets(), "Excel"));
        var rng = new Rng(11);
        var seen = new Dictionary<string, int>();
        for (int i = 0; i < 4000; i++)
        {
            bool disease = i % 5 == 0, positive = !disease && i % 2 == 0;
            string quirk = QuirkPool.Draw(tables.Quirks.Values, lore.QuirkFoes, positive, disease, "leper", new[] { "quirk_tough_pos", "quirk_steady_pos" }, rng);
            Assert.NotNull(quirk);
            Assert.DoesNotContain("kingdoms", quirk);
            Assert.NotEqual("quirk_fragile_neg", quirk);
            Assert.NotEqual("quirk_nervous_neg", quirk);
            Assert.NotEqual("disease_leprosy", quirk);
            var kind = tables.Quirks[quirk];
            Assert.Equal(disease, kind.IsDisease);
            if (!disease) Assert.Equal(positive, kind.IsPositive);
            seen[quirk] = seen.TryGetValue(quirk, out int n) ? n + 1 : 1;
        }
        Assert.True(seen.Count > 90, $"{seen.Count} kinds");
    }
}
