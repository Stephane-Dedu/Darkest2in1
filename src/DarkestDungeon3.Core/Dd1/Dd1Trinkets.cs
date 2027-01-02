using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>DD1 identity and restrictions, without substituting DD2 items or translating effects.</summary>
public sealed class Dd1Trinket
{
    public string Id { get; }
    public string Rarity { get; }
    /// <summary>The rarity its border and its page show.</summary>
    public string Look { get; }
    /// <summary>The set it is a piece of, or null.</summary>
    public string Set { get; }
    public string OriginDungeon { get; }
    public int Price { get; internal set; }
    public int Limit { get; }
    public IReadOnlyList<string> BuffIds { get; }
    public IReadOnlyList<string> HeroClasses { get; }

    internal Dd1Trinket(JObject entry)
    {
        Id = (string)entry["id"];
        HeroClasses = Strings(entry, "hero_class_requirements");
        Set = (string)entry["set_id"];
        Look = (string)entry["visual_rarity"] ?? (string)entry["rarity"];
        // A class of an expansion may have a rarity of its own. Here it is found as what it looks like, the pieces of a set as the best there is.
        Rarity = HeroClasses.Contains((string)entry["rarity"]) ? (string)entry["visual_rarity"] ?? "very_rare" : (string)entry["rarity"];
        OriginDungeon = (string)entry["origin_dungeon"];
        Price = (int?)entry["price"] ?? -1;
        Limit = (int?)entry["limit"] ?? -1;
        BuffIds = Strings(entry, "buffs");
        if (string.IsNullOrWhiteSpace(Id) || string.IsNullOrWhiteSpace(Rarity)
            || OriginDungeon == null || Price < 0 || Limit < 0)
            throw new FormatException("Incomplete DD1 trinket identity: " + Id);
    }

    private static IReadOnlyList<string> Strings(JObject entry, string key)
    {
        if (entry[key] is not JArray array || array.Any(t => t.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)t)))
            throw new FormatException("Invalid DD1 trinket " + key);
        return Array.AsReadOnly(array.Values<string>().ToArray());
    }
}

/// <summary>DD1's own trinkets, and those its expansions made for the classes they brought. Exact rarity queries do not settle ownership or
/// reward weighting.</summary>
public sealed class Dd1Trinkets
{
    private static readonly HashSet<string> Keys = new(new[] { "id", "rarity", "origin_dungeon", "price", "limit", "buffs", "hero_class_requirements" }, StringComparer.Ordinal);

    private readonly Dictionary<string, Dd1Trinket> _entries = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyList<string>> _sets = new(StringComparer.Ordinal);
    public int Count => _entries.Count;
    public IEnumerable<Dd1Trinket> All => _entries.Values;
    public Dd1Trinket Get(string id) => id != null && _entries.TryGetValue(id, out var item) ? item : null;

    public IReadOnlyList<Dd1Trinket> ForRarity(string rarity) => Array.AsReadOnly(_entries.Values
        .Where(t => string.Equals(t.Rarity, rarity, StringComparison.Ordinal)).OrderBy(t => t.Id, StringComparer.Ordinal).ToArray());

    /// <summary>Those of a rarity the party may come across: every effect works in a fight here, and one made for a hero
    /// only when a class of <paramref name="classes"/> (DD1 names) can wear it.</summary>
    public List<Dd1Trinket> Finds(string rarity, Func<string, Dd1Buff> buff, ICollection<string> classes) =>
        ForRarity(rarity).Where(t => Dd1TrinketEffect.Whole(t.BuffIds.Select(buff))
            && (t.HeroClasses.Count == 0 || t.HeroClasses.Any(classes.Contains))).ToList();

    /// <summary>DD1's buffs for wearing all pieces of a set.</summary>
    public IReadOnlyList<string> SetBuffs(string set) => set != null && _sets.TryGetValue(set, out var buffs) ? buffs : Array.Empty<string>();

    public IReadOnlyList<Dd1Trinket> Pieces(string set) =>
        set == null ? Array.Empty<Dd1Trinket>() : _entries.Values.Where(t => t.Set == set).OrderBy(t => t.Id, StringComparer.Ordinal).ToArray();

    public static Dd1Trinkets Load(Dd1Install dd1)
    {
        var all = LoadBase(dd1);
        foreach (string part in dd1.Expansions)
        {
            string heroes = Path.Combine(part, "heroes"), trinkets = Path.Combine(part, "trinkets");
            if (!Directory.Exists(heroes) || !Directory.Exists(trinkets)) continue;
            var classes = new HashSet<string>(Directory.GetDirectories(heroes).Select(Path.GetFileName), StringComparer.Ordinal);
            foreach (string file in Directory.GetFiles(trinkets, "*.entries.trinkets.json")) all.Add(File.ReadAllText(file), classes);
            foreach (string file in Directory.GetFiles(trinkets, "*.sets.trinkets.json"))
                foreach (var set in JToken.Parse(File.ReadAllText(file))["sets"] ?? new JArray())
                    all._sets[(string)set["id"]] = (set["buffs"] ?? new JArray()).Values<string>().ToArray();
        }
        return all;
    }

    /// <summary>An expansion's trinkets for its own <paramref name="classes"/>. Those that do more than lend buffs (they burn up, or answer a
    /// blow) are left out: the mod would only do half of it. One that DD1 never sells costs here what others of its rarity do.</summary>
    private void Add(string json, ICollection<string> classes)
    {
        foreach (var entry in (JToken.Parse(json)["entries"] as JArray ?? new JArray()).OfType<JObject>())
        {
            if (entry.Properties().Any(p => !Keys.Contains(p.Name) && p.Name is not ("visual_rarity" or "set_id"))) continue;
            var item = new Dd1Trinket(entry);
            if (item.HeroClasses.Count == 0 || !item.HeroClasses.All(classes.Contains) || _entries.ContainsKey(item.Id)) continue;
            if (item.Price == 0) item.Price = ForRarity(item.Rarity).Select(t => t.Price).DefaultIfEmpty(0).Max();
            _entries.Add(item.Id, item);
        }
    }

    public static Dd1Trinkets LoadBase(Dd1Install dd1)
    {
        if (dd1 == null) throw new ArgumentNullException(nameof(dd1));
        return Parse(File.ReadAllText(dd1.PathOf("trinkets", "base.entries.trinkets.json")));
    }

    public static Dd1Trinkets Parse(string json)
    {
        if (JToken.Parse(json)["entries"] is not JArray entries)
            throw new FormatException("Missing DD1 trinket entries.");
        var result = new Dd1Trinkets();
        foreach (var token in entries)
        {
            if (token is not JObject entry || entry.Properties().Any(p => !Keys.Contains(p.Name)))
                throw new FormatException("Unsupported DD1 trinket definition.");
            var item = new Dd1Trinket(entry);
            if (result._entries.ContainsKey(item.Id)) throw new FormatException("Duplicate DD1 trinket: " + item.Id);
            result._entries.Add(item.Id, item);
        }
        return result;
    }
}
