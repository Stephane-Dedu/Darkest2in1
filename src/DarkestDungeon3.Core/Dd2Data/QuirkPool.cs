using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Dd2Data;

/// <summary>
/// The quirks a hero can bring home from a quest: those DD2 hands out at its inns, the common ones more often than the rare
/// ones, and its general diseases. As in DD1 nobody gets what contradicts a quirk they have.
/// </summary>
public static class QuirkPool
{
    private const int Common = 3, Rare = 1;

    /// <param name="foes">DD1's quirks that exclude each other (incompatible_quirks), by DD1's ids.</param>
    public static string Draw(IEnumerable<Dd2Quirk> quirks, IReadOnlyDictionary<string, List<string>> foes, bool positive, bool disease,
                              string classId, IReadOnlyCollection<string> held, Rng rng)
    {
        var pool = quirks.Select(q => (Quirk: q, Weight: Weight(q, positive, disease)))
            .Where(p => p.Weight > 0 && p.Quirk.CanGenerate(classId) && !held.Contains(p.Quirk.Id) && !held.Any(h => Contradict(h, p.Quirk.Id, foes)))
            .OrderBy(p => p.Quirk.Id, StringComparer.Ordinal).ToList();
        int all = pool.Sum(p => p.Weight);
        if (all == 0) return null;
        int at = rng.Next(all);
        foreach (var (quirk, weight) in pool)
            if ((at -= weight) < 0) return quirk.Id;
        return null;
    }

    private static int Weight(Dd2Quirk q, bool positive, bool disease)
    {
        if (disease) return q.IsDisease && q.Tags.Contains("disease_general") ? Common : 0;
        if (q.IsDisease || (positive ? !q.IsPositive : !q.IsNegative)) return 0;
        string kind = positive ? "pos_inn_" : "neg_inn_";
        return q.Tags.Contains(kind + "normal") ? Common : q.Tags.Contains(kind + "rare") ? Rare : 0;
    }

    /// <summary>Tough and fragile, on and off guard; whoever fears the swine does not hate them too.</summary>
    public static bool Contradict(string a, string b, IReadOnlyDictionary<string, List<string>> foes)
    {
        string first = Bare(a), second = Bare(b);
        if (foes != null && (foes.TryGetValue(first, out var not) && not.Contains(second) || foes.TryGetValue(second, out not) && not.Contains(first)))
            return true;
        return Feared(first) is { } fear && Hunted(second) == fear || Feared(second) is { } other && Hunted(first) == other;

        static string Feared(string quirk) => After(quirk, "fear_of_");
        static string Hunted(string quirk) => After(quirk, "hatred_of_") ?? After(quirk, "slayer_of_");
        static string After(string quirk, string start) => quirk.StartsWith(start, StringComparison.Ordinal) ? quirk.Substring(start.Length).TrimEnd('s') : null;
    }

    /// <summary>DD2's id of one of DD1's quirks or diseases, when both games have it, or null.</summary>
    /// <param name="may">Which of DD2's may be had.</param>
    public static string SameIn(IReadOnlyDictionary<string, Dd2Quirk> dd2, string dd1Id, Func<Dd2Quirk, bool> may) =>
        new[] { dd1Id, "quirk_" + dd1Id, "quirk_" + dd1Id + "_pos", "quirk_" + dd1Id + "_neg", "disease_" + dd1Id,
                dd1Id.StartsWith("the_", StringComparison.Ordinal) ? "disease_" + dd1Id.Substring(4) : dd1Id }
            .FirstOrDefault(id => dd2.TryGetValue(id, out var quirk) && may(quirk));

    /// <summary>DD1's id of a quirk both games have: "quirk_tough_pos" is DD1's "tough".</summary>
    internal static string Bare(string id)
    {
        if (id.StartsWith("quirk_", StringComparison.Ordinal)) id = id.Substring(6);
        return id.EndsWith("_pos", StringComparison.Ordinal) || id.EndsWith("_neg", StringComparison.Ordinal) ? id.Substring(0, id.Length - 4) : id;
    }
}
