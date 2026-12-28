using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>
/// DD1's great crow. It carries off the trinkets that dead heroes leave on the road. Once eight lie in its nest it shows
/// itself: a quest to its perch (plot_trinket_retention_*) comes on the board, the harder the rarer its best piece, and
/// whoever returns alive brings the eight rarest home, won or not. If nobody goes, they lie in the nest again when the board
/// is made anew.
/// </summary>
public static class Shrieker
{
    /// <summary>The bird and its nest, by DD1's names (every level draws them alike).</summary>
    public static readonly string[] Monsters = { "nest_A", "crow_A" };

    public static bool Steals(PlotQuest plot) => plot.KeepsTrinkets > 0;

    /// <summary>Its perch and the prize it shows off: quests in DD1's Weald, or in the region that stands there.</summary>
    public static bool IsPerch(string plotId) => plotId != null
        && (plotId.StartsWith("plot_trinket_retention", StringComparison.Ordinal) || plotId == "plot_crow_trinket");

    /// <summary>Another quest to the perch, if there is reason for one and none is on the board.</summary>
    /// <param name="rarity">DD1's rarity of a trinket.</param>
    /// <param name="zones">The regions that can be reached.</param>
    public static void Show(Estate estate, Dd1Campaign dd1, Func<string, string> rarity, IEnumerable<string> zones)
    {
        if (rarity == null || dd1?.Goals == null || estate.Quests.Any(q => q.Stolen.Count > 0)) return;
        if (Offer(estate, dd1, rarity, zones) is { } perch) estate.Quests.Add(perch);
    }

    private static QuestOffer Offer(Estate estate, Dd1Campaign dd1, Func<string, string> rarity, IEnumerable<string> zones)
    {
        int Rank(string kind) => dd1.TrinketRarities.IndexOf(kind) is var at && at >= 0 ? at : int.MaxValue;
        var hoard = estate.Nest.OrderBy(t => Rank(rarity(t))).ThenBy(t => t, StringComparer.Ordinal).ToList();
        if (hoard.Count == 0) return null;
        int best = Rank(rarity(hoard[0]));
        var open = new HashSet<string>(zones);
        var plot = dd1.Goals.Plot.Where(Steals).OrderBy(p => Rank(p.KeepsFrom))
            .FirstOrDefault(p => hoard.Count >= p.KeepsTrinkets && best <= Rank(p.KeepsFrom) && open.Contains(CampaignRegions.StoryRegion(estate, p)));
        if (plot == null) return null;
        var offer = QuestBoard.PlotOffer(estate, dd1, plot);
        offer.Stolen = hoard.Take(plot.KeepsTrinkets).ToList();
        foreach (string trinket in offer.Stolen)
        {
            estate.Nest.Remove(trinket);
            offer.Rewards.Add(new Reward("trinket", 1, trinket));
        }
        return offer;
    }

    /// <summary>These quests leave the board: what they would have won back stays with the crow.</summary>
    public static void TakeBack(Estate estate, IEnumerable<QuestOffer> quests)
    {
        foreach (var quest in quests.Where(q => q.Stolen.Count > 0))
        {
            estate.Nest.AddRange(quest.Stolen);
            quest.Stolen = new List<string>();
        }
    }
}
