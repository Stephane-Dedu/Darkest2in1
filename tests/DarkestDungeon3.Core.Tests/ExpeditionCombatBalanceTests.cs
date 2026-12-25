using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Expedition;

namespace DarkestDungeon3.Core.Tests;

public sealed class ExpeditionCombatBalanceTests
{
    [Theory]
    [InlineData("dd2_city", 1, FightKind.Hall, .75f)]
    [InlineData("dd2_farm", 1, FightKind.Hall, .75f)]
    [InlineData("dd2_forest", 1, FightKind.Hall, .75f)]
    [InlineData("dd2_coast", 1, FightKind.Hall, .85f)]
    [InlineData("dd2_cave", 1, FightKind.Hall, .75f)]
    [InlineData("dd2_city", 1, FightKind.Room, 1f)]
    [InlineData("dd2_farm", 1, FightKind.Room, .95f)]
    [InlineData("dd2_forest", 1, FightKind.Room, .90f)]
    [InlineData("dd2_coast", 1, FightKind.Room, 1f)]
    [InlineData("dd2_cave", 1, FightKind.Room, .80f)]
    [InlineData("dd2_cave", 3, FightKind.Hall, .90f)]
    [InlineData("dd2_cave", 3, FightKind.Room, 1f)]
    public void Excess_early_durability_is_reduced_only_in_the_audited_region_and_slot(string zone, int tier, FightKind kind, float expected) =>
        Assert.Equal(expected, ExpeditionCombatBalance.HealthMultiplier(zone, tier, kind));

    [Fact]
    public void Higher_tiers_bosses_ambushes_memories_and_unmapped_regions_keep_native_balance()
    {
        foreach (string zone in new[] { "dd2_city", "dd2_farm", "dd2_forest", "dd2_coast", "dd2_cave" })
        {
            foreach (int tier in new[] { 0, 2, 4, 5, 6, 99 })
                foreach (FightKind kind in Enum.GetValues<FightKind>())
                    Assert.Equal(1f, ExpeditionCombatBalance.HealthMultiplier(zone, tier, kind));
            foreach (int tier in new[] { 1, 3, 5 })
                foreach (FightKind kind in new[] { FightKind.Boss, FightKind.CampAmbush })
                    Assert.Equal(1f, ExpeditionCombatBalance.HealthMultiplier(zone, tier, kind));
        }
        foreach (string zone in new[] { "crypts", "warrens", "weald", "cove", "darkestdungeon", "ds3", "dd2_future", null! })
            Assert.Equal(1f, ExpeditionCombatBalance.HealthMultiplier(zone, 1, FightKind.Hall));
    }

    private static ExpeditionState State() => new()
    {
        Started = true, Quest = new QuestOffer { Dungeon = "dd2_city", Difficulty = 1 },
        Party = { "a" }, PartyStates = { ["a"] = new() { Hp = 10, HpMax = 40, Outcome = new() { HeroId = "a" } } }
    };

    [Fact]
    public void Scope_requires_a_live_native_expedition_and_no_custom_lineup()
    {
        var state = State(); var plan = new FightPlan { NativePresentation = true, Kind = FightKind.Hall };
        Assert.Equal(.75f, ExpeditionCombatBalance.For(state, plan));
        plan.Enemies = new() { "lost_battalion_knight" }; // exported test boss uses this ordinary donor
        Assert.Equal(1f, ExpeditionCombatBalance.For(state, plan));
        plan.Enemies = null;
        plan.NativePresentation = false;
        Assert.Equal(1f, ExpeditionCombatBalance.For(state, plan));
        plan.NativePresentation = true;
        state.Ended = true;
        Assert.Equal(1f, ExpeditionCombatBalance.For(state, plan));
        state.Ended = false; state.Started = false;
        Assert.Equal(1f, ExpeditionCombatBalance.For(state, plan));
        Assert.Equal(1f, ExpeditionCombatBalance.For(null!, plan));
        Assert.Equal(1f, ExpeditionCombatBalance.For(State(), null!));
    }

    [Fact]
    public void Checkpoint_reload_preserves_the_same_budget_without_changing_saved_party_or_native_enemy_definition()
    {
        var state = State();
        var plan = new FightPlan { NativePresentation = true, Kind = FightKind.Hall };
        Assert.True(ExpeditionFight.Record(state, plan, "fanatic_mash_211", "arena", false, false));
        var saved = new SaveFile { Expedition = state }.ToJson();
        var loaded = SaveFile.FromJson(saved).Expedition;
        var restoredPlan = ExpeditionFight.Current(loaded)!.Plan();
        Assert.Equal(.75f, ExpeditionCombatBalance.For(loaded, restoredPlan));
        Assert.Null(restoredPlan.Enemies);
        Assert.Equal(10, loaded.PartyStates["a"].Hp);
        Assert.Equal(saved, new SaveFile { Expedition = state }.ToJson());
    }

    [Fact]
    public void Initial_enemy_slots_are_claimed_once_and_later_summons_corpses_and_repeated_hooks_are_excluded()
    {
        var budget = new ExpeditionEnemyBudget(.75f, new[] { "fanatic_whipper", "fanatic_whipper", "fanatic_pit_fighter" });
        Assert.False(budget.TryClaim(1, "fanatic_whipper_corpse"));
        Assert.False(budget.TryClaim(0, "fanatic_whipper"));
        Assert.False(budget.TryClaim(99, "hero"));
        Assert.True(budget.TryClaim(1, "fanatic_whipper"));
        Assert.False(budget.TryClaim(1, "fanatic_whipper"));
        Assert.True(budget.TryClaim(2, "fanatic_whipper"));
        Assert.False(budget.TryClaim(3, "fanatic_whipper"));
        budget.Seal(); // native combat has reached the first round
        Assert.False(budget.TryClaim(4, "fanatic_pit_fighter"));
        var restart = new ExpeditionEnemyBudget(.75f, new[] { "fanatic_whipper" });
        Assert.True(restart.TryClaim(1, "fanatic_whipper"));
        Assert.False(new ExpeditionEnemyBudget(1f, new[] { "fanatic_whipper" }).TryClaim(1, "fanatic_whipper"));
    }
}
