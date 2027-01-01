using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DarkestDungeon3.Core.Campaign.Town;

/// <summary>What there is to better in a DD2 skill, read from what DD2 lets it do (<see cref="Read"/>).</summary>
public sealed class SkillFacts
{
    /// <summary>One of the skill's effects in DD2.</summary>
    public struct Effect
    {
        /// <summary>It falls on the target (else on the hero who uses the skill).</summary>
        public bool OnTarget;
        public string Token;
        /// <summary>How many of it, and how many of its kind DD2 lets one bearer have (0: any number).</summary>
        public int Count, Limit;
        /// <summary>DD2 calls the token a good one.</summary>
        public bool Good;
        /// <summary>The resistance that can turn the token or the malady away: "stun", "debuff"; null for none.</summary>
        public string Resist;
        /// <summary>bleed, blight, burn, or hot for healing over time.</summary>
        public string Dot;
        public bool Moves, Heals, Calms;
    }

    public bool Damages, Heals, HealsLater;
    /// <summary>The damage DD2 writes on it, in the middle; 0 where it has none of its own.</summary>
    public float Might;
    /// <summary>It takes stress away, from the target or else from the hero.</summary>
    public bool Calms, CalmsTarget;
    /// <summary>The resistances of DD2 it has to get past: bleed, blight, burn, move, stun, debuff.</summary>
    public readonly SortedSet<string> Resisted = new(StringComparer.Ordinal);
    /// <summary>A good token there is room for one more of, and who gets it: the target, or else the hero.</summary>
    public string Token;
    public bool TokenToTarget;

    /// <summary>Whether what stands in this list of DD2's ActorDataEffects ("target_effects", "performer_effects"…) falls on the target.</summary>
    public static bool FallsOnTarget(string list) => list.StartsWith("target", StringComparison.Ordinal) || list.EndsWith("_to_target_effects", StringComparison.Ordinal);

    /// <summary>The resistance against a token with these tags, or against buffs with those.</summary>
    public static string ResistOf(IEnumerable<string> token, IEnumerable<string> buffs) =>
        token.Contains("stun_type") ? "stun" : token.Contains("vs_resistance_debuff") || buffs.Contains("debuff") ? "debuff" : null;

    public static SkillFacts Read(bool damages, bool friendly, IEnumerable<Effect> effects)
    {
        var facts = new SkillFacts { Damages = damages };
        var given = new List<(string Token, bool ToTarget, int Count, int Limit)>();
        foreach (var effect in effects)
        {
            if (effect.Dot == "hot") facts.HealsLater = true;
            facts.Heals |= effect.Heals;
            if (effect.Calms)
            {
                facts.Calms = true;
                facts.CalmsTarget |= effect.OnTarget && friendly;
            }
            if (!friendly && effect.OnTarget)
            {
                if (effect.Dot != null && effect.Dot != "hot") facts.Resisted.Add(effect.Dot);
                if (effect.Resist != null) facts.Resisted.Add(effect.Resist);
                if (effect.Moves) facts.Resisted.Add("move");
            }
            if (!effect.Good || effect.Token == null || effect.OnTarget && !friendly) continue;
            int at = given.FindIndex(g => g.Token == effect.Token && g.ToTarget == effect.OnTarget);
            if (at < 0) given.Add((effect.Token, effect.OnTarget, Math.Max(1, effect.Count), effect.Limit));
            else given[at] = (effect.Token, effect.OnTarget, given[at].Count + Math.Max(1, effect.Count), effect.Limit);
        }
        // What a friend gets comes before what the hero keeps. A bearer who is full of a token has no use for one more.
        given = given.OrderBy(g => g.ToTarget ? 0 : 1).ToList();
        var room = given.FirstOrDefault(g => g.Limit == 0 || g.Count < g.Limit);
        facts.Token = room.Token ?? new[] { "speed", "dodge", "block" }.First(token => given.All(g => g.Token != token));
        facts.TokenToTarget = room.Token != null ? room.ToTarget : given.Count > 0 && given[0].ToTarget;
        return facts;
    }
}

/// <summary>What some steps of training add to one skill, in DD2's own lines and in words.</summary>
public sealed class SkillGains
{
    /// <summary>ActorDataStats lines, "" for none.</summary>
    public string Stats = "";
    /// <summary>An Effect's lines (null for none), and the list of ActorDataEffects it stands in.</summary>
    public string Effect, EffectList;
    public readonly List<string> Words = new();
}

/// <summary>
/// The five levels of a combat skill that DD1's Guild teaches, with its prices, the resolve and the Guild's own upgrade each one asks
/// for, for DD2's skills. The third level is DD2's mastered version. Every other one is a step: DD1 gives a skill five points
/// of accuracy and one of critical hits, ten points more chance for what it inflicts, and a fifth more of what it hands out;
/// DD2 has no accuracy, so a step is five percent of damage here. DD2's mastery is worth far more than a step: its blows are 29 %
/// stronger on average, its heals a quarter to a half. So the second level goes two thirds of the way there. With a mere step in its
/// place the third level decided a veteran's long quest by itself: of a hundred parties without trinkets 26 came back whole with the
/// second and 87 with the third, now 50 and 87.
/// </summary>
public static class SkillLevels
{
    public const int Top = 5, Mastered = 3;
    private const float OnTheWay = 2f / 3f;

    // DD1's tree, for DD2's skills that DD1 does not know.
    private static readonly int[] Gold = { 1000, 250, 750, 1250, 2500 }, Resolve = { 0, 1, 2, 3, 5 };

    /// <summary>The level of a hero's skill: 0 while it is not learned. A hero of an older save who mastered it has the third.</summary>
    public static int Of(HeroRecord hero, string skillId, bool known)
    {
        int trained = hero.SkillRanks.TryGetValue(skillId, out int rank) ? Math.Min(rank, Top) : 0;
        if (hero.MasteredSkills.Contains(skillId)) return Math.Max(Mastered, trained);
        return !known ? 0 : trained >= Mastered - 1 ? Mastered - 1 : 1;
    }

    /// <summary>What the next level after <paramref name="level"/> asks for. Null at the top.</summary>
    public static HeroUpgradeLevel Next(HeroUpgrades upgrades, string classId, string skillId, int level)
    {
        if (level < 0 || level >= Top) return null;
        var tree = upgrades?.SkillTree(classId, skillId);
        var own = tree != null && tree.Count > level ? tree[level] : null;
        return new HeroUpgradeLevel
        {
            TreeId = own?.TreeId, Code = level.ToString(CultureInfo.InvariantCulture),
            Gold = own == null ? Gold[level] : level == 0 ? Math.Max(250, own.Gold) : own.Gold,
            Resolve = own?.Resolve ?? Resolve[level],
            Prerequisites = level == 0 ? new List<string>() : new List<string> { "guild.skill_levels:" + "abcd"[level - 1] },
        };
    }

    /// <summary>How many steps a hero is ahead of what DD2 says of the version of the skill that they use.</summary>
    /// <param name="mastery">DD2 has a mastered version of the skill. Without one the third level is a step like the others.</param>
    public static int Steps(int level, bool mastery) => level <= 1 ? 0 : mastery && level >= Mastered ? level - 2 : level - 1;

    /// <summary>What <paramref name="steps"/> steps add to a skill.</summary>
    /// <param name="tokenName">DD2's word for a token.</param>
    /// <param name="mastered">DD2's mastered version, if this is the one before it and the hero on the way there.</param>
    public static SkillGains Gains(SkillFacts skill, int steps, Func<string, string> tokenName = null, SkillFacts mastered = null)
    {
        var gains = new SkillGains();
        if (steps <= 0) return gains;
        float damage = .05f * steps, healing = .1f * steps;
        if (mastered != null)
        {
            if (skill.Might > 0f) damage = Math.Max(damage, (float)Math.Round((mastered.Might / skill.Might - 1f) * OnTheWay * 20f, MidpointRounding.AwayFromZero) / 20f);
            healing *= 2f;
        }
        static string N(float n) => n.ToString("0.##", CultureInfo.InvariantCulture);
        static string Said(string word) => char.ToUpperInvariant(word[0]) + word.Substring(1);
        var lines = new List<string>();
        void Percent(string key, float all, string words)
        {
            lines.Add(key + N(all) + ",");
            gains.Words.Add("+" + N(all * 100) + "% " + words);
        }
        if (skill.Damages)
        {
            lines.Add($"key_map,health_damage_dealt_percent,crit_chance,\nadd_stats,{N(damage)},{N(.02f * steps)},");
            gains.Words.Add($"+{N(damage * 100)}% DMG");
            gains.Words.Add($"+{2 * steps}% CRIT");
        }
        if (skill.Heals) Percent("sub_stat,health_heal_dealt_percent,skill,", healing, "Healing Given");
        foreach (string resist in skill.Resisted) Percent($"sub_stat,resistance_ignore,{resist},", .1f * steps, Said(resist) + " Piercing");
        if (steps >= 3)
            foreach (string dot in skill.Resisted.Where(r => r is "bleed" or "blight" or "burn"))
            {
                lines.Add($"sub_stat,dot_effect_value_dealt_change,{dot},1,");
                gains.Words.Add($"+1 {Said(dot)} each turn");
            }
        if (skill.HealsLater)
        {
            lines.Add($"sub_stat,dot_effect_value_dealt_change,hot,{(steps + 1) / 2},");
            gains.Words.Add($"+{(steps + 1) / 2} healing each turn");
            if (steps >= 2)
            {
                lines.Add("sub_stat,dot_extra_duration_dealt,hot,1,");
                gains.Words.Add("one turn longer");
            }
        }
        if (lines.Count > 0) gains.Stats = string.Join("\n", lines) + "\n";

        string chance = $"m_Chance,{N(.2f * steps)},\n";
        if (skill.Calms && !skill.Damages)
        {
            gains.Effect = chance + "m_StressHeal,1,\n";
            gains.EffectList = skill.CalmsTarget ? "target_effects" : "performer_effects";
            gains.Words.Add($"-10 Stress ({20 * steps}% chance)");
        }
        else if (gains.Words.Count == 0)
        {
            // A skill that neither hurts, heals nor hampers hands out one token more now and then.
            gains.Effect = chance + $"m_TokenAddId,{skill.Token},\nm_TokenAddAmount,1,\n";
            gains.EffectList = skill.TokenToTarget ? "target_effects" : "performer_effects";
            gains.Words.Add($"+1 {tokenName?.Invoke(skill.Token) ?? skill.Token.Replace('_', ' ')} ({20 * steps}% chance)");
        }
        return gains;
    }
}
