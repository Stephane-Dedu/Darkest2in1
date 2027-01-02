using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Assets.Code.Actor;
using Assets.Code.Actor.ActorController;
using Assets.Code.Actor.Events;
using Assets.Code.Combat;
using Assets.Code.Combat.Events;
using Assets.Code.Data;
using Assets.Code.Duration;
using Assets.Code.Effect;
using Assets.Code.Game;
using Assets.Code.Roster;
using Assets.Code.Skill;
using Assets.Code.Skill.Events;
using Assets.Code.Source;
using Assets.Code.UI;
using Assets.Code.Utils;
using DarkestDungeon3.Core;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using HarmonyLib;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// DD1's monsters at work in DD2's fights. DD2 finds out what an enemy can do in its turn and then draws one of it. For
/// these their own brain decides, with the skill and everyone it is to strike, and DD2 is left with that one choice.
/// </summary>
internal static class Dd1FoeFights
{
    private static readonly Dictionary<uint, Dd1FoeInAction> Acting = new();
    private static readonly HashSet<uint> JustHurt = new();     // whom a blow has hurt in this turn
    private static readonly HashSet<int> Aimed = new();         // the ranks something will come down on
    private static readonly Dictionary<uint, string> Caught = new();   // heroes an anchor holds, and the trait they had when it caught them
    private static readonly Dictionary<uint, (string Family, int Life)> Images = new();   // whose death will cost somebody else a life
    private static string _lastSkill;                           // DD1's name of the skill a monster has used in it
    private static Rng _rng = new(1);
    /// <summary>The round the fight is in, from 1, and DD1's name of the skill one of its monsters is using in this turn (null: none).</summary>
    internal static int Round => _rounds;
    internal static string LastSkill => _lastSkill;
    private static bool _reported, _spent, _carries, _kept;      // _kept: somebody stands there with whom every aim is gone
    private static int _rounds;

    /// <summary>A new fight: nobody in it has made up its mind.</summary>
    internal static void Begin()
    {
        Acting.Clear();
        JustHurt.Clear();
        Caught.Clear();
        Images.Clear();
        Aimed.Clear();
        Ui.AimSign.Forget(anotherFight: true);
        Ui.Offering.Forget();
        _lastSkill = null;
        _rng = new Rng(Environment.TickCount);
        _reported = _spent = _carries = _kept = false;
        _rounds = 0;
    }

    /// <summary>A round begins: whoever drives the others on does so.</summary>
    internal static void RoundStarts()
    {
        if (FightState.Teams is not { } teams) return;
        foreach (var (actor, foe) in Foes(teams))
        {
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

    /// <summary>The one who lives and has a song that takes a hero's will, or null.</summary>
    internal static (ActorInstance Actor, Dd1Foe Foe)? Singer => FightState.Teams is { } teams
        && Foes(teams).FirstOrDefault(f => f.Foe.Foe.StressOfTheEnthralled > 0 && f.Actor.IsLiving) is { Actor: not null } one ? (one.Actor, one.Foe.Foe) : null;

    /// <summary>The hero who sits in a pot, what is left of their life by now (0 to 1), and the pot. DD2 keeps count of the turns
    /// a captive has been gone, and only settles it when they come back.</summary>
    internal static (ActorInstance Hero, float Life, bool LetsGo, ActorInstance Pot)? Captive
    {
        get
        {
            if (!Dd2Combat.InFight || FightState.Teams is not { } teams || Singleton<GameTypeMgr>.Instance?.RosterManager is not { } roster) return null;
            foreach (var (pot, foe) in Foes(teams).Where(f => f.Foe.Foe.Simmers > 0f))
                foreach (var entry in roster.GetReadOnlyRosterEntriesBySourceGuid(pot.ActorGuid))
                    if (entry.GetRosterStatus() == RosterStatusType.CAPTURED && Dd2Api.Actor(entry.ActorGuid) is { } hero)
                    {
                        int turns = 0;
                        (entry as RosterEntry)?.RosterStatusDurationCount.TryGetValue(DurationType.EVERY_TURN_END, out turns);
                        return (hero, Mathf.Max(0f, Dd2Api.HpFraction(hero) - turns * foe.Foe.Simmers), foe.Foe.LetsGoAtDeathsDoor, pot);
                    }
            return null;
        }
    }

    private static bool IsCorpse(ActorInstance actor) => actor.ActorDataClass?.ContainsTag("corpse") == true;

    /// <summary>DD2 has the one who seizes a hero keep them. DD1's Hag throws them into her pot, which is another pot from then on.</summary>
    [HarmonyPatch]
    private static class IntoThePot
    {
        private static MethodBase TargetMethod() => AccessTools.Method("Assets.Code.Actor.Events.EventActorCapture:Trigger");

        private static void Prefix(uint capturedActorGuid, ref uint performerActorGuid)
        {
            if (FightState.Teams is not { } teams || Of(Dd2Api.Actor(performerActorGuid)) == null || Foes(teams).FirstOrDefault(f => f.Foe.Foe.Fills != null) is not { Actor: not null } pot) return;
            EffectApply.Apply(new AppliedEffects.Input<EffectDefinition>(new[] { OwnRules.Get<EffectDefinition>(pot.Foe.Foe.Fills) }, pot.Actor), SourceType.STATUS, "dd3_pot");
            performerActorGuid = pot.Actor.ActorGuid;
            Ui.CaptiveSign.IntoIt(Dd1Stress.NameOf(capturedActorGuid));
        }
    }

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
            Marked = Has(Dd1FoeRules.Mark), Aimed = hero && Aimed.Contains(actor.GetFrontRank() + 1), Enthralled = hero && Has(Dd1FoeRules.Enthralled), Stunned = Has("stun"), Guarded = Has("guard"), Guarding = guarding, Hidden = Has("stealth"), Taunting = Has("taunt"),
            Afflicted = afflicted, Virtuous = !afflicted && Dd1Stress.Trait(actor) != null,
            AtDeathsDoor = actor.GetIsStatusActive(ActorStatusType.DEATHS_DOOR),
            JustHurt = JustHurt.Contains(actor.ActorGuid),
            CanHold = !hero && Dd1FoeClasses.Of(actor.ActorDataId) is { Fills: not null } pot && pot.Id == actor.ActorDataId,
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
        private static void Postfix(ActorInstance ___m_PerformerActor)
        {
            Of(___m_PerformerActor)?.TurnStarts();
            // At Death's Door the pot lets go: DD2 frees whom it held and takes from them what every turn inside has cost.
            if (Captive is not { Life: <= 0f, LetsGo: true } held) return;
            Plugin.Log.LogInfo($"[pot] {held.Hero.ActorDataId} is done: it tips over");
            EffectApply.Apply(new AppliedEffects.Input<EffectDefinition>(new[] { OwnRules.Get<EffectDefinition>("instant_kill") }, held.Pot), SourceType.STATUS, "dd3_pot");
        }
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
            if (skillResult == null || !Dd2Combat.InFight) return;
            foreach (var blow in skillResult.ActorResults) if (blow.IsHit && blow.IsDamaging) JustHurt.Add(blow.m_TargetActorGuid);
            _lastSkill = null;
            if (Of(Dd2Api.Actor(skillResult.m_PerformerActorGuid)) is not { Deed: { } deed } foe || deed.Id != skillResult.m_SkillId) return;
            _lastSkill = deed.Skill.Dd1.Id;
            foe.Acts();
            if (foe.Foe.Next != null) _left = Dd2Api.HpFraction(Dd2Api.Actor(skillResult.m_PerformerActorGuid));      // should it end itself now
            _carries |= deed.Skill.Dd1.Teleports;
            if (deed.Skill.Dd1.Aims) AimAt(deed.Targets);
            else if (deed.Skill.Dd1.StrikesTheAimed) Lower();
            if (deed.Skill.Torch > 0 && skillResult.ActorResults.Any(r => r.IsHit)) Driver.Instance?.Darken(deed.Skill.Torch);
        }
    }

    /// <summary>A turn is over. DD1 gives some of them one of their own then: when their friend was hurt, or after the round's
    /// last, when a corpse lies in reach to be raised.</summary>
    [HarmonyPatch(typeof(BattleTurnOrder), nameof(BattleTurnOrder.IncrementTurn))]
    private static class TurnOver
    {
        private static void Prefix(BattleTurnOrder __instance, BattleTeams ___m_BattleTeams)
        {
            if (!Dd2Combat.InFight) return;
            if (_carries)
            {
                _carries = false;
                Dd2Combat.CarryOff(Foes(___m_BattleTeams).OrderBy(f => f.Actor.GetFrontRank()).Select(f => new LeftFoe { Monster = f.Foe.Foe.Monster, Life = Dd2Api.HpFraction(f.Actor) }).ToList());
                return;
            }
            Costs(___m_BattleTeams);
            Keeper(___m_BattleTeams);
            foreach (uint one in Next(__instance.GetIsOnLastTurn() ? Dd1Moment.RoundOver : Dd1Moment.TurnOver, ___m_BattleTeams))
            {
                EventBattleAddTurn.Trigger(one, 1, isEndRound: false, isValidOnExtraTurn: true);
                if (Acting.TryGetValue(one, out var foe) && foe.AsksThePlayer) AskWhoGoes(foe, ___m_BattleTeams);
            }
            JustHurt.Clear();
            _lastSkill = null;
            if (Captive is { } held && Dd1FoeClasses.Of(held.Pot.ActorDataId) is { } pot) DrawnFoes.Simmers(pot);
            Anchors(___m_BattleTeams);
            Companions(___m_BattleTeams);
            if (_spent && Foes(___m_BattleTeams).FirstOrDefault(f => f.Foe.Foe.SharesLife) is { Actor: { } last }) Give("instant_kill", last, "dd3_one_life");
            _spent = false;
            if (Singer != null || !OwnRules.Has("Effect", Dd1FoeRules.Awaken)) return;
            // Her song has ended, and whoever was under it wakes.
            foreach (var hero in Present(___m_BattleTeams).Where(a => a.TokenContainer.GetNumberOfInstancesWithId(Dd1FoeRules.Enthralled) > 0))
                EffectApply.Apply(new AppliedEffects.Input<EffectDefinition>(new[] { OwnRules.Get<EffectDefinition>(Dd1FoeRules.Awaken) }, hero), SourceType.STATUS, "dd3_awaken");
        }
    }

    /// <summary>The order of a new round is drawn. Some act before everybody else in it.</summary>
    [HarmonyPatch(typeof(BattleTurnOrder), "RollTurnOrder")]
    private static class RoundOpens
    {
        // Another shape is quicker or slower: DD2 rolls for what they are now.
        private static void Prefix(BattleTeams ___m_BattleTeams)
        {
            if (!Dd2Combat.InFight || _rounds++ == 0) return;
            foreach (var (actor, foe) in Foes(___m_BattleTeams).Where(f => f.Foe.Foe.Shapes.Count > 0))
                if (foe.Foe.Shifts(actor.GetFrontRank() + 1, _rng) is { } shape) Give(shape, actor, "dd3_shape");
        }

        private static void Postfix(BattleTeams ___m_BattleTeams, List<BattleTurnOrderElement> ___m_TurnOrder)
        {
            if (!Dd2Combat.InFight) return;
            foreach (var (_, foe) in Foes(___m_BattleTeams)) foe.RoundStarts();
            if (Aimed.Count > 0) Lower();
            Keeper(___m_BattleTeams);
            foreach (var late in ___m_TurnOrder.Where(turn => Speed(turn) < Slowest).ToList())
            {
                ___m_TurnOrder.Remove(late);
                ___m_TurnOrder.Add(late);
            }
            foreach (uint one in Next(Dd1Moment.RoundStarts, ___m_BattleTeams))
                ___m_TurnOrder.Insert(0, new BattleTurnOrderElement(one, BattleTurnType.DYNAMIC));
        }
    }

    // ---- The Ancestor ----

    private static float _left;             // what was left of its life when a foe with another form to come last acted

    /// <summary>The one no blow can hurt, how many of his lives he has left, and of how many.</summary>
    internal static (uint Guid, int Left, int All)? Lives => FightState.Teams is { } teams && Dd2Combat.InFight
        && Foes(teams).FirstOrDefault(f => f.Foe.Foe.Next != null && f.Foe.Foe.Untouchable).Actor is { } him
        ? (him.ActorGuid, Mathf.CeilToInt(Life(him) - .1f), Mathf.RoundToInt(him.CurrentHpMax)) : null;

    // The false images' deaths hurt the one they are images of, and nothing else does. With his last life gone everyone about him goes too, and
    // he is somebody else.
    private static void Costs(BattleTeams teams)
    {
        var foes = Foes(teams);
        foreach (var gone in Images.Where(image => foes.All(f => f.Actor.ActorGuid != image.Key)).ToList())
        {
            Images.Remove(gone.Key);
            var (lord, foe) = foes.FirstOrDefault(f => f.Foe.Foe.Family == gone.Value.Family);
            if (lord == null || Life(lord) <= .02f) continue;
            Life(lord) = Math.Max(.01f, Life(lord) - gone.Value.Life);
            EventActorHealthHeal.Trigger(lord.ActorGuid, lord.TeamIndex, 0f, 0f, false, SourceType.STATUS, true);
            Dd1Audio.Play(Dd1Cries.Event(foe.Foe.Family, "damage"));
            Plugin.Log.LogInfo($"[forms] {foe.Foe.Monster} has {Life(lord):0} lives left");
            if (Life(lord) > .02f) continue;
            foreach (var (other, _) in foes.Where(f => f.Actor != lord && f.Foe.Foe.LivesBy == foe.Foe.Monster)) Give("instant_kill", other, "dd3_next_form");
            Give("instant_kill", lord, "dd3_next_form");
            foes = Foes(teams);
        }
        foreach (var (actor, foe) in foes) if (foe.Foe.Costs.Life > 0) Images[actor.ActorGuid] = foe.Foe.Costs;
    }

    /// <summary>It is something else now. Some bring over what was left of their life, but no less than DD1 says.</summary>
    [HarmonyPatch]
    private static class NextForm
    {
        private static MethodBase TargetMethod() => AccessTools.Method("Assets.Code.Actor.Events.EventActorChangeClass:Trigger");

        private static void Postfix(uint __0, string __2, string __3)
        {
            if (!Dd2Combat.InFight || Dd1FoeClasses.Of(__2) is not { Next: not null } was || Dd1FoeClasses.ClassOf(was.Next) != __3 || Dd2Api.Actor(__0) is not { } actor) return;
            float left = _left;
            _left = 0f;
            Plugin.Log.LogInfo($"[forms] {was.Monster} becomes {was.Next}");
            Runtime.Ancestor.Speak("change_monster_class", Narration.BossClass(was.Monster), Narration.BossClass(was.Next));
            if (was.NextLife <= 0f) return;
            Life(actor) = Math.Max(1f, Mathf.Round(actor.CurrentHpMax * Mathf.Clamp01(Math.Max(was.NextLife, left))));
            EventActorHealthHeal.Trigger(actor.ActorGuid, actor.TeamIndex, 0f, 0f, false, SourceType.STATUS, true);
        }
    }

    // The heart takes one of them, and the player says whom. Where nobody can be asked it takes the weakest.
    private static void AskWhoGoes(Dd1FoeInAction foe, BattleTeams teams)
    {
        var heroes = Present(teams).Where(a => a.TeamIndex == BattleTeams.HERO_TEAM_INDEX && !IsCorpse(a)).ToList();
        if (heroes.Count == 0) return;
        foe.Named = heroes.OrderBy(Dd2Api.HpFraction).First().ActorGuid;
        if (Ui.Offering.Ask(heroes.Select(h => h.ActorGuid), named => foe.Named = named)) Plugin.Log.LogInfo("[forms] it asks for one of them");
    }

    private static void Give(string effect, ActorInstance to, string why) =>
        EffectApply.Apply(new AppliedEffects.Input<EffectDefinition>(new[] { OwnRules.Get<EffectDefinition>(effect) }, to), SourceType.STATUS, why);

    // The drowned man's anchor. Whoever has caught a hero is another monster from then on (DD1: one that does nothing but hold), every turn
    // that passes weighs on the hero, and it ends when he dies or when the hero's resolve has been tested, well or badly.
    private static void Anchors(BattleTeams teams)
    {
        if (!OwnRules.Has("Token", Dd1FoeRules.Anchored)) return;
        var foes = Foes(teams);
        foreach (var hero in Present(teams).Where(a => a.TeamIndex == BattleTeams.HERO_TEAM_INDEX).ToList())
        {
            uint? by = hero.TokenContainer.GetInstances().FirstOrDefault(t => t.Definition.Id == Dd1FoeRules.Anchored)?.SourceActorGuid;
            if (by == null) { if (Caught.Remove(hero.ActorGuid)) DrawnFoes.LetsGo(hero.ActorGuid); continue; }
            var (holder, foe) = foes.FirstOrDefault(f => f.Actor.ActorGuid == by);
            string trait = Dd1Stress.Trait(hero);
            bool known = Caught.TryGetValue(hero.ActorGuid, out string before), brave = trait != null && !Dd1Stress.Afflicted(hero);
            if (holder == null || known && trait != before || !known && brave)
            {
                Give(Dd1FoeRules.LetGo, hero, "dd3_anchor");
                Caught.Remove(hero.ActorGuid);
                DrawnFoes.LetsGo(hero.ActorGuid);
                if (foe?.Foe.Empties is { } free) Give(free, holder, "dd3_anchor");
                Plugin.Log.LogInfo($"[anchor] lets go of {hero.ActorDataId}");
            }
            else if (!known)
            {
                Caught[hero.ActorGuid] = trait;
                DrawnFoes.Holds(by.Value, hero.ActorGuid);
                if (foe.Foe.Fills is { } full) Give(full, holder, "dd3_anchor");
                Plugin.Log.LogInfo($"[anchor] holds {hero.ActorDataId}");
            }
            else if (foe.Foe.Weighs > 0)
            {
                hero.ApplyStressDamage(ResolveStress.Units(foe.Foe.Weighs), false, SourceType.STATUS, "dd3_anchor", by.Value);
                DrawnFoes.Simmers(foe.Foe);
            }
        }
    }

    // Some are stronger as long as another of a certain family lives beside them, and mend after every turn.
    private static void Companions(BattleTeams teams)
    {
        var foes = Foes(teams);
        foreach (var (actor, foe) in foes.Where(f => f.Foe.Foe.Companion != null))
        {
            var help = foe.Foe.CompanionHelp;
            bool with = foes.Any(o => o.Actor != actor && o.Foe.Foe.Family == foe.Foe.Companion);
            bool has = actor.BuffContainer.GetInstances().Any(b => b.Definition.Id == help.Buff);
            if (with != has) Give(with ? help.Gives : help.Takes, actor, "dd3_companion");
            if (with && foe.Foe.CompanionHeals > 0f && Dd2Api.HpFraction(actor) < 1f) actor.ApplyHealthHeal(actor.CurrentHpMax * foe.Foe.CompanionHeals, false, SourceType.STATUS, false);
        }
    }

    // ---- One life for several (DD1's `shared_health`: the Flesh) ----

    private static readonly AccessTools.FieldRef<ActorInstance, float> Life = AccessTools.FieldRefAccess<ActorInstance, float>("m_Hp");

    [HarmonyPatch(typeof(EventActorHealthDamage), nameof(EventActorHealthDamage.Trigger))]
    private static class AllAreHurt
    {
        private static void Postfix(uint actorGuid, ActorHealthDamageCalculation healthDamageCalculation) => Share(actorGuid, healthDamageCalculation?.m_IsKill == true);
    }

    [HarmonyPatch(typeof(EventActorHealthHeal), nameof(EventActorHealthHeal.Trigger))]
    private static class AllAreHealed
    {
        private static void Postfix(uint actorGuid, float healthChange) { if (healthChange > 0f) Share(actorGuid, false); }
    }

    // What one of them has now, all of them have. DD2 has worked out beforehand what a skill that strikes two of them does to each: where only both
    // blows together are the end of them, nobody is told to die, and that is made up for when the turn is over (_spent).
    private static void Share(uint guid, bool dies)
    {
        if (!Dd2Combat.InFight || FightState.Teams is not { } teams || Of(Dd2Api.Actor(guid)) is not { Foe.SharesLife: true }) return;
        var one = Dd2Api.Actor(guid);
        _spent |= Life(one) <= 0f && !dies;
        if (_spent) Life(one) = .01f;
        foreach (var (other, foe) in Foes(teams).Where(f => f.Foe.Foe.SharesLife && f.Actor != one && f.Actor.TeamIndex == one.TeamIndex))
        {
            Life(other) = Math.Max(.01f, Life(one));
            EventActorHealthHeal.Trigger(other.ActorGuid, other.TeamIndex, 0f, 0f, false, SourceType.STATUS, true);     // its bar goes down with the struck one's
        }
    }

    /// <summary>They have fought this party before, and stand there as it left them.</summary>
    internal static void Wounded(IReadOnlyList<float> life)
    {
        if (FightState.Teams is not { } teams) return;
        foreach (var ((actor, _), left) in Foes(teams).OrderBy(f => f.Actor.GetFrontRank()).Zip(life, (foe, left) => (foe, left)).Where(p => p.left < 1f))
        {
            Life(actor) = Math.Max(1f, Mathf.Round(actor.CurrentHpMax * left));
            EventActorHealthHeal.Trigger(actor.ActorGuid, actor.TeamIndex, 0f, 0f, false, SourceType.STATUS, true);
        }
    }

    private const float Slowest = -4f;      // DD1's man with the match is so slow that everybody else comes before him, whatever luck they have

    private static float Speed(BattleTurnOrderElement turn) => Dd2Api.Actor(turn.m_ActorGuid)?.GetUnclampedStatValue(ActorStatType.SPEED) ?? 0f;

    /// <summary>DD2 lets somebody who is called into a round act at once. DD1 rolls for him like for everybody: he acts after whoever is quicker.</summary>
    [HarmonyPatch(typeof(BattleTurnOrder), "HandleEventCreateActor")]
    private static class WaitsHisTurn
    {
        private static void Postfix(EventCreateActor __0, List<BattleTurnOrderElement> ___m_TurnOrder, int ___m_CurrentTurn)
        {
            if (!Dd2Combat.InFight || !__0.IsAddToTurnOrder || Dd1FoeClasses.Of(Dd2Api.Actor(__0.m_CreatedActorGuid)?.ActorDataId) == null) return;
            int at = ___m_TurnOrder.FindIndex(Math.Max(0, ___m_CurrentTurn), turn => turn.m_ActorGuid == __0.m_CreatedActorGuid);
            if (at < 0) return;
            var his = ___m_TurnOrder[at];
            ___m_TurnOrder.RemoveAt(at);
            float speed = Speed(his);
            while (at < ___m_TurnOrder.Count && Speed(___m_TurnOrder[at]) >= speed) at++;
            ___m_TurnOrder.Insert(at, his);
        }
    }

    // It is the place that is aimed at. Whoever leaves it is safe, and whoever steps into it is not.
    private static void AimAt(IEnumerable<uint> targets)
    {
        foreach (uint guid in targets)
            if (Dd2Api.Actor(guid) is { } hero && Aimed.Add(hero.GetFrontRank() + 1)) Ui.AimSign.Over(Dd2Figures.Fighting.FirstOrDefault(f => f != null && f.GetActorGuid() == guid));
        Plugin.Log.LogInfo("[aim] at rank " + string.Join(" and ", Aimed.OrderBy(rank => rank)));
    }

    // The brigands' powder keg: with it gone nothing comes down any more.
    private static void Keeper(BattleTeams teams)
    {
        bool kept = Foes(teams).Any(f => f.Foe.Foe.KeepsTheAim);
        if (_kept && !kept && Aimed.Count > 0) Lower();
        _kept = kept;
    }

    private static void Lower()
    {
        Aimed.Clear();
        Ui.AimSign.Forget();
    }

    // Who acts at this moment besides the turns of his speed.
    private static List<uint> Next(Dd1Moment moment, BattleTeams teams)
    {
        var foes = Foes(teams);
        if (foes.Count == 0) return new List<uint>();
        var fighters = Fighters(teams);
        return foes.Where(f => f.Foe.TakesATurn(moment, fighters.First(o => o.Id == f.Actor.ActorGuid), fighters, _lastSkill)).Select(f => f.Actor.ActorGuid).ToList();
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
