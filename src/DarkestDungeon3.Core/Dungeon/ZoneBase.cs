using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Dungeon;

/// <summary>
/// One of the two bosses of an extra zone. As in DD1 each has three quests, for apprentices, veterans and champions: the
/// first boss's come at the zone's levels 2, 4 and 6, the second's at 3, 5 and 7, whatever became of the first.
/// </summary>
public sealed class LairBoss
{
    /// <summary>Its key in the zone's "bosses" (zones.json).</summary>
    public readonly string Key;
    public readonly bool Second;
    /// <summary>The trinkets it leaves to whoever beats it at its strongest, one of them, as DD1's bosses do (their
    /// "boss_necromancer" and so on). Empty when it has none of its own.</summary>
    public readonly IReadOnlyList<string> Trophies;
    /// <summary>The painted place it waits in (a room's file without its ending); null: any made for a fight.</summary>
    public readonly string Place;

    public LairBoss(string key, bool second, IReadOnlyList<string> trophies, string place = null)
    {
        (Key, Second, Place) = (key, second, place);
        Trophies = trophies ?? Array.Empty<string>();
    }

    /// <summary>The zone's level that its quest of this tier (1 to 3) waits for.</summary>
    public int ZoneLevel(int tier) => tier * 2 + (Second ? 1 : 0);

    /// <summary>What the estate remembers a won quest by.</summary>
    public string QuestId(string zone, int tier) => $"region_{zone}_{(Second ? "second" : "boss")}_{tier}";
}

/// <summary>
/// Extra zones (DD2's regions, an estate option) borrow a DD1 zone's data: its maps, curios, quest tables, heirlooms,
/// loot and art. Filled from data/zones.json ("dd1_zone", "lairs"); every DD1 lookup by zone goes through
/// <see cref="Of"/>, so a DD1 zone is its own base.
/// </summary>
public static class ZoneBase
{
    // Written by every ZoneEncounters.Load (the tests load several at once).
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (string Dd1Zone, IReadOnlyList<LairBoss> Bosses)> Extra = new(
        new Dictionary<string, (string, IReadOnlyList<LairBoss>)>
        {
            ["dd2_city"] = ("crypts", Lairs("librarian", "exemplar")), ["dd2_farm"] = ("warrens", Lairs("harvest_child", "meat_hook")),
            ["dd2_forest"] = ("weald", Lairs("dreaming_general", "mother_of_threads")), ["dd2_coast"] = ("cove", Lairs("leviathan", "archduke")),
            ["dd2_cave"] = ("warrens", Lairs()),
        });

    private static IReadOnlyList<LairBoss> Lairs(params string[] keys) => keys.Select((key, i) => new LairBoss(key, i > 0, null)).ToList();

    public static void Register(string zone, string dd1Zone, IReadOnlyList<LairBoss> bosses)
    {
        if (!string.IsNullOrEmpty(zone) && !string.IsNullOrEmpty(dd1Zone)) Extra[zone] = (dd1Zone, bosses ?? Lairs());
    }

    /// <summary>The Darkest Dungeon's four quests: each has places and sounds of its own, by these names.</summary>
    public static readonly IReadOnlyList<string> DarkestParts =
        Enumerable.Range(1, 4).Select(part => Campaign.QuestBoard.DarkestDungeon + "_" + part).ToArray();

    /// <summary>The DD1 zone whose data this zone uses (itself for DD1's own zones).</summary>
    public static string Of(string zone) => zone == null ? null : Extra.TryGetValue(zone, out var e) ? e.Dd1Zone
        : DarkestParts.Contains(zone) ? Campaign.QuestBoard.DarkestDungeon : zone;

    /// <summary>One of the extra zones (DD2 regions): fights there are DD2's own, among them groups of DD1's monsters.</summary>
    public static bool IsExtra(string zone) => zone != null && Extra.ContainsKey(zone);

    /// <summary>Whether DD2's figures stand in the fights there: in its own regions, and in the Darkest Dungeon, which is DD2's Mountain
    /// here. In DD1's own dungeons its monsters are drawn over them.</summary>
    public static bool OnDd2sStage(string zone) => IsExtra(zone) || Of(zone) == Campaign.QuestBoard.DarkestDungeon;

    /// <summary>The bosses an extra zone's kill-boss quests lead to, the first one first; none for DD1's own zones.</summary>
    public static IReadOnlyList<LairBoss> BossesOf(string zone) => zone != null && Extra.TryGetValue(zone, out var e) ? e.Bosses : Array.Empty<LairBoss>();

    /// <summary>The boss a quest in an extra zone leads to, or null.</summary>
    public static LairBoss BossOf(Campaign.QuestOffer quest) => quest?.BossId == null ? null : BossesOf(quest.Dungeon).FirstOrDefault(b => b.Key == quest.BossId);

    public static IEnumerable<string> ExtraZones => Extra.Keys;
}
