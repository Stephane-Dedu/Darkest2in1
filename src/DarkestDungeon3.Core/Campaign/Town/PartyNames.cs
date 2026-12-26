using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Dd1;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Campaign.Town;

/// <summary>
/// DD1 has a name for some four hundred parties ("The Usual Suspects": a vestal, a plague doctor, a highwayman and a
/// crusader). Its lists (shared/party_name, and the DLC's own) give the four classes from the back rank to the front;
/// the words are in party_names.string_table.xml under "party_name_&lt;id&gt;".
/// </summary>
public sealed class PartyNames
{
    private readonly List<(string Id, string[] Classes)> _names = new();

    public int Count => _names.Count;

    public static PartyNames Load(Dd1Install dd1)
    {
        var all = new PartyNames();
        var files = new List<string>();
        string own = dd1.PathOf("shared", "party_name", "party_name_library.json"), dlc = dd1.PathOf("dlc");
        if (File.Exists(own)) files.Add(own);
        if (Directory.Exists(dlc)) files.AddRange(Directory.GetFiles(dlc, "*.party_name_library.json", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal));
        foreach (string file in files)
            foreach (var name in JToken.Parse(File.ReadAllText(file))["party_names"] ?? new JArray())
                if (name["required_hero_class"] is JArray classes) all._names.Add(((string)name["id"], classes.Select(c => (string)c).ToArray()));
        return all;
    }

    /// <summary>The id of the party's name, or null. The four may stand in any order; some have several names, and then
    /// the one whose order is theirs is meant.</summary>
    /// <param name="backToFront">The classes of the party, from the last rank to the first.</param>
    public string Of(IReadOnlyList<string> backToFront)
    {
        string any = null, key = Key(backToFront);
        foreach (var (id, classes) in _names)
        {
            if (Key(classes) != key) continue;
            if (classes.SequenceEqual(backToFront)) return id;
            any ??= id;
        }
        return any;
    }

    private static string Key(IEnumerable<string> classes) => string.Join(" ", classes.OrderBy(c => c, StringComparer.Ordinal));
}
