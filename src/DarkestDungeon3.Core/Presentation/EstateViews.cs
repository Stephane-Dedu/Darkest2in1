using System;
using System.Collections.Generic;
using DarkestDungeon3.Core.Campaign;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// Where the quest map's eye stands: over the whole valley, or close to one of its regions. Chosen by looking at the
/// painted valley from many places (the stand-in's order "valley"), so that each region fills the room between the quest's
/// letter and the roster.
/// </summary>
public static class EstateViews
{
    public static readonly PaintedEstate.View Valley = new(new(-2, 92, -126), new(-2, 33, 220));

    /// <summary>The eye comes down from here when the map opens.</summary>
    public static readonly PaintedEstate.View Approach = new(new(-2, 108, -176), new(-2, 37, 220));

    // The close view, and where the region's name hangs: above its roofs as the whole valley shows them.
    private static readonly Dictionary<string, (PaintedEstate.View Close, HamletLayout.Point Sign)> Regions = new(StringComparer.Ordinal)
    {
        ["warrens"] = (new(new(-30, 42, 80), new(-39, 19, 205)), new(-52.4f, 38.5f, 208)),
        ["crypts"] = (new(new(0, 70, 160), new(2, 58, 346)), new(-18.2f, 89.8f, 346)),
        ["darkestdungeon"] = (new(new(60, 112, 120), new(140, 82, 960)), new(247.7f, 92.2f, 960)),
        ["cove"] = (new(new(57, 48, 66), new(68, 14, 206)), new(54.8f, 36.1f, 206)),
        ["weald"] = (new(new(2, 16, -8), new(6, 9.5f, 80)), new(37.6f, 22.3f, 92)),
        // The Hamlet lies behind the eye. From its gate one looks up the road on which the brigands come down, with the city burning above it.
        [QuestBoard.Town] = (new(new(8, 12, -52), new(-2, 18, 200)), new(-9.5f, 34.6f, 60)),
    };

    private static readonly string[] Order = { "warrens", "crypts", "darkestdungeon", "cove", "weald", QuestBoard.Town };

    /// <summary>The places in the order in which an eye turning to the right over the valley meets them.</summary>
    public static IReadOnlyList<string> Round => Order;

    /// <summary>The view of a region from close by, or of the whole valley.</summary>
    public static PaintedEstate.View Of(string location) =>
        location != null && Regions.TryGetValue(location, out var region) ? region.Close : Valley;

    public static HamletLayout.Point Sign(string location) => Regions[location].Sign;

    /// <summary>The next of the shown regions to the right (1) or to the left (-1).</summary>
    public static string Beside(string location, int way, Func<string, bool> shown)
    {
        int at = Array.IndexOf(Order, location), all = Order.Length;
        for (int i = 1; i <= all; i++)
        {
            string next = Order[((at + way * i) % all + all) % all];
            if (next != location && shown(next)) return next;
        }
        return null;
    }
}
