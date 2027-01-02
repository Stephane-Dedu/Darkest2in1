using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DarkestDungeon3.Core.Expedition;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>What a foe's skill does besides its damage: ids of DD2 effects and buffs.</summary>
public sealed class Dd1FoeDeeds
{
    /// <summary>Effects on everyone it strikes, on the foe itself, and on itself once the skill is over.</summary>
    public List<string> Target { get; } = new();
    public List<string> Self { get; } = new();
    public List<string> After { get; } = new();
    /// <summary>Buffs that count only while the blow is worked out ("harder against the marked").</summary>
    public List<string> Against { get; } = new();
    /// <summary>How much of the party's torch it puts out.</summary>
    public int Torch { get; internal set; }
    /// <summary>Whom it raises from a corpse, and how often it is the one or the other.</summary>
    public List<(string Effect, float Share)> Raises { get; } = new();
    /// <summary>It takes whom it strikes out of the party (`capture`).</summary>
    public bool Captures { get; internal set; }
    /// <summary>It holds whom it strikes where they stand.</summary>
    public bool Anchors { get; internal set; }
    /// <summary>It aims at ranks, or strikes at those that were aimed at.</summary>
    public bool Aims { get; internal set; }
    public bool StrikesTheAimed { get; internal set; }
    /// <summary>Whom it calls to its side.</summary>
    public List<Dd1Call> Calls { get; } = new();
}

/// <summary>One call for help: DD1 rolls whether anybody comes, then who it is. Of some no more than so many may stand there
/// at once; they are left out of the draw.</summary>
public sealed class Dd1Call
{
    /// <summary>Somebody who may come: his family, how likely he is against the others, how many of his kind may stand there
    /// (0: as many as there is room for) and the effect that brings him.</summary>
    public sealed class Caller
    {
        public string Family, Effect;
        public float Weight;
        public int Most;
    }

    public float Chance { get; internal set; } = 1f;
    public IReadOnlyList<Caller> Who { get; internal set; }
    /// <summary>Whether it can happen that nobody comes although there is room.</summary>
    public bool MayFail => Chance < 1f || Who.All(w => w.Most > 0);

    /// <summary>Who comes this time, by his number, or -1.</summary>
    internal int Draw(Func<string, int> standing, Rng rng)
    {
        if (Chance < 1f && rng.NextDouble() >= Chance) return -1;
        var free = Enumerable.Range(0, Who.Count).Where(i => Who[i].Most == 0 || standing(Who[i].Family) < Who[i].Most).ToList();
        double at = rng.NextDouble() * free.Sum(i => Who[i].Weight);
        foreach (int i in free)
            if ((at -= Who[i].Weight) < 0) return i;
        return free.Count > 0 ? free[free.Count - 1] : -1;
    }
}

/// <summary>
/// Says DD1's monster effects in DD2's rules. Everything a monster can do to a hero is an entry of its own, in the words of
/// DD2's data files and named after what it does ("dd3_blight_3", "dd3_stun_75pct"), so all monsters share them.
/// DD1's numbers stay where DD2 has the same measure. Where DD2 only has a token for it (accuracy, defence, damage), the
/// token comes as often as DD1's number is large.
/// </summary>
public sealed class Dd1FoeRules
{
    /// <summary>The token of a hero DD1's monsters have marked.</summary>
    public const string Mark = "dd3_marked";
    /// <summary>The token of a hero whom a song has taken (DD1's `control`), and the effect that gives them back.</summary>
    public const string Enthralled = "dd3_enthralled", Awaken = "dd3_awaken";
    /// <summary>The token of a hero who is held where they stand, and the effect that frees them.</summary>
    public const string Anchored = "dd3_anchored", LetGo = "dd3_let_go";
    /// <summary>The templars' look into a hero's soul: DD1's name of the skill.</summary>
    public const string Eye = "darkest_eye";
    /// <summary>The tag of a DD1 skill on DD2's, for whoever is proof against it.</summary>
    public static string SkillTag(string skill) => "dd1_" + skill;
    /// <summary>Buffs that make a hero take more stress start with this, then say how much in percent.</summary>
    public const string MoreStress = "dd3_more_stress_";

    // Three turns, DD1's own length for most weaknesses; what lasts for the rest of the fight says so in its name.
    private const int Turns = 3;
    // The loss that is worth one whole token: DD2's blind misses every other blow, its vulnerable and weak are half a blow.
    private const float AccuracyOfAToken = .20f, DefenceOfAToken = .20f, DamageOfAToken = .25f, CritOfAToken = .20f;

    private readonly Func<string, DarkestRecord> _effects;
    private readonly Func<string, Dd1Buff> _buffs;
    private readonly Func<string, string> _foe;
    private readonly float _harder, _tougher;
    private readonly List<(string Kind, string Id, string Text)> _rules = new();
    private readonly HashSet<string> _written = new();

    /// <summary>Every rule asked for so far, each once; what a rule names stands before it.</summary>
    public IReadOnlyList<(string Kind, string Id, string Text)> All => _rules;
    /// <summary>The words DD2's pages need for them, by DD2's keys.</summary>
    public Dictionary<string, string> Words { get; } = new();
    /// <summary>DD1 effects nothing in DD2 could stand for.</summary>
    public HashSet<string> Unsaid { get; } = new();
    /// <summary>DD1 monsters the skills bring into the fight.</summary>
    public HashSet<string> Called { get; } = new();

    /// <param name="effects">DD1's effects by name.</param>
    /// <param name="buffs">DD1's buffs by id.</param>
    /// <param name="foe">DD1 monster → its enemy class in DD2.</param>
    /// <param name="harder">How much harder than in DD1 its damage over time is, like its blows.</param>
    /// <param name="tougher">How much more life it heals than in DD1, like the life it has.</param>
    public Dd1FoeRules(Func<string, DarkestRecord> effects, Func<string, Dd1Buff> buffs, Func<string, string> foe, float harder = 1f, float tougher = 1f)
        => (_effects, _buffs, _foe, _harder, _tougher) = (effects, buffs, foe, harder, tougher);

    internal void Add(string kind, string id, params string[] lines)
    {
        if (_written.Add(kind + ":" + id)) _rules.Add((kind, id, string.Join("\n", lines) + "\n"));
    }

    /// <summary>The effect that marks somebody, for those who do it to themselves.</summary>
    public string MarkOnly() => MarkIt(1f);

    /// <summary>What a DD1 skill does besides its damage.</summary>
    public Dd1FoeDeeds Of(SkillShape skill)
    {
        var deeds = new Dd1FoeDeeds();
        foreach (string name in skill.Effects)
            if (_effects(name) is not { } effect || !Say(effect, deeds)) Unsaid.Add(name);
        if (skill.HealMax > 0) deeds.Target.Add(Heal((skill.HealMin + skill.HealMax) / 2f * _tougher));
        if (skill.MoveBack > 0) deeds.Self.Add("move_backward_" + Math.Min(3, skill.MoveBack));
        if (skill.MoveForward > 0) deeds.Self.Add("move_forward_" + Math.Min(3, skill.MoveForward));
        return deeds;
    }

    /// <summary>What a monster enters the fight with, or gives its side: DD1's effects, as DD2 effects on itself.</summary>
    /// <param name="ripostes">Whether it knows how to answer a blow.</param>
    public List<string> AtItsStart(IEnumerable<string> effects, bool ripostes = false)
    {
        var start = new List<string>();
        foreach (string name in effects)
            if (ripostes && Ripostes(name)) start.Add(Ready);
            else if (_effects(name) is { } effect && effect.Int("stealth") > 0) start.Add(effect.Int("duration") > 1 ? "add_2_stealth" : "add_1_stealth");
            else if (_effects(name)?.Values("buff_ids").Select(_buffs).FirstOrDefault(b => b?.Stat == "damage_received_percent") is { } armour) start.Add(Armour(armour.Amount));
            else Unsaid.Add(name);
        return start;
    }

    /// <summary>DD2's own token for it, which is gone with the blow it answers: whoever ripostes in DD1 without end takes another with every answer.</summary>
    internal const string Ready = "add_1_riposte";

    /// <summary>Whether this DD1 effect lets somebody answer every blow for as long as the fight lasts.</summary>
    internal bool Ripostes(string effect) => _effects(effect) is { } e && e.Int("riposte") > 0 && e.Int("duration") < 0;

    /// <summary>Whether this DD1 effect takes back what was aimed at the party's ranks.</summary>
    internal bool LowersTheAim(string effect) => _effects(effect)?.Has("clear_rank_target") == true;

    // All blows do this much less (-0.25) as long as the fight lasts.
    private string Armour(float amount)
    {
        string id = (amount < 0 ? "dd3_armour_" : "dd3_soft_") + Percent(Math.Abs(amount));
        Add("ActorDataStats", id, "key_map,health_damage_received_percent", "add_stats," + Number(amount));
        Add("Buff", id, "m_DurationType,combat_end", "m_DurationAmount,1", "m_Tags," + (amount < 0 ? "buff" : "debuff"));
        return Effect(id, 1f, "buffs," + id, "m_IsVisible,False");
    }

    /// <summary>An effect that lets everyone it is given strike harder for the rest of the round, or null.</summary>
    public string Rouse(IEnumerable<string> buffs)
    {
        float more = buffs.Select(id => _buffs(id)).Where(b => b?.Stat == "combat_stat_multiply" && b.Sub == "damage_high").Sum(b => b.Amount);
        if (more <= 0) return null;
        string id = "dd3_roused_" + Percent(more);
        Add("ActorDataStats", id, "key_map,health_damage_dealt_percent", "add_stats," + Number(more));
        Add("Buff", id, "m_DurationType,round_end", "m_DurationAmount,1", "m_Tags,buff");
        return Effect(id, 1f, "buffs," + id, "m_IsVisible,False");
    }

    /// <summary>The effect that makes a monster another one, which then has to be known too.</summary>
    internal string Becomes(string monster)
    {
        if (_foe(monster) is not { } id) return null;
        Called.Add(monster);
        return Effect("dd3_becomes_" + id, 1f, "m_ChangeClassActorId," + id, "m_AddTurn,0", "m_IsVisible,False");
    }

    /// <summary>A monster another one turns into or brings along, if it has a body: it has to be known too. Null otherwise.</summary>
    internal string Known(string monster) => monster != null && _foe(monster) != null && (Called.Add(monster) || true) ? monster : null;

    /// <summary>Everyone these effects call, one after the other.</summary>
    internal List<string> Brings(IEnumerable<string> effects) => effects.Select(_effects).Where(e => e != null && e.Int("summon_count") > 0)
        .SelectMany(e => Enumerable.Repeat(Known(e.Values("summon_monsters").FirstOrDefault()), e.Int("summon_count"))).Where(m => m != null).ToList();

    /// <summary>What whoever strikes it gets for it.</summary>
    internal List<string> OnWhoever(IEnumerable<string> effects)
    {
        var deeds = new Dd1FoeDeeds();
        foreach (string name in effects)
            if (_effects(name) is not { } effect || !Say(effect, deeds)) Unsaid.Add(name);
        return deeds.Target;
    }

    /// <summary>The same effect once more, under a name of its own.</summary>
    internal string Again(string effect, int time)
    {
        Add("Effect", effect + "_x" + time, _rules.First(r => r.Kind == "Effect" && r.Id == effect).Text.TrimEnd('\n'));
        return effect + "_x" + time;
    }

    /// <summary>What a turn inside a pot costs, as a part of all the life they can have.</summary>
    internal string Simmer(float part) => Effect("dd3_simmer_" + Number(part * 10000), 1f, "m_HealthDamagePercent," + part.ToString("0.####", CultureInfo.InvariantCulture));

    private bool Say(DarkestRecord e, Dd1FoeDeeds to)
    {
        float chance = e.Has("chance") ? Math.Min(1f, e.Float("chance")) : 1f;
        if (e.Has("keyStatus")) { to.Against.Add(AgainstTheMarked(e.Float("damage_low_multiply"))); return true; }
        if (e.Int("torch_decrease") > 0) { to.Torch += e.Int("torch_decrease"); return true; }
        if (e.Has("performer_rank_target")) return to.Aims = true;
        if (e.Has("clear_rank_target")) return to.StrikesTheAimed = true;
        if (e.Int("kill") > 0)
        {
            string whom = e.Str("target", "target");
            if (whom != "performer" && whom != "target") return false;
            (whom == "performer" ? to.After : to.Target).Add("instant_kill");
            return true;
        }
        if (e.Int("summon_count") > 0) { for (int i = 0; i < e.Int("summon_count"); i++) Summon(e, to, chance); return true; }

        var on = e.Str("target", "target").StartsWith("performer", StringComparison.Ordinal) ? to.Self : to.Target;
        int before = on.Count + to.After.Count, turns = e.Has("duration") ? e.Int("duration") : Turns;
        if (e.Int("dotBleed") > 0) on.Add(Wound("bleed", e.Int("dotBleed"), turns, chance));
        if (e.Int("dotPoison") > 0) on.Add(Wound("blight", e.Int("dotPoison"), turns, chance));
        if (e.Int("dotStress") > 0) on.Add(Horror(e.Int("dotStress"), turns, chance));
        if (e.Int("stress") > 0) on.Add(Stress(e.Int("stress"), chance));
        if (e.Int("healstress") > 0) on.Add(Relief(e.Int("healstress"), chance));
        if (e.Int("stun") > 0) on.Add(Token("stun", chance));
        if (e.Int("push") > 0) on.Add(Move("move_knockback_", e.Int("push"), chance));
        if (e.Int("pull") > 0) on.Add(Move("move_pull_", -e.Int("pull"), chance));
        if (e.Has("shuffletarget") || e.Has("shuffleparty")) on.Add(chance >= 1f ? "move_shuffle" : Effect("dd3_shuffle", chance, "m_Shuffle,True"));
        if (e.Has("disease")) on.Add(Disease(e.Str("disease"), chance));
        if (e.Int("tag") > 0) on.Add(MarkIt(chance));
        if (e.Int("control") > 0) on.Add(Enthral(e.Int("control"), chance));
        if (e.Int("capture") > 0 && e.Int("capture_remove_from_party") > 0) { to.Captures = true; on.Add(Effect("dd3_capture", chance, "m_Capture,True", "m_IgnoreResist,True")); }
        else if (e.Int("capture") > 0) { to.Anchors = true; on.Add(Anchor(chance)); }
        if (e.Int("heal") > 0) on.Add(Heal(e.Int("heal") * _tougher));
        if (e.Int("untag") > 0)
        {
            TheMark();
            on.Add(Effect("dd3_unmark", chance, "m_TokenRemoveId," + Mark, "m_TokenRemoveAmount,99", "m_ShowValue,False"));
        }
        // What takes a token from the one who acts, DD2 allows only after the blow.
        if (e.Int("clearguarded") > 0) (on == to.Self ? to.After : on).Add("remove_all_guard");
        if (e.Int("guard") > 0) on.Add("add_2_guard");
        if (e.Int("combat_stat_buff") > 0)
        {
            Weigh("attack_rating", e.Float("attack_rating_add"), turns, chance, on);
            Weigh("defense_rating", e.Float("defense_rating_add"), turns, chance, on);
            Weigh("protection_rating", e.Float("protection_rating_add"), turns, chance, on);
            Weigh("damage", e.Float("damage_high_multiply"), turns, chance, on);
            Weigh("crit_chance", e.Float("crit_chance_add"), turns, chance, on);
            // The Mountain's effects write it without "_add", as nothing else in DD1's files does.
            Weigh("speed_rating", e.Has("speed_rating_add") ? e.Float("speed_rating_add") : e.Float("speed_rating"), turns, chance, on);
        }
        if (e.Str("buff_type") == "hp_heal_received_percent") on.Add(LessHealing(e.Float("buff_amount"), turns, chance));
        foreach (var buff in e.Values("buff_ids").Select(_buffs).Where(b => b != null))
            if (buff.Stat == "resistance") on.Add(LessResistance(buff.Sub, buff.Amount, turns, chance));
            else if (buff.Stat == "stress_dmg_received_percent") on.Add(StressTaken(buff.Amount, turns, chance));
        return on.Count + to.After.Count > before;
    }

    // DD1 changes a fighter's numbers for a few rounds. DD2 has numbers for some of them and a token for the others.
    private void Weigh(string stat, float amount, int turns, float chance, List<string> on)
    {
        if (amount == 0) return;
        bool less = amount < 0;
        float size = Math.Abs(amount);
        string effect = stat switch
        {
            "attack_rating" => less ? Token("blind", chance * size / AccuracyOfAToken) : null,   // nobody misses for lack of it in DD2
            "defense_rating" => Token(less ? "vulnerable" : "dodge", chance * size / DefenceOfAToken),
            "protection_rating" => Token(less ? "vulnerable" : "block", chance),
            "damage" => Token(less ? "weak" : "strength", chance * size / DamageOfAToken),
            "crit_chance" => less ? Weakness("dd3_less_crit_" + Percent(size), turns, chance, "key_map,crit_chance", "add_stats," + Number(amount))
                : Token("crit", chance * size / CritOfAToken),
            "speed_rating" => less ? Weakness("dd3_slower_" + Number(size), turns, chance, "key_map,speed", "add_stats," + Number(amount)) : Token("speed", chance),
            _ => null,
        };
        if (effect != null) on.Add(effect);
    }

    /// <summary>One of DD2's tokens, with a chance.</summary>
    internal string Token(string token, float chance) =>
        chance >= 1f ? "add_1_" + token : Effect("dd3_" + token, chance, "m_TokenAddId," + token, "m_TokenAddAmount,1", "m_ShowValue,False");

    private string Move(string own, int ranks, float chance)
    {
        ranks = Math.Max(-3, Math.Min(3, ranks));
        return chance >= 1f ? own + Math.Abs(ranks) : Effect("dd3_" + own + Math.Abs(ranks), chance, "m_Move," + ranks);
    }

    // DD2 has single effects for one to ten points of damage a turn.
    private string Wound(string type, int each, int turns, float chance)
    {
        each = Math.Max(1, Math.Min(10, (int)Math.Round(each * _harder, MidpointRounding.AwayFromZero)));
        return Lasting(type, type, each, "health_damage_" + each, turns, chance, "m_Tags," + type + ",dot,dmgdot");
    }

    private string Horror(int each, int turns, float chance) =>
        Lasting("horror", "horror", each, Stress(each, 1f), turns, chance, "m_Tags,horror,dot");

    private string Lasting(string name, string type, int each, string everyTurn, int turns, float chance, string tags)
    {
        string id = $"dd3_{name}_{each}" + Length(turns);
        Add("Dot", id, "m_Type," + type, tags, "m_DurationAmount," + turns, "m_DurationType,performer_turn_start",
            "effects," + everyTurn, "m_IgnoreFriendlyDealtModifications,True");
        return Effect(id, chance, "m_DotAddId," + id, "m_DotAddAmount,1");
    }

    /// <summary>Stress in DD1's own points; DD2 counts ten of them as one, and the plugin sees that it keeps the tenths.</summary>
    internal string Stress(int points, float chance)
    {
        string id = Effect("dd3_stress_" + points, chance, "m_StressDamage," + Number(points / 10f));
        Words["effect_skill_" + id + "_override"] = $"<color=#{{debuff}}>+{points}</color> <sprite name=\"token_stress\">" + (chance < 1f ? $" ({Percent(chance)}%)" : "");
        return id;
    }

    // The same the other way.
    private string Relief(int points, float chance)
    {
        string id = Effect("dd3_relief_" + points, chance, "m_StressHeal," + Number(points / 10f));
        Words["effect_skill_" + id + "_override"] = $"<color=#{{buff}}>-{points}</color> <sprite name=\"token_stress\">" + (chance < 1f ? $" ({Percent(chance)}%)" : "");
        return id;
    }

    private string Heal(float life)
    {
        int amount = Math.Max(1, (int)Math.Round(life, MidpointRounding.AwayFromZero));
        return Effect("dd3_heal_" + amount, 1f, "m_HealthHealAmount," + amount, "m_CritChance,0.05", "m_CritMultiplier,0.5");
    }

    private string Disease(string which, float chance) => which switch
    {
        "rabies" => Effect("dd3_rabies", chance, "quirks,disease_rabies"),
        "the_worries" => Effect("dd3_worries", chance, "quirks,disease_worries"),
        _ => Effect("dd3_disease", chance, "m_QuirkAddTag,disease_general", "m_QuirkAddAmount,1", "m_QuirkAddAmountRange,0"),
    };

    private string MarkIt(float chance)
    {
        TheMark();
        const string may = "dd3_can_be_marked";
        Add("Condition", may, "m_ConditionType,buff_tag_amount", "m_ConditionActorType,TARGET", "m_ConditionString," + Dd1TrinketEffect.Unmarkable,
            "m_IsVisible,False", "m_ConditionNumber,0", "m_ConditionNumberType,EQUAL");
        return Effect("dd3_mark", chance, "m_TokenAddId," + Mark, "m_TokenAddAmount,1", "m_ShowValue,False", "all_conditions," + may);
    }

    private void TheMark()
    {
        Add("Token", Mark, "m_Chance,1", "m_ConsumeTypes,manual", "m_Tags,negative,token,top", "m_DurationType,performer_turn_end",
            "m_DurationAmount," + Turns, "m_Limit,1", "m_ShowDescription,True");
        Words["token_" + Mark] = "<sprite name=\"token_marked_for_death\">";
        Words["token_name_" + Mark] = "<color=#{notable}>Marked</color>";
        Words["token_" + Mark + "_description"] = "Some monsters pick out a marked hero, and strike them harder.";
    }

    // DD1 leads such a hero over to the monsters' side for a few turns. DD2 has no way across: they stay where they are, and
    // on their turn the plugin lets them strike a friend.
    private string Enthral(int turns, float chance)
    {
        Add("Token", Enthralled, "m_Chance,1", "m_ConsumeTypes,manual", "m_Tags,negative,token,top,vs_resistance_debuff", "m_DurationType,performer_turn_end",
            "m_DurationAmount," + turns, "m_Limit,1", "m_ShowDescription,True");
        Words["token_" + Enthralled] = "<sprite name=\"token_daze\">";
        Words["token_name_" + Enthralled] = "<color=#{notable}>Enthralled</color>";
        Words["token_" + Enthralled + "_description"] = "Hears nothing but the song. On their turn they strike a friend, and it weighs on them. It ends with the singer.";
        Effect(Awaken, 1f, "m_TokenRemoveId," + Enthralled, "m_TokenRemoveAmount,99", "m_ShowValue,False");
        return Effect("dd3_enthral", chance, "m_TokenAddId," + Enthralled, "m_TokenAddAmount,1", "m_ShowValue,False");
    }

    // DD2 takes a captive out of the party. The drowned man's anchor only keeps them in their place: they fight on, and every
    // turn weighs on them, which is the plugin's to say (Dd1FoeFights).
    private string Anchor(float chance)
    {
        Add("SkillBlock", Anchored, "m_PerformerSkillTags,move", "m_TargetSkillTags,move", "effect_skill_attribute_tags,move");
        Add("Token", Anchored, "m_Chance,1", "m_ConsumeTypes,manual", "m_Tags,negative,token,top", "m_DurationType,combat_end", "m_DurationAmount,1",
            "m_Limit,1", "m_ShowDescription,True", "m_IsRemovedOnSourceDeath,True");
        Words["token_" + Anchored] = "<sprite name=\"token_immobilize\">";
        Words["token_name_" + Anchored] = "<color=#{notable}>Anchored</color>";
        Words["token_" + Anchored + "_description"] = "Held by a drowned man's anchor: cannot change places, and every turn that passes weighs on them. It ends when he dies, or when their resolve is tested.";
        Effect(LetGo, 1f, "m_TokenRemoveId," + Anchored, "m_TokenRemoveAmount,99", "m_ShowValue,False");
        return Effect("dd3_anchor", chance, "m_TokenAddId," + Anchored, "m_TokenAddAmount,1", "m_ShowValue,False", "m_IgnoreResist,True");
    }

    /// <summary>What a monster has while its companion lives: DD1's buffs in one of DD2's, the effect that gives it and the one that takes it away.</summary>
    internal (string Buff, string Gives, string Takes) With(string companion, IEnumerable<string> buffs)
    {
        string id = "dd3_with_" + companion;
        var stats = new List<string>();
        foreach (var buff in buffs.Select(_buffs).Where(b => b != null))
            if (buff.Stat == "combat_stat_add" && buff.Sub == "protection_rating") stats.InsertRange(0, new[] { "key_map,health_damage_received_percent", "add_stats," + Number(-buff.Amount) });
            else if (buff.Stat == "resistance") stats.Add("sub_stat,resistance," + (buff.Sub == "poison" ? "blight" : buff.Sub) + "," + Number(buff.Amount));
        Add("ActorDataStats", id, stats.ToArray());
        Add("Buff", id, "m_DurationType,combat_end", "m_DurationAmount,1", "m_Tags,buff," + id);
        return (id, Effect(id, 1f, "buffs," + id, "m_IsVisible,False"), Effect(id + "_no_more", 1f, "m_BuffRemoveTag," + id, "m_BuffRemoveAmount,9", "m_IsVisible,False"));
    }

    private string AgainstTheMarked(float more)
    {
        const string marked = "dd3_target_is_marked";
        TheMark();
        Add("Condition", marked, "m_ConditionType,token_amount", "m_ConditionActorType,TARGET", "m_ConditionString," + Mark,
            "m_ConditionNumber,1", "m_ConditionNumberType,GREATER_THAN_OR_EQUAL");
        string id = "dd3_against_marked_" + Percent(more);
        Add("ActorDataStats", id, "key_map,health_damage_dealt_percent", "add_stats," + Number(more));
        Add("Buff", id, "m_DurationType,skill_calculate", "m_DurationAmount,1", "m_ConditionId," + marked);
        Words["performer_buff_desc_" + id + "_override"] = $"<color=#{{buff}}>+{Percent(more)}% DMG</color> vs <sprite name=\"token_marked_for_death\">";
        return id;
    }

    private string LessHealing(float amount, int turns, float chance) =>
        Weakness("dd3_less_healing_" + Percent(-amount), turns, chance, "key_map,health_heal_received_percent", "add_stats," + Number(amount));

    private string LessResistance(string dd1, float amount, int turns, float chance)
    {
        string type = dd1 switch { "poison" => "blight", "death_blow" => "death", _ => dd1 };
        return Weakness($"dd3_less_{type}_resistance_{Percent(-amount)}", turns, chance, "sub_stat,resistance," + type + "," + Number(amount));
    }

    // DD2 has no number for it: the plugin reads it off the buff's id when it hands out stress.
    private string StressTaken(float amount, int turns, float chance)
    {
        string id = Weakness(MoreStress + Percent(amount), turns, chance);
        Words["buff_tooltip_" + MoreStress + Percent(amount) + Length(turns) + "_override"] = $"<color=#{{debuff}}>+{Percent(amount)}%</color> <sprite name=\"token_stress\"> taken";
        return id;
    }

    /// <summary>By how much a buff of these rules raises the stress its bearer takes (0.15), or 0 for any other buff.</summary>
    public static float StressTakenBy(string buff)
    {
        if (buff == null || !buff.StartsWith(MoreStress, StringComparison.Ordinal)) return 0f;
        string number = buff.Substring(MoreStress.Length);
        int end = number.IndexOf('_');
        return int.TryParse(end < 0 ? number : number.Substring(0, end), NumberStyles.Integer, CultureInfo.InvariantCulture, out int percent) ? percent / 100f : 0f;
    }

    private string Weakness(string id, int turns, float chance, params string[] stats)
    {
        id += Length(turns);
        if (stats.Length > 0) Add("ActorDataStats", id, stats);
        Add("Buff", id, turns < 0 ? "m_DurationType,combat_end" : "m_DurationType,performer_turn_end", "m_DurationAmount," + Math.Max(1, turns), "m_Tags,debuff");
        return Effect(id, chance, "buffs," + id);
    }

    // DD1 puts a newcomer at the front of the line unless it names a rank, or lets it rise where a corpse lies.
    private void Summon(DarkestRecord e, Dd1FoeDeeds to, float chance)
    {
        var who = e.Values("summon_monsters");
        var weights = who.Select((_, i) => e.Float("summon_chances", i, 1f)).ToList();
        bool fromACorpse = string.Equals(e.Str("summon_rank_is_previous_monster_class"), "true", StringComparison.OrdinalIgnoreCase);
        var ranks = e.Values("summon_ranks");
        var some = new List<Dd1Call.Caller>();
        for (int i = 0; i < who.Count; i++)
        {
            string id = _foe(who[i]);
            if (id == null) { Unsaid.Add(e.Str("name", "summon") + ":" + who[i]); continue; }
            Called.Add(who[i]);
            if (fromACorpse) { to.Raises.Add((Effect("dd3_raise_" + id, 1f, "m_ChangeClassActorId," + id, "m_AddTurn,0", "all_conditions,target_is_corpse"), weights[i] / weights.Sum())); continue; }
            // Some act in the round they come in.
            bool behind = i < ranks.Count && ranks[i].All(c => c > '2'), atOnce = e.Float("summon_does_roll_initiatives", i) > 0;
            var lines = new List<string> { "m_SummonClassActorId," + id, "m_SummonLocationType," + (behind ? "BACK" : "FRONT"), "m_SummonIfRoom,True" };
            if (atOnce) lines.Add("m_SummonAddToTurnOrderAfterCurrentTurnIndex,1");
            some.Add(new Dd1Call.Caller
            {
                Family = Dd1Bestiary.Split(who[i]).Family, Weight = weights[i], Most = (int)e.Float("summon_limits", i),
                Effect = Effect("dd3_call_" + id + (behind ? "_behind" : "") + (atOnce ? "_at_once" : ""), 1f, lines.ToArray()),
            });
        }
        if (some.Count > 0) to.Calls.Add(new Dd1Call { Chance = chance, Who = some });
    }

    private string Effect(string id, float chance, params string[] lines)
    {
        chance = Math.Max(.01f, Math.Min(1f, chance));
        if (chance < 1f) id += "_" + Percent(chance) + "pct";
        Add("Effect", id, new[] { "m_Chance," + Number(chance) }.Concat(lines).ToArray());
        return id;
    }

    private static string Length(int turns) => turns < 0 ? "_fight" : turns == Turns ? "" : "_" + turns + "_turns";
    private static int Percent(float share) => (int)Math.Round(share * 100, MidpointRounding.AwayFromZero);
    internal static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
