using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>Small DD1 facts the Hamlet borrows: recruit names, quirk polarity, trinket prices by rarity.</summary>
public sealed class Dd1Lore
{
    public List<string> HeroNames { get; } = new();
    /// <summary>DD1's quirks and diseases by id.</summary>
    public Dictionary<string, Dd1Quirk> Quirks { get; } = new();
    /// <summary>The quirks nobody has together with this one (incompatible_quirks).</summary>
    public Dictionary<string, List<string>> QuirkFoes { get; } = new();
    public Dictionary<string, int> TrinketPriceByRarity { get; } = new();
    /// <summary>DD1's English monster names ("skeleton_arbalist_A" → "Bone Arbalist") and monster skill names ("crossbow_shot").</summary>
    public Dictionary<string, string> MonsterNames { get; } = new();
    public Dictionary<string, string> MonsterSkillNames { get; } = new();
    /// <summary>All of DD1's English strings by id ("upgrade_tree_name_abbey.meditation" → "Cloister").</summary>
    public Dictionary<string, string> Strings { get; } = new();

    /// <summary>DD1's English text for an id, or null.</summary>
    public string Text(string id) => id != null && Strings.TryGetValue(id, out var t) ? t : null;

    public static Dd1Lore Load(Dd1Install dd1)
    {
        var lore = new Dd1Lore();

        // names.string_table.xml holds every language; the English block comes first.
        var names = dd1.PathOf("localization", "names.string_table.xml");
        if (File.Exists(names))
        {
            string xml = File.ReadAllText(names);
            int english = xml.IndexOf("<language id=\"english\"", System.StringComparison.Ordinal);
            int end = english >= 0 ? xml.IndexOf("</language>", english, System.StringComparison.Ordinal) : -1;
            string block = english >= 0 && end > english ? xml.Substring(english, end - english) : xml;
            foreach (Match m in Regex.Matches(block, "id=\"hero_name_\\d+\"><!\\[CDATA\\[([^\\]]+)\\]\\]>"))
                if (!lore.HeroNames.Contains(m.Groups[1].Value)) lore.HeroNames.Add(m.Groups[1].Value);
        }

        // Every English string of DD1's string tables (their English block), and the monster and skill names. The expansions
        // have tables of their own (what a building says of their classes, what those wear): they only add to DD1's.
        string localization = dd1.PathOf("localization");
        var own = Directory.Exists(localization) ? Directory.GetFiles(localization, "*.string_table.xml") : new string[0];
        foreach (var (file, adds) in own.Select(f => (f, false)).Concat(dd1.ExpansionTexts().Select(f => (f, true))))
        {
            string xml = File.ReadAllText(file);
            int english = xml.IndexOf("<language id=\"english\"", System.StringComparison.Ordinal);
            int end = english >= 0 ? xml.IndexOf("</language>", english, System.StringComparison.Ordinal) : -1;
            if (english < 0 || end < 0) continue;
            string block = xml.Substring(english, end - english);
            foreach (Match m in Regex.Matches(block, @"<entry id=""([^""]+)""><!\[CDATA\[(.*?)\]\]>", RegexOptions.Singleline))
                if (!adds || !lore.Strings.ContainsKey(m.Groups[1].Value)) lore.Strings[m.Groups[1].Value] = m.Groups[2].Value;
        }
        foreach (var kv in lore.Strings)
        {
            if (kv.Key.StartsWith("str_monstername_", System.StringComparison.Ordinal)) lore.MonsterNames[kv.Key.Substring(16)] = kv.Value;
            else if (kv.Key.StartsWith("str_monster_skill_", System.StringComparison.Ordinal)) lore.MonsterSkillNames[kv.Key.Substring(18)] = kv.Value;
        }

        var quirks = dd1.PathOf("shared", "quirk", "quirk_library.json");
        if (File.Exists(quirks))
            foreach (var q in JToken.Parse(File.ReadAllText(quirks))["quirks"] ?? new JArray())
            {
                var quirk = Dd1Quirk.Read(q);
                lore.Quirks[quirk.Id] = quirk;
                if (q["incompatible_quirks"] is JArray { Count: > 0 } foes) lore.QuirkFoes[quirk.Id] = foes.Select(f => (string)f).ToList();
            }

        var trinkets = dd1.PathOf("trinkets", "base.entries.trinkets.json");
        if (File.Exists(trinkets))
            foreach (var g in (JToken.Parse(File.ReadAllText(trinkets))["entries"] ?? new JArray())
                     .GroupBy(t => (string)t["rarity"]))
            {
                var prices = g.Select(t => (int?)t["price"] ?? 0).Where(p => p > 1).ToList();
                if (prices.Count > 0) lore.TrinketPriceByRarity[g.Key] = (int)prices.Average();
            }
        return lore;
    }

    public string RandomName(Rng rng) => HeroNames.Count > 0 ? rng.Pick(HeroNames) : "Nameless";
}
