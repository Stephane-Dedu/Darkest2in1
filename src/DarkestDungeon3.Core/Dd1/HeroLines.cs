using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>
/// What the heroes say. DD1's dialogue keeps several lines under one id: "leper+str_afflicted_selfish" are the Leper's own,
/// "str_afflicted_selfish" anybody's. The classes of its add-ons bring theirs in tables of their own. DD2's heroes have
/// words of their own for many of the same moments; they join DD1's.
/// </summary>
public sealed class HeroLines
{
    private const string CombatLines = "GENERATED_barks_combat*.txt";

    /// <summary>DD2's name of a moment, and DD1's. The last two have no line in DD1.</summary>
    private static readonly Dictionary<string, string> SameMoment = new(StringComparer.Ordinal)
    {
        ["bark_stall"] = "combat_wastingtime",
        ["bark_stress_damage"] = "bark_increasingstress",
        ["bark_dot_bleed"] = "bark_bleeddot", ["bark_dot_blight"] = "bark_poisondot",
        ["bark_torch_decrease_to_40"] = "bark_torch_0", ["bark_torch_decrease_to_20"] = "bark_torch_1", ["bark_torch_decrease_to_0"] = "bark_torch_2",
        ["bark_deaths_door_enter"] = "bark_deathsdoor", ["bark_deaths_door_enter_ally"] = "bark_deathsdoor_ally",
        ["bark_deaths_door_survive"] = "bark_deathsdoorsurvive", ["bark_deaths_door_survive_ally"] = "bark_deathsdoorsurvive_ally",
        ["bark_crit_performed"] = "critbyhero", ["bark_crit_targeted"] = "bark_bigwound", ["bark_crit_targeted_ally"] = "bark_bigwound_ally",
        ["bark_move_back"] = "combat_knockback",
        ["bark_dot_burn"] = "bark_firedot", ["bark_dot_horror"] = "bark_stressdot",
    };

    private readonly Dictionary<string, List<string>> _dd1 = new(StringComparer.Ordinal), _dd2 = new(StringComparer.Ordinal);

    public int Count => _dd1.Values.Concat(_dd2.Values).Sum(l => l.Count);

    /// <summary>The lines of DD1 and its add-ons, and of the heroes DD1 doesn't know.</summary>
    /// <param name="dd2Texts">DD2's folder of texts (StreamingAssets/Localization/Sources), or null.</param>
    public static HeroLines Load(Dd1Install dd1, string dd2Texts = null)
    {
        var lines = new HeroLines();
        var tables = new List<string> { dd1.PathOf("localization", "dialogue.string_table.xml") };
        foreach (var folder in dd1.DlcFolders().Concat(dd1.DlcFeatures()).Select(d => Path.Combine(d, "localization")).Where(Directory.Exists))
            tables.AddRange(Directory.GetFiles(folder, "*.string_table.xml").OrderBy(p => p, StringComparer.Ordinal));
        foreach (string table in tables.Where(File.Exists)) lines.Read(File.ReadAllText(table));
        VilhelmLines.AddTo(lines);
        if (dd2Texts != null && Directory.Exists(dd2Texts))
            foreach (string file in Directory.GetFiles(dd2Texts, CombatLines, SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
                lines.ReadDd2(File.ReadAllText(file));
        return lines;
    }

    /// <summary>Take the English lines of one of DD1's string tables.</summary>
    public void Read(string xml)
    {
        const string Entry = "<entry id=\"", Text = "\"><![CDATA[", End = "]]>";
        int at = xml.IndexOf("<language id=\"english\"", StringComparison.Ordinal);
        int last = at < 0 ? -1 : xml.IndexOf("</language>", at, StringComparison.Ordinal);
        if (last < 0) return;
        while ((at = xml.IndexOf(Entry, at, last - at, StringComparison.Ordinal)) >= 0)
        {
            int id = at + Entry.Length, text = xml.IndexOf(Text, id, last - id, StringComparison.Ordinal);
            if (text < 0) return;
            int line = text + Text.Length, end = xml.IndexOf(End, line, last - line, StringComparison.Ordinal);
            if (end < 0) return;
            Add(xml.Substring(id, text - id), xml.Substring(line, end - line));
            at = end;
        }
    }

    /// <summary>Take the lines of one of DD2's tables ("bark_dot_bleed+leper=My blood flows yet."). Its heroes travel by
    /// coach; what they say of it makes no sense down here.</summary>
    public void ReadDd2(string table)
    {
        foreach (string row in table.TrimStart('\uFEFF').Split('\n'))
        {
            int text = row.IndexOf('=');
            if (text <= 0) continue;
            string id = row.Substring(0, text), line = row.Substring(text + 1).Replace("<i>", "").Replace("</i>", "").Trim();
            int whose = id.IndexOf('+');
            if (!SameMoment.TryGetValue(whose < 0 ? id : id.Substring(0, whose), out string occasion) || line.Length == 0
                || line.IndexOf("coach", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            Keep(_dd2, (whose < 0 ? "" : id.Substring(whose + 1) + "+") + "str_" + occasion, line);
        }
    }

    public void Add(string id, string line)
    {
        line = line.Trim();
        // DD1 marks the acts its afflictions never do with a note to itself.
        if (id.IndexOf("str_", StringComparison.Ordinal) < 0 && !id.StartsWith(Temptation, StringComparison.Ordinal)
            || line.Length == 0 || line.Contains("<--ERROR") || line == "INVALID") return;
        Keep(_dd1, id, line);
    }

    /// <summary>What a hero says who cannot leave a curio alone goes by another name than all the rest.</summary>
    private const string Temptation = "trigger_curio_";

    private static void Keep(Dictionary<string, List<string>> among, string id, string line)
    {
        if (!among.TryGetValue(id, out var said)) among[id] = said = new List<string>();
        if (!said.Contains(line)) said.Add(line);
    }

    /// <summary>One of the lines a hero has for an occasion: their own, else anybody's; null when there is none.</summary>
    /// <param name="occasion">DD1's name of it without "str_": "afflicted", "bark_deathsdoor".</param>
    /// <param name="trait">The affliction or virtue it depends on, or null.</param>
    public string Pick(string heroClass, string occasion, string trait, Rng rng)
    {
        string plain = occasion.StartsWith(Temptation, StringComparison.Ordinal) ? occasion : "str_" + occasion, own = heroClass + "+" + plain;
        if (trait != null && Of(own + "_" + trait) is { Count: > 0 } theirs) return rng.Pick(theirs);
        var said = Of(own);
        var anybodys = trait != null && Of(plain + "_" + trait) is { Count: > 0 } known ? known : Of(plain);
        // Where a hero has no more than a line or two of their own, they borrow one now and then instead of repeating it.
        if (said.Count > 0 && (anybodys.Count == 0 || said.Count >= Plenty || rng.Chance(OwnShare))) return rng.Pick(said);
        return anybodys.Count == 0 ? null : rng.Pick(anybodys);
    }

    private const int Plenty = 4;
    private const double OwnShare = .6;

    private List<string> Of(string id)
    {
        _dd1.TryGetValue(id, out var dd1);
        _dd2.TryGetValue(id, out var dd2);
        return dd1 == null ? dd2 ?? None : dd2 == null ? dd1 : dd1.Union(dd2).ToList();
    }

    private static readonly List<string> None = new();
}
