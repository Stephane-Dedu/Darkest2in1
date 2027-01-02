using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Dungeon;

/// <summary>
/// A boss of an extra zone. A region has one line of three boss quests, for apprentices, veterans and champions, at its
/// levels 2, 4 and 6 (<see cref="Campaign.LairLine"/>): DD1's old bosses, whom an altar of the past calls back, and last its
/// own master. Beside the line stands one more, whose quest comes when that master is dead.
/// </summary>
public sealed class LairBoss
{
    /// <summary>Its key in the zone's "bosses" (zones.json).</summary>
    public readonly string Key;
    /// <summary>For one of DD1's: the family of monsters its group is known by (the Drowned Crew by its captain).</summary>
    public readonly string Monster;
    /// <summary>The steps of the line it holds, 1 to 3.</summary>
    public readonly IReadOnlyList<int> Tiers;
    /// <summary>One of DD1's: it is not there until somebody touches the altar in the last room.</summary>
    public readonly bool Altar;
    /// <summary>It stands beside the line.</summary>
    public readonly bool Second;
    /// <summary>The trinkets it leaves to whoever beats it, one of them, as DD1's bosses do at their strongest (their
    /// "boss_necromancer" and so on). Empty when it has none of its own.</summary>
    public readonly IReadOnlyList<string> Trinkets;
    /// <summary>What a region's master leaves at its strongest, and the Darkest Dungeon opens for (an item of DD2's), or null.</summary>
    public readonly string Trophy;
    /// <summary>The painted place it waits in (a room's file without its ending); null: any made for a fight.</summary>
    public readonly string Place;
    /// <summary>Where it waits as long as the region's pack has no <see cref="Place"/>: the one of the older places that suits it. Packs are installed by hand, and later than a DLL.</summary>
    public readonly string OldPlace;

    public LairBoss(string key, IReadOnlyList<int> tiers, bool altar = false, bool second = false, IReadOnlyList<string> trinkets = null,
        string place = null, string trophy = null, string monster = null, string oldPlace = null)
    {
        (Key, Tiers, Altar, Second, Place, Trophy, Monster) = (key, tiers ?? new[] { 1, 2, 3 }, altar, second, place, trophy, monster ?? key);
        OldPlace = oldPlace;
        Trinkets = trinkets ?? Array.Empty<string>();
    }

    /// <summary>The zone's level that its quest of this tier waits for.</summary>
    public int ZoneLevel(int tier) => tier * 2;

    /// <summary>What the estate remembers a won quest by.</summary>
    public string QuestId(string zone, int tier) => $"region_{zone}_{(Altar ? "altar" : Second ? "second" : "boss")}_{tier}";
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
            ["dd2_city"] = ("crypts", null), ["dd2_farm"] = ("warrens", null), ["dd2_forest"] = ("weald", null), ["dd2_coast"] = ("cove", null),
            ["dd2_cave"] = ("warrens", null),
        });

    public static void Register(string zone, string dd1Zone, IReadOnlyList<LairBoss> bosses)
    {
        if (!string.IsNullOrEmpty(zone) && !string.IsNullOrEmpty(dd1Zone)) Extra[zone] = (dd1Zone, bosses);
    }

    /// <summary>The Darkest Dungeon's parts, one for each of DD1's four quests: each has places and sounds of its own, by these names. Our own fifth
    /// quest goes through one of them (<see cref="Campaign.Confession.Part"/>).</summary>
    public static readonly IReadOnlyList<string> DarkestParts =
        Enumerable.Range(1, 4).Select(part => Campaign.QuestBoard.DarkestDungeon + "_" + part).ToArray();

    /// <summary>The DD1 zone whose data this zone uses (itself for DD1's own zones).</summary>
    public static string Of(string zone) => zone == null ? null : Extra.TryGetValue(zone, out var e) ? e.Dd1Zone
        : DarkestParts.Contains(zone) ? Campaign.QuestBoard.DarkestDungeon : zone;

    /// <summary>One of the extra zones (DD2 regions): fights there are DD2's own, among them groups of DD1's monsters.</summary>
    public static bool IsExtra(string zone) => zone != null && Extra.ContainsKey(zone);

    /// <summary>Whether DD2's figures stand in the fights there: in its own regions, in the Darkest Dungeon, which is DD2's Mountain
    /// here, and in the Hamlet's streets. In DD1's own dungeons its monsters are drawn over them.</summary>
    public static bool OnDd2sStage(string zone) => IsExtra(zone) || !Campaign.CampaignRegions.IsRegion(Of(zone));

    /// <summary>The bosses an extra zone's kill-boss quests lead to, in the order they come; none for DD1's own zones.</summary>
    public static IReadOnlyList<LairBoss> BossesOf(string zone) => zone != null && Extra.TryGetValue(zone, out var e) && e.Bosses != null ? e.Bosses : Array.Empty<LairBoss>();

    /// <summary>The boss a quest in an extra zone leads to, or null.</summary>
    public static LairBoss BossOf(Campaign.QuestOffer quest) => quest?.BossId == null ? null : BossesOf(quest.Dungeon).FirstOrDefault(b => b.Key == quest.BossId);

    public static IEnumerable<string> ExtraZones => Extra.Keys;
}
