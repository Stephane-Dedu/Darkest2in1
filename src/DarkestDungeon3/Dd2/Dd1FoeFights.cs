using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Actor.ActorController;
using Assets.Code.Actor.Events;
using Assets.Code.Combat;
using Assets.Code.Combat.Events;
using Assets.Code.Data;
using Assets.Code.Effect;
using Assets.Code.Skill;
using Assets.Code.Skill.Events;
using Assets.Code.Source;
using Assets.Code.UI;
using DarkestDungeon3.Core;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using HarmonyLib;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// DD1's monsters at work in DD2's fights. DD2 finds out what an enemy can do in its turn and then draws one of it. For
/// these their own brain decides, with the skill and everyone it is to strike, and DD2 is left with that one choice.
/// </summary>
internal static class Dd1FoeFights
{
    private static readonly Dictionary<uint, Dd1FoeInAction> Acting = new();
    private static Rng _rng = new(1);
    private static bool _reported;

    /// <summary>A new fight: nobody in it has made up its mind.</summary>
    internal static void Begin()
    {
        Acting.Clear();
        _rng = new Rng(Environment.TickCount);
        _reported = false;
    }

    /// <summary>A round begins: whoever drives the others on does so.</summary>
    internal static void RoundStarts()
    {
        if (FightState.Teams is not { } teams) return;
        foreach (var (actor, foe) in Foes(teams))
        {
            foe.RoundStarts();
            if (foe.Foe.Rouses is not { } rouses || OwnRules.Get<EffectDefinition>(rouses) is not { } effect) continue;
            foreach (var friend in Present(teams).Where(a => a != actor && a.TeamIndex == actor.TeamIndex && !IsCorpse(a)))
                EffectApply.Apply(new AppliedEffects.Input<EffectDefinition>(new[] { effect }, friend), SourceType.STATUS, foe.Foe.Id);
        }
    }

    /// <summary>The foe behind an actor of this fight, or null for everyone else, corpses too.</summary>
    private static Dd1FoeInAction Of(ActorInstance actor)
    {
        if (!Dd2Combat.InFight || actor is not { IsLiving: true } || Dd1FoeClasses.Of(actor.ActorDataId) is not { } foe || foe.Id != actor.ActorDataId) return null;
        // A corpse that is raised is somebody new.
        if (!Acting.TryGetValue(actor.ActorGuid, out var acting) || acting.Foe != foe) Acting[actor.ActorGuid] = acting = Dd1FoeClasses.Enter(foe);
        return acting;
    }

    private static List<(ActorInstance Actor, Dd1FoeInAction Foe)> Foes(BattleTeams teams) =>
        Present(teams).Select(a => (Actor: a, Foe: Of(a))).Where(f => f.Foe != null).ToList();

    private static List<ActorInstance> Present(BattleTeams teams)
    {
        var present = new List<ActorInstance>();
        for (int i = 0; i < teams.GetNumberOfTeams(); i++) present.AddRange(teams.GetTeam(i).Actors.Where(a => a is { IsLiving: true }));
        return present;
    }

    private static bool IsCorpse(ActorInstance actor) => actor.ActorDataClass?.ContainsTag("corpse") == true;

    // ---- What a brain sees ----

    private static List<Dd1Fighter> Fighters(BattleTeams teams)
    {
        var present = Present(teams);
        var guards = new HashSet<uint>(present.SelectMany(a => a.TokenContainer.GetInstances()).Where(t => t.Definition.Id == "guard").Select(t => t.SourceActorGuid));
        return present.Select(a => Seen(a, guards.Contains(a.ActorGuid))).ToList();
    }

    private static Dd1Fighter Seen(ActorInstance actor, bool guarding)
    {
        bool hero = actor.TeamIndex == BattleTeams.HERO_TEAM_INDEX, afflicted = Dd1Stress.Afflicted(actor);
        bool Has(string token) => actor.TokenContainer.GetNumberOfInstancesWithId(token) > 0;
        return new Dd1Fighter
        {
            Id = actor.ActorGuid,
            Hero = hero,
            Fallen = hero && IsCorpse(actor),
            Class = hero ? actor.ActorDataId : IsCorpse(actor) ? actor.Size > 1 ? "corpse_large" : "corpse"
                : Dd1Foe.MonsterOf(actor.ActorDataId) is { } monster ? Dd1Bestiary.Split(monster).Family : actor.ActorDataId,
            Rank = actor.GetFrontRank() + 1,   // DD2 counts from 0
            Size = actor.Size,
            Life = Dd2Api.HpFraction(actor),
            Stress = hero ? ResolveStress.Dd1(actor.Stress) : 0f,
            Marked = Has(Dd1FoeRules.Mark), Stunned = Has("stun"), Guarded = Has("guard"), Guarding = guarding, Hidden = Has("stealth"), Taunting = Has("taunt"),
            Afflicted = afflicted, Virtuous = !afflicted && Dd1Stress.Trait(actor) != null,
            AtDeathsDoor = actor.GetIsStatusActive(ActorStatusType.DEATHS_DOOR),
            Resists = harm => actor.GetUnclampedStatValue(ActorStatType.RESISTANCE, harm == "poison" ? "blight" : harm),
        };
    }

    // ---- DD2's turn ----

    /// <summary>DD2 has found out what an enemy can do. This runs before DD2 works out what each of it would bring about,
    /// and again whenever something in the turn changes that; the foe keeps to its choice as long as it can.</summary>
    [HarmonyPatch(typeof(SkillCalculation), "HandleEventActorControllerCalculatedValidSkills")]
    private static class Chooses
    {
        private static void Prefix(EventActorControllerCalculatedValidSkills __0, BattleTeams ___m_BattleTeams)
        {
            var actor = ___m_BattleTeams.GetActorFromActorGuid(__0.m_PerformerActorGuid);
            if (actor?.Controller?.GetCurrentTurnType() == null || Of(actor) is not { } foe) return;
            var open = actor.Controller.GetValidSkillTargetEntries();
            if (open == null || open.Count == 0) return;
            try { Leave(open, foe.Decide(Fighters(___m_BattleTeams), id => open.FirstOrDefault(s => s.m_SkillId == id)?.m_ValidTargetActorGuids ?? Array.Empty<uint>(), _rng)); }
            catch (Exception e)
            {
                // DD2 then draws one of the foe's skills itself.
                if (!_reported) Plugin.Log.LogError($"[foes] {foe.Foe.Monster} could not decide: {e}");
                _reported = true;
            }
        }

        // Nothing at all is left when the foe lets its turn pass.
        private static void Leave(IReadOnlyList<SkillTargetEntry> open, Dd1FoeDeed deed)
        {
            foreach (var skill in open)
                if (skill.m_SkillId != deed?.Id) skill.SetValidityType(SkillTargetValidityType.INVALID_SKILL_BLOCK);
                else if (skill.m_ValidTargetActorGuids is List<uint> targets)
                {
                    targets.Clear();
                    targets.AddRange(deed.Targets);
                }
        }
    }

    [HarmonyPatch(typeof(ActorControllerBase), nameof(ActorControllerBase.OnStartTurn))]
    private static class TurnStarts
    {
        private static void Postfix(ActorInstance ___m_PerformerActor) => Of(___m_PerformerActor)?.TurnStarts();
    }

    [HarmonyPatch(typeof(ActorControllerBase), nameof(ActorControllerBase.OnEndTurn))]
    private static class TurnEnds
    {
        private static void Prefix(ActorInstance ___m_PerformerActor) => Of(___m_PerformerActor)?.TurnEnds();
    }

    /// <summary>It acts: from here on nothing changes its mind. Some of what it does eats at the party's light.</summary>
    [HarmonyPatch(typeof(EventSkillFinalizeResults), nameof(EventSkillFinalizeResults.Trigger))]
    private static class Acts
    {
        private static void Postfix(SkillCalculation.SkillResult skillResult)
        {
            if (skillResult == null || Of(Dd2Api.Actor(skillResult.m_PerformerActorGuid)) is not { Deed: { } deed } foe || deed.Id != skillResult.m_SkillId) return;
            foe.Acts();
            if (deed.Skill.Torch > 0 && skillResult.ActorResults.Any(r => r.IsHit)) Driver.Instance?.Darken(deed.Skill.Torch);
        }
    }

    /// <summary>The round's last turn is over. DD1 gives some of them one more there, when a corpse lies in reach to be raised.</summary>
    [HarmonyPatch(typeof(BattleTurnOrder), nameof(BattleTurnOrder.IncrementTurn))]
    private static class RoundEnds
    {
        private static void Prefix(BattleTurnOrder __instance, BattleTeams ___m_BattleTeams)
        {
            if (!Dd2Combat.InFight || Acting.Count == 0 || !__instance.GetIsOnLastTurn()) return;
            var fighters = Fighters(___m_BattleTeams);
            foreach (var (actor, foe) in Foes(___m_BattleTeams))
                if (foe.TakesTheLastTurn(fighters.First(f => f.Id == actor.ActorGuid), fighters))
                    EventBattleAddTurn.Trigger(actor.ActorGuid, 1, isEndRound: false, isValidOnExtraTurn: true);
        }
    }

    /// <summary>Under an enemy's name DD2 writes what it is. That goes by the body; for these DD1 says it.</summary>
    [HarmonyPatch(typeof(CombatInterfaceBarUiBhv), "SetEnemyStatsFromTarget")]
    private static class IsCalled
    {
        private static void Postfix(ActorInstance target, DataContextBhv ___m_DataContextBhv)
        {
            if (Dd1FoeClasses.Of(target?.ActorDataId) is { } foe && foe.Id == target.ActorDataId) ___m_DataContextBhv.SetStringValue("monster_type", foe.Nature);
        }
    }
}
