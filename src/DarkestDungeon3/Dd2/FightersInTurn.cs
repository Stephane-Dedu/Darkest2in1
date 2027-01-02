using System.Collections;
using Assets.Code.Actor;
using DarkestDungeon3.Core.Presentation;
using HarmonyLib;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// A fight's models are loaded before it starts (see <see cref="CombatAssetPrewarm"/>), so DD2 puts all its fighters there in one
/// frame: five of them took 55 ms, in which the party on its way to its places stood still. While the road still covers the fight, one
/// of them comes a frame.
/// </summary>
[HarmonyPatch(typeof(ActorBhv), "AddResource")]
internal static class FightersInTurn
{
    private static readonly OneAFrame Turns = new(() => Time.frameCount, () => Dd2Combat.SettingUp);

    private static void Postfix(ref IEnumerator __result)
    {
        if (Dd2Combat.SettingUp && __result != null) __result = Turns.InTurn(__result);
    }
}
