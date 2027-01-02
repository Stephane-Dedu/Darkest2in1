using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>Campaign region identity, availability and a one-time transition from the old DD1-first board.
/// DD1 remains the rules/data foundation; its region IDs remain available as separate optional destinations.</summary>
public static class CampaignRegions
{
    public const int LayoutVersion = 1;
    public static readonly IReadOnlyList<string> Primary = new[] { "dd2_city", "dd2_farm", "dd2_forest", "dd2_coast" };
    public static readonly IReadOnlyList<string> Legacy = new[] { "crypts", "warrens", "weald", "cove" };
    /// <summary>Every place on the estate's map: DD1's four regions, where whatever stands for them is found too, and the two its story leads to.</summary>
    public static readonly IReadOnlyList<string> Places = Legacy.Concat(new[] { QuestBoard.DarkestDungeon, QuestBoard.Town }).ToArray();
    /// <summary>Where on the map an area lies.</summary>
    public static string PlaceOf(string zone) => zone != null && IsRegion(zone) ? ZoneBase.Of(zone) : zone;
    public static IEnumerable<string> Options => Primary.Concat(Legacy).Concat(ZoneBase.ExtraZones.Except(Primary).OrderBy(z => z, StringComparer.Ordinal));
    /// <summary>Whether a place is one of the estate's regions. DD1's story leads to two that are not: the Mountain, and the Hamlet itself once brigands are at the
    /// door. Those have no level, no switch among the options and no quests of the week.</summary>
    public static bool IsRegion(string zone) => zone is not (QuestBoard.DarkestDungeon or QuestBoard.Town);
    public static string MainFor(string dd1Zone) => Primary.FirstOrDefault(z => ZoneBase.Of(z) == dd1Zone);
    public static bool Enabled(Estate estate, string zone) => estate.Toggles.TryGetValue("zone." + zone, out bool on) ? on : Primary.Contains(zone);
    public static int UnlockAfter(Dd1Campaign dd1, string zone) => dd1.ZoneUnlocks.TryGetValue(ZoneBase.Of(zone), out int after) ? after : 1;
    public static bool Unlocked(Estate estate, Dd1Campaign dd1, string zone) => estate.QuestsCompleted >= UnlockAfter(dd1, zone);
    public static IEnumerable<string> Open(Estate estate, Dd1Campaign dd1) => Options.Where(z => Enabled(estate, z) && Unlocked(estate, dd1, z)).Distinct();

    /// <summary>Enabled destinations sharing a map position, native first. Locked areas remain visible so their
    /// unlock requirement can be shown. This does not merge their campaign identities or progress. The Mountain is always
    /// in sight, the Hamlet only while a quest is to be done there.</summary>
    public static IReadOnlyList<string> AtLocation(Estate estate, string location) =>
        IsRegion(location) ? Options.Where(z => ZoneBase.Of(z) == location && Enabled(estate, z)).Distinct().ToList()
            : location == QuestBoard.DarkestDungeon || estate.Quests.Any(q => q.Dungeon == location) ? new[] { location } : Array.Empty<string>();

    // The intro/crow story survives in a native region when the original area is disabled. DD1 boss chains stay optional.
    public static string StoryRegion(Estate estate, PlotQuest plot) =>
        (plot.Id == "plot_tutorial_crypts" || Shrieker.IsPerch(plot.Id)) && !Enabled(estate, plot.Dungeon)
            ? MainFor(plot.Dungeon) ?? plot.Dungeon : plot.Dungeon;

    public static bool Migrate(Estate estate, Dd1Campaign dd1)
    {
        if (estate.RegionLayoutVersion >= LayoutVersion) return false;
        foreach (var legacy in Legacy)
        {
            string main = MainFor(legacy);
            if (main != null && estate.ZoneXp.TryGetValue(legacy, out int oldXp))
                estate.ZoneXp[main] = Math.Max(oldXp, estate.ZoneXp.TryGetValue(main, out int nativeXp) ? nativeXp : 0);
        }
        foreach (var quest in estate.Quests)
        {
            if (Enabled(estate, quest.Dungeon)) continue;
            if (!quest.IsPlot && MainFor(quest.Dungeon) is { } main) quest.Dungeon = main;
            else if (dd1.Goals?.Plot.FirstOrDefault(p => p.Id == quest.PlotId) is { } plot) quest.Dungeon = StoryRegion(estate, plot);
        }
        estate.Quests.RemoveAll(q => IsRegion(q.Dungeon) && !Enabled(estate, q.Dungeon));
        if (estate.Quests.Count == 0) estate.Quests = QuestBoard.Generate(estate, dd1);
        else
            foreach (var plot in QuestBoard.PlotOffers(estate, dd1, Open(estate, dd1)))
                if (!estate.Quests.Any(q => q.PlotId == plot.PlotId)) estate.Quests.Add(plot);
        estate.RegionLayoutVersion = LayoutVersion;
        return true;
    }
}
