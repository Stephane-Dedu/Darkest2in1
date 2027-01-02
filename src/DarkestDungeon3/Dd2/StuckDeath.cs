using System;
using System.Linq;
using System.Reflection;
using Assets.Code.Actor;
using Assets.Code.Actor.Events;
using Assets.Code.Combat;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Expedition;
using HarmonyLib;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

internal static class StuckDeath
{
    private const float Every = 0.25f, Falls = 1.4f;
    private static readonly MethodInfo Report = AccessTools.Method(typeof(CombatActorBhv), "OnDeathAnimationCompleted");
    private static readonly DeadEnemyWatch Watch = new();
    private static float _clock, _next, _hurries = float.PositiveInfinity;

    public static void Reset()
    {
        Watch.Reset();
        _clock = (_next = 0f);
        _hurries = float.PositiveInfinity;
    }

    /// <summary>F10 has struck everybody down: whoever still lies there once they have all fallen leaves the field without a report.</summary>
    public static void Hurry() => _hurries = _clock + Falls;

    public static void Tick()
    {
        if (Time.timeScale <= 0f) return;
        _clock += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (_clock < _next) return;
        _next = _clock + Every;
        if (_clock >= _hurries) (Watch.AtOnce, _hurries) = (true, float.PositiveInfinity);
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
        if (!Watch.AtOnce) foreach (var line in FightState.Describe()) Plugin.Log.LogWarning("[combat] stuck death: " + line);
        var figure = Dd2Figures.InFight
            .FirstOrDefault(a => a != null && a.GetActorGuid() == actor.ActorGuid);
        try
        {
            if (figure != null && !figure.GetHasSentActorRemoveEvent()) Report?.Invoke(figure, null);
        }
        catch (Exception ex) { Plugin.Log.LogWarning("[combat] stuck death: " + (ex.InnerException ?? ex)); }
        if (!actor.IsLiving && !actor.GetShouldRemoveFromTeam())
            EventActorRemove.Trigger(actor.ActorGuid, shouldDestroy: true);
        if (Watch.AtOnce) Plugin.Log.LogInfo("[combat] " + actor.ActorDataId + " leaves the field at once");
        else Plugin.Log.LogWarning("[combat] " + actor.ActorDataId + " was dead and still in the fight: taken off the field");
    }
}
