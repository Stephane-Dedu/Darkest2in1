using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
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
    /// <summary>Whoever this hero strikes burns for so much on each of their next turns.</summary>
    public int Burn;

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

    /// <summary>What the Runaway's Kindle leaves her companions with. In DD1 these are three Piles of Ash, trinkets that set on fire whoever is struck
    /// and are used up after eight blows. Here nobody has to put one on, and it lasts as many battles as eight blows do.</summary>
    public const string Embers = "dd3_embers";

    public static Dd1Buffs Load(Dd1Install dd1)
    {
        var lib = new Dd1Buffs();
        lib._buffs[Embers] = new Dd1Buff { Id = Embers, Stat = "tag_blocked", Sub = "", DurationType = "combat_end", Duration = 2, Burn = 2 };
        // The base game's buffs first, then campaign DLCs' own (the Shieldbreaker's); the first id read wins.
        foreach (var (folder, item) in dd1.Expansions.Prepend(dd1.Root)
            .Select(d => (Folder: d, Buffs: Path.Combine(d, "shared", "buffs"))).Where(d => Directory.Exists(d.Buffs))
            .SelectMany(d => Directory.GetFiles(d.Buffs, "*.json").OrderBy(f => f, StringComparer.Ordinal).Select(f => (d.Folder, f))))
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
                        Unless = (bool?)b["is_false_rule"] == true,
                        Burn = b["attack_additional_effect_ids"] is JArray { Count: > 0 } onHit ? Burning(folder, onHit) : 0 };
                }
            }
        }
        return lib;
    }

    /// <summary>The fire these effects set, which lie in the same part of DD1 as the buff that names them.</summary>
    private static int Burning(string folder, JArray effects)
    {
        string files = Path.Combine(folder, "effects");
        return !Directory.Exists(files) ? 0 : Directory.GetFiles(files, "*.effects.darkest").SelectMany(DarkestFile.Load)
            .Where(e => e.Type == "effect" && effects.Any(id => (string)id == e.Str("name"))).Sum(e => e.Int("dotBurn"));
    }

    public Dd1Buff Get(string id)
    {
        if (id == null) return null;
        if (_buffs.TryGetValue(id, out var buff) || _withAmount.TryGetValue(id, out buff)) return buff;
        if (id.StartsWith(OfTheQuest, StringComparison.Ordinal)) return FromId(id) is { } own ? _withAmount.GetOrAdd(id, own) : null;
        int at = id.LastIndexOf(':');
        if (at <= 0 || !_buffs.TryGetValue(id.Substring(0, at), out buff)
            || !float.TryParse(id.Substring(at + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out var amount))
            return null;
        return _withAmount.GetOrAdd(id, buff.With(id, amount));
    }

    public static string Strength(string id, float amount) => id + ":" + amount.ToString("R", CultureInfo.InvariantCulture);

    // ---- what a curio leaves on a hero ----

    private const string OfTheQuest = "quest/";

    // The numbers an effect may carry beside its "combat_stat_buff", and which stat of a buff each of them is.
    private static readonly (string Field, string Stat, string Sub)[] Carried =
    {
        ("damage_low_multiply", "combat_stat_multiply", "damage_low"), ("damage_high_multiply", "combat_stat_multiply", "damage_high"),
        ("attack_rating_add", "combat_stat_add", "attack_rating"), ("crit_chance_add", "combat_stat_add", "crit_chance"),
        ("defense_rating_add", "combat_stat_add", "defense_rating"), ("protection_rating_add", "combat_stat_add", "protection_rating"),
        ("speed_rating_add", "combat_stat_add", "speed_rating"),
    };

    /// <summary>The buffs an effect gives outside a fight, for the rest of the quest: those it names (.buff_ids), and those
    /// whose numbers it carries itself (.combat_stat_buff). The latter have everything in their id, so that a saved
    /// expedition still knows them.</summary>
    public static IEnumerable<string> OfEffect(DarkestRecord effect)
    {
        if (effect == null) yield break;
        foreach (string id in effect.Values("buff_ids")) yield return id;
        if (effect.Int("combat_stat_buff") == 0) yield break;
        foreach (var (field, stat, sub) in Carried)
            if (effect.Float(field) is var amount && amount != 0f) yield return Strength(OfTheQuest + stat + "/" + sub, amount);
    }

    private static Dd1Buff FromId(string id)
    {
        var parts = id.Substring(OfTheQuest.Length).Split('/', ':');
        return parts.Length == 3 && float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float amount)
            ? new Dd1Buff { Id = id, Stat = parts[0], Sub = parts[1], Amount = amount } : null;
    }
}
