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
    /// <summary>DD2 classes with no DD1 namesake borrow a DD1 class's camp skills. The Runaway has her own where DD1's expansion with her is installed.</summary>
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
                        : null }).Select(e => e.Type == "loot" && e.SubType == Ashes ? Embers : e).ToList() };
                    ShareRolls(skill.Effects);
                    lib.Skills[id] = skill;
                }
                foreach (var c in (IEnumerable<JToken>)(s["hero_classes"] ?? new JArray()))
                    if (!skill.Classes.Contains((string)c)) skill.Classes.Add((string)c);
            }
        }
        foreach (var cls in lib.Skills.Values.SelectMany(campSkill => campSkill.Classes).Distinct())
        {
            string info = dd1.HeroFolders(cls).Select(d => Path.Combine(d, cls + ".info.darkest"))
                .FirstOrDefault(File.Exists);
            if (info != null && DarkestFile.Load(info).Any(r => r.Type == "tag" && r.Str("id") == "religious"))
                lib.Religious.Add(cls);
        }
        return lib;
    }

    // DD1's three Piles of Ash are for the three others: <see cref="Dd1Buffs.Embers"/>.
    private const string Ashes = "RW_KINDLE_ASH";
    private static CampEffect Embers => new() { Selection = "party_other", Type = "buff", SubType = Dd1Buffs.Embers };

    private static void ShareRolls(List<CampEffect> effects)
    {
        for (int first = 0; first < effects.Count; first++)
        {
            float sum = 0f;
            int next = first;
            while (next < effects.Count && effects[next].Chance < 1f && sum < 0.999f) sum += effects[next++].Chance;
            if (next - first < 2 || sum is < 0.999f or > 1.001f) continue;
            float from = 0f;
            for (; first < next; first++)
            {
                effects[first].From = from;
                from += effects[first].Chance;
            }
            first--;
        }
    }

    // ---- what the skills do, in words (DD1's camping buffs live in shared/buffs/*.json) ----

    private Dd1Buffs _buffs;

    private const string Idle = "(no effect here)";
    public const string AtDeathsDoor = "has_deaths_door_recovery_buffs";

    private static string Pct(float f) => (f >= 0 ? "+" : "") + (f * 100f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%";
    private static string Num(float f) => f.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
    private static string Signed(float f) => (f >= 0f ? "+" : "") + Num(f);

    private static string Say(float amount, string what) =>
        float.IsNaN(amount) || what.EndsWith(Idle) ? what : (what.StartsWith("SPD") ? Signed(amount) : Pct(amount)) + " " + what;

    private (float Amount, string What)? Bonus(CampEffect e)
    {
        var b = _buffs?.Get(e.BuffId);
        if (b == null) return null;
        if (Dd1TrinketEffect.Adapt(b) is { Plain: true } plain) return (float.NaN, plain.Label);
        (float Amount, string What) bonus = (b.Stat, b.Sub) switch
        {
            ("combat_stat_add", "attack_rating") => (b.Amount / 3f, "CRIT"),
            ("combat_stat_add", "crit_chance") => (b.Amount, "CRIT"),
            ("combat_stat_add", "defense_rating" or "protection_rating") => (-b.Amount, "DMG Taken"),
            ("combat_stat_add", "speed_rating") => (b.Amount, "SPD"),
            ("combat_stat_multiply", "damage_low" or "damage_high") => (b.Amount, "DMG"),
            ("combat_stat_multiply", "max_hp") => (b.Amount, "MAX HP"),
            ("resistance", "poison") => (b.Amount, "Blight Resist"),
            ("resistance", _) => (b.Amount, char.ToUpperInvariant(b.Sub[0]) + b.Sub.Substring(1) + " Resist"),
            ("damage_received_percent", _) => (b.Amount, "DMG Taken"),
            ("stress_dmg_received_percent", _) => (b.Amount, "Stress"),
            ("hp_heal_received_percent", _) => (b.Amount, "Healing Received"),
            ("scouting_chance", _) => (b.Amount, "Scouting Chance"),
            ("party_surprise_chance", _) => (b.Amount, "Chance Party Surprised"),
            ("monsters_surprise_chance", _) => (b.Amount, "Chance Monsters Surprised"),
            ("poison_chance", _) => (b.Amount, "Blight Skill Chance"),
            ("ignore_protection", _) when Dd1TrinketEffect.Adapt(b) is { Idle: false } through => (through.Amount, through.Label + through.When),
            _ => (b.Amount, b.Stat.Replace('_', ' ') + " " + Idle),
        };
        bonus.What += b.Rule switch
        {
            "monsterSize" => " vs large foes",
            "in_rank" when b.RuleNumber == 0 => b.Unless ? " if not in the front rank" : " in the front rank",
            "rangedonly" => " Ranged Skills",
            "meleeonly" => " Melee Skills",
            "firstroundonly" => " on First Round",
            "has_buff" => " while riposting",
            _ => "",
        };
        return bonus;
    }

    /// <summary>One effect in DD1's words: whom it is for, then what it does. "One Companion: -15 Stress". Stress counts as in DD1, to 200.</summary>
    public string Describe(CampEffect e) => Describe(e, Bonus(e) is { } b ? Say(b.Amount, b.What) : null);

    private string Describe(CampEffect e, string buff)
    {
        string what = e.Type switch
        {
            "stress_heal_amount" => "-" + Num(e.Amount) + " Stress",
            "stress_damage_amount" => "+" + Num(e.Amount) + " Stress",
            "health_heal_max_health_percent" => "Heal " + Num(e.Amount * 100f) + "% HP",
            "health_damage_max_health_percent" => "Suffer " + Num(e.Amount * 100f) + "% HP DMG",
            "buff" => buff ?? e.SubType,
            "remove_bleed" or "remove_bleeding" => "Remove Bleeding",
            "remove_poison" => "Remove Blight",
            "remove_disease" => "Remove Disease",
            "remove_deaths_door_recovery_buffs" => null,
            "refresh_camp_skill_uses" => "Camping skills can be used again",
            "reduce_ambush_chance" => "Prevents nighttime ambush",
            "reduce_torch" => "Reduce torchlight by " + Num(e.Amount),
            "loot" when e.SubType == "KEYONLY" => "Finds a skeleton key",
            "loot" => e.SubType?.StartsWith("T") == true ? "Produces a random trinket" : "Produces a random supply item",
            _ => e.Type.Replace('_', ' '),
        };
        if (what == null) return null;
        if (e.BuffId != null && _buffs?.Get(e.BuffId)?.Battles is > 0 and var battles) what += $" ({battles} Battles)";
        foreach (var need in Enumerable.Reverse(e.Needs ?? new List<string>()))
            what = need switch { "religious" => "If religious: ", "not_religious" => "If not religious: ",
                "afflicted" => "If afflicted: ", AtDeathsDoor => "If at Death's Door: ", _ => "" } + what;
        string who = e.Selection switch { "self" => "Self Only", "individual" => "One Companion", "party" => "Party",
            "party_other" => "All Companions", _ => e.Selection };
        return who + ": " + (e.Chance < 1f ? "(" + Num(e.Chance * 100f) + "% chance) " : "") + what;
    }

    /// <summary>All of a skill's effects in words, one person's or group's after the other's, paired damage-low/high buffs merged.</summary>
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
        foreach (var e in skill.Effects.GroupBy(campEffect => campEffect.Selection).SelectMany(whose => whose))
        {
            string sum = null;
            if (Bonus(e) is { } b)
            {
                if (!said.Add(b.What + For(e))) continue;
                sum = Say(bonuses.Where(o => o.Whose == For(e) && o.Bonus.What == b.What).Sum(o => o.Bonus.Amount), b.What);
            }
            string line = Describe(e, sum);
            if (line != null && !lines.Contains(line)) lines.Add(line);
        }
        return lines;
        static string For(CampEffect campEffect) =>
            campEffect.Selection + campEffect.Chance + string.Join(",", campEffect.Needs ?? new List<string>());
    }

    public CampSkill Get(string id) => id != null && Skills.TryGetValue(id, out var s) ? s : null;

    private bool Shared(CampSkill skill) => skill.Classes.Count >= SharedThreshold;
    private bool HasOwn(string classId) => Skills.Values.Any(s => !Shared(s) && s.Classes.Contains(classId));

    /// <summary>The camp skills a DD2 class can learn, via its DD1 namesake.</summary>
    public List<string> ForClass(string dd2ClassId)
    {
        string dd1Class = Dd1ClassFor.TryGetValue(dd2ClassId, out var mapped) && !HasOwn(dd2ClassId) ? mapped : dd2ClassId;
        return Skills.Values
            .Where(s => s.Classes.Contains(dd1Class) || Shared(s))
            .Select(s => s.Id).ToList();
    }

    // What the Runaway borrowed from the Arbalest, and what she has of her own that is nearest to it.
    private static readonly Dictionary<string, string> HerOwn = new()
    {
        ["field_dressing"] = "cauterize", ["triage"] = "kindle", ["restring_crossbow"] = "play_with_fire", ["marching_plan"] = "pickpocket",
    };

    /// <summary>Until January 2027 a Runaway learned the Arbalest's skills. Whoever did has as many of her own now.</summary>
    /// <returns>Whether that changed anything.</returns>
    public bool GiveOwn(Campaign.HeroRecord hero)
    {
        if (hero.ClassId != "runaway" || !HasOwn(hero.ClassId) || !hero.CampingSkills.Any(HerOwn.ContainsKey)) return false;
        List<string> Own(List<string> skills) => skills?.Select(id => HerOwn.TryGetValue(id, out string own) ? own : id).Distinct().ToList();
        hero.CampingSkills = Own(hero.CampingSkills);
        hero.CampingBrought = Own(hero.CampingBrought);
        return true;
    }

    /// <summary>A newcomer knows one of the skills that everybody can learn and two of their class's own (DD1's <c>generation</c>, the same in
    /// every hero's file), and an experienced one <paramref name="more"/>. DD1's first two heroes have theirs <paramref name="given"/>.</summary>
    public List<string> Starting(string dd2ClassId, Rng rng, int more = 0, IReadOnlyList<string> given = null)
    {
        var all = ForClass(dd2ClassId);
        rng.Shuffle(all);
        bool Shared(string id) => this.Shared(Skills[id]);
        var known = (given ?? new List<string>()).Where(all.Contains).ToList();
        void Add(IEnumerable<string> ids, int most) => known.AddRange(ids.Except(known).Take(most - known.Count).ToList());
        if (known.Count == 0) known.AddRange(all.Where(Shared).Take(1).Concat(all.Where(id => !Shared(id)).Take(2)));
        Add(all.Where(id => !Shared(id)), 3);
        Add(all, 3 + more);
        return known;
    }
}

public enum Meal { None, Half, Full, Feast }

/// <summary>A camp in progress (DD1: firewood in a cleared room, 12 respite points).</summary>
public sealed class CampState
{
    public int RespiteLeft;
    public bool Ate;
    /// <summary>The party has said what it had to say round the fire (<see cref="HeroTalk.RoundTheFire"/>).</summary>
    public bool Talked;
    public float AmbushReduction;
    public Dictionary<string, int> Uses = new();      // "heroId:skillId" -> times used
    /// <summary>DD1 camp buffs per hero, applied as DD2 tokens at the next fights.</summary>
    public Dictionary<string, List<string>> Buffs = new();
}
