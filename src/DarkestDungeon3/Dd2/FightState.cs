using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Assets.Code.Actor;
using Assets.Code.Combat;
using Assets.Code.Utils;
using HarmonyLib;

namespace DarkestDungeon3.Dd2;

internal static class FightState
{
    private static readonly FieldInfo BattleField = AccessTools.Field(typeof(CombatBhv), "m_Battle");
    private static readonly FieldInfo TeamsField = AccessTools.Field(typeof(Battle), "m_BattleTeams");
    private static readonly FieldInfo KillTriggered = AccessTools.Field(typeof(CombatActorBhv), "m_KillTriggered");
    private static readonly FieldInfo KillDone = AccessTools.Field(typeof(CombatActorBhv), "m_KillAnimationHasCompleted");

    public static IEnumerable<(int Team, ActorInstance Actor)> Actors()
    {
        BattleTeams teams = Teams;
        int t = 0;
        while (teams != null && t < teams.GetNumberOfTeams())
        {
            var team = teams.GetTeam(t);
            int i = 0;
            while (team != null && i < team.GetNumberOfActors())
            {
                var actor = team.GetActorAtIndex(i);
                if (actor != null) yield return (Team: t, Actor: actor);
                i++;
            }
            t++;
        }
    }

    public static IEnumerable<string> Describe()
    {
        if (!SingletonMonoBehaviour<CombatBhv>.HasInstance())
        {
            yield return "no fight";
            yield break;
        }
        var combat = SingletonMonoBehaviour<CombatBhv>.Instance;
        yield return $"state {combat.CurrentBattleState?.GetName()}, round {combat.CurrentRound}, turn of {combat.GetCurrentActorGuid()}, running {combat.IsBattleRunning}";
        var shown = UnityEngine.Object.FindObjectsOfType<CombatActorBhv>(true).Where(a => a != null).ToList();
        foreach (var item in Actors())
        {
            int team = item.Team;
            var actor = item.Actor;
            var on = shown.FirstOrDefault(a => a.GetActorGuid() == actor.ActorGuid);
            yield return $"team {team}: {actor.ActorGuid} {actor.ActorDataId}, hp {actor.HpRaw:0}, living {actor.IsLiving}, leaving {actor.GetShouldRemoveFromTeam()}/{actor.GetShouldDestroy()}, "
                + (on == null ? "no figure" : ($"figure {(on.gameObject.activeInHierarchy ? "on" : "off")}, kill {KillTriggered?.GetValue(on)}/{KillDone?.GetValue(on)}, "
                + $"left {on.GetHasSentActorRemoveEvent()}, timeline {on.CachedActorBhv?.IsTimelinePlaying}"));
        }
    }

    public static BattleTeams Teams
    {
        get
        {
            if (!SingletonMonoBehaviour<CombatBhv>.HasInstance()
                || !(BattleField?.GetValue(SingletonMonoBehaviour<CombatBhv>.Instance)is Battle battle))
                return null;
            return TeamsField?.GetValue(battle) as BattleTeams;
        }
    }

    public static bool DeathIsSilent(uint guid)
    {
        var figure = UnityEngine.Object.FindObjectsOfType<CombatActorBhv>(true)
            .FirstOrDefault(a => a != null && a.GetActorGuid() == guid);
        if (figure == null) return true;
        object obj = KillTriggered?.GetValue(figure);
        if (!(obj is bool) || !(bool)obj) return false;
        try { return !figure.CachedActorBhv.IsTimelinePlaying; }
        catch (NullReferenceException) { return true; }
    }
}
