using System; // woven
using System.Linq; // woven
using System.Reflection; // woven
using Assets.Code.Actor; // woven
using Assets.Code.Actor.Events; // woven
using Assets.Code.Combat; // woven
using Assets.Code.Utils; // woven
using DarkestDungeon3.Core.Expedition; // woven
using HarmonyLib; // woven
using UnityEngine; // woven

namespace DarkestDungeon3.Dd2;

internal static class StuckDeath
{
    private const float Every = 0.25f;
    private static readonly MethodInfo Report = AccessTools.Method(typeof(CombatActorBhv), "OnDeathAnimationCompleted");
    private static readonly DeadEnemyWatch Watch = new();
    private static float _clock, _next;

    public static void Reset()
    {
        Watch.Reset();
        _clock = (_next = 0f);
    }

    public static void Tick()
    {
        if (Time.timeScale <= 0f) return;
        _clock += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (_clock < _next) return;
        _next = _clock + Every;
        bool awaitingOrder = SingletonMonoBehaviour<CombatBhv>.HasInstance()
            && SingletonMonoBehaviour<CombatBhv>.Instance.CurrentBattleState == BattleState.IN_TURN_SELECT;
        foreach (var(team, actor) in FightState.Actors().ToList())
        {
            if (team != 0)
            {
                bool silent = !actor.IsLiving && !actor.GetShouldRemoveFromTeam()
                    && FightState.DeathIsSilent(actor.ActorGuid);
                switch (Watch.See(actor.ActorGuid, actor.IsLiving, actor.GetShouldRemoveFromTeam(), awaitingOrder, silent,
                    _clock))
                {
                    case DeadEnemyWatch.Step.TakeOff: TakeOff(actor); break;
                    case DeadEnemyWatch.Step.ClearTeams:
                        FightState.Teams?.ProcessQueueNextStateChanges(processMovement: false, processAddRemove: true);
                        break;
                }
            }
        }
    }

    private static void TakeOff(ActorInstance actor)
    {
        foreach (var line in FightState.Describe()) Plugin.Log.LogWarning("[combat] stuck death: " + line);
        var figure = UnityEngine.Object.FindObjectsOfType<CombatActorBhv>(true)
            .FirstOrDefault(a => a != null && a.GetActorGuid() == actor.ActorGuid);
        try
        {
            if (figure != null && !figure.GetHasSentActorRemoveEvent()) Report?.Invoke(figure, null);
        }
        catch (Exception ex) { Plugin.Log.LogWarning("[combat] stuck death: " + (ex.InnerException ?? ex)); }
        if (!actor.IsLiving && !actor.GetShouldRemoveFromTeam())
            EventActorRemove.Trigger(actor.ActorGuid, shouldDestroy: true);
        Plugin.Log.LogWarning("[combat] " + actor.ActorDataId + " was dead and still in the fight: taken off the field");
    }
}
