using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Dd2Data;

/// <summary>
/// Which DD2 trinkets a DD1 rarity can turn into. As in both games, some have an owner: the Shambler, the Collector and
/// the lair bosses leave trinkets of their own, and nothing else drops or sells those.
/// </summary>
public static class TrinketPool
{
    /// <summary>How many of the trinkets the party finds are DD1's own: two in three (the owner finds them the more
    /// tempting ones); the others are DD2's.</summary>
    public const float Dd1Share = 2f / 3f;

    /// <summary>DD1 rarity → DD2 trinket rarities (DD2's "cultist" trinkets are the Cult's cursed ones: never sold).</summary>
    private static readonly Dictionary<string, string[]> Rarities = new()
    {
        ["very_common"] = new[] { "common" },
        ["common"] = new[] { "common" },
        ["uncommon"] = new[] { "common", "rare" },
        ["rare"] = new[] { "rare" },
        ["very_rare"] = new[] { "epic" },
        ["ancestral"] = new[] { "ancestral" },
    };

    /// <summary>DD1 rarity → how the ids of the one owner's trinkets begin.</summary>
    private static readonly Dictionary<string, string> Owners = new()
    {
        ["ancestral_shambler"] = "trinket_shambler_",
        ["collector"] = "trinket_collector_",
    };

    /// <summary>DD1 rarities that belong to one owner there and are unknown in DD2, and what comes closest when none of DD1's own is left.</summary>
    private static readonly Dictionary<string, string> Dd1Owners = new() { ["crow"] = "very_rare", ["courtier"] = "rare", ["madman"] = "rare" };

    /// <summary>Whether only DD1 has trinkets of this rarity: then DD2's do not take turns with them.</summary>
    public static bool OnlyInDd1(string rarity) => rarity != null && Dd1Owners.ContainsKey(rarity);

    /// <summary>The lair bosses' trinkets are called trinket_&lt;region&gt;_boss_&lt;name&gt;.</summary>
    private const string LairBoss = "_boss_";

    public static bool HasOwner(string id) => id != null
        && (id.Contains(LairBoss) || Owners.Values.Any(o => id.StartsWith(o, StringComparison.Ordinal)));

    /// <summary>The trinkets this DD1 rarity can be, in a stable order. A hero's own are left out unless they are for
    /// <paramref name="forClass"/>. A rarity DD2 knows nothing of gives any trinket.</summary>
    public static List<Dd2Trinket> For(IEnumerable<Dd2Trinket> trinkets, string rarity, string forClass = null)
    {
        var known = trinkets.OrderBy(t => t.Id, StringComparer.Ordinal).ToList();
        if (rarity != null && Owners.TryGetValue(rarity, out var owner))
        {
            var his = known.Where(t => t.Id.StartsWith(owner, StringComparison.Ordinal)).ToList();
            if (his.Count > 0) return his;
            rarity = "very_rare";
        }
        if (OnlyInDd1(rarity)) rarity = Dd1Owners[rarity];
        var all = known.Where(t => t.Rarity != "cultist" && !HasOwner(t.Id) && (t.HeroClass == null || t.HeroClass == forClass)).ToList();
        var wanted = rarity != null && Rarities.TryGetValue(rarity, out var r) ? r : new[] { "common" };
        var matching = all.Where(t => wanted.Contains(t.Rarity)).ToList();
        return matching.Count > 0 ? matching : all;
    }
}
