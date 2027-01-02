using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>DD1's trinkets that change food, hunger and comfort.</summary>
public class RoadTrinketTests
{
    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly CrawlContent Content = CrawlContent.Load(Install);
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Install);
    private static readonly Dd1Trinkets Trinkets = Dd1Trinkets.LoadBase(Install);

    private static IEnumerable<Dd1Buff> Of(string trinket) => Trinkets.Get(trinket).BuffIds.Select(Content.Buffs.Get);

    /// <summary>Four heroes on the road, each with the trinket that is named for them (empty: none).</summary>
    private static (Crawl, FakeParty) Road(params string[] worn)
    {
        var heroes = new[] { "a", "b", "c", "d" };
        var quest = new QuestOffer { Dungeon = "crypts", Type = "explore", Length = 1, Difficulty = 1 };
        var map = MapGenerator.Generate(Dd1.MapGen.Find("crypts", "short", "explore"), 3, Dd1.Props("crypts"));
        var state = new ExpeditionState { Quest = quest, Map = map, Seed = 3 };
        state.Party.AddRange(heroes);
        state.CampSkills["a"] = new() { "encourage" };
        state.Pack.Add(Supply.Firewood, 1);
        state.Pack.Add(Supply.Food, 12);
        var party = new FakeParty(heroes);
        var crawl = new Crawl(state, CrawlRules.FromDd1(Dd1.Rules), party, Content)
        {
            EquipmentBuffs = h => worn.ElementAtOrDefault(System.Array.IndexOf(heroes, h)) is { Length: > 0 } trinket ? Of(trinket) : Enumerable.Empty<Dd1Buff>(),
        };
        crawl.Begin();
        return (crawl, party);
    }

    [Theory]
    [InlineData(4, "")]
    [InlineData(5, "ancestors_bottle")]                                      // +50 %: that hero eats two
    [InlineData(6, "ancestors_bottle", "hunters_talon")]
    [InlineData(3, "fasting_seal")]
    [InlineData(3, "bloodthirst_ring", "ancestors_bottle", "bloodthirst_ring")]
    [InlineData(1, "fasting_seal", "fasting_seal", "fasting_seal", "fasting_seal")]
    public void ATrinketChangesHowMuchItsWearerEats(int food, params string[] worn)
    {
        var (crawl, _) = Road(worn);
        crawl.State.Hungry = true;
        Assert.Equal(food, crawl.MealForAll);
        crawl.State.Pack.TryUse(Supply.Food, 12 - food + 1);
        Assert.False(crawl.CanEat);
        crawl.State.Pack.Add(Supply.Food, 1);
        Assert.True(crawl.CanEat);
        Assert.Equal(food, crawl.AnswerHunger(eat: true).Single(e => e.Type == CrawlEventType.Ate).Amount);
        Assert.Equal(0, crawl.State.Pack.Count(Supply.Food));
    }

    [Theory]
    [InlineData("", 2, 4, 8)]
    [InlineData("ancestors_bottle", 3, 5, 10)]
    [InlineData("fasting_seal", 2, 3, 6)]
    public void AndAtTheCamp(string worn, int reduced, int full, int feast)
    {
        var (crawl, _) = Road(worn);
        crawl.MakeCamp();
        Assert.Equal(0, crawl.MealCost(Meal.None));
        Assert.Equal(new[] { reduced, full, feast }, new[] { Meal.Half, Meal.Full, Meal.Feast }.Select(crawl.MealCost));
    }

    [Fact]
    public void WhoFastsIsNotHurtByHunger()
    {
        var (crawl, party) = Road("fasting_seal");
        crawl.State.Hungry = true;
        crawl.AnswerHunger(eat: false);
        Assert.Equal(1f, party.Hp["a"]);
        Assert.Equal(0f, party.Stress["a"]);
        Assert.All(new[] { "b", "c", "d" }, h => { Assert.True(party.Hp[h] < 1f); Assert.True(party.Stress[h] > 0f); });
        Assert.DoesNotContain(party.Log, line => line.Contains(" a "));

        (crawl, party) = Road("fasting_seal");
        crawl.MakeCamp();
        Assert.True(crawl.EatMeal(Meal.None));
        Assert.Equal(1f, party.Hp["a"]);
        Assert.Equal(0f, party.Stress["a"]);
        Assert.All(new[] { "b", "c", "d" }, h => { Assert.True(party.Hp[h] < 1f); Assert.True(party.Stress[h] > 0f); });
    }

    /// <summary>A camp skill's comfort follows who takes it: the Camper's Helmet only at the fire, the Commander's Orders always.</summary>
    [Theory]
    [InlineData("", 1.5f)]
    [InlineData("campers_helmet", 1.8f)]
    [InlineData("commanders_orders", 1.7f)]
    [InlineData("drifters_buckle", 1.4f)]
    public void AComfortAtTheFireFollowsTheTrinket(string worn, float less)
    {
        var (crawl, party) = Road("", worn);
        foreach (string h in party.Stress.Keys.ToList()) party.Stress[h] = 6f;
        crawl.MakeCamp();
        Assert.True(crawl.EatMeal(Meal.Full));
        Assert.True(crawl.UseCampSkill("a", "encourage", "b"));                 // DD1: 15 stress less
        Assert.Equal(6f - less, party.Stress["b"], 3);
    }

    [Fact]
    public void OnlyWhatNothingHereCanDoStaysOutOfTheFinds()
    {
        string[] work = { "ancestors_bottle", "ancestors_scroll", "commanders_orders", "bright_tambourine", "hunters_talon", "fasting_seal", "campers_helmet", "bloodthirst_ring", "drifters_buckle", "stunning_satchel" };
        Assert.All(work, id => Assert.True(Dd1TrinketEffect.Whole(Of(id)), id));
        Assert.False(Dd1TrinketEffect.Whole(Of("padlock_5")));                  // the Abomination's other shape
        string[] Lines(string id) => Dd1TrinketEffect.Lines(Of(id).Select(Dd1TrinketEffect.Adapt).Where(e => e != null)).ToArray();
        Assert.All(new[] { "-100% Food Eaten", "-100% Damage from Starving", "-100% Stress from Hunger", "-100% Stress from Camp Meals" }, line => Assert.Contains(line, Lines("fasting_seal")));
        Assert.Contains("+20% Stress Healing Received (while camping)", Lines("campers_helmet"));
    }

    [Theory]
    [InlineData("fools_bane", "starving_damage_percent", 1f, 100f, 1.5f)]
    [InlineData("pet_rock", "food_consumption_percent", 1f, 100f, 1f)]
    [InlineData("pet_rock", "food_consumption_percent", .2f, 100f, 1.5f)]
    [InlineData("keljores_lost_valor", "food_consumption_percent", 1f, 76f, 1.5f)]
    [InlineData("keljores_lost_valor", "food_consumption_percent", 1f, 75f, 1f)]
    public void ARuleIsAskedInItsMoment(string trinket, string stat, float life, float torch, float left) =>
        Assert.Equal(left, Dd1TrinketEffect.Left(Of(trinket), stat, "", new Dd1TrinketEffect.Moment { Life = life, Torch = torch, Rank = 1 }), 3);
}
