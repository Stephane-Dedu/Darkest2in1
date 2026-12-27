using System.Collections.Generic;

namespace DarkestDungeon3.Core.Dungeon;

/// <summary>
/// Extra zones (DD2's regions, an estate option) borrow a DD1 zone's data: its maps, curios, quest tables, heirlooms,
/// loot and art. Filled from data/zones.json ("dd1_zone", "region_boss"); every DD1 lookup by zone goes through
/// <see cref="Of"/>, so a DD1 zone is its own base.
/// </summary>
public static class ZoneBase
{
    // Written by every ZoneEncounters.Load (the tests load several at once).
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (string Dd1Zone, string Boss)> Extra = new(
        new Dictionary<string, (string, string)>
        {
            ["dd2_city"] = ("crypts", "librarian"), ["dd2_farm"] = ("warrens", "harvest_child"),
            ["dd2_forest"] = ("weald", "dreaming_general"), ["dd2_coast"] = ("cove", "leviathan"),
            ["dd2_cave"] = ("warrens", null),
        });

    public static void Register(string zone, string dd1Zone, string boss)
    {
        if (!string.IsNullOrEmpty(zone) && !string.IsNullOrEmpty(dd1Zone)) Extra[zone] = (dd1Zone, boss);
    }

    // Region → the trinkets its lair boss leaves (zones.json "boss_trinkets").
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, IReadOnlyList<string>> Trophies = new();

    public static void RegisterTrophies(string zone, IReadOnlyList<string> trinkets)
    {
        if (!string.IsNullOrEmpty(zone) && trinkets is { Count: > 0 }) Trophies[zone] = trinkets;
    }

    /// <summary>The trinkets the lair boss of an extra zone leaves to whoever beats it at its strongest, as DD1's bosses
    /// do (their "boss_necromancer" and so on). Empty when the zone has none of its own.</summary>
    public static IReadOnlyList<string> TrophiesOf(string zone) =>
        zone != null && Trophies.TryGetValue(zone, out var trinkets) ? trinkets : System.Array.Empty<string>();

    /// <summary>The DD1 zone whose data this zone uses (itself for DD1's own zones).</summary>
    public static string Of(string zone) => zone != null && Extra.TryGetValue(zone, out var e) ? e.Dd1Zone : zone;

    /// <summary>One of the extra zones (DD2 regions): fights there are DD2's own, among them groups of DD1's monsters.</summary>
    public static bool IsExtra(string zone) => zone != null && Extra.ContainsKey(zone);

    /// <summary>The lair boss an extra zone's kill-boss quests lead to (a key of its zones.json "bosses").</summary>
    public static string BossOf(string zone) => zone != null && Extra.TryGetValue(zone, out var e) ? e.Boss : null;

    public static IEnumerable<string> ExtraZones => Extra.Keys;
}
