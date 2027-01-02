using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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

/// <summary>One private, combat-scoped stat child on each original native enemy, with what the Core rule leaves it of
/// its health and its damage. Shared actor/skill definitions are never edited, and DD2 removes the child when the actor
/// leaves its battle team.</summary>
internal static class ExpeditionCombatBalance
{
    private const string StatId = "dd3_expedition_balance";
    private static FoeStrength _pending = FoeStrength.Native;
    private static bool _whole;       // a boss's or visitor's fight: everybody in it, whoever is called later too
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
        "shared_pillager_melee", "shared_pillager_ranged",
    };

    private static readonly string[] OverTime = { "bleed", "blight", "burn" };

    /// <summary>What this fight's enemies have of DD2's own health.</summary>
    internal static float Health => _budget?.Strength.Health ?? 1f;

    internal static void Begin(FightPlan plan)
    {
        Clear();
        var save = Session.Current?.Save;
        var own = Session.Current?.Zones?.StrengthOf(plan, save?.Expedition?.Quest?.Difficulty ?? 1);
        _pending = BalanceRules.Strength(save?.Expedition, plan,
            save?.Expedition?.Party.Select(save.Estate.Hero).Where(h => h != null).Select(h => h.ResolveLevel), own);
        _whole = own != null || plan?.Kind == FightKind.Boss;
        if (!_pending.IsNative) Plugin.Log.LogInfo($"[combat balance] this party's enemies: {_pending}");
    }

    internal static void Resolved(string battle)
    {
        if (_pending.IsNative || string.IsNullOrEmpty(battle)) return;
        var library = SingletonMonoBehaviour<Library<string, BattleConfigurationDefinition>>.Instance;
        if (library?.TryGetLibraryElement(battle, out var definition) == true)
            _budget = new ExpeditionEnemyBudget(_pending, definition.m_EnemyActors, _whole);
    }

    internal static void Apply(ActorInstance actor)
    {
        if (!Dd2Combat.InFight || _budget == null || actor?.BattleActorData == null || actor.TeamIndex != 1
            || actor.ActorDataClass == null || actor.ActorDataClass.m_IsBattleComplete || !actor.IsLiving
            || !_whole && !OrdinaryActors.Contains(actor.ActorDataId)) return;
        if (!_budget.TryClaim(actor.ActorGuid, actor.ActorDataId)) return;

        float hpBefore = actor.CurrentHpMax;
        string damage = (_budget.Strength.Damage - 1f).ToString("0.###", CultureInfo.InvariantCulture);
        var stats = new ActorDataStats(StatId, "multiply_stat,health_max,"
            + (_budget.Strength.Health - 1f).ToString("0.###", CultureInfo.InvariantCulture)
            + ",\nkey_map,health_damage_dealt_percent,\nadd_stats," + damage + ",\n"
            + string.Concat(OverTime.Select(kind => $"sub_stat,dot_effect_value_dealt_multiplier,{kind},{damage},\n")));
        stats.Init(StatId);
        stats.SetSource(SourceType.COMBAT, StatId);
        actor.BattleActorData.AddChild(stats);
        // If DD2 has paused refresh during team construction, its following UnpauseRefreshStats(false)
        // updates the previous maximum and clamps HP. Otherwise native RefreshStats keeps the fraction.
        actor.RefreshStats();
        Plugin.Log.LogInfo($"[combat balance] {actor.ActorDataId}-{actor.ActorGuid}: max HP {hpBefore:0.##}->{actor.CurrentHpMax:0.##}; {_budget.Strength}");
    }

    internal static void Seal() => _budget?.Seal();

    internal static void Clear()
    {
        _pending = FoeStrength.Native;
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
