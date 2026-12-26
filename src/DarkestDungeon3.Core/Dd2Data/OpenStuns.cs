using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Dd2Data;

/// <summary>
/// The owner's rule for the heroes' stuns: DD2 lets most of them work only on a target with a Combo token; here they
/// simply stun, as in DD1. The daze such a skill gave instead goes with it (a stun takes its place in DD2 too), and the
/// target keeps its Combo when nothing else in the skill feeds on it.
/// </summary>
public static class OpenStuns
{
    private const string Needs = "combo_add_1_", Stun = "add_1_stun", Daze = "add_1_daze";

    /// <summary>The lines of a skill's ActorDataEffects ("key,effect,effect,"), changed or as they were.</summary>
    public static List<string[]> Rewrite(List<string[]> lines)
    {
        bool Asks(string effect) => effect.StartsWith(Needs + "stun", StringComparison.Ordinal)
            || effect.StartsWith(Needs + "daze", StringComparison.Ordinal);
        if (lines == null || !lines.Any(line => line.Skip(1).Any(Asks))) return lines;
        var open = lines.Select(line => line.Select((word, i) =>
            i > 0 && Asks(word) ? word.Substring("combo_".Length) : word).ToArray()).ToList();
        var effects = open.SelectMany(line => line.Skip(1)).ToList();
        bool stuns = effects.Any(e => e.StartsWith(Stun, StringComparison.Ordinal));
        bool feeds = effects.Any(e => e.StartsWith("combo_", StringComparison.Ordinal));
        bool Stays(string effect) => !(stuns && (effect == Daze || effect.StartsWith("no_combo_" + Daze, StringComparison.Ordinal)))
            && (feeds || !effect.StartsWith("end_combo", StringComparison.Ordinal));
        return open.Select(line => line.Where((word, i) => i == 0 || Stays(word)).ToArray())
            .Where((line, i) => line.Skip(1).Any(word => word.Length > 0) || !lines[i].Skip(1).Any(word => word.Length > 0)).ToList();
    }

    /// <summary>The same for DD2's own text of the element.</summary>
    public static string Rewrite(string text)
    {
        if (string.IsNullOrEmpty(text) || text.IndexOf(Needs, StringComparison.Ordinal) < 0) return text;
        var lines = text.Replace("\r", "").Split('\n').Select(line => line.Split(',')).ToList();
        var open = Rewrite(lines);
        return ReferenceEquals(open, lines) ? text : string.Join("\n", open.Select(line => string.Join(",", line)));
    }
}
