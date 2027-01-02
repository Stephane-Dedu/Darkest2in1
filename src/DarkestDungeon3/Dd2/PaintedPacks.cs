using System;
using System.Collections.Generic;
using System.IO;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>The painted packs: where they lie, which regions have one, and which scenery a quest gets because of it.</summary>
internal static class PaintedPacks
{
    private static readonly Dictionary<string, bool> Known = new();
    private static bool _wanted;

    /// <summary>Their folder: the one the settings name, or the plugin's own.</summary>
    internal static string Root
    {
        get
        {
            string chosen = Plugin.PaintedSceneryPath?.Value;
            if (chosen == null || chosen.Length <= 0)
                return Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location) ?? ".", "data", "expedition-painted");
            return chosen;
        }
    }

    /// <summary>The region whose places this quest shows. The parts of the Darkest Dungeon have painted places only: without
    /// that pack DD1's own paintings stand there.</summary>
    internal static string Scenery(QuestOffer quest)
    {
        string region = RegionalScenery.Of(quest);
        return RegionalScenery.For(region) is { PaintedOnly: true } && !Paints(region) ? quest.Dungeon : region;
    }

    /// <summary>The region's places are painted ones, and the settings want them.</summary>
    internal static bool Paints(string region)
    {
        bool wanted = Plugin.PaintedScenery?.Value == true && Plugin.Expedition3D?.Value == true;
        if (_wanted != wanted) Known.Clear();
        _wanted = wanted;
        if (region == null || !wanted) return false;
        if (!Known.TryGetValue(region, out bool has)) Known[region] = has = Has(region);
        return has;
    }

    internal static bool Has(string region)
    {
        if (Plugin.PaintedScenery?.Value != true || region == null
            || !SystemInfo.SupportsTextureFormat(TextureFormat.BC7))
            return false;
        try { return PackFiles.Exists(Path.Combine(Root, region, "view.json")); }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("[expedition3d] " + region + " painted pack: " + ex.Message
                + "; using the earlier scenery");
            return false;
        }
    }

    /// <summary>How many pixels the scenery's picture has for each of the window's.</summary>
    internal static float Detail => Mathf.Clamp(Plugin.SceneryDetail?.Value ?? 2f, 1f, 3f);
}
