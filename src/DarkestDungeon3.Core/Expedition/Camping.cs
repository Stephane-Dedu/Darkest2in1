using System.Globalization; // woven
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Dd1;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Expedition;

public sealed class CampEffect
{
    public string Selection;   // self, individual, party, party_other
    public string Type;        // stress_heal_amount, health_heal_max_health_percent, buff, remove_poison...
    public string SubType;     // buff id for "buff"
    public float Amount;
    public float Chance = 1f;

    public float From;
    public List<string> Needs;

    public string BuffId
    {
        get
        {
            if (!(Type != "buff") && !string.IsNullOrEmpty(SubType))
            {
                if (Amount != 0f) return Dd1Buffs.Strength(SubType, Amount);
                return SubType;
            }
            return null;
        }
    }
}

public sealed class CampSkill
{
    public string Id;
    public int Cost;
    public int UseLimit;
    public List<CampEffect> Effects = new();
    public List<string> Classes = new();
    public int TeachCost;      // gold at the Survivalist
    public bool NeedsTarget => Effects.Any(e => e.Selection == "individual");
}

/// <summary>DD1 camping skills (<c>raid/camping/*.camping_skills.json</c>, including DLC classes).</summary>
public sealed class CampingSkills
{
    /// <summary>DD2 classes with no DD1 namesake borrow a DD1 class's camp skills.</summary>
    public static readonly Dictionary<string, string> Dd1ClassFor = new()
    {
        ["runaway"] = "arbalest",
        [Campaign.Town.ExperimentalHeroes.Vilhelm] = Campaign.Town.ExperimentalHeroes.VilhelmDonor,
    };

    public Dictionary<string, CampSkill> Skills { get; } = new();

    /// <summary>DD1: a skill listed for this many classes or more counts as shared by everyone.</summary>
    public int SharedThreshold { get; private set; } = 4;

    public HashSet<string> Religious { get; } = new HashSet<string>();

    public static CampingSkills Load(Dd1Install dd1, Dd1Buffs buffs = null)
    {
        var lib = new CampingSkills { _buffs = buffs ?? Dd1Buffs.Load(dd1) };
        var list = new List<string>();
        list.Add(dd1.PathOf("raid", "camping", "default.camping_skills.json"));
        var files = list;
        string dlc = dd1.PathOf("dlc");
        if (Directory.Exists(dlc))
            files.AddRange(Directory.GetFiles(dlc, "*.camping_skills.json", SearchOption.AllDirectories));
        foreach (var item in files.Where(File.Exists))
        {
            var jToken = JToken.Parse(File.ReadAllText(item));
            if (jToken["configuration"]?["class_specific_number_of_classes_threshold"] is JValue t)
                lib.SharedThreshold = (int)(JToken)t;
            foreach (var s in (IEnumerable<JToken>)(jToken["skills"] ?? new JArray()))
            {
                string id = (string)s["id"];
                if (!lib.Skills.TryGetValue(id, out var skill))
                {
                    skill = new CampSkill { Id = id, Cost = ((int?)s["cost"]).GetValueOrDefault(),
                        UseLimit = ((int?)s["use_limit"]) ?? 1,
                        TeachCost = ((int?)s["upgrade_requirements"]?.First?["currency_cost"]?.First?["amount"]) ?? 1750,
                        Effects = s["effects"].Select(e => new CampEffect { Selection = (string)e["selection"],
                        Type = (string)e["type"], SubType = (string)e["sub_type"], Amount = ((float?)e["amount"])
                        .GetValueOrDefault(), Chance = ((float?)e["chance"]?["amount"]) ?? 1f,
                        Needs = e["requirements"] is JArray { Count: > 0 } jArray ? jArray.Select(n => (string)n).ToList()
                        : null }).ToList() };
                    ShareRolls(skill.Effects);
                    lib.Skills[id] = skill;
                }
                foreach (var c in (IEnumerable<JToken>)(s["hero_classes"] ?? new JArray()))
                    if (!skill.Classes.Contains((string)c)) skill.Classes.Add((string)c);
            }
        }
        foreach (var cls in lib.Skills.Values.SelectMany(campSkill => campSkill.Classes).Distinct())
        {
            string info = Dd1HeroArt.Candidates(dd1, cls).Select(d => Path.Combine(d, cls + ".info.darkest"))
                .FirstOrDefault(File.Exists);
            if (info != null && DarkestFile.Load(info).Any(r => r.Type == "tag" && r.Str("id") == "religious"))
                lib.Religious.Add(cls);
        }
        return lib;
    }

    private static void ShareRolls(List<CampEffect> effects)
    {
        for (int first = 0; first < effects.Count; first++)
        {
            float sum = 0f;
            int next = first;
            while (next < effects.Count && effects[next].Chance < 1f && sum < 0.999f) sum += effects[next++].Chance;
            bool flag = next - first < 2;
            if (!flag)
            {
                bool flag2 = sum < 0.999f || sum > 1.001f ? true : false;
                flag = flag2;
            }
            if (!flag)
            {
                float from = 0f;
                while (first < next)
                {
                    effects[first].From = from;
                    from += effects[first++].Chance;
                }
                first--;
            }
        }
    }

    // ---- what the skills do, in words (DD1's camping buffs live in shared/buffs/*.json) ----

    private Dd1Buffs _buffs;

    private const string Idle = "(no effect here)";
    public const string AtDeathsDoor = "has_deaths_door_recovery_buffs";

    private static string Pct(float f) => (f >= 0 ? "+" : "") + (f * 100f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%";
    private static string Num(float f) => f.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

    private static string Say(float amount, string what) =>
        what.EndsWith(Idle) ? what : (what.StartsWith("speed") ? ((amount >= 0f ? "+" : "") + Num(amount)) : Pct(amount))
            + " " + what;

    private (float Amount, string What)? Bonus(CampEffect e)
    {
        var b = _buffs?.Get(e.BuffId);
        if (b == null) return null;
        (float Amount, string What) bonus = (b.Stat, b.Sub) switch
        {
            ("combat_stat_add", "attack_rating") => (b.Amount / 3f, "crit"),
            ("combat_stat_add", "crit_chance") => (b.Amount, "crit"),
            ("combat_stat_add", "defense_rating" or "protection_rating") => (-b.Amount, "damage taken"),
            ("combat_stat_add", "speed_rating") => (b.Amount, "speed"),
            ("combat_stat_multiply", "damage_low" or "damage_high") => (b.Amount, "damage"),
            ("combat_stat_multiply", "max_hp") => (b.Amount, "max HP"),
            ("resistance", "poison") => (b.Amount, "blight resist"),
            ("resistance", _) => (b.Amount, b.Sub + " resist"),
            ("damage_received_percent", _) => (b.Amount, "damage taken"),
            ("stress_dmg_received_percent", _) => (b.Amount, "stress taken"),
            ("hp_heal_received_percent", _) => (b.Amount, "healing received"),
            ("scouting_chance", _) => (b.Amount, "scouting"),
            ("party_surprise_chance", _) => (b.Amount, "chance the party is surprised"),
            ("monsters_surprise_chance", _) => (b.Amount, "chance to surprise monsters"),
            ("poison_chance", _) => (b.Amount, "blight resist piercing"),
            _ => (b.Amount, b.Stat.Replace('_', ' ') + " " + Idle),
        };
        bonus.What += b.Rule switch
        {
            "monsterSize" => " vs large foes",
            "in_rank" when b.RuleNumber == 0 => b.Unless ? " if not in front" : " in the front rank",
            "rangedonly" => " (ranged)",
            "meleeonly" => " (melee)",
            "firstroundonly" => " in the first round",
            "has_buff" => " while riposting",
            _ => "",
        };
        return bonus;
    }

    /// <summary>One effect in words: "-1.5 stress (ally)", "+20% damage (self)". DD1 stress counts in tenths here.</summary>
    public string Describe(CampEffect e)
    {
        var tuple = Bonus(e);
        object buff;
        if (tuple.HasValue)
        {
            var b = tuple.GetValueOrDefault();
            buff = Say(b.Item1, b.Item2);
        }
        else buff = null;
        return Describe(e, (string)buff);
    }

    private static string Describe(CampEffect e, string buff)
    {
        string text;
        switch (e.Type)
        {
            case "stress_heal_amount": text = "-" + Num(e.Amount) + " stress"; break;
            case "stress_damage_amount": text = "+" + Num(e.Amount) + " stress"; break;
            case "health_heal_max_health_percent": text = "heal " + Num(e.Amount * 100f) + "% HP"; break;
            case "health_damage_max_health_percent": text = "lose " + Num(e.Amount * 100f) + "% HP"; break;
            case "buff": text = buff ?? e.SubType; break;
            case "remove_bleed":
            case "remove_bleeding":
                text = "cure bleeding";
                break;
            case "remove_poison": text = "cure blight"; break;
            case "remove_disease": text = "cure a disease"; break;
            case "remove_deaths_door_recovery_buffs": text = null; break;
            case "refresh_camp_skill_uses": text = "camp skills can be used again"; break;
            case "reduce_ambush_chance": text = "no ambush tonight"; break;
            case "reduce_torch": text = "the torch burns down"; break;
            case "loot": text = "find supplies"; break;
            default: text = e.Type.Replace('_', ' '); break;
        }
        string what = text;
        if (what == null) return null;
        string who = e.Selection switch { "self" => "self", "individual" => "ally", "party" => "party",
            "party_other" => "others", _ => e.Selection };
        foreach (var need in e.Needs ?? new List<string>())
        {
            text = who;
            who = text + need switch { "religious" => ", if religious", "not_religious" => ", if not religious",
                "afflicted" => ", if afflicted", AtDeathsDoor => ", if at Death's Door", _ => "" };
        }
        return (e.Chance < 1f ? (Num(e.Chance * 100f) + "%: ") : "") + what + " (" + who + ")";
    }

    /// <summary>All of a skill's effects in words, paired damage-low/high buffs merged, plus how long buffs last.</summary>
    public List<string> DescribeAll(CampSkill skill)
    {
        var lines = new List<string>();
        if (skill == null) return lines;
        var bonuses = skill.Effects.Where(campEffect => 
        {
            var dd1Buff = _buffs?.Get(campEffect.BuffId);
            return dd1Buff != null && dd1Buff.Sub != "damage_high";
        }).Select(e2 => (Whose: For(e2), Bonus: Bonus(e2).Value)).ToList();
        var said = new HashSet<string>();
        foreach (var e in skill.Effects)
        {
            string sum = null;
            var tuple = Bonus(e);
            if (tuple.HasValue)
            {
                var b = tuple.GetValueOrDefault();
                if (!said.Add(b.What + For(e))) continue;
                sum = Say(bonuses.Where(o => o.Whose == For(e) && o.Bonus.What == b.What).Sum(o => o.Bonus.Amount), b.What);
            }
            string line = Describe(e, sum);
            if (line != null && !lines.Contains(line)) lines.Add(line);
        }
        int battles = skill.Effects.Select(campEffect => (_buffs?.Get(campEffect.BuffId)?.Battles).GetValueOrDefault())
            .DefaultIfEmpty(0).Max();
        if (battles > 0) lines.Add($"(buffs last {battles} battles)");
        return lines;
        static string For(CampEffect campEffect) =>
            campEffect.Selection + campEffect.Chance + string.Join(",", campEffect.Needs ?? new List<string>());
    }

    public CampSkill Get(string id) => id != null && Skills.TryGetValue(id, out var s) ? s : null;

    /// <summary>The camp skills a DD2 class can learn, via its DD1 namesake.</summary>
    public List<string> ForClass(string dd2ClassId)
    {
        string dd1Class = Dd1ClassFor.TryGetValue(dd2ClassId, out var mapped) ? mapped : dd2ClassId;
        return Skills.Values
            .Where(s => s.Classes.Contains(dd1Class) || s.Classes.Count >= SharedThreshold)
            .Select(s => s.Id).ToList();
    }

    /// <summary>DD1 heroes start knowing four of their class's camp skills.</summary>
    public List<string> Starting(string dd2ClassId, Rng rng)
    {
        var all = ForClass(dd2ClassId);
        rng.Shuffle(all);
        return all.Take(4).ToList();
    }
}

public enum Meal { None, Half, Full, Feast }

/// <summary>A camp in progress (DD1: firewood in a cleared room, 12 respite points).</summary>
public sealed class CampState
{
    public int RespiteLeft;
    public bool Ate;
    public float AmbushReduction;
    public Dictionary<string, int> Uses = new();      // "heroId:skillId" -> times used
    /// <summary>DD1 camp buffs per hero, applied as DD2 tokens at the next fights.</summary>
    public Dictionary<string, List<string>> Buffs = new();
}
