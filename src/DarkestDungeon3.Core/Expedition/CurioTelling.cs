using System.Collections.Generic;

namespace DarkestDungeon3.Core.Expedition;

/// <summary>Under which names DD1 keeps what it says about a curio's outcome (localization/curios.string_table.xml): by the
/// curio, the item laid on it and the kind of outcome.</summary>
public static class CurioTelling
{
    /// <summary>The names to look for, the closest one first.</summary>
    /// <param name="id">Whose words they are: the curio's own id, or that of the curio it borrows them from.</param>
    public static IEnumerable<string> Keys(CurioReport report, string id)
    {
        if (report == null || id == null) yield break;
        string of = "str_curio_" + id + "_";
        string outcome = report.OutcomeType switch
        {
            "Scouting" => "scout",
            "Quest" => "loot",              // the objects of a quest have only this
            "NeedsItem" or null => null,
            var type => type.ToLowerInvariant(),
        };
        if (outcome == null) yield break;
        if (outcome == "purge" && report.Purged == null) yield return "str_curio_no_negative_quirks_to_remove";
        string item = report.ItemUsed?.Substring(report.ItemUsed.IndexOf('+') + 1);
        if (item is "food" or "provision") item = "provisions";
        if (item != null)
        {
            if (report.Summoned != null) yield return $"{of}{item}_{outcome}_{report.Summoned}";
            yield return $"{of}{item}_{outcome}";
            yield return of + item;
            yield break;                    // never the words for bare hands
        }
        if (outcome == "effect" && report.Effects.Count > 0) yield return of + "effect_" + report.Effects[0].ToLowerInvariant().Replace(' ', '_');
        yield return of + outcome;
    }
}
