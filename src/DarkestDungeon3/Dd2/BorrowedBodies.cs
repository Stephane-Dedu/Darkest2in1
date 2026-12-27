using Assets.Code.Actor;
using Assets.Code.Actor.Events;
using Assets.Code.Combat;
using Assets.Code.Combat.Presentation;
using HarmonyLib;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// A death that is no skill's blow (bleed, blight, a corpse's third round) reaches the figure as an event, and DD2 lets a
/// figure fall only when the event names the class its art belongs to. A foe in a borrowed body goes by another name: it
/// stood dead in the fight until the watch took it off (see StuckDeath). Here it falls as DD2 lets its own fall.
/// </summary>
[HarmonyPatch(typeof(CombatActorBhv), "HandleEventActorDeath")]
internal static class BorrowedBodies
{
    private static readonly AccessTools.FieldRef<CombatActorBhv, bool> Falling =
        AccessTools.FieldRefAccess<CombatActorBhv, bool>("m_KillTriggered");

    private static void Postfix(CombatActorBhv __instance, EventActorDeath actorDeathEvent)
    {
        var how = actorDeathEvent.m_DeathType;
        if (__instance.GetActorGuid() != actorDeathEvent.m_DyingActorGuid || !how.m_IsInlineDeathValid || Falling(__instance)) return;
        var body = __instance.CurrentResource;
        if (body == null || !Dd1FoeClasses.Wears(actorDeathEvent.m_DyingActorDataId, body.name)) return;
        // This one the fight's presentation shows by itself, close up.
        if (how.m_DeathPresentationType == DeathPresentationType.InLineZoomIn && body.m_SupportsInLineDeathZoomIn) return;
        if (__instance.CachedActorBhv.IsTimelinePlaying && __instance.CurrentSkillPresentation != null)
            __instance.GetComponentInParent<CombatPresentationBhv>()?.EndRecoverySequence();
        __instance.StartKill(actorDeathEvent.m_IsDeathClassValid, killedCompleteTeam: false, how);
    }
}
