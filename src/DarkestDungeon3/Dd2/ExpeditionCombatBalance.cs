using System;
using System.Collections.Generic;
using System.Globalization;
using Assets.Code.Actor;
using Assets.Code.Combat.BattleConfiguration;
using Assets.Code.Combat.Events;
using Assets.Code.Library;
using Assets.Code.Source;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using HarmonyLib;
using BalanceRules = DarkestDungeon3.Core.Expedition.ExpeditionCombatBalance;

namespace DarkestDungeon3.Dd2;

/// <summary>One private, combat-scoped stat child on each original native enemy. Shared actor/skill
/// definitions are never edited, and DD2 removes the child when the actor leaves its battle team.</summary>
internal static class ExpeditionCombatBalance
{
    private const string StatId = "dd3_expedition_balance";
    private static float _pendingMultiplier = 1f;
    private static ExpeditionEnemyBudget _budget;

    // These are the ordinary actors reached by the audited native region tables. Explicitly listing
    // them avoids changing a future boss, custom visitor, corpse or exported model sharing a prefix.
    private static readonly HashSet<string> OrdinaryActors = new(StringComparer.Ordinal)
    {
        "cave_swine_brute", "cave_swine_brute_b", "cave_swine_skiver", "cave_swine_skiver_b", "cave_swine_skulker",
        "coastal_bosun", "coastal_bosun_b", "coastal_cabin_boy", "coastal_captain", "coastal_captain_b",
        "coastal_docker", "coastal_fish_monger", "coastal_wharf_rat",
        "fanatic_blind_shaman", "fanatic_flayer", "fanatic_immolatist", "fanatic_immolatist_b",
        "fanatic_pit_fighter", "fanatic_sacrificial", "fanatic_whipper", "fanatic_whipper_b",
        "lost_battalion_arbalist", "lost_battalion_arbalist_b", "lost_battalion_bishop", "lost_battalion_drummer",
        "lost_battalion_foot_soldier", "lost_battalion_knight", "lost_battalion_knight_b",
        "plague_eater_butcher", "plague_eater_butcher_b", "plague_eater_dinner_cart", "plague_eater_lady",
        "plague_eater_livestock", "plague_eater_livestock_b", "plague_eater_lord", "plague_eater_maid",
        "shared_carrion_eater", "shared_carrion_eater_mutated", "shared_ghoul", "shared_lost_soul",
        "shared_lost_soul_widow", "shared_lost_soul_yeoman",
    };

    internal static void Begin(FightPlan plan)
    {
        Clear();
        _pendingMultiplier = BalanceRules.For(Driver.Instance?.Expedition, plan);
    }

    internal static void Resolved(string battle)
    {
        if (_pendingMultiplier >= 1f || string.IsNullOrEmpty(battle)) return;
        var library = SingletonMonoBehaviour<Library<string, BattleConfigurationDefinition>>.Instance;
        if (library?.TryGetLibraryElement(battle, out var definition) == true)
            _budget = new ExpeditionEnemyBudget(_pendingMultiplier, definition.m_EnemyActors);
    }

    internal static void Apply(ActorInstance actor)
    {
        if (!Dd2Combat.InFight || _budget == null || actor?.BattleActorData == null || actor.TeamIndex != 1
            || actor.ActorDataClass == null || actor.ActorDataClass.m_IsBattleComplete || !actor.IsLiving
            || !OrdinaryActors.Contains(actor.ActorDataId)) return;
        if (!_budget.TryClaim(actor.ActorGuid, actor.ActorDataId)) return;

        float hpBefore = actor.CurrentHpMax;
        var stats = new ActorDataStats(StatId, "multiply_stat,health_max,"
            + (_budget.HealthMultiplier - 1f).ToString("R", CultureInfo.InvariantCulture) + ",\n");
        stats.Init(StatId);
        stats.SetSource(SourceType.COMBAT, StatId);
        actor.BattleActorData.AddChild(stats);
        // If DD2 has paused refresh during team construction, its following UnpauseRefreshStats(false)
        // updates the previous maximum and clamps HP. Otherwise native RefreshStats keeps the fraction.
        actor.RefreshStats();
        Plugin.Log.LogInfo($"[combat balance] {actor.ActorDataId}-{actor.ActorGuid}: max HP {hpBefore:0.##}->{actor.CurrentHpMax:0.##}; base modifier {_budget.HealthMultiplier:0.##}, native damage unchanged");
    }

    internal static void Seal() => _budget?.Seal();

    internal static void Clear()
    {
        _pendingMultiplier = 1f;
        _budget = null;
    }
}

[HarmonyPatch(typeof(Dd2Combat), nameof(Dd2Combat.Start))]
internal static class SetExpeditionCombatBudget
{
    private static void Prefix(FightPlan plan) => ExpeditionCombatBalance.Begin(plan);
    private static void Postfix(bool __result)
    {
        if (!__result) ExpeditionCombatBalance.Clear();
    }
}

[HarmonyPatch(typeof(Dd2Combat), nameof(Dd2Combat.RollBattle))]
internal static class CaptureInitialExpeditionEnemies
{
    [HarmonyPriority(Priority.Last)]
    private static void Postfix(string __result) => ExpeditionCombatBalance.Resolved(__result);
}

[HarmonyPatch(typeof(ActorInstance), nameof(ActorInstance.OnBattleStart))]
internal static class ApplyExpeditionEnemyHealthBeforeSpawn
{
    private static void Prefix(ActorInstance __instance) => ExpeditionCombatBalance.Apply(__instance);
}

[HarmonyPatch(typeof(EventBattleStartRound), nameof(EventBattleStartRound.Trigger))]
internal static class SealInitialExpeditionEnemyBudget
{
    private static void Prefix() => ExpeditionCombatBalance.Seal();
}

[HarmonyPatch(typeof(Dd2Combat), nameof(Dd2Combat.OnFightOver))]
internal static class ClearExpeditionCombatBudget
{
    private static void Prefix() => ExpeditionCombatBalance.Clear();
}
