using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>
/// What the heroes say. DD1's dialogue keeps several lines under one id: "leper+str_afflicted_selfish" are the Leper's own,
/// "str_afflicted_selfish" anybody's. The classes of its add-ons bring theirs in tables of their own.
/// </summary>
public sealed class HeroLines
{
    private readonly Dictionary<string, List<string>> _lines = new(StringComparer.Ordinal);

    public int Count => _lines.Values.Sum(l => l.Count);

    /// <summary>The lines of DD1 and its add-ons, and of the heroes DD1 doesn't know.</summary>
    public static HeroLines Load(Dd1Install dd1)
    {
        var lines = new HeroLines();
        var tables = new List<string> { dd1.PathOf("localization", "dialogue.string_table.xml") };
        foreach (var folder in dd1.DlcFolders().Concat(dd1.DlcFeatures()).Select(d => Path.Combine(d, "localization")).Where(Directory.Exists))
            tables.AddRange(Directory.GetFiles(folder, "*.string_table.xml").OrderBy(p => p, StringComparer.Ordinal));
        foreach (string table in tables.Where(File.Exists)) lines.Read(File.ReadAllText(table));
        VilhelmLines.AddTo(lines);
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

    public void Add(string id, string line)
    {
        line = line.Trim();
        // DD1 marks the acts its afflictions never do with a note to itself.
        if (id.IndexOf("str_", StringComparison.Ordinal) < 0 || line.Length == 0 || line.Contains("<--ERROR")) return;
        if (!_lines.TryGetValue(id, out var said)) _lines[id] = said = new List<string>();
        if (!said.Contains(line)) said.Add(line);
    }

    /// <summary>One of the lines a hero has for an occasion: their own, else anybody's; null when DD1 has none.</summary>
    /// <param name="occasion">DD1's name of it without "str_": "afflicted", "bark_deathsdoor".</param>
    /// <param name="trait">The affliction or virtue it depends on, or null.</param>
    public string Pick(string heroClass, string occasion, string trait, Rng rng)
    {
        string id = "str_" + occasion;
        foreach (string known in trait == null ? new[] { id } : new[] { id + "_" + trait, id })
            foreach (string whose in new[] { heroClass + "+" + known, known })
                if (_lines.TryGetValue(whose, out var said)) return rng.Pick(said);
        return null;
    }
}
