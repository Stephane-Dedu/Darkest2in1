using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;

namespace DarkestDungeon3.Core.Expedition;

/// <summary>What the enemies of a fight keep of DD2's own health and damage (damage over time included).</summary>
public readonly struct FoeStrength
{
    public static readonly FoeStrength Native = new(1f, 1f);
    public readonly float Health, Damage;
    public FoeStrength(float health, float damage) => (Health, Damage) = (Fit(health), Fit(damage));
    public bool IsNative => Health == 1f && Damage == 1f;
    private static float Fit(float share) => float.IsNaN(share) || share <= 0f || share > 3f ? 1f : Math.Max(.4f, Math.Min(2f, share));
    public override string ToString() => $"health x{Health:0.##}, damage x{Damage:0.##}";
}

/// <summary>
/// How hard DD2's enemies are in our dungeons. DD2 balances a fight for four heroes who come rested to each of them; in
/// DD1's dungeons the same party walks through four or five in a row, and a new estate sends beginners. So, as DD1's
/// apprentice, veteran and champion monsters do, the enemies follow who comes: beginners meet weaker ones, and DD2's
/// full strength waits for heroes who have outgrown the quest's own level.
/// </summary>
public static class ExpeditionCombatBalance
{
    /// <summary>The Old Road: two heroes who have never fought, and the bandits who teach them how.</summary>
    public static readonly FoeStrength OldRoad = new(.7f, .6f);

    /// <summary>What each missing level of the party takes off its enemies.</summary>
    private const float Level = .125f, BossLevel = .1f;

    /// <summary>How many levels (0 to 2) the party's average is short of outgrowing a quest: an apprentice quest at
    /// resolve 2, a veteran's at 4, a champion's at 6.</summary>
    public static float Shortfall(int difficulty, IEnumerable<int> resolve)
    {
        var levels = resolve?.ToList();
        if (levels == null || levels.Count == 0) return 0f;
        return (float)Math.Max(0, Math.Min(2, difficulty + 1 - levels.Average()));
    }

    /// <summary>The enemies' strength in this fight. A fight taken up again from a save comes out the same: everything it
    /// depends on is in the save. Custom line-ups (memories, exported bosses) keep DD2's.</summary>
    /// <param name="own">What this very battle has of DD2's strength at the quest's level (zones.json): the bosses' and the visitors'.</param>
    public static FoeStrength Strength(ExpeditionState state, FightPlan plan, IEnumerable<int> resolve, FoeStrength? own = null)
    {
        if (state?.Quest == null || !state.Started || state.Ended || plan == null || !plan.NativePresentation && own == null
            || FadedMemory.Active(state)) return FoeStrength.Native;
        if (state.Quest.MapName == PlotMap.Opening) return OldRoad;
        if (plan.Enemies != null) return FoeStrength.Native;
        float party = 1f - Shortfall(state.Quest.Difficulty, resolve) * (own != null || plan.Kind == FightKind.Boss ? BossLevel : Level);
        if (own is { } boss) return new FoeStrength(party * boss.Health, party * boss.Damage);
        return new FoeStrength(party * HealthMultiplier(state.Quest.Dungeon, state.Quest.Difficulty, plan.Kind),
            party * DamageMultiplier(state.Quest.Difficulty, plan.Kind));
    }

    /// <summary>What DD2's road packs keep of their damage, so that a fight with them costs a party about as much of its life
    /// as one with DD1's own monsters in the same dungeon: a seventh in the first ones, a fifth in the second, less than a
    /// third in the last.</summary>
    public static float DamageMultiplier(int difficulty, FightKind kind) =>
        kind is not (FightKind.Hall or FightKind.Room) ? 1f : difficulty == 1 ? .9f : .8f;

    /// <summary>Limits the excess durability of DD2's road packs, region by region.</summary>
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
}

/// <summary>Only the original enemy slots may receive a balance modifier. A repeated actor, corpse,
/// later summon or second wave cannot consume an extra copy. A new fight/restart owns a fresh budget.
/// A boss's or visitor's own fight is weaker or stronger as a whole: whoever they call is as they are.</summary>
public sealed class ExpeditionEnemyBudget
{
    private readonly Dictionary<string, int> _remaining = new(StringComparer.Ordinal);
    private readonly HashSet<uint> _claimed = new();
    private readonly bool _whole;
    private bool _sealed;
    public FoeStrength Strength { get; }

    public ExpeditionEnemyBudget(FoeStrength strength, IEnumerable<string> initialEnemies, bool whole = false)
    {
        Strength = strength;
        _whole = whole;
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
        if (guid == 0 || string.IsNullOrEmpty(actorClass) || Strength.IsNative || _claimed.Contains(guid)) return false;
        if (_whole) return _claimed.Add(guid);
        if (_sealed || !_remaining.TryGetValue(actorClass, out int count) || count <= 0) return false;
        _remaining[actorClass] = count - 1;
        _claimed.Add(guid);
        return true;
    }

    public void Seal() => _sealed = true;
}
