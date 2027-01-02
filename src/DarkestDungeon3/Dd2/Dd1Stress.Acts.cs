using System.Globalization;
using System.Linq;
using System.Reflection;
using Assets.Code.Actor;
using Assets.Code.Actor.ActorController;
using Assets.Code.Actor.Events;
using Assets.Code.Combat;
using Assets.Code.Effect;
using Assets.Code.Library;
using Assets.Code.Skill;
using Assets.Code.Source;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using HarmonyLib;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

internal static partial class Dd1Stress
{
    internal static void Turn(ActorInstance actor,uint actorGuid,BattleTurnType turn,bool valid)
    {
        if (!Owns(actor) || actor.ActorGuid!=actorGuid || !actor.IsLiving) return;
        var binding=Actors[actorGuid];binding.Pass=binding.RandomCommand=false;binding.RandomSkill=null;
        if (!valid || turn.m_IsExtra || binding.Restoring || binding.Applying || Sings(binding) || binding.State.IsToxic || binding.State.TraitId==null) return;
        var act=Session.Current.ResolveRules.PickAct(binding.State,binding.Hero.ClassId,NextRng());
        if (act == null || act.Id=="nothing") return;
        var allies=Actors.Values.Where(b=>Owns(b.Actor) && b.Actor.IsLiving && b.Actor.TeamIndex==actor.TeamIndex).Select(b=>b.Actor).ToList();
        var others=allies.Where(a=>a!=actor).ToList();
        ActorInstance PickOther() => others.Count>0 ? NextRng().Pick(others) : null;
        string words=act.Id;
        switch (act.Id)
        {
            case "ignore_command": binding.Pass=true;break;
            case "random_command": binding.RandomCommand=true;break;
            case "attack_self": Hurt(actor,actor,act.Amount);break;
            case "attack_friendly":
                if (PickOther() is not { } target) return;
                Hurt(actor,target,act.Amount); ApplyDd1Effect(actor,target,act.Effect);binding.Pass=true;
                break;
            case "bark_stress": if (PickOther() is { } stressed) ApplyDd1Effect(actor,stressed,act.Effect);break;
            case "stress_heal_self": ApplyDd1Effect(actor,actor,act.Effect);break;
            case "stress_heal_party": foreach (var ally in allies) ApplyDd1Effect(actor,ally,act.Effect);break;
            case "heal_self": actor.ApplyHealthHeal(actor.CurrentHpMax*act.Amount,false,SourceType.STATUS,false);break;
            case "buff_random_party_member": if (PickOther() is { } buffed) ApplyDd1Effect(actor,buffed,act.Effect);break;
            case "buff_party": foreach (var ally in allies) ApplyDd1Effect(actor,ally,act.Effect);break;
            case "mark_self": Mark(actor);break;
            case "change_pos":
                bool back=act.MovesBack(NextRng());
                words+=back ? "_back" : "_fwd";
                actor.MoveTeamPosition(back ? -1 : 1,SourceType.STATUS,actorGuid);break;
        }
        Tell(binding,words,Deed(act.Id),act:true);
        Plugin.Log.LogInfo($"[resolve act] {binding.Hero.Id}: {act.Id}");
    }

    /// <summary>DD1's Siren has taken this hero: they strike a friend as hard as they can strike, and it weighs on them.</summary>
    private static bool Sings(Binding taken)
    {
        if (taken.Actor.TokenContainer.GetNumberOfInstancesWithId(Dd1FoeRules.Enthralled)==0 || Dd1FoeFights.Singer is not { } singer) return false;
        taken.Pass=true;
        var friends=Actors.Values.Where(b=>b!=taken && Owns(b.Actor) && b.Actor.IsLiving && b.Actor.TeamIndex==taken.Actor.TeamIndex).ToList();
        if (friends.Count>0)
        {
            var friend=NextRng().Pick(friends);
            var (low,high)=HeroSkills.DamageRange(taken.Actor);
            float blow=low+(high-low)*(float)NextRng().NextDouble();
            friend.Actor.ApplyHealthDamage(Mathf.Max(1f,Mathf.Round(blow)),false,false,taken.Actor,DeathType.EFFECT,SourceType.STATUS,"dd1_song",false);
            Ui.Gui.Announce($"{taken.Hero.Name} hears only the song, and strikes {friend.Hero.Name}",2.5f);
        }
        taken.Actor.ApplyStressDamage(ResolveStress.Units(singer.Foe.StressOfTheEnthralled),false,SourceType.STATUS,Source,singer.Actor.ActorGuid);
        Plugin.Log.LogInfo($"[song] {taken.Hero.Id} is not themself");
        return true;
    }

    /// <summary>They say it themselves, with what they do over their words. Without words it is announced.</summary>
    private static void Tell(Binding who,string words,string deed,bool act=false,float patience=4f,System.Action then=null)
    {
        if (Talk.Say(who.Hero.Id,words,byTrait:true,deed:deed,act:act,patience:patience,then:then)) return;
        then?.Invoke();
        Ui.Gui.Announce(who.Hero.Name+": "+Name(who.State.TraitId)+(deed==null ? "" : ", "+deed),2.5f);
    }

    /// <summary>What an act or a refusal means for the player, who may have wanted something else.</summary>
    private static string Deed(string id) => id switch
    {
        "ignore_command" => "refuses to act",
        "random_command" => "does as they please",
        "attack_friendly" => "turns on a friend",
        "attack_self" => "hurts themself",
        "mark_self" => "draws the enemy",
        "change_pos" => "breaks the ranks",
        "stress_heal_self" => "takes heart",
        "stress_heal_party" or "buff_party" => "heartens everyone",
        "buff_random_party_member" => "heartens a friend",
        "heal_self" => "shakes off the pain",
        "block_move" => "will not move",
        "block_heal" => "refuses the healing",
        "block_buff" or "block_camping_skill_target" => "wants no help",
        "block_item" => "will not take it",
        "block_combat_retreat" => "will not retreat",
        "block_effect" => "stands firm",
        "block_camping_meal" => "will not eat",
        "block_camping_skill_performer" => "will not do it",
        _ => null,
    };
    private static void Hurt(ActorInstance source,ActorInstance target,float fraction)
    { if (fraction>0) target.ApplyHealthDamage(target.CurrentHpMax*fraction,false,false,source,DeathType.EFFECT,SourceType.STATUS,"dd1_affliction",false); }

    /// <summary>DD1's mark, which draws its monsters to him.</summary>
    private static void Mark(ActorInstance target) =>
        EffectApply.Apply(new AppliedEffects.Input<EffectDefinition>(new[]{Dd1FoeClasses.Mark()},target),SourceType.STATUS,Source);
    private static void ApplyDd1Effect(ActorInstance performer,ActorInstance target,string name)
    {
        var e=Session.Current?.Content?.Effects.Get(name);if (e==null || target==null || !target.IsLiving) return;
        if(RefusesEffect(target,name))return;
        float stress=e.Float("stress"),relief=e.Float("healstress");
        if (stress>0) target.ApplyStressDamage(ResolveStress.Units(stress),false,SourceType.STATUS,Source,performer.ActorGuid);
        if (relief>0) target.ApplyStressHeal(Dd1TrinketData.Comforted(performer,target,ResolveStress.Units(relief)),SourceType.STATUS);
        if (e.Float("tag")>0) Mark(target);
        foreach (var buffId in e.Values("buff_ids"))
        {
            var dd1=Session.Current.Content.Buffs.Get(buffId);var effect=Dd1TrinketEffect.Adapt(dd1);
            if (effect?.Stats==null) continue;
            int turns=dd1.Duration>0 ? dd1.Duration : 3;
            var buff=Dd1NativeBuffs.Define("dd3_resolve_act_"+buffId,effect,
                $"m_DurationType,performer_turn_end,\nm_DurationAmount,{turns.ToString(CultureInfo.InvariantCulture)},\n");
            if (buff!=null) target.BuffContainer.TryAdd(buff,false,SourceType.STATUS,"dd1_resolve_act",performer.ActorGuid);
        }
        target.BuffContainer.RefreshActiveBuffs();target.RefreshStats();
        var effects=SingletonMonoBehaviour<Library<string,EffectDefinition>>.Instance;
        var mapped = Dd1SkillToDd2.Map(e)
            .Target.Where(id => id.StartsWith("skill_dot_") || id.StartsWith("dot_horror_") || id == "add_1_stun")
            .Select(id => effects.GetLibraryElement(id)).Where(definition => definition != null).ToList();
        if(mapped.Count>0) EffectApply.Apply(new AppliedEffects.Input<EffectDefinition>(mapped,1,performer,target),SourceType.STATUS,Source);
    }
    // DD1's party does not react the same way twice in a row, unless a hero of it is hit.
    private static string _lastReaction;
    private static bool Reacts(Binding who,string reaction,out ResolveAct act)
    {
        act=null;
        if (who.Restoring || who.Applying || !who.Actor.IsLiving || reaction==_lastReaction) return false;
        if (Session.Current?.ResolveRules?.Get(who.State.TraitId)?.Reactions.TryGetValue(reaction,out act)!=true || act.Chance<=0 || !NextRng().Chance(act.Chance)) return false;
        if (reaction!="comment_self_hit") _lastReaction=reaction;
        return true;
    }
    internal static bool Refuses(ActorInstance actor,string reaction)
    {
        if (!Owns(actor) || !Reacts(Actors[actor.ActorGuid],reaction,out _)) return false;
        var binding=Actors[actor.ActorGuid];
        Tell(binding,reaction,Deed(reaction));
        Plugin.Log.LogInfo($"[resolve reaction] {binding.Hero.Id}: {reaction}");
        return true;
    }
    internal static bool RefusesRetreat() => Actors.Values.Where(b=>b.Actor.IsLiving && Owns(b.Actor)).Any(b=>Refuses(b.Actor,"block_combat_retreat"));
    internal static bool RefusesEffect(ActorInstance actor,string effect)
    {
        var trait=Session.Current?.ResolveRules?.Get(Trait(actor));
        return trait?.Reactions.TryGetValue("block_effect",out var reaction)==true && reaction.Effect==effect && Refuses(actor,"block_effect");
    }
    /// <summary>An afflicted hero has something to say about what befell them or a friend. It weighs on whom it is said to,
    /// or on all the others, as soon as they hear it.</summary>
    internal static bool Comments(ActorInstance speaker,string reaction,ActorInstance about,float patience=4f)
    {
        if (!Owns(speaker) || !Reacts(Actors[speaker.ActorGuid],reaction,out var act)) return false;
        var binding=Actors[speaker.ActorGuid];
        Tell(binding,reaction,null,patience:patience,then:() =>
        {
            foreach (var hearer in Actors.Values.Where(b=>Owns(b.Actor) && b.Actor!=speaker && b.Actor.TeamIndex==speaker.TeamIndex && (about==speaker || b.Actor==about)).Select(b=>b.Actor).ToList())
                ApplyDd1Effect(speaker,hearer,act.Effect);
        });
        Plugin.Log.LogInfo($"[resolve reaction] {binding.Hero.Id}: {reaction}");
        return true;
    }

    /// <summary>The others, one after the other, until somebody has something to say about this hero.</summary>
    internal static bool Others(ActorInstance about,string reaction,float patience=4f) => (Driver.Instance?.Party?.Guids ?? Enumerable.Empty<uint>())
        .Select(Dd2Api.Actor).Where(a=>a!=null && a!=about).ToList().Any(a=>Comments(a,reaction,about,patience));
    internal static bool Pass(ActorInstance actor) => Owns(actor) && Actors[actor.ActorGuid].Pass;
    internal static bool Pass(ActorControllerBase controller,ActorInstance actor)
    {
        if (Automatic(actor) && !controller.GetValidSkillTargetEntries().Any(e=>e.IsValid && e.m_ValidTargetActorGuids.Count>0))
        { Actors[actor.ActorGuid].RandomCommand=false;Actors[actor.ActorGuid].Pass=true; }
        return Pass(actor);
    }
    internal static bool Automatic(ActorInstance actor) => Owns(actor) && Actors[actor.ActorGuid].RandomCommand;
    internal static string ChooseSkill(ActorControllerBase controller,ActorInstance actor)
    {
        var entries=controller.GetValidSkillTargetEntries().Where(e=>e.IsValid && e.m_ValidTargetActorGuids.Count>0).ToList();
        if(entries.Count==0)return null;
        var binding=Actors[actor.ActorGuid];binding.RandomSkill=NextRng().Pick(entries);return binding.RandomSkill.m_SkillId;
    }
    internal static uint ChooseTarget(ActorInstance actor)
    {
        var targets=Actors[actor.ActorGuid].RandomSkill?.m_ValidTargetActorGuids;
        return targets?.Count>0 ? NextRng().Pick(targets) : 0;
    }
}

[HarmonyPatch(typeof(ActorInstance),nameof(ActorInstance.OnStartTurn))]
internal static class ResolveStartTurn
{
    private static void Postfix(ActorInstance __instance,uint actorGuid,BattleTurnType battleTurnType,bool isActOutsValid)
        => Dd1Stress.Turn(__instance,actorGuid,battleTurnType,isActOutsValid);
}
[HarmonyPatch]
internal static class ResolvePassCommand
{
    private static MethodBase TargetMethod() => AccessTools.Method(AccessTools.TypeByName("Assets.Code.Actor.ActorController.ActorControllerInput"),"CalculateIsSkip");
    private static void Postfix(ActorControllerBase __instance,ref bool __result)
    { var actor=(ActorInstance)AccessTools.Field(typeof(ActorControllerBase),"m_PerformerActor").GetValue(__instance);__result|=Dd1Stress.Pass(__instance,actor); }
}
[HarmonyPatch]
internal static class ResolveRandomCommand
{
    private static MethodBase TargetMethod() => AccessTools.Method(AccessTools.TypeByName("Assets.Code.Actor.ActorController.ActorControllerInput"),"SelectSkilIId");
    private static bool Prefix(ActorControllerBase __instance,ref string __result)
    {
        var actor=(ActorInstance)AccessTools.Field(typeof(ActorControllerBase),"m_PerformerActor").GetValue(__instance);
        if(!Dd1Stress.Automatic(actor))return true;__result=Dd1Stress.ChooseSkill(__instance,actor);return false;
    }
}
[HarmonyPatch]
internal static class ResolveRandomTarget
{
    private static MethodBase TargetMethod() => AccessTools.Method(AccessTools.TypeByName("Assets.Code.Actor.ActorController.ActorControllerInput"),"SelectTargetGuid");
    private static bool Prefix(ActorControllerBase __instance,ref uint __result)
    {
        var actor=(ActorInstance)AccessTools.Field(typeof(ActorControllerBase),"m_PerformerActor").GetValue(__instance);
        if(!Dd1Stress.Automatic(actor))return true;__result=Dd1Stress.ChooseTarget(actor);return false;
    }
}
[HarmonyPatch]
internal static class ResolveAutomaticInput
{
    private static MethodBase TargetMethod() => AccessTools.Method(AccessTools.TypeByName("Assets.Code.Actor.ActorController.ActorControllerInput"),"GetIsInputValid");
    private static void Postfix(ActorControllerBase __instance,ref bool __result)
    { var actor=(ActorInstance)AccessTools.Field(typeof(ActorControllerBase),"m_PerformerActor").GetValue(__instance);if(Dd1Stress.Automatic(actor))__result=false; }
}
[HarmonyPatch(typeof(ActorInstance),nameof(ActorInstance.ApplyHealthHeal))]
internal static class ResolveRefuseHealing
{
    private static void Prefix(ActorInstance __instance,ref float heal)
    { if(heal>0 && Dd1Stress.Refuses(__instance,"block_heal"))heal=0; }
}

/// <summary>DD1: when the player moves a hero in a fight, an afflicted friend may not make room. The order comes to nothing and the
/// turn is not spent; asked once more they give way, for nobody reacts the same way twice in a row.</summary>
[HarmonyPatch(typeof(BattleStateMachine),"HandleEventSelectActor")]
internal static class ResolveRefuseToMove
{
    private static bool Prefix(EventSelectActor selectActorEvent,BattleTurnOrder ___m_BattleTurnOrder,BattleState ___m_CurrentState)
    {
        if(!selectActorEvent.m_IsUserInput || ___m_CurrentState!=BattleState.IN_TURN_SELECT)return true;
        var mover=___m_BattleTurnOrder.GetCurrentActor();uint friend=selectActorEvent.m_ActorGuid;
        if(!Dd1Stress.Owns(mover) || mover.GetSelectedSkill()?.IsMoveSkill!=true || friend==mover.ActorGuid)return true;
        if(!mover.Controller.GetIsInputValid() || !mover.Controller.GetIsValidSkillTarget(mover.GetSelectedSkillId(),friend))return true;
        return !Dd1Stress.Refuses(Dd2Api.Actor(friend),"block_move");
    }
}

/// <summary>What a blow makes the party say, in DD1's order: whoever was hit or missed, else a friend of theirs; a friend of
/// the hero who struck; and the hero themself at a critical hit. What nobody comments may draw a cry over the monster's skill.</summary>
[HarmonyPatch(typeof(Assets.Code.Skill.Events.EventSkillFinalizeResults),nameof(Assets.Code.Skill.Events.EventSkillFinalizeResults.Trigger))]
internal static class ResolveSkillReactions
{
    private static void Postfix(SkillCalculation.SkillResult skillResult)
    {
        var blows=skillResult.ActorResults.Select(r=>(Result:r,Target:Dd2Api.Actor(r.m_TargetActorGuid),Performer:Dd2Api.Actor(r.m_PerformerActorGuid)))
            .Where(b=>b.Target!=null && b.Performer!=null && b.Target.TeamIndex!=b.Performer.TeamIndex).ToList();
        if(blows.Count==0)return;
        var struck=blows.Where(b=>Dd1Stress.Owns(b.Target)).ToList();
        if(struck.Count>0)
        {
            bool said=false;
            foreach(var blow in struck)said|=Dd1Stress.Comments(blow.Target,blow.Result.IsHit ? "comment_self_hit" : "comment_self_missed",blow.Target);
            var seen=struck[Dd1Stress.NextRng().Next(struck.Count)];
            said|=Dd1Stress.Others(seen.Target,seen.Result.IsHit ? "comment_ally_hit" : "comment_ally_missed");
            if(!said && HeroTalk.OfTheSkill(skillResult.m_SkillId) is { } cry)Talk.Someone(cry);
        }
        var hero=blows.FirstOrDefault(b=>Dd1Stress.Owns(b.Performer)).Performer;
        if(hero==null)return;
        bool critical=blows.Any(b=>b.Result.IsCrit);
        if(critical && Talk.Chance(Session.Current?.Rules?.CritTalkChance ?? HeroTalk.Crit) && FightTalk.HeroOf(hero.ActorGuid) is { } id)Talk.Say(id,"critbyhero");
        Dd1Stress.Others(hero,blows.Any(b=>b.Result.IsHit) ? "comment_ally_attack_hit" : "comment_ally_attack_missed");
    }
}
