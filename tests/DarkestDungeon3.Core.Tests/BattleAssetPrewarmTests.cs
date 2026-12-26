using System.Linq;
using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class BattleAssetPrewarmTests
{
    private static readonly ZoneEncounters Zones = ZoneEncounters.Parse(@"{
      'zones': { 'test': {
        'arenas': { 'hall': ['outside'], 'room': ['inside'] },
        'battles': {
          '1': { 'hall': ['table:easy'], 'room': ['table:easy', 'config:rare', 'config:rare'] },
          '3': { 'hall': ['table:hard'], 'room': ['config:champion'] }
        },
        'bosses': { 'boss': { 'battle': 'config:boss', 'arena': 'lair' } }
      } }
    }");

    [Fact]
    public void WarmupEnumeratesAlternativesAndDoesNotSelectAnEncounter()
    {
        var plans = Zones.PrewarmPlans("test", 1).ToList();
        Assert.Equal(new[] { "table:easy", "table:easy", "config:rare" }, plans.Select(p => p.Battle));
        Assert.Equal(new[] { FightKind.Hall, FightKind.Room, FightKind.Room }, plans.Select(p => p.Kind));
        Assert.Equal("outside", plans[0].Arenas.Single());
        Assert.Equal("inside", plans[1].Arenas.Single());
        Assert.All(plans, p => Assert.Null(p.Enemies));
    }

    [Theory]
    [InlineData(0, "table:easy")]
    [InlineData(2, "table:easy")]
    [InlineData(3, "table:hard")]
    [InlineData(5, "table:hard")]
    public void WarmupUsesTheSameNearestTierAsTheActualRoll(int difficulty, string hall)
    {
        Assert.Equal(hall, Zones.PrewarmPlans("test", difficulty).First().Battle);
        Assert.Equal(hall, Zones.Plan("test", difficulty, FightKind.Hall, new Rng(7)).Battle);
    }

    [Fact]
    public void OnlyTheQuestBossIsIncludedAndUnknownZonesHaveNothingToLoad()
    {
        Assert.DoesNotContain(Zones.PrewarmPlans("test", 1), p => p.Kind == FightKind.Boss);
        var boss = Zones.PrewarmPlans("test", 1, "boss_A").Single(p => p.Kind == FightKind.Boss);
        Assert.Equal("config:boss", boss.Battle);
        Assert.Equal(new[] { "lair", "inside" }, boss.Arenas);
        Assert.Empty(Zones.PrewarmPlans("missing", 1, "boss_A"));
    }

    [Fact]
    public void AFightWhereThePartyStandsTakesTheBareArenaAndABossKeepsItsLair()
    {
        foreach (var plan in Zones.PrewarmPlans("test", 1, "boss_A"))
        {
            Assert.Equal(plan.Arenas, plan.ArenasToLoad(inPlace: false));
            if (plan.Kind == FightKind.Boss) Assert.Equal("lair", plan.ArenasToLoad(inPlace: true).First());
            else
            {
                Assert.Equal(FightPlan.BareArena, plan.ArenasToLoad(inPlace: true).First());
                Assert.Equal(plan.Arenas, plan.ArenasToLoad(inPlace: true).Skip(1));   // should the bare one be missing
            }
        }
    }

    [Fact]
    public void RepeatedWarmupCannotChangeTheLaterSeededEncounterOrArenaOrder()
    {
        var actual = new Rng(4827);
        var control = new Rng(4827);
        for (int i = 0; i < 12; i++)
        {
            _ = Zones.PrewarmPlans("test", 1, "boss_A").ToList();
            var next = Zones.Plan("test", 1, FightKind.Room, actual);
            var expected = Zones.Plan("test", 1, FightKind.Room, control);
            Assert.Equal(expected.Battle, next.Battle);
            Assert.Equal(expected.Arenas, next.Arenas);
        }
        Assert.Equal(control.NextULong(), actual.NextULong());
    }
}
