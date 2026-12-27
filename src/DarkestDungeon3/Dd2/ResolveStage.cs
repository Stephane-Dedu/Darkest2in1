using System.Collections;
using Assets.Code.Affinity.Presentation;
using Assets.Code.Combat.Presentation;
using Assets.Code.Combat.Queries;
using Assets.Code.Stress;
using Assets.Code.UI;
using Assets.Code.UI.Managers;
using Assets.Code.Utils;
using DarkestDungeon3.Runtime;
using HarmonyLib;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// A tested resolve in the middle of a fight. DD2 stops between two moves to show a hero's meltdown; ours are shown in the
/// same pause, on the page that shows them on the road (Ui/CrawlUi.CloseUp.cs). DD2's own scene never starts for them.
/// </summary>
internal static class ResolveStage
{
    private const float LastMove = 6f, Longest = 20f;   // seconds the fight waits for a hero's own move, and for the page
    private static uint _shows;

    /// <summary>The hero for whom the fight has stopped, or 0.</summary>
    internal static uint Shows => Dd2Combat.InFight ? _shows : 0u;

    /// <summary>The hero the next pause belongs to, or 0. Only a fight in the party's own scene can show them.</summary>
    internal static uint Due => Dd2Combat.InFight && Dd2Combat.InPlace && !Dd2Combat.Returning && Dd1Backdrop.ShowsPartyScene
        && Plugin.HeroModels.Value && HeroStage.Lit && ResolveMoments.Next is { } next && HeroStage.Instance.HasHeroModel(next.Actor)
        ? next.Actor : 0u;

    internal static IEnumerator Pause(OverstressCombatPresentationBhv stage, uint actor, CombatPresentationBhv fight)
    {
        var fighter = QueryGetCombatActorBhv.Trigger(actor).CombatActorBhv;
        float until = Time.unscaledTime + LastMove;
        while (fighter != null && fighter.CachedActorBhv.IsTimelinePlaying && Time.unscaledTime < until) yield return null;
        Hold(stage, true);
        _shows = actor;
        until = Time.unscaledTime + Longest;
        while (ResolveMoments.Of(actor) != null && Time.unscaledTime < until) yield return null;
        _shows = 0;
        Hold(stage, false);
        if (ResolveMoments.Of(actor) is { } unseen) ResolveMoments.OnlySay(unseen);
        yield return fight.WaitForActorUpdates(waitForKill: true, waitForMove: true, waitForStatus: true, waitForPopText: true);
    }

    /// <summary>DD2's buttons and its rising numbers wait, as they do for a meltdown.</summary>
    private static void Hold(OverstressCombatPresentationBhv stage, bool on)
    {
        if (SingletonMonoBehaviour<PopTextManager>.HasInstance())
        {
            if (on) SingletonMonoBehaviour<PopTextManager>.Instance.AddPauseRequest(stage);
            else SingletonMonoBehaviour<PopTextManager>.Instance.RemovePauseRequest(stage);
        }
        if (SingletonMonoBehaviour<CombatUiBhv>.HasInstance()) SingletonMonoBehaviour<CombatUiBhv>.Instance.SetUIBlockerActive(on);
    }

    internal static void Reset() => _shows = 0;
}

[HarmonyPatch(typeof(StressManager), nameof(StressManager.GetFirstOverstressedActorGuid))]
internal static class ResolveStageIsDue
{
    private static void Postfix(ref uint __result)
    {
        if (__result == 0) __result = ResolveStage.Due;
    }
}

[HarmonyPatch(typeof(OverstressCombatPresentationBhv), "RunOverstressSequence")]
internal static class ResolveStageTakesThePause
{
    private static bool Prefix(OverstressCombatPresentationBhv __instance, uint resolveActorGuid, CombatPresentationBhv combatPresentation,
        ref IEnumerator __result)
    {
        if (ResolveMoments.Of(resolveActorGuid) == null) return true;
        __result = ResolveStage.Pause(__instance, resolveActorGuid, combatPresentation);
        return false;
    }
}
