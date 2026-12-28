using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using DarkestDungeon3.Core.Dd1;

namespace DarkestDungeon3.Runtime;

/// <summary>
/// DD1's own English strings (localization/*.string_table.xml, which hold every language: we read the English
/// block), looked up by id. Loaded per table on first use.
/// </summary>
internal static class Dd1Text
{
    private static readonly Dictionary<string, Dictionary<string, string>> Tables = new();
    private static readonly Regex Entry = new("<entry id=\"([^\"]+)\"><!\\[CDATA\\[(.*?)\\]\\]></entry>", RegexOptions.Singleline | RegexOptions.Compiled);

    public static void Prepare(Dd1Install dd1)
    {
        var array = new[] { "miscellaneous", "heroes", "party_names", "curios", "PSN" };
        foreach (var table in array)
        {
            try { Tables[table] = Load(dd1, table); }
            catch (IOException ex)
            {
                Plugin.Log.LogWarning("[text] " + table + " is left for its first use: " + ex.Message);
            }
        }
    }

    public static string Get(string table, string id)
    {
        // A request before content is ready must not permanently cache an empty table.
        if (Session.Current?.Dd1 == null) return null;
        if (!Tables.TryGetValue(table, out var strings))
            using (FrameTally.Time("DD1's words read")) strings = (Tables[table] = Load(Session.Current.Dd1, table));
        return id != null && strings.TryGetValue(id, out var s) ? s : null;
    }

    /// <summary>Every text DD1 keeps under one id (the loading screens' tips share theirs).</summary>
    public static IReadOnlyList<string> All(string table, string id)
    {
        var texts = new List<string>();
        for (string s = Get(table, id); s != null; s = Get(table, id + "#" + texts.Count)) texts.Add(s);
        return texts;
    }

    private static Dictionary<string, string> Load(Dd1Install dd1, string table)
    {
        var strings = new Dictionary<string, string>();
        string path = dd1.PathOf("localization", table + ".string_table.xml");
        if (!File.Exists(path))
        {
            foreach (var item in dd1.DlcFolders())
            {
                string candidate = Path.Combine(item, "localization", table + ".string_table.xml");
                if (File.Exists(candidate))
                {
                    path = candidate;
                    break;
                }
            }
        }
        if (!File.Exists(path)) return strings;
        string xml = File.ReadAllText(path);
        int start = xml.IndexOf("<language id=\"english\"", StringComparison.Ordinal);
        int end = start >= 0 ? xml.IndexOf("</language>", start, StringComparison.Ordinal) : -1;
        string block = start >= 0 && end > start ? xml.Substring(start, end - start) : xml;
        foreach (Match m in Entry.Matches(block))
        {
            string id = m.Groups[1].Value;
            for (int n = 1; strings.ContainsKey(id); n++) id = m.Groups[1].Value + "#" + n;
            strings[id] = m.Groups[2].Value.Trim();
        }
        return strings;
    }

    /// <summary>A camping skill's DD1 name ("Encourage"), else a tidied id.</summary>
    public static string CampSkillName(string id)
    {
        var s = Get("heroes", "camping_skill_name_" + id);
        return s != null ? System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s.ToLowerInvariant()) : Ui.HamletUi.Pretty(id);
    }
}
