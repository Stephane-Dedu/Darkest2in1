using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DarkestDungeon3.Core.Dd1;

namespace DarkestDungeon3.Core.Campaign.Town;

/// <summary>
/// Sir Vilhelm's eight skills; he carries five of them. A skill of the Crusader (the donor) lends each its camera and the
/// moment of its blow, and whatever the kit does not say itself: targets, numbers, effects.
/// His own is the Dark Hand. Every blow on a burning foe feeds it with a Dark Sigil, and it spends them on one great blow
/// that goes through a guard and drains life.
/// </summary>
public static class VilhelmKit
{
    /// <summary>The token that feeds the Dark Hand, how many he can hold and how many the hand asks for.</summary>
    public const string Sigil = "dd3_dark_sigil";
    public const int SigilLimit = 3, SigilsForTheHand = 2;

    private const string SigilOfBurning = "dd3_sigil_of_burning", SigilAtOnce = "dd3_sigil", SigilsSpent = "dd3_sigils_spent";
    private const string EnoughSigils = "dd3_enough_sigils", AllSigils = "dd3_all_sigils";
    private const string LifeDrained = "dd3_life_drained", MoreLifeDrained = "dd3_life_drained_u";

    /// <summary>One rank of a skill: only what differs from the donor's.</summary>
    internal sealed class Rank
    {
        /// <summary>Least and greatest damage, and the chance of a critical blow.</summary>
        internal (int Least, int Most, double Crit)? Blow;
        /// <summary>Lines in DD2's words that replace the donor's lines of the same key.</summary>
        internal string[] Rules = Array.Empty<string>();
        /// <summary>The effects in DD2's words; null leaves the donor's.</summary>
        internal string[] Effects;
    }

    public sealed class Skill
    {
        public string Key { get; }
        public string Name { get; }
        public string Donor { get; }
        public string Id { get; }
        internal Rank First { get; }
        internal Rank Mastered { get; }
        internal Skill(string key, string name, string donor, Rank first = null, Rank mastered = null)
        {
            (Key, Name, Donor) = (key, name, donor);
            (First, Mastered) = (first ?? new Rank(), mastered ?? first ?? new Rank());
            Id = Dd1SkillToDd2.GeneratedId(donor, ExperimentalHeroes.Vilhelm, key);
        }
    }

    public static IReadOnlyList<Skill> Skills { get; } = new[]
    {
        new Skill("slash", "Onyx Slash", "cru_smite",
            new Rank { Effects = new[] { "target_effects,end_combo", "performer_per_target_effects," + SigilOfBurning } }),
        new Skill("sweep", "Onyx Sweep", "cru_reap",
            new Rank { Blow = (3, 4, .05), Effects = new[] { "target_effects,skill_dot_small_burn",
                "performer_per_target_effects," + SigilOfBurning } },
            new Rank { Blow = (4, 6, .05), Effects = new[] { "target_effects,skill_dot_medium_burn",
                "performer_per_target_effects," + SigilOfBurning } }),
        new Skill("heal", "Great Heal", "cru_battle_heal"),
        new Skill("blackflame", "Elfriede's Blackflame", "cru_radiance",
            new Rank { Effects = new[] { "performer_effects,hot_heal_small,cru_radiance_spd_buff_e,cru_radiance_ranged_bonus_e,cru_radiance_melee_bonus_e," + SigilAtOnce } },
            new Rank { Effects = new[] { "performer_effects,cru_radiance_u_hot,cru_radiance_u_spd_buff,cru_radiance_u_ranged_bonus_e,cru_radiance_u_melee_bonus_e," + SigilAtOnce } }),
        new Skill("hand", "Dark Hand", "cru_stunning_blow",
            new Rank { Blow = (8, 12, .10), Rules = HandRules, Effects = HandEffects(LifeDrained) },
            new Rank { Blow = (10, 15, .15), Rules = HandRules, Effects = HandEffects(MoreLifeDrained) }),
        new Skill("advance", "Advancing Strike", "cru_holy_lance",
            new Rank { Effects = new[] { "target_effects,skill_dot_small_burn", "performer_effects,move_forward_1",
                "performer_per_target_effects," + SigilOfBurning } },
            new Rank { Effects = new[] { "target_effects,skill_dot_medium_burn,prime_combo", "performer_effects,move_forward_1",
                "performer_per_target_effects," + SigilOfBurning } }),
        new Skill("serpent", "Black Serpent", "cru_zealous_accusation",
            new Rank { Blow = (2, 3, .05), Rules = SerpentRules, Effects = new[] { "target_effects,skill_dot_small_burn",
                "performer_per_target_effects," + SigilOfBurning } },
            new Rank { Blow = (3, 5, .05), Rules = SerpentRules, Effects = new[] { "target_effects,skill_dot_medium_burn",
                "performer_per_target_effects," + SigilOfBurning } }),
        new Skill("ward", "Dark Shield", "cru_bulwark_of_faith",
            new Rank { Effects = new[] { "performer_effects,add_2_block,add_2_taunt_nr," + SigilAtOnce } },
            new Rank { Effects = new[] { "performer_effects,add_2_block,add_3_taunt_nr,hot_heal_small," + SigilAtOnce } }),
    };

    // He strikes what stands before him, whatever it holds up against him, once the hand is fed.
    private static string[] HandRules => new[] { "m_AllConditionIds," + EnoughSigils, "performer_buffs," + AllSigils,
        "token_ignores,til_piercing,til_ignore_block" };
    private static string[] HandEffects(string drain) => new[] { "target_effects,ignored_token_remove_1_block_plus,ignored_token_remove_1_block",
        "performer_per_target_effects," + drain, "performer_after_target_effects," + SigilsSpent };
    // The black flame runs along the ground to those who hide behind.
    private static string[] SerpentRules => new[] { "launch_ranks,1,2,3", "target_ranks,3,4" };

    /// <summary>What his skills need of DD2's rules besides themselves: the sort of the entry, its id and its text in DD2's
    /// words, in the order DD2 has to learn them.</summary>
    public static IReadOnlyList<(string Kind, string Id, string Text)> Rules { get; } = new[]
    {
        ("Token", Sigil, "m_Chance,1\nm_ConsumeTypes,manual\nm_Tags,token,top," + Sigil + "\nm_Limit," + SigilLimit + "\nm_ShowDescription,True\n"),
        ("Condition", EnoughSigils, SigilCount(SigilsForTheHand)),
        ("Condition", AllSigils, SigilCount(SigilLimit)),
        ("ActorDataStats", AllSigils, "key_map,health_damage_dealt_percent\nadd_stats,0.5\n"),
        ("Buff", AllSigils, "m_DurationType,skill_calculate\nm_DurationAmount,1\nm_ConditionId," + AllSigils + "\n"),
        ("Effect", SigilAtOnce, AddSigil),
        ("Effect", SigilOfBurning, AddSigil + "all_conditions,target_has_burn_dot\n"),
        ("Effect", SigilsSpent, "m_Chance,1\nm_TokenRemoveTag," + Sigil + "\nm_TokenRemoveAmount," + SigilLimit + "\nm_IsVisible,False\n"),
        ("Effect", LifeDrained, Heal(.20)),
        ("Effect", MoreLifeDrained, Heal(.30)),
    };

    private static string AddSigil => "m_Chance,1\nm_TokenAddId," + Sigil + "\nm_TokenAddAmount,1\nm_ShowValue,False\n";
    private static string Heal(double part) => "m_Chance,1\nm_HealthHealPercent," + part.ToString(CultureInfo.InvariantCulture) + "\nm_CritChance,0.05\nm_CritMultiplier,0.5\n";
    private static string SigilCount(int least) => "m_ConditionType,token_tag_amount\nm_ConditionActorType,PERFORMER\nm_ConditionString," + Sigil
        + "\nm_ConditionNumber," + least + "\nm_ConditionNumberType,GREATER_THAN_OR_EQUAL\n";

    // DD2 draws the sigil with the sign it has for an Occultist's gathered power.
    private const string Sign = "<sprite name=\"token_uc_power\">", Notable = "<color=#{notable}>", Buff = "<color=#{buff}>", End = "</color>";
    private const string Flame = "<sprite name=\"icon_burn\">";

    /// <summary>His own words for the pages and tips of DD2, by DD2's keys. A colour is written as DD2's text files write it.</summary>
    public static IReadOnlyDictionary<string, string> Words { get; } = MakeWords();
    private static Dictionary<string, string> MakeWords()
    {
        var words = new Dictionary<string, string>
        {
            ["token_" + Sigil] = Sign,
            ["token_name_" + Sigil] = Notable + "Dark Sigil" + End,
            ["token_" + Sigil + "_description"] = "Feeds the Dark Hand.\nGained by hitting a foe that has " + Flame + ".",
            ["effect_condition_" + EnoughSigils + "_override"] = Notable + "Requires Self" + End + " " + Sign + Sign,
            ["effect_skill_condition_" + SigilOfBurning + "_target_has_burn_dot_override"] = Sign + " when target " + Flame,
            ["performer_buff_desc_" + AllSigils + "_override"] = Buff + "+50% DMG" + End + " with " + Sign + Sign + Sign,
        };
        foreach (var skill in Skills) words["skill_name_" + skill.Id] = words["skill_name_" + skill.Id + "_u"] = skill.Name;
        return words;
    }

    // Asked for several times a frame by everything that shows him in a fight.
    private static readonly Dictionary<string, Skill> ById =
        Skills.SelectMany(s => new[] { (s.Id, s), (Id: s.Id + "_u", s) }).ToDictionary(p => p.Id, p => p.s);

    public static Skill Find(string id) => id != null && ById.TryGetValue(id, out var skill) ? skill : null;

    /// <summary>The five skills he comes with.</summary>
    public static string[] Loadout => Of("slash", "sweep", "heal", "blackflame", "hand");
    private static string[] FirstLoadout => Of("slash", "sweep", "heal", "blackflame", "advance");
    private static string[] Of(params string[] keys) => keys.Select(k => Skills.First(s => s.Key == k).Id).ToArray();

    /// <summary>A Vilhelm who was hired before he knew the Dark Hand, and whose skills were never changed, takes it up.</summary>
    public static bool TakeUpTheHand(HeroRecord hero)
    {
        if (hero == null || hero.ClassId != ExperimentalHeroes.Vilhelm || !new HashSet<string>(FirstLoadout).SetEquals(hero.EquippedSkills)) return false;
        hero.EquippedSkills.Clear(); hero.EquippedSkills.AddRange(Loadout);
        return true;
    }

    /// <summary>The skill in DD2's words: the donor's targets and conditions where the kit has none of its own, but its own
    /// history, cooldown and mastery.</summary>
    public static string SkillText(string donorText, Skill skill, bool mastered)
    {
        var own = (mastered ? skill.Mastered : skill.First).Rules.Concat(new[] { "m_SkillHistoryIdOverride," + skill.Id, "m_SkillCooldownIdOverride," + skill.Id }).ToList();
        var keys = new HashSet<string>(own.Select(Key)) { "m_ProfileUnlockId" };
        return Joined(Lines(donorText).Where(l => !keys.Contains(Key(l))).Concat(own));
    }

    /// <summary>The skill's numbers in DD2's words.</summary>
    public static string StatsText(string donorText, Skill skill, bool mastered) => (mastered ? skill.Mastered : skill.First).Blow is { } blow
        ? string.Format(CultureInfo.InvariantCulture, "key_map,health_damage,health_damage_range,crit_chance\nadd_stats,{0},{1},{2}\n", blow.Least, blow.Most - blow.Least, blow.Crit)
        : donorText;

    /// <summary>What the skill does besides its damage, in DD2's words.</summary>
    public static string EffectsText(string donorText, Skill skill, bool mastered) =>
        (mastered ? skill.Mastered : skill.First).Effects is { } own ? Joined(own) : donorText;

    /// <summary>His skills for the pages of the town: DD2 itself learns them only when an expedition begins.</summary>
    public static void Tell(Dd2Data.TrinketDescriptions dd2)
    {
        foreach (var (kind, id, text) in Rules) dd2.Add(kind, id, text);
        foreach (var skill in Skills)
            foreach (bool mastered in new[] { false, true })
            {
                string id = skill.Id + (mastered ? "_u" : ""), donor = skill.Donor + (mastered ? "_u" : "");
                dd2.Add("ActorDataSkill", id, SkillText(dd2.Source("ActorDataSkill", donor), skill, mastered));
                dd2.Add("ActorDataStats", id, StatsText(dd2.Source("ActorDataStats", donor), skill, mastered));
                dd2.Add("ActorDataEffects", id, EffectsText(dd2.Source("ActorDataEffects", donor), skill, mastered));
            }
        dd2.Add(Words);
    }

    private static string Key(string line) => line.Split(',')[0];
    private static IEnumerable<string> Lines(string text) => text.Replace("\r", "").Split('\n').Where(l => !string.IsNullOrWhiteSpace(l));
    private static string Joined(IEnumerable<string> lines) => string.Join("\n", lines) + "\n";
}
