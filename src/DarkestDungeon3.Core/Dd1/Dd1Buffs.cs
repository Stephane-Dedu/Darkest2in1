using System.Collections.Concurrent; // woven
using System.Globalization; // woven
using System; // woven
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>A DD1 buff (shared/buffs/*.json): one stat change and how long it lasts.</summary>
public sealed class Dd1Buff
{
    public string Id;
    public string Stat;          // combat_stat_add, combat_stat_multiply, resistance, stress_dmg_received_percent ...
    public string Sub;           // attack_rating, damage_low, poison ...
    public float Amount;
    public string DurationType;  // combat_end, quest_end, activity_end ... (null: for the expedition)
    public int Duration;
    public string Rule = "always", RuleString = "";
    public float RuleNumber;
    public bool Unless;

    public Dd1Buff Always()
    {
        var obj = (Dd1Buff)MemberwiseClone();
        obj.Rule = "always";
        obj.Unless = false;
        return obj;
    }

    internal Dd1Buff With(string id, float amount)
    {
        var obj = (Dd1Buff)MemberwiseClone();
        obj.Id = id;
        obj.Amount = amount;
        return obj;
    }

    /// <summary>Battles this buff lasts in the dungeon, or 0 if it lasts the whole expedition.</summary>
    public int Battles => DurationType == "combat_end" ? System.Math.Max(1, Duration) : 0;

    /// <summary>Town-only buffs (Abbey/Tavern stress relief) have no use in the dungeon.</summary>
    public bool InDungeon => DurationType != "activity_end" && DurationType != "idle_start_town_visit";
}

public sealed class Dd1Buffs
{
    private readonly Dictionary<string, Dd1Buff> _buffs = new(System.StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, Dd1Buff> _withAmount = new();

    public int Count => _buffs.Count;

    public static Dd1Buffs Load(Dd1Install dd1)
    {
        var lib = new Dd1Buffs();
        // The base game's buffs first, then campaign DLCs' own (the Shieldbreaker's); the first id read wins.
        var dirs = new[] { dd1.PathOf("shared", "buffs") }.Concat(dd1.DlcFolders().Select(d => Path.Combine(d, "shared", "buffs")));
        foreach (var item in new string[] { dd1.Root }.Concat(dd1.DlcFolders()).Concat(dd1.DlcFeatures())
            .Select(d => Path.Combine(d, "shared", "buffs")).Where(Directory.Exists)
            .SelectMany(d => Directory.GetFiles(d, "*.json").OrderBy(f => f, StringComparer.Ordinal)))
        {
            foreach (var b in (IEnumerable<JToken>)(JToken.Parse(File.ReadAllText(item))["buffs"] ?? new JArray()))
            {
                string id = (string)b["id"];
                if (id != null && !lib._buffs.ContainsKey(id))
                {
                    lib._buffs[id] = new Dd1Buff { Id = id, Stat = ((string)b["stat_type"]) ?? "",
                        Sub = ((string)b["stat_sub_type"]) ?? "", Amount = ((float?)b["amount"]).GetValueOrDefault(),
                        DurationType = (string)b["duration_type"], Duration = ((int?)b["duration"]).GetValueOrDefault(),
                        Rule = ((string)b["rule_type"]) ?? "always",
                        RuleString = ((string)b["rule_data"]?["string"]) ?? "",
                        RuleNumber = ((float?)b["rule_data"]?["float"]).GetValueOrDefault(),
                        Unless = (bool?)b["is_false_rule"] == true };
                }
            }
        }
        return lib;
    }

    public Dd1Buff Get(string id)
    {
        if (id == null) return null;
        if (_buffs.TryGetValue(id, out var buff) || _withAmount.TryGetValue(id, out buff)) return buff;
        int at = id.LastIndexOf(':');
        if (at <= 0 || !_buffs.TryGetValue(id.Substring(0, at), out buff)
            || !float.TryParse(id.Substring(at + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out var amount))
            return null;
        return _withAmount.GetOrAdd(id, buff.With(id, amount));
    }

    public static string Strength(string id, float amount) => id + ":" + amount.ToString("R", CultureInfo.InvariantCulture);
}
