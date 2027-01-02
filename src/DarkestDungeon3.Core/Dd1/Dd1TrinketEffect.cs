using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>
/// What a DD1 buff does here. Conditional rules are retained, never flattened. What DD1's rules decide (stress, food, scouting, the camp,
/// the Hamlet) asks <see cref="Holds"/>; the rest works on DD2's numbers. DD2 has neither accuracy nor dodge: accuracy becomes a third
/// of itself in critical chance, and dodge less damage taken.
/// </summary>
public sealed class Dd1TrinketEffect
{
    public string Stats, Condition;
    /// <summary>DD2's effect on whoever is struck, and the word DD2's conditions find the hero by; null for none.</summary>
    public string OnHit, Tag;
    public float Stress;

    /// <summary>The word of whoever DD1's monsters cannot mark.</summary>
    public const string Unmarkable = "dd3_unmarkable";

    // DD2's fires, from one point a turn to six, those that nobody resists.
    private static readonly string[] Fires = { "very_small", "small", "medium", "large", "very_large", "massive" };

    public string Key;
    public float Amount;
    /// <summary>DD1 has it, the mod does not: the text says so, and nothing happens.</summary>
    public bool Idle;

    /// <summary>The kind of monster it is meant for (<see cref="MonsterKinds"/>), or null.</summary>
    public string Kind;

    private Dd1Buff _buff;

    /// <summary>What is going on while a hero gains stress, eats, rests or looks out. DD2 has no say in that, so the rules are asked here.</summary>
    public struct Moment
    {
        public float Torch, Life;
        /// <summary>In DD1's points.</summary>
        public float Stress;
        /// <summary>Their place in the line, from 1; the round of the fight, 0 outside one.</summary>
        public int Rank, Round;
        /// <summary>DD1's name of the monster's skill it comes from, or null.</summary>
        public string Skill;
        public bool Camping;
        /// <summary>DD1's name of the region ("crypts"), or null for none.</summary>
        public string Region;
        /// <summary>The party is in a hallway; it is backing out of it.</summary>
        public bool InHall, Backing;
        /// <summary>The kinds of monsters that stand against the party, or null outside a fight.</summary>
        public IReadOnlyCollection<string> Foes;
        /// <summary>What the hero does with their week in the Hamlet ("gambling"), or null.</summary>
        public string Activity;
    }

    /// <summary>Whether a buff's rule holds at such a moment. What nothing here can tell never does, not even turned round.</summary>
    public static bool Holds(Dd1Buff buff, in Moment now)
    {
        bool? holds = buff.Rule switch
        {
            "always" => true,
            "lightbelow" => now.Torch < buff.RuleNumber,
            "lightabove" => now.Torch > buff.RuleNumber,
            "hpbelow" => now.Life < buff.RuleNumber,
            "hpabove" => now.Life > buff.RuleNumber,
            "at_deaths_door" => now.Life <= 0f,
            "in_rank" => now.Rank == (int)buff.RuleNumber + 1,
            "firstroundonly" => now.Round == 1,
            "skill" => now.Skill == buff.RuleString,
            "in_camp" => now.Camping,
            "stress_above" => now.Stress > buff.RuleNumber,
            "in_dungeon" => now.Region == null ? null : (bool?)(now.Region == buff.RuleString),
            "in_corridor" => now.InHall,
            "walking_backwards" => now.Backing,
            "monster_type_count_min" => now.Foes?.Contains(buff.RuleString) == true,
            "in_activity" => now.Activity == buff.RuleString,
            _ => null,
        };
        return holds is { } known && known != buff.Unless;
    }

    // DD1's regions, and DD2's in the same places of the map.
    private static readonly Dictionary<string, string> Places = new(StringComparer.Ordinal)
    {
        ["crypts"] = "the Ruins and the Sprawl", ["warrens"] = "the Warrens and the Foetor",
        ["weald"] = "the Weald and the Tangle", ["cove"] = "the Cove and the Shroud",
    };

    /// <summary>What this adds to the stress a hero gains at such a moment (-1: they feel nothing of it).</summary>
    public float StressAt(in Moment now) => Stress == 0f || Idle || !Holds(_buff, now) ? 0f : Stress;

    /// <summary>What these buffs leave of something at such a moment, by DD1's percents (1: all of it, 0: nothing).</summary>
    public static float Left(IEnumerable<Dd1Buff> buffs, string stat, string sub, Moment now) =>
        Math.Max(0f, 1f + (buffs?.Where(b => b != null && b.Stat == stat && b.Sub == sub && Holds(b, now)).Sum(b => b.Amount) ?? 0f));

    /// <summary>What it changes, and under which circumstances (empty for always). <see cref="Flat"/> is a plain number.</summary>
    public string Label = "", When = "";
    public bool Flat;
    /// <summary>There is no number to it.</summary>
    public bool Plain;

    public string Text => Say(Amount);

    private string Say(float amount)
    {
        if (Plain) return Label + When;
        string number = Flat ? Signed(amount, "R") : Signed(amount * 100, "0.##") + "%";
        return number + " " + Label + When + (Idle ? " (no effect here)" : "");
    }

    /// <summary>What a whole set adds, while each of its <paramref name="pieces"/> is worn; null for what has no place in DD2's fights.</summary>
    public static Dd1TrinketEffect WithSet(Dd1Buff buff, string set, int pieces)
    {
        if (Adapt(buff) is not { Idle: false, Stats: not null, Condition: null } effect) return null;
        effect.Condition = Ask("item_equipped_tag", "PERFORMER", SetTag(set), pieces, "GREATER_THAN_OR_EQUAL");
        return effect;
    }

    /// <summary>The word by which DD2 counts the worn pieces of a set.</summary>
    public static string SetTag(string set) => "dd3_set_" + set;

    private static string Number(float n) => n.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>DD2's question whether something works just now.</summary>
    private static string Ask(string type, string actor, string value, float n, string comparison) =>
        "m_ConditionType," + type + ",\nm_ConditionActorType," + actor + ",\nm_ConditionString," + value
        + ",\nm_ConditionNumber," + Number(n) + ",\nm_ConditionNumberType," + comparison + ",\n";

    private static string Signed(float n, string format) => (n >= 0 ? "+" : "") + n.ToString(format, CultureInfo.InvariantCulture);

    /// <summary>The lines a tooltip shows: two buffs that change the same thing under the same circumstances are one line.</summary>
    public static IEnumerable<string> Lines(IEnumerable<Dd1TrinketEffect> effects) =>
        effects.GroupBy(e => (e.Label, e.When, e.Flat, e.Idle)).Select(same => same.First().Say(same.Sum(e => e.Amount)));

    /// <summary>Who is meant by the kinds of monsters these speak of, a line each.</summary>
    public static IEnumerable<string> Notes(IEnumerable<Dd1TrinketEffect> effects) =>
        effects.Where(e => !e.Idle).Select(e => MonsterKinds.Note(e.Kind) ?? (e._buff.Rule == "skill" ? Eye : null)).Where(n => n != null).Distinct();

    private const string Eye = "Revelation: the templars of the Darkest Dungeon look into a hero's soul.";

    public static float Total(IEnumerable<Dd1Buff> buffs, string key) =>
        buffs.Select(Adapt).Where(e => e != null && e.Stats != null && e.Condition == null && e.Key == key)
            .Sum(e => e.Amount);

    /// <summary>Whether everything these buffs promise happens here.</summary>
    public static bool Whole(IEnumerable<Dd1Buff> buffs) => buffs.All(b => b != null && (IsUpperBound(b) || Adapt(b) is { Idle: false }));

    /// <summary>DD1 writes one change of damage as two buffs, for the weakest and the strongest blow.</summary>
    private static bool IsUpperBound(Dd1Buff b) => b.Sub == "damage_high";

    public static Dd1TrinketEffect Adapt(Dd1Buff b)
    {
        if (b == null || IsUpperBound(b)) return null;
        var result = new Dd1TrinketEffect { Amount = b.Amount, _buff = b };
        string number(float n) => Number(n);
        void stat(string key, float amount, string label, bool multiply = false)
        {
            result.Stats = "key_map," + key + ",\n" + (multiply ? "multiply_stats," : "add_stats,") + number(amount) + ",\n";
            result.Label = label;
            result.Key = key;
            result.Amount = amount;
        }
        switch (b.Stat, b.Sub)
        {
            case ("combat_stat_multiply", "damage_low"): stat("health_damage_dealt_percent", b.Amount, "DMG"); break;
            case ("combat_stat_multiply", "max_hp"): stat("health_max", b.Amount, "Max HP", true); break;
            case ("combat_stat_add", "speed_rating"): stat("speed", b.Amount, "SPD"); result.Flat = true; break;
            case ("combat_stat_add", "crit_chance"): stat("crit_chance", b.Amount, "CRIT"); break;
            case ("combat_stat_add", "attack_rating"): stat("crit_chance", b.Amount / 3f, "CRIT"); break;
            case ("combat_stat_add", "defense_rating"): stat("health_damage_received_percent", -b.Amount, "Damage Taken"); break;
            case ("combat_stat_add", "protection_rating"): stat("health_damage_received_percent", -b.Amount, "Damage Taken"); break;
            case ("damage_received_percent", _): stat("health_damage_received_percent", b.Amount, "Damage Taken"); break;
            case ("hp_heal_percent", _): stat("health_heal_dealt_percent", b.Amount, "Healing Given"); break;
            case ("hp_heal_received_percent", _): stat("health_heal_received_percent", b.Amount, "Healing Received"); break;
            case ("resistance", "trap"): result.Label = "Trap Disarm"; break;
            case ("resistance", var sub):
                sub = sub == "poison" ? "blight" : sub == "death_blow" ? "death" : sub;
                result.Stats = "sub_stat,resistance," + sub + "," + number(b.Amount) + ",\n";
                result.Label = sub.ToUpperInvariant() + " RES"; break;
            case ("poison_chance", _):
            case ("bleed_chance", _):
            case ("stun_chance", _):
            case ("debuff_chance", _):
            case ("move_chance", _):
                string resist = b.Stat.Replace("_chance", "").Replace("poison", "blight");
                result.Stats = "sub_stat,resistance_ignore," + resist + "," + number(b.Amount) + ",\n";
                result.Label = resist.ToUpperInvariant() + " Piercing"; break;
            case ("stress_dmg_received_percent", ""): result.Stress = b.Amount; result.Label = "Stress Received"; break;
            // These work outside DD2's numbers: food and hunger on the road, comfort there and in a fight (Left).
            case ("food_consumption_percent", _): result.Label = "Food Eaten"; break;
            case ("starving_damage_percent", _): result.Label = "Damage from Starving"; break;
            case ("stress_dmg_received_percent", "hunger"): result.Label = "Stress from Hunger"; break;
            case ("stress_dmg_received_percent", "camping_eat"): result.Label = "Stress from Camp Meals"; break;
            case ("stress_heal_percent", _): result.Label = "Stress Healing Given"; break;
            case ("stress_heal_received_percent", _): result.Label = "Stress Healing Received"; break;
            case ("resolve_check_percent", _):
                result.Stats = "sub_stat,overstress_chance_modifier,resolute," + number(b.Amount) + ",\n";
                result.Label = "Virtue Chance"; break;
            case ("resolve_xp_bonus_percent", _): result.Label = "Resolve XP"; break;
            case ("party_surprise_chance", _): result.Label = "Party Surprise Chance"; break;
            case ("monsters_surprise_chance", _): result.Label = "Enemy Surprise Chance"; break;
            case ("scouting_chance", _): result.Label = "Scouting Chance"; break;
            case (_, _) when b.Burn > 0:
                result.OnHit = "dot_" + Fires[Math.Min(b.Burn, Fires.Length) - 1] + "_burn_nr";
                result.Plain = true; result.Label = "Blows set fire: " + b.Burn + " Burn"; break;
            case ("tag_blocked", _): result.Tag = Unmarkable; result.Plain = true; result.Label = "Cannot be marked"; break;
            // DD1's protection is DD2's Block, which halves a blow: a tenth of it less lets through a fifth more.
            case ("ignore_protection", _) when b.Rule == "always": stat("health_damage_dealt_percent", b.Amount * 2f, "DMG"); break;
            case ("upgrade_discount", var what): result.Amount = -b.Amount; result.Label = (what == "weapon" ? "Weapon" : "Armour") + " Upgrade Cost"; break;
            default:
                result.Idle = true;
                result.Label = (b.Stat + (b.Sub == "" ? "" : " " + b.Sub)).Replace('_', ' ').Replace(" percent", ""); return result;
        }
        void when(string said, string type, string actor, string value, float n, string comparison)
        {
            result.Condition = Ask(type, actor, value, n, comparison);
            result.When = " (" + said + ")";
        }
        void idle(string rule)
        {
            result.Idle = true;
            result.Stats = null; result.Stress = 0; result.When = " (" + rule.Replace('_', ' ') + ")";
        }
        bool below = b.Rule.EndsWith("below");
        switch (b.Rule)
        {
            case "always" when b.Stat == "ignore_protection": when("vs Block", "token_tag_amount", "TARGET", "block", 1, "GREATER_THAN_OR_EQUAL"); break;
            case "always" when !b.Unless: break;
            // "Not in front" keeps DD2's own comparison with rank 1; every other "unless" has no DD2 condition.
            case "in_rank" when b.Unless && b.RuleNumber == 0: when("not in Rank 1", "rank", "PERFORMER", "", 1, "EQUAL"); break;
            case "firstroundonly":
                when(b.Unless ? "after Round 1" : "Round 1", "round", "NONE", "", b.Unless ? 2 : 1, b.Unless ? "GREATER_THAN_OR_EQUAL" : "EQUAL"); break;
            case var _ when b.Unless: idle("not " + b.Rule); break;
            case "in_rank": when("Rank " + (b.RuleNumber + 1), "rank", "PERFORMER", "", b.RuleNumber + 1, "PARAMETER"); break;
            case "meleeonly": when("melee skills", "skill_tag", "NONE", "melee", 1, "BOOL"); break;
            case "rangedonly": when("ranged skills", "skill_tag", "NONE", "ranged", 1, "BOOL"); break;
            case "monsterSize": when("vs large foes", "size", "TARGET", "", b.RuleNumber, "GREATER_THAN_OR_EQUAL"); break;
            case "hpabove":
            case "hpbelow":
                when((below ? "HP below " : "HP above ") + number(b.RuleNumber * 100) + "%", "health_percent", "PERFORMER", "",
                    b.RuleNumber, below ? "LESS_THAN" : "GREATER_THAN"); break;
            case "lightbelow":
            case "lightabove":
                when((below ? "Torch below " : "Torch above ") + number(b.RuleNumber), "run_value", "NONE", "torch",
                    b.RuleNumber, below ? "LESS_THAN" : "GREATER_THAN"); break;
            case "has_buff" when b.RuleString == "riposte":
                when("while Riposting", "token_amount", "PERFORMER", "riposte", 1, "GREATER_THAN_OR_EQUAL"); break;
            // DD1's mark is DD2's Combo. Its kinds of monsters are marked on DD2's enemies too.
            case "actorStatus" when b.RuleString == "tagged":
                when("vs Combo", "token_amount", "TARGET", "combo", 1, "GREATER_THAN_OR_EQUAL"); break;
            case "actorStatus" when b.RuleString == "poisoned":
                when("vs Blighted", "dot_tag_amount", "TARGET", "blight", 1, "GREATER_THAN_OR_EQUAL"); break;
            case "in_camp" when b.Stat is "stress_heal_received_percent" or "stress_heal_percent" or "hp_heal_percent":
                result.Stats = null; result.When = " (while camping)"; break;
            // What works outside DD2's numbers may ask for more than DD2 can tell.
            case "stress_above" when result.Stats == null: result.When = " (Stress above " + number(b.RuleNumber) + ")"; break;
            case "stress_above": when("Stress above " + number(b.RuleNumber), "stress", "PERFORMER", "", Expedition.ResolveStress.Units(b.RuleNumber), "GREATER_THAN"); break;
            case "in_dungeon" when result.Stats == null && Places.TryGetValue(b.RuleString, out string places): result.When = " (in " + places + ")"; break;
            case "in_corridor" when result.Stats == null: result.When = " (in hallways)"; break;
            case "walking_backwards" when result.Stats == null: result.When = " (walking back)"; break;
            case "monster_type_count_min" when result.Stats == null && MonsterKinds.Hunted.Contains(b.RuleString):
                result.When = " (facing " + MonsterKinds.Name(b.RuleString) + " foes)"; result.Kind = b.RuleString; break;
            case "in_activity" when result.Stats == null: result.When = ""; break;
            case "at_deaths_door": when("Death's Door", "health_percent", "PERFORMER", "", 0, "LESS_THAN_OR_EQUAL"); break;
            case "monsterType" when MonsterKinds.Hunted.Contains(b.RuleString):
                when("vs " + MonsterKinds.Name(b.RuleString), "tag", "TARGET", MonsterKinds.Tag(b.RuleString), 1, "GREATER_THAN_OR_EQUAL");
                result.Kind = b.RuleString; break;
            // The templars' eye, which only the Talisman of the Flame keeps off.
            case "skill" when b.RuleString == Dd1FoeRules.Eye: when("Revelation", "skill_tag", "NONE", Dd1FoeRules.SkillTag(b.RuleString), 1, "BOOL"); break;
            default: idle(b.Rule); break;
        }
        return result;
    }
}
