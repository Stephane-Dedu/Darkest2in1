using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Buff;
using Assets.Code.Effect;
using Assets.Code.Library;
using Assets.Code.Skill;
using Assets.Code.Source;
using Assets.Code.Token;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using HarmonyLib;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// The Guild's levels (<see cref="SkillLevels"/>) in DD2's fights. A hero gets a hidden, lasting buff for every skill they are
/// ahead with, and DD2 itself lets a buff hold only while a certain skill is used.
/// </summary>
internal static class SkillTraining
{
    private const string Prefix = "dd3_level_", Source = "dd3_guild";
    private static readonly AccessTools.FieldRef<TokenDefinition, int> TokenLimit = AccessTools.FieldRefAccess<TokenDefinition, int>("m_Limit");

    /// <summary>What DD2 lets the skill do: from its libraries when they are open, else from their tables.</summary>
    private static SkillFacts Facts(string skillId)
    {
        if (OwnRules.Get<ActorDataSkill>(skillId) is not { } skill) return HeroPathBridge.Facts(skillId);
        var effects = new List<SkillFacts.Effect>();
        foreach (var group in skill.ActorDataEffects?.EffectGroups ?? new List<EffectGroup<ActorDataEffectType>>())
            foreach (var effect in group.SourceEffects.Select(s => s.Definition))
            {
                var token = effect.m_TokenAddId == null ? null : OwnRules.Get<TokenDefinition>(effect.m_TokenAddId);
                effects.Add(new SkillFacts.Effect
                {
                    OnTarget = SkillFacts.FallsOnTarget(group.m_EffectType.m_EffectsParseKey), Token = effect.m_TokenAddId, Count = effect.m_TokenAddAmount, Limit = token == null ? 0 : TokenLimit(token),
                    Good = token?.Tags.Contains("positive") == true,
                    Resist = SkillFacts.ResistOf(token?.Tags ?? new List<string>(), effect.Buffs?.SelectMany(buff => buff.Tags) ?? new List<string>()),
                    Dot = effect.m_DotAddId == null ? null : OwnRules.Get<Assets.Code.Dot.DotDefinition>(effect.m_DotAddId)?.m_Type,
                    Moves = effect.HasMove, Heals = effect.HasHealthHeal, Calms = effect.HasStressHeal,
                });
            }
        var facts = SkillFacts.Read(skill.GetIsDamaging() && !skill.m_IgnoreDamageMultipliers, skill.m_IsFriendly, effects);
        var stats = Core.Dd1.Dd1SkillToDd2.Stats(Dd1SkillData.Text<ActorDataStats>(skillId));
        if (stats.TryGetValue("health_damage", out float least)) facts.Might = least + (stats.TryGetValue("health_damage_range", out float range) ? range / 2f : 0f);
        return facts;
    }

    /// <summary>DD2's mastered version of a skill, which the Guild's second level leads up to; null for one that is mastered or cannot be.</summary>
    private static SkillFacts Onward(string skillId) => skillId.EndsWith("_u", StringComparison.Ordinal) ? null : Facts(skillId + "_u");

    /// <summary>How many steps a hero is ahead of the version of the skill that they use.</summary>
    private static int Steps(string baseId, int level) => SkillLevels.Steps(level, HasMastery(baseId));

    /// <summary>Whether there is a mastered version of the skill. The Shieldbreaker's come from DD1 and have none.</summary>
    public static bool HasMastery(string baseId) => VilhelmKit.Find(baseId) != null || HeroPathBridge.Catalog?.CanMaster(baseId) == true;

    /// <summary>What a level adds to the version of the skill a hero then uses, in words; "" for nothing.</summary>
    public static string Words(string baseId, string skillId, int level) =>
        Facts(skillId) is { } facts ? string.Join(", ", SkillLevels.Gains(facts, Steps(baseId, level), HeroPathBridge.TokenName, Onward(skillId)).Words) : "";

    /// <summary>Puts what a hero learned at the Guild on their fresh actor, once its path and its mastered skills are settled.</summary>
    internal static void Apply(HeroRecord hero, ActorInstance actor)
    {
        if (actor.BuffContainer == null) return;
        var told = new List<string>();
        foreach (string baseId in hero.SkillRanks.Keys.Concat(hero.MasteredSkills).Distinct())
        {
            int level = SkillLevels.Of(hero, baseId, known: true), steps = Steps(baseId, level);
            if (steps == 0 || OwnRules.Get<ActorDataSkill>(HeroPathBridge.SkillId(hero, baseId)) is not { } skill) continue;
            if (Buff(skill, steps) is not { } buff) continue;
            actor.BuffContainer.TryAdd(buff, isLockedTeamPosition: false, SourceType.CLASS, Source, actor.ActorGuid);
            told.Add($"{baseId} {level}");
        }
        if (told.Count == 0) return;
        actor.BuffContainer.RefreshActiveBuffs();
        Plugin.Log.LogInfo($"[party] {hero.Name}: skill levels {string.Join(", ", told)}");
    }

    private static BuffDefinition Buff(ActorDataSkill skill, int steps)
    {
        string id = Prefix + skill.Id + "_" + steps;
        if (OwnRules.Get<BuffDefinition>(id) is { } made) return made;
        if (Facts(skill.Id) is not { } facts) return null;
        var gains = SkillLevels.Gains(facts, steps, null, Onward(skill.Id));
        if (gains.Stats.Length > 0) OwnRules.Add("ActorDataStats", id, gains.Stats);
        if (gains.Effect != null)
        {
            OwnRules.Add("Effect", id, gains.Effect);
            OwnRules.Add("ActorDataEffects", id, gains.EffectList + "," + id + ",\n");
        }
        OwnRules.Add("Condition", id, "m_ConditionType,skill,\nm_ConditionActorType,NONE,\nm_ConditionString," + skill.ConditionId + ",\nm_ConditionNumberType,BOOL,\n");
        OwnRules.Add("Buff", id, Dd1NativeBuffs.Lasting + Dd1NativeBuffs.Hidden);
        return OwnRules.Get<BuffDefinition>(id);
    }

    /// <summary>What the Guild added to this skill of a hero of ours, from the buff it left on them; null for nothing.</summary>
    internal static (int Level, string Words)? On(ActorInstance actor, ActorDataSkill skill)
    {
        if (actor?.BuffContainer == null || skill == null || !Dd1Stress.Owns(actor)) return null;
        foreach (var buff in actor.BuffContainer.GetInstances())
            if (buff.Definition.Id.StartsWith(Prefix + skill.Id + "_", StringComparison.Ordinal) && int.TryParse(buff.Definition.Id.Substring(Prefix.Length + skill.Id.Length + 1), out int steps)
                && Facts(skill.Id) is { } facts)
                return (skill.Id.EndsWith("_u", StringComparison.Ordinal) ? steps + 2 : steps + 1, string.Join(", ", SkillLevels.Gains(facts, steps, HeroPathBridge.TokenName, Onward(skill.Id)).Words));
        return null;
    }
}

/// <summary>In a fight DD2 tells a skill's damage without what the hero brings to it: the Guild's level gets a line of its own.</summary>
[HarmonyPatch(typeof(SkillDescription), nameof(SkillDescription.GetTopBarString))]
internal static class SkillLevelInWords
{
    private static void Postfix(ActorDataSkill actorDataSkill, ActorInstance actorInstance, ref string __result)
    {
        if (SkillTraining.On(actorInstance, actorDataSkill) is { } trained)
            __result = (string.IsNullOrEmpty(__result) ? "" : __result + "\n") + $"Level {trained.Level}: {trained.Words}";
    }
}
