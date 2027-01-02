using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>Installed enemy numbers and complete skill list, separate from DD2's borrowed presentation.</summary>
public sealed class Dd1EnemyKit
{
    public string Id { get; private set; }
    public string Family { get; private set; }
    public char Tier { get; private set; }
    public int Size { get; private set; }
    public int Hp { get; private set; }
    public int Speed { get; private set; }
    public int Turns { get; private set; }
    public bool Boss { get; private set; }
    public bool Corpse { get; private set; }
    public bool CanBeSummonRank { get; private set; }
    public int AliveRoundLimit { get; private set; }
    public string DeathClassId { get; private set; }
    public string Brain { get; private set; }
    /// <summary>The monster family with which it dies: it need not do anything itself (the Shrieker's nest).</summary>
    public string LifeLinkBaseClass { get; private set; }
    /// <summary>What a turn under its song costs a hero in DD1's stress (`controller`).</summary>
    public int StressOfTheEnthralled { get; private set; }
    /// <summary>It can hold a hero (`captor_empty`): the monster it is with somebody inside.</summary>
    public string FullClass { get; private set; }
    /// <summary>It holds one (`captor_full`): the monster it is again without them, what part of their life every turn in
    /// there takes, and whether it lets them go at Death's Door.</summary>
    public string EmptyClass { get; private set; }
    public float Simmers { get; private set; }
    public bool LetsGoAtDeathsDoor { get; private set; }
    /// <summary>What every turn in its hold costs a hero in DD1's stress.</summary>
    public int Weighs { get; private set; }
    /// <summary>The family it stands with, the buffs it has while one of them lives, and the part of its life it gets back after every
    /// turn then (`companion`).</summary>
    public string Companion { get; private set; }
    public IReadOnlyList<string> CompanionBuffs { get; private set; }
    public float CompanionHeals { get; private set; }
    /// <summary>It has one life with the others who say the same (`shared_health`).</summary>
    public bool SharesLife { get; private set; }
    /// <summary>What it may be in the next round, how likely each is against the others, and the ranks where it can be one (`shape_shifter`).</summary>
    public IReadOnlyList<(string Monster, int Weight, IReadOnlyList<int> Ranks)> Shapes { get; private set; }
    /// <summary>All it may be by and by, itself among them.</summary>
    public IReadOnlyList<string> Brood { get; private set; }
    /// <summary>What it turns into when its life is out (`death_class` that is no corpse), the effects of that moment, and the least part of
    /// its life it has then (0: all of it).</summary>
    public string NextForm { get; private set; }
    public IReadOnlyList<string> NextEffects { get; private set; }
    public float NextLife { get; private set; }
    /// <summary>The family its death hurts, and how many points of their life that costs it (`death_damage`).</summary>
    public (string Family, int Life) Costs { get; private set; }
    /// <summary>DD1 effects on whoever strikes it (`skill_reaction`).</summary>
    public IReadOnlyList<string> Answers { get; private set; }
    /// <summary>DD1 effects on the others of its side when it is killed (`was_killed_other_monsters_effects`).</summary>
    public IReadOnlyList<string> LastDeeds { get; private set; }
    /// <summary>What it answers a blow with while it has DD1's riposte (`riposte_skill`), or null.</summary>
    public SkillShape Riposte { get; private set; }
    /// <summary>No blow hurts it.</summary>
    public bool Untouchable { get; private set; }
    /// <summary>Nobody is blamed for a long fight while it lives.</summary>
    public bool NeverStalls { get; private set; }
    public IReadOnlyList<SkillShape> Skills { get; private set; }
    public IReadOnlyDictionary<string, float> Resists { get; private set; }
    public float Dodge { get; private set; }
    public float Protection { get; private set; }
    /// <summary>What DD1 counts it as: unholy, man, beast, eldritch, stonework.</summary>
    public IReadOnlyList<string> Kinds { get; private set; }
    /// <summary>DD1 effects it enters the fight with (stealth).</summary>
    public IReadOnlyList<string> SpawnEffects { get; private set; }
    /// <summary>DD1 buffs its whole side has while it lives.</summary>
    public IReadOnlyList<string> BuffsForOthers { get; private set; }

    private static bool Said(IEnumerable<DarkestRecord> records, string type, string key, string word) =>
        string.Equals(records.FirstOrDefault(r => r.Type == type)?.Str(key), word, StringComparison.OrdinalIgnoreCase);

    /// <summary>Exact tier only. Another tier's stats/skills must never silently stand in for a missing boss.</summary>
    public static Dd1EnemyKit Read(Dd1Install dd1, string family, char tier)
    {
        if (dd1 == null || string.IsNullOrEmpty(family) || family.Any(c => !(c >= 'a' && c <= 'z') && c != '_')
            || tier < 'A' || tier > 'D') return null;
        string id = family + "_" + tier;
        string file = dd1.PathOf("monsters", family, id, id + ".info.darkest");
        if (!File.Exists(file)) return null;
        var records = DarkestFile.Load(file);
        var stats = records.FirstOrDefault(r => r.Type == "stats");
        if (stats == null) return null;
        var skills = Dd1MonsterSkills.Parse(records);
        int size = records.FirstOrDefault(r => r.Type == "display")?.Int("size") ?? 0;
        int hp = stats.Int("hp"), turns = records.FirstOrDefault(r => r.Type == "initiative")?.Int("number_of_turns_per_round", fallback: 1) ?? 1;
        bool corpse = records.Any(r => r.Type == "enemy_type" && r.Str("id") == "corpse");
        string bound = records.FirstOrDefault(r => r.Type == "life_link")?.Str("base_class");
        if (hp <= 0 || size < 1 || size > 4 || turns < 0 || (!corpse && bound == null && skills.Count == 0)
            || skills.Any(s => string.IsNullOrEmpty(s.Id)) || skills.Select(s => s.Id).Distinct().Count() != skills.Count) return null;
        var next = records.FirstOrDefault(r => r.Type == "death_class" && r.Str("type") != "corpse" && r.Str("monster_class_id")?.StartsWith("corpse", StringComparison.Ordinal) == false);
        var costs = records.FirstOrDefault(r => r.Type == "death_damage");
        var resists = new Dictionary<string, float>(StringComparer.Ordinal);
        foreach (var pair in new[] { ("stun", "stun"), ("poison", "blight"), ("bleed", "bleed"), ("debuff", "debuff"), ("move", "move") })
            resists[pair.Item2] = stats.Float(pair.Item1 + "_resist");
        return new Dd1EnemyKit
        {
            Id = id, Family = family, Tier = tier, Size = size, Hp = hp, Speed = stats.Int("spd"), Turns = turns,
            Dodge = stats.Float("def"), Protection = stats.Float("prot"),
            Boss = records.Any(r => r.Type == "tag" && r.Str("id") == "boss"),
            Corpse = corpse,
            CanBeSummonRank = string.Equals(records.FirstOrDefault(r => r.Type == "battle_modifier")?.Str("can_be_summon_rank"), "True", StringComparison.OrdinalIgnoreCase),
            AliveRoundLimit = records.FirstOrDefault(r => r.Type == "life_time")?.Int("alive_round_limit") ?? 0,
            DeathClassId = records.FirstOrDefault(r => r.Type == "death_class" && r.Str("type") == "corpse")?.Str("monster_class_id"),
            Brain = records.FirstOrDefault(r => r.Type == "monster_brain")?.Str("id"),
            LifeLinkBaseClass = bound,
            StressOfTheEnthralled = records.FirstOrDefault(r => r.Type == "controller")?.Int("stress_per_controlled_turn") ?? 0,
            FullClass = records.FirstOrDefault(r => r.Type == "captor_empty")?.Str("captor_full_monster_class"),
            EmptyClass = records.FirstOrDefault(r => r.Type == "captor_full")?.Str("captor_empty_monster_class"),
            Simmers = records.FirstOrDefault(r => r.Type == "captor_full")?.Float("per_turn_damage_percent") ?? 0f,
            LetsGoAtDeathsDoor = Said(records, "captor_full", "release_on_prisoner_at_deaths_door", "true"),
            Weighs = records.FirstOrDefault(r => r.Type == "captor_full")?.Int("per_turn_stress_damage") ?? 0,
            Companion = records.FirstOrDefault(r => r.Type == "companion")?.Str("monster_class"),
            CompanionBuffs = records.FirstOrDefault(r => r.Type == "companion")?.Values("buffs").ToList() ?? new List<string>(),
            CompanionHeals = records.FirstOrDefault(r => r.Type == "companion")?.Float("heal_per_turn_percent") ?? 0f,
            SharesLife = records.Any(r => r.Type == "shared_health"),
            Shapes = ShapesIn(records),
            Brood = BroodOf(dd1, id, records),
            NextForm = next?.Str("monster_class_id"), NextEffects = next?.Values("change_class_effects").ToList() ?? new List<string>(),
            NextLife = next?.Float("carry_over_hp_min_percent") ?? 0f,
            Costs = costs != null ? (costs.Str("target_base_class_id"), costs.Int("target_damage")) : default,
            Answers = Reaction(records, "was_hit_performer_effects"), LastDeeds = Reaction(records, "was_killed_other_monsters_effects"),
            Riposte = Dd1MonsterSkills.Riposte(records),
            Untouchable = Said(records, "battle_modifier", "can_be_damaged_directly", "false") || Said(records, "battle_modifier", "can_be_hit", "false"),
            NeverStalls = string.Equals(records.FirstOrDefault(r => r.Type == "battle_modifier")?.Str("disable_stall_penalty"), "True", StringComparison.OrdinalIgnoreCase),
            Skills = skills.AsReadOnly(),
            Kinds = records.Where(r => r.Type == "enemy_type").Select(r => r.Str("id")).Where(k => k != null && k != "corpse").Distinct().ToList(),
            SpawnEffects = records.Where(r => r.Type == "spawn").SelectMany(r => r.Values("effects")).ToList(),
            BuffsForOthers = records.Where(r => r.Type == "battle_modifier").SelectMany(r => r.Values("living_other_enemy_buffs")).ToList(),
            Resists = new System.Collections.ObjectModel.ReadOnlyDictionary<string, float>(resists),
        };
    }

    private static List<string> Reaction(IEnumerable<DarkestRecord> records, string to) =>
        records.FirstOrDefault(r => r.Type == "skill_reaction")?.Values(to).ToList() ?? new List<string>();

    private static List<(string Monster, int Weight, IReadOnlyList<int> Ranks)> ShapesIn(IEnumerable<DarkestRecord> records)
    {
        if (records.FirstOrDefault(r => r.Type == "shape_shifter") is not { } shifts) return new();
        var ranks = shifts.Values("monster_class_valid_ranks");
        return shifts.Values("monster_class_ids").Select((monster, i) => (monster, shifts.Int("monster_class_chances", i, 1),
            (IReadOnlyList<int>)(i < ranks.Count ? ranks[i] : "1234").Where(char.IsDigit).Select(c => c - '0').ToList())).ToList();
    }

    private static List<string> BroodOf(Dd1Install dd1, string monster, List<DarkestRecord> records)
    {
        var brood = new List<string> { monster };
        for (int i = 0; i < brood.Count; i++)
        {
            string file = dd1.PathOf("monsters", brood[i].Substring(0, brood[i].Length - 2), brood[i], brood[i] + ".info.darkest");
            foreach (var (next, _, _) in ShapesIn(i == 0 ? records : File.Exists(file) ? DarkestFile.Load(file) : new()))
                if (!brood.Contains(next)) brood.Add(next);
        }
        return brood;
    }

    public string ActorClassText(string lifeLinkActorId = null) => Corpse
        ? $"m_Size,{Size},\nm_Tags,monster,corpse,\nm_ActorControllerType,RANDOM,\nm_EquippedCombatSkillLimit,0,\n"
          + $"m_IsBattleComplete,True,\nm_IsSummonReplacable,{(CanBeSummonRank ? "True" : "False")},\nm_DeathRound,{AliveRoundLimit},\n"
          + "m_ClearContainerTypes,BuffContainer,TokenContainer,DotContainer,\nm_SkillBlockId,corpse,\n"
          + "m_IsTickTriggerValid,False,\nm_IsStressTriggerValid,False,\nm_IsStallCounted,False,\n"
        : $"m_Size,{Size},\nm_Tags,monster,{(Boss ? "boss," : "")}\n"
        + $"m_ActorControllerType,RANDOM,\nm_EquippedCombatSkillLimit,{Skills.Count},\n"
        + "m_IsTickTriggerValid,True,\nm_IsStressTriggerValid,True,\n"
        + $"m_IsStallCounted,{(!Boss ? "True" : "False")},\n"
        + (!string.IsNullOrEmpty(LifeLinkBaseClass) && !string.IsNullOrEmpty(lifeLinkActorId)
            ? $"m_DeathChainIds,{lifeLinkActorId},\nm_IsDeathChainDeathClassValid,False,\n" : "");

    /// <summary>DD2 retains its combat engine; it has no accuracy/dodge stat, and DD1 has no burn resistance.</summary>
    public string ActorStatsText()
    {
        string text = $"key_map,health_max,speed,speed_number_of_turns,health_damage_received_percent,\n"
            + $"add_stats,{Hp},{Speed},{Turns},{(-Protection).ToString("R", CultureInfo.InvariantCulture)},\n";
        foreach (var pair in Resists) text += "sub_stat,resistance," + pair.Key + "," + pair.Value.ToString("R", CultureInfo.InvariantCulture) + ",\n";
        return text + "sub_stat,resistance,death,0,\n";
    }
}
