using System.Collections.Generic;
using Assets.Code.Actor;
using Assets.Code.Actor.Events;
using Assets.Code.Bark;
using Assets.Code.Combat;
using Assets.Code.Combat.Events;
using Assets.Code.Dot.Events;
using Assets.Code.Source;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using HarmonyLib;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// The heroes speak in DD2's fights as they do on the road (<see cref="Talk"/>). DD2 has a balloon and a few moments of its
/// own for them; ours take their place, with DD1's chances. What an effect or a boss makes them say stays DD2's.
/// </summary>
internal static class FightTalk
{
    /// <summary>The hero of ours behind an actor of the fight, or null.</summary>
    internal static string HeroOf(uint actor)
    {
        var driver = Driver.Instance;
        if (driver?.Party == null || driver.Expedition == null || actor == 0) return null;
        foreach (string hero in driver.Expedition.Party) if (driver.Party.Guid(hero) == actor) return hero;
        return null;
    }

    private static string InFight(uint actor) => Dd2Combat.InFight ? HeroOf(actor) : null;

    /// <summary>DD2 goes on to the next step of a battle once everything of the last one has been shown.</summary>
    [HarmonyPatch(typeof(CombatBhv), nameof(CombatBhv.MoveNext))]
    private static class BeforeTheNextStep
    {
        private static bool Prefix(CombatBhv __instance, ref BattleState __result)
        {
            if (!Talk.Holds(__instance.CurrentBattleState) && !DrawnFoes.Changing && !Ui.Offering.Open) return true;
            __result = __instance.CurrentBattleState;
            return false;
        }
    }

    /// <summary>DD2's own moments: a fight that drags on it leaves to us, the others have a cause of their own here.</summary>
    [HarmonyPatch(typeof(BarkManager), nameof(BarkManager.QueueBarkTrigger), typeof(BarkTriggerQueueElement))]
    private static class InsteadOfDd2s
    {
        private static bool Prefix(BarkTriggerQueueElement barkTriggerQueueElement)
        {
            var moment = barkTriggerQueueElement.m_TriggerType;
            if (moment == BarkTriggerType.EFFECT || InFight(barkTriggerQueueElement.m_ActorGuid) is not { } hero) return true;
            if (moment == BarkTriggerType.STALL) Talk.Say(hero, "combat_wastingtime");
            return false;
        }
    }

    [HarmonyPatch(typeof(EventDotApplied), nameof(EventDotApplied.Trigger))]
    private static class WoundsThatLast
    {
        private static readonly Dictionary<string, string> Of = new()
            { ["bleed"] = "bark_bleeddot", ["blight"] = "bark_poisondot", ["burn"] = "bark_firedot", ["horror"] = "bark_stressdot" };

        private static void Postfix(uint actorGuid, string dotType)
        {
            if (dotType != null && Of.TryGetValue(dotType, out string occasion) && InFight(actorGuid) is { } hero && Talk.Chance(HeroTalk.Remark))
                Talk.Say(hero, occasion);
        }
    }

    [HarmonyPatch(typeof(EventActorSurviveDeathsDoor), nameof(EventActorSurviveDeathsDoor.Trigger))]
    private static class NotYet
    {
        private static void Postfix(uint actorGuid)
        {
            if (InFight(actorGuid) is { } hero) Talk.SelfOrFriend(hero, "bark_deathsdoorsurvive");
        }
    }

    /// <summary>An enemy has pushed a hero back or drawn them forward.</summary>
    [HarmonyPatch(typeof(EventTeamPositionChange), nameof(EventTeamPositionChange.Trigger))]
    private static class Pushed
    {
        private static void Postfix(uint actorGuid, int previousTeamPosition, int newTeamPosition, SourceType sourceType, uint sourceActorGuid)
        {
            if (sourceType == SourceType.SKILL && newTeamPosition > previousTeamPosition && InFight(actorGuid) is { } hero
                && HeroOf(sourceActorGuid) == null && Talk.Chance(HeroTalk.Remark)) Talk.Say(hero, "combat_knockback");
        }
    }

    [HarmonyPatch(typeof(EventActorZoomIn), nameof(EventActorZoomIn.Trigger))]
    private static class TheCameraGoesIn
    {
        private static void Postfix(bool isAdd)
        {
            if (isAdd && Dd2Combat.InFight) Talk.Hush();
        }
    }

    /// <summary>Where a fighter's head is on our page (1920 by 1080), or null while DD2 does not show it.</summary>
    internal static Vector2? Head(uint actor)
    {
        if (!Dd1Backdrop.Ready || Dd1Backdrop.SceneCamera is not { } camera || camera == null) return null;
        foreach (var fighter in Dd2Figures.Fighting)
            if (fighter != null && fighter.GetActorGuid() == actor && ActorHeads.Of(fighter.CachedActorBhv) is { } head)
            {
                return OnPage(camera, head);
            }
        return null;
    }

    /// <summary>Where a place in the fight is on our page, or null while DD2 does not show it.</summary>
    internal static Vector2? OnPage(Vector3 place) => Dd1Backdrop.Ready && Dd1Backdrop.SceneCamera is { } camera && camera != null ? OnPage(camera, place) : null;

    private static Vector2? OnPage(Camera camera, Vector3 place)
    {
        var at = camera.WorldToScreenPoint(place);
        if (at.z <= 0f) return null;
        float page = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
        return new Vector2((at.x - (Screen.width - 1920f * page) / 2f) / page, (Screen.height - at.y - (Screen.height - 1080f * page) / 2f) / page);
    }
}

/// <summary>An actor's head, wherever its figure stands.</summary>
internal static class ActorHeads
{
    private const string Bone = "hit_head";
    private static readonly Dictionary<ActorBhv, (GameObject Shape, Transform Head)> Heads = new();

    internal static Vector3? Of(ActorBhv actor)
    {
        if (actor == null || actor.IsLoading || !actor.HasArtState) return null;
        // Who takes another shape has another head.
        var shape = actor.GetActiveMesh();
        if (!Heads.TryGetValue(actor, out var known) || known.Shape != shape)
        {
            foreach (var gone in new List<ActorBhv>(Heads.Keys)) if (gone == null) Heads.Remove(gone);
            Heads[actor] = known = (shape, shape != null ? actor.GetAnimationBone(Bone) : null);
        }
        return known.Head != null ? known.Head.position : null;
    }
}
