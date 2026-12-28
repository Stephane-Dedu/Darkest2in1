using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dungeon;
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

    // A fight with DD2's own road packs costs a party what one with DD1's monsters of the same dungeon does.
    [Theory]
    [InlineData(1, FightKind.Hall, .9f)]
    [InlineData(1, FightKind.Room, .9f)]
    [InlineData(3, FightKind.Room, .8f)]
    [InlineData(5, FightKind.Hall, .8f)]
    [InlineData(5, FightKind.Boss, 1f)]
    [InlineData(1, FightKind.CampAmbush, 1f)]
    public void Road_packs_strike_as_hard_as_the_monsters_of_the_first_game(int tier, FightKind kind, float expected) =>
        Assert.Equal(expected, ExpeditionCombatBalance.DamageMultiplier(tier, kind));

    private static ExpeditionState State() => new()
    {
        Started = true, Quest = new QuestOffer { Dungeon = "dd2_city", Difficulty = 1 },
        Party = { "a" }, PartyStates = { ["a"] = new() { Hp = 10, HpMax = 40, Outcome = new() { HeroId = "a" } } }
    };

    /// <summary>Heroes who have outgrown an apprentice quest: only the region's own rule is left.</summary>
    private static readonly int[] Grown = { 2, 2, 2, 2 }, Beginners = { 0, 0, 0, 0 };

    [Fact]
    public void Scope_requires_a_live_native_expedition_and_no_custom_lineup()
    {
        var state = State(); var plan = new FightPlan { NativePresentation = true, Kind = FightKind.Hall };
        void Is(float health, ExpeditionState at, FightPlan of, float damage = 1f)
        {
            var strength = ExpeditionCombatBalance.Strength(at, of, Grown);
            Assert.Equal(health, strength.Health, 3);
            Assert.Equal(damage, strength.Damage, 3);
        }
        Is(.75f, state, plan, .9f);
        plan.Enemies = new() { "lost_battalion_knight" }; // exported test boss uses this ordinary donor
        Is(1f, state, plan);
        plan.Enemies = null;
        plan.NativePresentation = false;
        Is(1f, state, plan);
        plan.NativePresentation = true;
        state.Ended = true;
        Is(1f, state, plan);
        state.Ended = false; state.Started = false;
        Is(1f, state, plan);
        Is(1f, null!, plan);
        Is(1f, State(), null!);
    }

    [Theory]
    [InlineData(1, new[] { 0, 0, 0, 0 }, 2f)]
    [InlineData(1, new[] { 1, 1, 1, 1 }, 1f)]
    [InlineData(1, new[] { 0, 0, 2, 2 }, 1f)] // two veterans pull two recruits up half the way
    [InlineData(1, new[] { 2, 2, 2, 2 }, 0f)]
    [InlineData(1, new[] { 5, 5, 5, 5 }, 0f)] // never harder than DD2
    [InlineData(3, new[] { 3, 3, 3, 3 }, 1f)]
    [InlineData(3, new[] { 0, 0, 0, 0 }, 2f)] // nor softer than two levels
    [InlineData(5, new[] { 6, 6, 6, 6 }, 0f)]
    [InlineData(1, new int[0], 0f)]
    public void The_enemies_wait_for_the_party_to_outgrow_the_quest(int difficulty, int[] resolve, float shortfall) =>
        Assert.Equal(shortfall, ExpeditionCombatBalance.Shortfall(difficulty, resolve), 3);

    [Fact]
    public void Beginners_meet_weaker_enemies_in_every_kind_of_fight()
    {
        var state = State();
        FoeStrength Of(FightKind kind) => ExpeditionCombatBalance.Strength(state, new FightPlan { NativePresentation = true, Kind = kind }, Beginners);
        Assert.Equal(.5625f, Of(FightKind.Hall).Health, 3);   // three quarters of the region's three quarters
        Assert.Equal(.675f, Of(FightKind.Hall).Damage, 3);
        Assert.Equal(.75f, Of(FightKind.Room).Health, 3);
        Assert.Equal(.8f, Of(FightKind.Boss).Health, 3);      // a boss keeps more of itself
        Assert.Equal(.8f, Of(FightKind.Boss).Damage, 3);
        Assert.True(ExpeditionCombatBalance.Strength(state, new FightPlan { NativePresentation = true, Kind = FightKind.Boss }, Grown).IsNative);
    }

    [Fact]
    public void A_boss_or_visitor_is_as_strong_as_its_own_line_says_at_the_quests_level()
    {
        var zones = ZoneEncounters.Load(System.IO.Path.GetFullPath(System.IO.Path.Combine(System.AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "zones.json")));
        foreach (string boss in new[] { "librarian", "harvest_child", "dreaming_general", "leviathan" })
        {
            string zone = zones.Zones.Single(z => ZoneBase.IsExtra(z) && zones.Plan(z, 1, FightKind.Boss, new Rng(1), boss) is { } p && zones.StrengthOf(p, 1) != null);
            var plan = zones.Plan(zone, 1, FightKind.Boss, new Rng(1), boss);
            var (first, second, last) = (zones.StrengthOf(plan, 1)!.Value, zones.StrengthOf(plan, 3)!.Value, zones.StrengthOf(plan, 5)!.Value);
            Assert.True(first.Health < second.Health && second.Health < last.Health, boss);
            Assert.True(first.Damage < second.Damage && second.Damage < last.Damage, boss);
            // A quest between two of them takes the lower; nobody falls under four tenths, whoever comes.
            Assert.Equal(second, zones.StrengthOf(plan, 4)!.Value);
            Assert.True(ExpeditionCombatBalance.Strength(State(), plan, Beginners, first).Health >= .4f);
        }
        // In a hall, yet no hall fight: the region's own shares are for the region's own packs.
        var visit = zones.VisitorPlan("dd2_coast", 1, "collector_A", new Rng(1));
        var own = zones.StrengthOf(visit, 1)!.Value;
        Assert.Equal(own.Health * .8f, ExpeditionCombatBalance.Strength(State(), visit, Beginners, own).Health, 3);
        Assert.Equal(own.Damage, ExpeditionCombatBalance.Strength(State(), visit, Grown, own).Damage, 3);
        // Taken up again from a save the battle has lost its "config:".
        visit.Battle = visit.BattleId;
        Assert.Equal(own, zones.StrengthOf(visit, 1));
        Assert.Null(zones.StrengthOf(zones.Plan("dd2_coast", 1, FightKind.Hall, new Rng(1)), 1));
    }

    [Fact]
    public void Whoever_a_boss_calls_is_as_strong_as_the_boss()
    {
        var budget = new ExpeditionEnemyBudget(new FoeStrength(.6f, .6f), new[] { "shared_collector" }, whole: true);
        Assert.True(budget.TryClaim(1, "shared_collector"));
        budget.Seal();
        Assert.True(budget.TryClaim(2, "shared_collector_head_ves"));
        Assert.True(budget.TryClaim(3, "shared_collector_head_ves"));
        Assert.False(budget.TryClaim(3, "shared_collector_head_ves"));
    }

    [Fact]
    public void The_old_road_is_a_lesson_whoever_walks_it_and_whatever_stands_on_it()
    {
        var state = State();
        state.Quest!.MapName = PlotMap.Opening;
        var plan = new FightPlan { NativePresentation = true, Kind = FightKind.Hall, Enemies = new() { "shared_pillager_melee" } };
        Assert.Equal(ExpeditionCombatBalance.OldRoad, ExpeditionCombatBalance.Strength(state, plan, Grown));
        Assert.False(ExpeditionCombatBalance.OldRoad.IsNative);
    }

    [Fact]
    public void A_strength_out_of_bounds_leaves_the_enemies_as_they_are()
    {
        Assert.True(new FoeStrength(float.NaN, 5f).IsNative);
        Assert.True(new FoeStrength(0f, -1f).IsNative);
        Assert.Equal((.4f, 2f), (new FoeStrength(.1f, 1f).Health, new FoeStrength(1f, 2.5f).Damage));   // nobody falls over, nobody kills with a look
        Assert.False(new FoeStrength(1f, .6f).IsNative);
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
        Assert.Equal(ExpeditionCombatBalance.Strength(state, plan, Beginners), ExpeditionCombatBalance.Strength(loaded, restoredPlan, Beginners));
        Assert.Equal(.75f, ExpeditionCombatBalance.Strength(loaded, restoredPlan, Grown).Health, 3);
        Assert.Null(restoredPlan.Enemies);
        Assert.Equal(10, loaded.PartyStates["a"].Hp);
        Assert.Equal(saved, new SaveFile { Expedition = state }.ToJson());
    }

    [Fact]
    public void Initial_enemy_slots_are_claimed_once_and_later_summons_corpses_and_repeated_hooks_are_excluded()
    {
        var budget = new ExpeditionEnemyBudget(new FoeStrength(.75f, .75f), new[] { "fanatic_whipper", "fanatic_whipper", "fanatic_pit_fighter" });
        Assert.False(budget.TryClaim(1, "fanatic_whipper_corpse"));
        Assert.False(budget.TryClaim(0, "fanatic_whipper"));
        Assert.False(budget.TryClaim(99, "hero"));
        Assert.True(budget.TryClaim(1, "fanatic_whipper"));
        Assert.False(budget.TryClaim(1, "fanatic_whipper"));
        Assert.True(budget.TryClaim(2, "fanatic_whipper"));
        Assert.False(budget.TryClaim(3, "fanatic_whipper"));
        budget.Seal(); // native combat has reached the first round
        Assert.False(budget.TryClaim(4, "fanatic_pit_fighter"));
        var restart = new ExpeditionEnemyBudget(new FoeStrength(.75f, 1f), new[] { "fanatic_whipper" });
        Assert.True(restart.TryClaim(1, "fanatic_whipper"));
        Assert.False(new ExpeditionEnemyBudget(FoeStrength.Native, new[] { "fanatic_whipper" }).TryClaim(1, "fanatic_whipper"));
    }
}
