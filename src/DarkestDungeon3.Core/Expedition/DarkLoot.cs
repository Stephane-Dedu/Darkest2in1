using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Dd1;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Expedition;

/// <summary>
/// What DD1 lays on top for a party that goes without light (<c>loot/darkness_overrides.loot.json</c>): one more draw
/// from a loot table, likelier the darker it is, after a won fight and in a chest.
/// </summary>
public sealed class DarkLoot
{
    public const string Battle = "battle", Chest = "chest";

    /// <summary>DD1's table of gold and gems: three parts to one.</summary>
    private const string Purse = "B";

    private readonly Dictionary<string, List<(float From, float Chance, List<string> Codes)>> _rows = new();

    public static DarkLoot Load(Dd1Install dd1)
    {
        var loot = new DarkLoot();
        string path = dd1.PathOf("loot", "darkness_overrides.loot.json");
        if (!File.Exists(path)) return loot;
        foreach (var kind in JToken.Parse(File.ReadAllText(path))["darkness_bonuses"] ?? new JArray())
            loot._rows[(string)kind["key"]] = kind["data"].Select(row => ((float)row["darkness"], (float)row["chance"],
                row["codes"].Select(code => (string)code).ToList())).OrderBy(row => row.Item1).ToList();
        return loot;
    }

    /// <summary>The tables to draw from once more at this light (0 to 100). Empty when the party's luck is out.</summary>
    public IReadOnlyList<string> Bonus(string kind, float light, Rng rng)
    {
        if (!_rows.TryGetValue(kind, out var rows) || rows.Count == 0) return new List<string>();
        var (_, chance, codes) = rows.LastOrDefault(row => light >= row.From) is { Codes: not null } row ? row : rows[0];
        return rng.Chance(chance) ? codes : new List<string>();
    }

    /// <summary>
    /// What a fight leaves besides the monsters' own loot. DD2's fights last longer than DD1's and there are as many of
    /// them in a quest, so each one worth the name pays a purse of gold or gems of its own (the owner's wish for more of
    /// both); nobody goes home from a won fight with empty hands.
    /// </summary>
    public List<LootDrop> AfterFight(LootTables tables, int enemies, float light, int difficulty, string zone, Rng rng)
    {
        var codes = Bonus(Battle, light, rng).ToList();
        if (enemies != 1) codes.Add(Purse);
        return codes.Where(tables.Has).SelectMany(code => tables.Roll(code, 1, difficulty, zone, rng)).ToList();
    }

    /// <summary>What DD1 finds deeper down in a chest opened without much light.</summary>
    public List<LootDrop> InChest(LootTables tables, float light, int difficulty, string zone, Rng rng) =>
        Bonus(Chest, light, rng).Where(tables.Has).SelectMany(code => tables.Roll(code, 1, difficulty, zone, rng)).ToList();
}
