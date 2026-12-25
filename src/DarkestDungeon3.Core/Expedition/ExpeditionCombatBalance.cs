using System;
using System.Collections.Generic;

namespace DarkestDungeon3.Core.Expedition;

/// <summary>Limits the excess durability of early native road packs in DD1's denser dungeon maps.
/// Native damage, DoTs, resistances, tokens, bosses and champion encounters retain their own rules.</summary>
public static class ExpeditionCombatBalance
{
    public static float HealthMultiplier(string region, int difficulty, FightKind kind)
    {
        if (kind is not (FightKind.Hall or FightKind.Room)) return 1f;
        if (difficulty == 1)
            return (region, kind) switch
            {
                ("dd2_city", FightKind.Hall) => .75f,
                ("dd2_farm", FightKind.Hall) => .75f,
                ("dd2_forest", FightKind.Hall) => .75f,
                ("dd2_coast", FightKind.Hall) => .85f,
                ("dd2_cave", FightKind.Hall) => .75f,
                ("dd2_farm", FightKind.Room) => .95f,
                ("dd2_forest", FightKind.Room) => .90f,
                ("dd2_cave", FightKind.Room) => .80f,
                _ => 1f,
            };
        // Only the Sluice's veteran hallway pool exceeds the reference HP envelope.
        return difficulty == 3 && region == "dd2_cave" && kind == FightKind.Hall ? .90f : 1f;
    }

    /// <summary>A checkpoint restarts its original kind and the quest retains its difficulty; no balance
    /// value is serialized or rolled again. Explicit lineups belong to memories/custom encounters.</summary>
    public static float For(ExpeditionState state, FightPlan plan)
    {
        if (state?.Quest == null || !state.Started || state.Ended || plan == null
            || !plan.NativePresentation || plan.Enemies != null || FadedMemory.Active(state)) return 1f;
        return HealthMultiplier(state.Quest.Dungeon, state.Quest.Difficulty, plan.Kind);
    }
}

/// <summary>Only the original enemy slots may receive a balance modifier. A repeated actor, corpse,
/// later summon or second wave cannot consume an extra copy. A new fight/restart owns a fresh budget.</summary>
public sealed class ExpeditionEnemyBudget
{
    private readonly Dictionary<string, int> _remaining = new(StringComparer.Ordinal);
    private readonly HashSet<uint> _claimed = new();
    private bool _sealed;
    public float HealthMultiplier { get; }

    public ExpeditionEnemyBudget(float healthMultiplier, IEnumerable<string> initialEnemies)
    {
        HealthMultiplier = float.IsNaN(healthMultiplier) || float.IsInfinity(healthMultiplier)
            || healthMultiplier < .75f || healthMultiplier > 1f ? 1f : healthMultiplier;
        if (initialEnemies == null) return;
        foreach (string actor in initialEnemies)
        {
            if (string.IsNullOrEmpty(actor)) continue;
            _remaining.TryGetValue(actor, out int count);
            _remaining[actor] = count + 1;
        }
    }

    public bool TryClaim(uint guid, string actorClass)
    {
        if (_sealed || guid == 0 || string.IsNullOrEmpty(actorClass) || HealthMultiplier >= 1f
            || _claimed.Contains(guid) || !_remaining.TryGetValue(actorClass, out int count) || count <= 0) return false;
        _remaining[actorClass] = count - 1;
        _claimed.Add(guid);
        return true;
    }

    public void Seal() => _sealed = true;
}
