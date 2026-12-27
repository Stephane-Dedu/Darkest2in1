using System.Collections.Generic;
using Assets.Code.Locale;
using HarmonyLib;

namespace DarkestDungeon3.Dd2;

/// <summary>The mod's own words on DD2's pages and tips, by DD2's keys. They are given where DD2 finds its own, so that it
/// fills in their colours and numbers.</summary>
[HarmonyPatch(typeof(Localization), nameof(Localization.GetLocalizedStrings))]
internal static class OwnWords
{
    private static readonly Dictionary<string, IReadOnlyList<string>> Known = new();

    internal static void Add(IEnumerable<KeyValuePair<string, string>> words)
    {
        foreach (var word in words) Known[word.Key] = new[] { word.Value };
    }

    private static bool Prefix(string key, ref IReadOnlyList<string> __result)
    {
        if (key == null || !Known.TryGetValue(key, out var words)) return true;
        __result = words;
        return false;
    }
}
