using System.Collections.Generic;
using Assets.Code.Actor;
using Assets.Code.Combat;
using HarmonyLib;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// Every figure DD2 has made, kept as they come and go. Unity's own search looks through everything DD2 has loaded, its
/// libraries included: 8 to 12 ms a time on the owner's machine, a picture lost whenever something of ours asked. One of
/// them asked four times a second, in the Hamlet, on the road and in every fight.
/// </summary>
internal static class Dd2Figures
{
    private static readonly List<ActorBhv> Actors = new();
    private static readonly List<CombatActorBhv> Fighters = new();
    private static bool _kept;   // DD2's figures report themselves (the patches below); without them we have to search

    /// <summary>All of them, on the road and in a fight, that are switched on.</summary>
    internal static List<ActorBhv> All => Shown(Actors);

    /// <summary>Those of DD2's fight that are switched on.</summary>
    internal static List<CombatActorBhv> Fighting => Shown(Fighters);

    /// <summary>Those of DD2's fight, hidden ones too.</summary>
    internal static List<CombatActorBhv> InFight => Search(Fighters, hidden: true) ?? new List<CombatActorBhv>(Fighters);

    private static List<T> Shown<T>(List<T> known) where T : MonoBehaviour =>
        Search(known, hidden: false) ?? known.FindAll(figure => figure.gameObject.activeInHierarchy);

    private static List<T> Search<T>(List<T> known, bool hidden) where T : MonoBehaviour
    {
        if (!_kept) return new List<T>(Object.FindObjectsOfType<T>(hidden));
        known.RemoveAll(figure => figure == null);
        return null;
    }

    [HarmonyPatch(typeof(ActorBhv), "Awake")]
    private static class ActorComes
    {
        private static void Postfix(ActorBhv __instance)
        {
            _kept = true;
            Actors.Add(__instance);
        }
    }

    [HarmonyPatch(typeof(CombatActorBhv), nameof(CombatActorBhv.PreLoadInitialize))]
    private static class FighterComes
    {
        private static void Prefix(CombatActorBhv __instance)
        {
            if (!Fighters.Contains(__instance)) Fighters.Add(__instance);
        }
    }
}
