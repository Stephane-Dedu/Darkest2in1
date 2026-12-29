using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>
/// The order in which a region of DD2 sends its bosses, and what they open. One line of three: an apprentice's, a veteran's
/// and a champion's quest, each after the one before it, so that no region ever has more than one of them on the board. The
/// last is the region's master. He leaves a trophy, and every trophy opens the next of the Darkest Dungeon's quests,
/// whichever region it comes from. Then the boss beside the line has his one quest.
/// </summary>
public static class LairLine
{
    public const int Version = 1;
    private const int Last = 3;

    /// <summary>Whether this step of a region's line is behind the campaign. Campaigns from before the altars met the
    /// region's master at every step; that counts.</summary>
    public static bool Won(Estate estate, string zone, int tier) =>
        estate.CompletedPlotQuests.Contains($"region_{zone}_altar_{tier}") || estate.CompletedPlotQuests.Contains($"region_{zone}_boss_{tier}");

    /// <summary>Whether a region of this level sends word of this boss now.</summary>
    public static bool Ready(Estate estate, string zone, LairBoss boss, int tier, int zoneLevel) =>
        zoneLevel >= boss.ZoneLevel(tier) && (boss.Second ? Won(estate, zone, Last) : tier == 1 || Won(estate, zone, tier - 1));

    /// <summary>The trophies the campaign has brought home: the region and what its master left there.</summary>
    public static IReadOnlyList<(string Zone, string Item)> Trophies(Estate estate) =>
        (from master in Masters()
         where estate.CompletedPlotQuests.Contains(master.Boss.QuestId(master.Zone, Last))
         select (master.Zone, master.Boss.Trophy)).ToList();

    /// <summary>The trophy that waits at the end of this quest, or null: a region's master leaves it at his strongest.</summary>
    public static string TrophyOf(QuestOffer quest) =>
        ZoneBase.BossOf(quest) is { Trophy: { } trophy } master && quest.PlotId == master.QuestId(quest.Dungeon, Last) ? trophy : null;

    /// <summary>The regions' masters, who leave a trophy at their strongest.</summary>
    public static IEnumerable<(string Zone, LairBoss Boss)> Masters() =>
        from zone in CampaignRegions.Primary
        from boss in ZoneBase.BossesOf(zone)
        where boss.Trophy != null
        select (zone, boss);

    /// <summary>Whether the Darkest Dungeon's next quest is open: a trophy for each but the last. DD1's own dungeons have none; there it
    /// opens as in DD1, with the first of them that has reached its last levels.</summary>
    public static bool MountainReady(Estate estate, Dd1Campaign dd1, IEnumerable<string> open)
    {
        // Four masters, five quests: the last trophy opens the fourth quest, and that one the last.
        int needed = Math.Min(Confessions.Won(estate) + 1, Math.Max(1, Masters().Count()));
        return estate.MountainOpen || Trophies(estate).Count >= needed
            || open.Any(z => !ZoneBase.IsExtra(z) && Level(estate, dd1, z) >= QuestBoard.DarkestDungeonAt);
    }

    internal static int Level(Estate estate, Dd1Campaign dd1, string zone) => dd1.ZoneLevel(estate.ZoneXp.TryGetValue(zone, out int xp) ? xp : 0);

    /// <summary>A campaign from before the altars: what was open stays open, and this week's board gets the bosses the
    /// regions have now.</summary>
    public static bool Migrate(Estate estate, Dd1Campaign dd1)
    {
        if (estate.LairPlan >= Version) return false;
        estate.LairPlan = Version;
        estate.MountainOpen = CampaignRegions.Open(estate, dd1).Any(z => Level(estate, dd1, z) >= QuestBoard.DarkestDungeonAt)
            || estate.CompletedPlotQuests.Any(id => id.StartsWith("plot_darkest_dungeon", StringComparison.Ordinal));
        if (dd1.Goals == null || estate.Quests.Count == 0) return true;
        var now = QuestBoard.PlotOffers(estate, dd1, CampaignRegions.Open(estate, dd1)).Where(IsLair).ToList();
        estate.Quests.RemoveAll(q => IsLair(q) && now.All(n => n.PlotId != q.PlotId));
        estate.Quests.AddRange(now.Where(n => estate.Quests.All(q => q.PlotId != n.PlotId)));
        return true;
    }

    private static bool IsLair(QuestOffer quest) => quest.IsPlot && quest.PlotId?.StartsWith("region_", StringComparison.Ordinal) == true;
}
