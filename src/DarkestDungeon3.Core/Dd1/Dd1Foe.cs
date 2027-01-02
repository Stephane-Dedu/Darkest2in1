using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>One skill of a foe: DD1's, under an id DD2 knows it by.</summary>
public sealed class Dd1FoeSkill
{
    public SkillShape Dd1 { get; internal set; }
    /// <summary>The DD2 skill that lends its gesture, camera and sounds.</summary>
    public string Donor { get; internal set; }
    /// <summary>How much of the party's torch it puts out.</summary>
    public int Torch { get; internal set; }
    /// <summary>It strikes a marked hero harder.</summary>
    public bool HarderOnTheMarked { get; internal set; }
    /// <summary>Its ids in DD2 and how often it is which: more than one only where chance decides what it does.</summary>
    public IReadOnlyList<Dd1FoeWay> Ways { get; internal set; }
    internal IReadOnlyList<Dd1Call> Calls = Array.Empty<Dd1Call>();

    /// <summary>The way it goes this time.</summary>
    internal string Way(IReadOnlyList<Dd1Fighter> fighters, Rng rng)
    {
        if (Calls.Count > 0)
        {
            var come = Calls.Select(c => c.Draw(family => fighters.Count(f => !f.Hero && f.Class == family), rng)).ToList();
            return Ways.First(w => w.Come.SequenceEqual(come)).Id;
        }
        double at = rng.NextDouble() * Ways.Sum(w => w.Share);
        foreach (var (id, share) in Ways)
            if ((at -= share) < 0) return id;
        return Ways[Ways.Count - 1].Id;
    }
}

/// <summary>One of the ways a skill may go: its id in DD2 and how often it is this one while there is room for everybody.</summary>
public sealed class Dd1FoeWay
{
    public string Id { get; internal set; }
    public float Share { get; internal set; }
    /// <summary>Who comes, by his number in each of the skill's calls (-1: nobody).</summary>
    internal IReadOnlyList<int> Come = Array.Empty<int>();

    public void Deconstruct(out string id, out float share) => (id, share) = (Id, Share);
}

/// <summary>
/// A DD1 monster as an enemy of its own in DD2's fights: DD1's life, resistances, turns, skills and effects in DD2's rules,
/// on the body <see cref="Dd1FoeBody"/> gives it. DD1's own tiers make the regions harder; its numbers are raised only as
/// far as DD2's heroes are stronger than DD1's.
/// </summary>
public sealed class Dd1Foe
{
    public const string Prefix = "dd3_foe_";
    private const string Corpse = "_corpse";

    /// <summary>Its class in DD2 and the one of its corpse (null: it leaves none).</summary>
    public string Id { get; private set; }
    public string CorpseId { get; private set; }
    /// <summary>The DD1 monster with its tier ("skeleton_common_A") and without.</summary>
    public string Monster { get; private set; }
    public string Family { get; private set; }
    /// <summary>What DD1 takes it for, in words ("Unholy", "Human / Beast").</summary>
    public string Nature { get; private set; }
    public Dd1FoeBody Body { get; private set; }
    public int Size { get; private set; }
    public IReadOnlyList<Dd1FoeSkill> Skills { get; private set; }
    /// <summary>What it answers every blow with, or null.</summary>
    public Dd1FoeSkill Riposte { get; private set; }
    /// <summary>The DD1 brain that chooses for it.</summary>
    public string Brain { get; private set; }
    /// <summary>The effect it gives the others of its side at the start of every round while it lives, or null.</summary>
    public string Rouses { get; private set; }
    /// <summary>DD1 monsters it may bring into the fight.</summary>
    public IReadOnlyCollection<string> Calls { get; private set; }
    /// <summary>The DD1 monster it dies with, whether that one is there or not, or null.</summary>
    public string LivesBy { get; private set; }
    /// <summary>It can hold a hero: the DD1 monster it is with somebody inside, and the effect that makes it that one.</summary>
    public string Full { get; private set; }
    public string Fills { get; private set; }
    /// <summary>It holds one: the DD1 monster it is again without them, and the part of their life every turn in there takes.</summary>
    public string Empty { get; private set; }
    public float Simmers { get; private set; }
    public bool LetsGoAtDeathsDoor { get; private set; }
    /// <summary>What every turn in its hold costs a hero in DD1's stress, and the effect that makes it one with nobody in its hold.</summary>
    public int Weighs { get; private set; }
    public string Empties { get; private set; }
    /// <summary>The family it stands with: the buff it has while one of them lives, the effects that give it and take it, and the part of
    /// its life it gets back after every turn then.</summary>
    public string Companion { get; private set; }
    public (string Buff, string Gives, string Takes) CompanionHelp { get; private set; }
    public float CompanionHeals { get; private set; }
    /// <summary>It has one life with the others of its kind: what one of them loses or gets back, all of them do.</summary>
    public bool SharesLife { get; private set; }
    /// <summary>What it may be in the next round: the DD1 monster, the effect that makes it that one (null for itself), how likely it is
    /// against the others, and the ranks where it can be one.</summary>
    public IReadOnlyList<(string Monster, string Effect, int Weight, IReadOnlyList<int> Ranks)> Shapes { get; private set; }

    /// <summary>The effect of the shape it takes for the next round, or null where it stays what it is.</summary>
    public string Shifts(int rank, Rng rng)
    {
        var open = Shapes.Where(s => s.Ranks.Contains(rank)).ToList();
        int at = open.Count == 0 ? 0 : rng.Next(open.Sum(s => s.Weight));
        foreach (var shape in open)
            if ((at -= shape.Weight) < 0) return shape.Effect;
        return null;
    }
    /// <summary>What it turns into when its life is out, whom that brings along, and the least part of its life it has then (0: all of it).</summary>
    public string Next { get; private set; }
    public IReadOnlyList<string> NextBrings { get; private set; }
    public float NextLife { get; private set; }
    /// <summary>The family its death hurts, and how many points of their life that costs it (0: nobody).</summary>
    public (string Family, int Life) Costs { get; private set; }
    /// <summary>No blow does it any harm.</summary>
    public bool Untouchable { get; private set; }
    /// <summary>What a turn under its song costs a hero in DD1's stress; 0 for those who do not sing.</summary>
    public int StressOfTheEnthralled { get; private set; }
    /// <summary>Nothing comes down on the ranks that were aimed at once it is dead.</summary>
    public bool KeepsTheAim { get; private set; }
    /// <summary>Everything DD2 has to learn for it: the sort of the entry, its id and its text, in that order.</summary>
    public IReadOnlyList<(string Kind, string Id, string Text)> Rules { get; private set; }
    /// <summary>Its words for DD2's pages, by DD2's keys.</summary>
    public IReadOnlyDictionary<string, string> Words { get; private set; }
    /// <summary>DD1 effects nothing in DD2 could stand for.</summary>
    public IReadOnlyCollection<string> Unsaid { get; private set; }

    /// <summary>The DD2 class of a DD1 monster that is a foe of its own.</summary>
    public static string IdOf(string monster) => Prefix + monster;

    /// <summary>The DD1 monster behind a class of these, alive or as its corpse, or null for any other class.</summary>
    public static string MonsterOf(string id)
    {
        if (id == null || !id.StartsWith(Prefix, StringComparison.Ordinal)) return null;
        string monster = id.Substring(Prefix.Length);
        return monster.EndsWith(Corpse, StringComparison.Ordinal) ? monster.Substring(0, monster.Length - Corpse.Length) : monster;
    }

    // DD1's own numbers in the first dungeons. DD2's heroes have half as much life again as DD1's and stronger blows, but nobody
    // misses them, where DD1's monsters miss three blows of ten: a fight comes out as dear as in DD1. Later monsters give a little
    // away, because DD1's heroes gain more by every weapon and armour than DD2's do.
    private static float Tougher(char tier) => tier switch { 'A' => 1f, 'B' => .85f, _ => .75f };
    private static float Harder(char tier) => tier switch { 'A' => 1f, 'B' => .9f, _ => .8f };

    // DD1's monsters gain as much with every tier as its heroes do with their skills' levels. DD2's heroes gain about half.
    private static (float Resistance, float Dodge, int Speed) Growth(char tier) => tier switch
    {
        'A' => (0f, 0f, 0), 'B' => (.20f, .0875f, 1), 'C' => (.40f, .2125f, 2), _ => (.475f, .2375f, 2),
    };

    /// <param name="kit">DD1's monster.</param>
    /// <param name="body">Its figure.</param>
    /// <param name="effects">DD1's effects by name.</param>
    /// <param name="buffs">DD1's buffs by id.</param>
    /// <param name="dd2">DD2's own text of an entry by its sort and id, or null.</param>
    /// <param name="foe">DD1 monster → its enemy class in DD2.</param>
    /// <param name="lore">DD1's names.</param>
    public static Dd1Foe Make(Dd1EnemyKit kit, Dd1FoeBody body, Func<string, DarkestRecord> effects, Func<string, Dd1Buff> buffs,
        Func<string, string, string> dd2, Func<string, string> foe, Dd1Lore lore)
    {
        var rules = new Dd1FoeRules(effects, buffs, foe, Harder(kit.Tier), Tougher(kit.Tier));
        var made = new Dd1Foe
        {
            Id = IdOf(kit.Id), Monster = kit.Id, Family = kit.Family, Body = body, Size = Math.Max(1, kit.Size), Brain = kit.Brain,
            StressOfTheEnthralled = kit.StressOfTheEnthralled,
            Full = kit.FullClass, Empty = kit.EmptyClass, Simmers = kit.Simmers, LetsGoAtDeathsDoor = kit.LetsGoAtDeathsDoor, Weighs = kit.Weighs,
            Companion = kit.Companion, CompanionHeals = kit.CompanionHeals, SharesLife = kit.SharesLife, Untouchable = kit.Untouchable,
            Nature = string.Join(" / ", kit.Kinds.Select(MonsterKinds.Name).Where(n => n != null)),
            CorpseId = body.Corpse != "" && kit.DeathClassId?.StartsWith("corpse", StringComparison.Ordinal) == true ? IdOf(kit.Id) + Corpse : null,
        };
        made.Skills = kit.Skills.Where(s => body.Skills.ContainsKey(s.Id)).Select(s => made.Teach(s, body.Skills[s.Id], rules, kit.Tier)).ToList();
        if (kit.Riposte != null && body.Skills.TryGetValue(kit.Riposte.Id, out string answer) && kit.SpawnEffects.Any(rules.Ripostes))
            made.Riposte = made.Teach(kit.Riposte, answer, rules, kit.Tier, riposte: true);
        made.KeepsTheAim = kit.LastDeeds.Any(rules.LowersTheAim);
        made.Rouses = rules.Rouse(kit.BuffsForOthers);
        if (made.Full != null) made.Fills = rules.Becomes(made.Full);
        if (made.Empty != null) made.Empties = rules.Becomes(made.Empty);
        if (made.Companion != null) made.CompanionHelp = rules.With(made.Companion, kit.CompanionBuffs);
        made.Shapes = kit.Shapes.Select(s => (s.Monster, s.Monster == kit.Id ? null : rules.Becomes(s.Monster), s.Weight, s.Ranks)).ToList();
        if (made.CorpseId != null) made.Lie(kit, dd2, rules);
        (made.Next, made.NextLife, made.NextBrings, made.Costs) = (rules.Known(kit.NextForm), kit.NextLife, rules.Brings(kit.NextEffects), kit.Costs);
        made.Stand(kit, dd2, rules, foe);
        made.Name(lore, rules.Words);
        (made.Rules, made.Words, made.Unsaid, made.Calls) = (rules.All, rules.Words, rules.Unsaid, rules.Called);
        return made;
    }

    private Dd1FoeSkill Teach(SkillShape skill, string donor, Dd1FoeRules rules, char tier, bool riposte = false)
    {
        var deeds = rules.Of(skill);
        (skill.Captures, skill.Anchors, skill.Aims, skill.StrikesTheAimed) = (deeds.Captures, deeds.Anchors, deeds.Aims, deeds.StrikesTheAimed);
        string id = Dd1SkillToDd2.GeneratedId(donor, Monster, skill.Id);
        var ways = new List<Dd1FoeWay>();
        string Next() => ways.Count == 0 ? id : id + "__" + (ways.Count + 1);
        if (deeds.Raises.Count > 0)
            foreach (var (effect, share) in deeds.Raises)
            {
                string way = Next();
                Write(way, effect, Array.Empty<string>());
                ways.Add(new Dd1FoeWay { Id = way, Share = share });
            }
        else
            // Whoever may come with whom: DD2 knows an effect for each of them, but draws none itself.
            foreach (var come in Choices(deeds.Calls))
            {
                string way = Next();
                Write(way, null, come.Select((who, i) => who < 0 ? null : deeds.Calls[i].Who[who].Effect).Where(e => e != null).ToList());
                ways.Add(new Dd1FoeWay
                {
                    Id = way, Come = come, Share = come.Select((who, i) => who < 0 ? 1f - deeds.Calls[i].Chance
                        : deeds.Calls[i].Chance * deeds.Calls[i].Who[who].Weight / deeds.Calls[i].Who.Sum(w => w.Weight)).Aggregate(1f, (a, b) => a * b),
                });
            }
        return new Dd1FoeSkill { Dd1 = skill, Donor = donor, Torch = deeds.Torch, HarderOnTheMarked = deeds.Against.Count > 0, Ways = ways, Calls = deeds.Calls };

        void Write(string way, string raises, IReadOnlyList<string> calls)
        {
            if (skill.DamageMax > 0 && !skill.Friendly)
            {
                int least = Math.Max(1, Round(skill.DamageMin * Harder(tier) * Body.Harm)), most = Math.Max(least, Round(skill.DamageMax * Harder(tier) * Body.Harm));
                rules.Add("ActorDataStats", way, "key_map,health_damage,health_damage_range,crit_chance",
                    $"add_stats,{least},{most - least}," + Dd1FoeRules.Number(skill.CritValid ? skill.Crit : 0f));
            }
            var effects = new List<string>();
            if (raises != null) effects.Add("target_effects," + raises);
            else if (deeds.Target.Count > 0) effects.Add("target_effects," + string.Join(",", deeds.Target.Distinct()));
            // Three who come at once are three effects: DD2 does the same one only once.
            var each = calls.Select((call, i) => calls.Take(i).Count(c => c == call) is var before && before > 0 ? rules.Again(call, before + 1) : call);
            if (riposte) deeds.Self.Add(Dd1FoeRules.Ready);
            if (deeds.Self.Count + calls.Count > 0) effects.Add("performer_effects," + string.Join(",", deeds.Self.Concat(each).Distinct()));
            if (deeds.After.Count > 0) effects.Add("performer_after_target_effects," + string.Join(",", deeds.After.Distinct()));
            if (effects.Count > 0) rules.Add("ActorDataEffects", way, effects.ToArray());
            rules.Add("ActorDataSkill", way, Aim(skill, way, deeds, raises != null, riposte).ToArray());
        }
    }

    // Every choice there is among those who may be called: one number for each call, -1 for nobody.
    private static IEnumerable<IReadOnlyList<int>> Choices(IReadOnlyList<Dd1Call> calls)
    {
        IEnumerable<IReadOnlyList<int>> all = new[] { Array.Empty<int>() };
        foreach (var call in calls)
        {
            var who = Enumerable.Range(0, call.Who.Count).Concat(call.MayFail ? new[] { -1 } : Array.Empty<int>()).ToList();
            all = all.SelectMany(_ => who, (before, one) => (IReadOnlyList<int>)before.Append(one).ToList()).ToList();
        }
        return all;
    }

    // Whom the skill may reach and from where, in DD2's words. DD1's own choice among its skills is made elsewhere (Dd1Brain):
    // none of them is forced or has to wait here.
    private static IEnumerable<string> Aim(SkillShape skill, string id, Dd1FoeDeeds deeds, bool raises, bool riposte)
    {
        bool alone = skill.TargetRanks.Count == 0 && !raises, friendly = skill.Friendly || alone || raises;
        yield return "m_IsFriendly," + (friendly ? "True" : "False");
        if (alone) { yield return "m_IsFriendlySelfTargetValid,True"; yield return "m_IsOnlySelfTargetValid,True"; }
        else if (friendly && !raises && skill.SelfTargetValid) yield return "m_IsFriendlySelfTargetValid,True";
        yield return "launch_ranks," + Ranks(skill.LaunchRanks);
        if (raises) yield return "target_ranks,1,2,3,4";
        else if (!alone) yield return "target_ranks," + Ranks(skill.TargetRanks);
        yield return "m_IsMultiHit," + (skill.AllTargets || skill.ExtraTargets > 0 ? "True" : "False");
        // It may strike one more: as many as DD2 lets it pick, and the brain says how many it takes this time.
        if (!skill.AllTargets && skill.ExtraTargets > 0) yield return "m_MultiHitTargetLimit," + (1 + skill.ExtraTargets);
        if (raises) yield return "m_AllConditionIds,target_is_corpse";
        else if (friendly && !alone) yield return "m_AllConditionIds,target_is_not_corpse_hidden";
        if (!friendly && skill.CanBeRiposted) yield return "m_CanBeRiposted,True";
        if (!friendly) yield return "m_ValidActOutTypes,skill_before,skill_after,skill_additional";
        yield return "m_AverageRankIgnored,False";
        if (deeds.Against.Count > 0) yield return "performer_buffs," + string.Join(",", deeds.Against.Distinct());
        if (riposte) { yield return "m_IsRiposteDamaging,True"; yield return "m_IsRiposteNonDamaging,True"; }      // a miss is answered too
        var ignores = new List<string>();
        if (riposte) ignores.Add("til_standard_riposte");
        if (skill.IgnoreProtection) ignores.Add("til_ignore_block_buff");
        if (skill.IgnoreGuard) ignores.Add("til_ignore_guard");
        if (skill.IgnoreStealth) ignores.Add("til_ignore_stealth");
        if (ignores.Count > 0) yield return "token_ignores," + string.Join(",", ignores);
        if (skill.PerBattleLimit > 0) yield return "m_Limit," + skill.PerBattleLimit;
        yield return "m_Tags," + (friendly ? "" : skill.Ranged ? "ranged," : "melee,") + (riposte ? "riposte," : "") + id + (skill.Id == Dd1FoeRules.Eye ? "," + Dd1FoeRules.SkillTag(skill.Id) : "");
        yield return "m_IsStallInvalidating,False";
    }

    // The living monster. The kind of creature DD2 takes its body for stays, as some of DD2's trinkets and skills go by it.
    private void Stand(Dd1EnemyKit kit, Func<string, string, string> dd2, Dd1FoeRules rules, Func<string, string> foe)
    {
        var growth = Growth(kit.Tier);
        int hp = kit.SharesLife ? kit.Hp * 4 / Size : kit.Hp;      // a line full of them has it together, and each shows all of it
        var stats = new List<string>
        {
            "key_map,health_max,speed,speed_number_of_turns",
            $"add_stats,{(kit.Untouchable && kit.NextForm != null ? hp : Math.Max(1, Round(hp * Tougher(kit.Tier) * Body.Life)))},{(kit.Speed < 0 ? kit.Speed / 2 : Math.Max(0, kit.Speed - (growth.Speed + 1) / 2))},{kit.Turns}",
        };
        // Whoever is another in every round has no use for tokens that only its first shape would get.
        bool shifts = kit.Shapes.Count > 0;
        // Whom DD2 may not strike it does not let act on himself either: whoever acts takes no harm from any blow instead, as DD1 has it.
        bool proof = kit.Untouchable && Skills.Count > 0;
        if (shifts || proof) (stats[0], stats[1]) = (stats[0] + ",health_damage_received_percent", stats[1] + "," + Dd1FoeRules.Number(proof ? -1f : 0f - kit.Protection));
        foreach (var (dd1, type) in new[] { ("stun", "stun"), ("blight", "blight"), ("bleed", "bleed"), ("move", "move"), ("debuff", "debuff") })
            stats.Add($"sub_stat,resistance,{type}," + Dd1FoeRules.Number(Math.Max(0f, (kit.Resists.TryGetValue(dd1, out float r) ? r : 0f) - growth.Resistance / 2)));
        stats.AddRange(Lines(dd2("ActorDataStats", Body.Of)).Where(l => l.StartsWith("sub_stat,resistance,burn,") || l.StartsWith("sub_stat,resistance,disease,")));
        stats.Add("sub_stat,resistance,death,0");
        rules.Add("ActorDataStats", Id, stats.ToArray());

        // DD1's armour takes a part off every blow, its dodge lets some go wide: DD2's tokens for the first blows.
        var start = new List<string>();
        if (kit.Protection >= .1f && !shifts && !kit.Untouchable) start.Add(kit.Protection > .34f ? "add_3_block" : kit.Protection > .2f ? "add_2_block" : "add_1_block");
        float dodge = kit.Dodge - growth.Dodge;
        if (kit.Untouchable) dodge = 0f;
        if (dodge >= .145f) start.Add(dodge >= .245f ? "add_2_dodge" : "add_1_dodge");
        start.AddRange(rules.AtItsStart(kit.SpawnEffects, Riposte != null));
        var effects = new List<string> { "turn_skip_effects,stun_temp_resist_buff_e" };
        if (start.Count > 0) effects.Insert(0, "spawn_effects," + string.Join(",", start));
        if (Simmers > 0) effects.Add("on_release_per_turn_captured_effects," + rules.Simmer(Simmers));   // DD2 settles it when they come out
        if (dodge >= .35f) effects.Add("turn_start_effects,add_1_dodge");   // a bird is hard to hit all through the fight
        if (rules.OnWhoever(kit.Answers) is { Count: > 0 } answers) effects.Add("on_hit_as_target_to_performer_effects," + string.Join(",", answers));
        rules.Add("ActorDataEffects", Id, effects.ToArray());

        var tags = new List<string> { "monster" };
        tags.AddRange(Tags(dd2("ActorDataClass", Body.Of)).Where(Creatures.Contains));
        if (Size > 1) tags.Add("large");
        if (kit.Boss) tags.Add("boss");
        tags.AddRange(kit.Kinds.Select(MonsterKinds.Tag));
        var kind = new List<string> { "m_Tags," + string.Join(",", tags), "m_Size," + Size, "m_IsTickTriggerValid,True", "m_IsStressTriggerValid,True", "m_IsStallCounted,True" };
        if (kit.NeverStalls) kind.Add("m_IsStallInvalidating,True");
        if (kit.Untouchable && !proof) kind.Add("m_IsTargetable,False");
        if (kit.LifeLinkBaseClass != null && foe(kit.LifeLinkBaseClass + "_" + kit.Tier) is { } life)
        {
            kind.Add("m_DeathChainIds," + life);
            kind.Add("m_IsDeathChainDeathClassValid,False");
            LivesBy = kit.LifeLinkBaseClass + "_" + kit.Tier;
        }
        if (shifts) kind.Add("m_ActorChangeClassHealType,MAX_HP_DELTA");      // another shape, the same life
        if (NextBrings.Count > 0) kind.Add("m_DeathFrontActorClassIds," + string.Join(",", NextBrings.Select(foe)));
        if (kit.SharesLife)
        {
            kind.Add("m_DeathChainIds," + string.Join(",", kit.Brood.Select(foe).Where(f => f != null)));
            kind.Add("m_IsDeathChainDeathClassValid,False");
        }
        rules.Add("ActorDataClass", Id, kind.ToArray());
    }

    private static readonly HashSet<string> Creatures = new() { "gaunt", "cadaver", "military", "fanatic", "pillager", "animal", "vermin", "coven", "swine",
        "beastmen", "coastal", "cosmic", "cultist", "gentry", "ghoul", "dog", "carrion" };

    // What is left of it: DD1's corpse, which holds the rank for three rounds.
    private void Lie(Dd1EnemyKit kit, Func<string, string, string> dd2, Dd1FoeRules rules)
    {
        int life = kit.Tier switch { 'A' => Size > 1 ? 15 : 7, 'B' => Size > 1 ? 21 : 10, _ => Size > 1 ? 29 : 14 };
        rules.Add("ActorDataStats", CorpseId, "key_map,health_max", "add_stats," + life, "sub_stat,resistance,stun,2", "sub_stat,resistance,debuff,2", "sub_stat,resistance,move,2");
        rules.Add("ActorDataClass", CorpseId, "m_Tags,corpse,monster", "m_IsBattleComplete,True", "m_ClearContainerTypes,BuffContainer,TokenContainer,DotContainer",
            "m_Size," + Size, "m_IgnoredSkillAttributeTypes,TOKEN_ADD,BUFF_ADD,QUIRK_ADD", "m_IsTickTriggerValid,False", "m_SkillBlockId,corpse", "m_DeathRound,3",
            "m_TokenViewValid,False", "m_IsEffectsReasonValid,False", "m_IsSummonReplacable,True");   // a newcomer takes its rank
    }

    private void Name(Dd1Lore lore, Dictionary<string, string> words)
    {
        string name = lore != null && lore.MonsterNames.TryGetValue(Monster, out var known) ? known : Family;
        words[Id] = words["actor_class_" + Id] = name;
        if (CorpseId != null) words[CorpseId] = words["actor_class_" + CorpseId] = "Corpse";
        foreach (var skill in Skills)
            foreach (var (id, _) in skill.Ways)
                words["skill_name_" + id] = lore != null && lore.MonsterSkillNames.TryGetValue(skill.Dd1.Id, out var called) ? called : skill.Dd1.Id;
        if (Riposte != null) words["skill_name_" + Riposte.Ways[0].Id] = "Riposte";
    }

    private static string Ranks(IEnumerable<int> ranks) => string.Join(",", ranks.Select(r => r.ToString(CultureInfo.InvariantCulture)));
    private static int Round(float value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
    private static IEnumerable<string> Lines(string text) => (text ?? "").Replace("\r", "").Split('\n').Select(l => l.TrimEnd(','));
    private static IEnumerable<string> Tags(string text) => Lines(text).Where(l => l.StartsWith("m_Tags,", StringComparison.Ordinal)).SelectMany(l => l.Split(',').Skip(1));
}
