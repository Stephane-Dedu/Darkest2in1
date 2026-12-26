using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Token;
using HarmonyLib;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// The owner's rule for our fights, and DD1's: a monster without health is dead. DD2 lets its stronger ones stand at
/// death's door, by the one to three tokens of death armour they come with or are given. The heroes keep theirs.
/// </summary>
internal static class MonstersJustDie
{
    private static bool Applies(ActorInstance actor) =>
        Dd2Combat.InFight && actor != null && !Dd2Api.Party.Contains(actor.ActorGuid);

    [HarmonyPatch(typeof(TokenDefinition), nameof(TokenDefinition.ClampAddAmount))]
    private static class NoDeathArmour
    {
        private static void Postfix(TokenDefinition __instance, ActorInstance actor, ref int __result)
        {
            if (__result > 0 && __instance.m_Id == "deaths_door_armor" && Applies(actor)) __result = 0;
        }
    }

    [HarmonyPatch(typeof(ActorInstance), nameof(ActorInstance.GetCanHaveDeathsDoor))]
    private static class NoDeathsDoor
    {
        private static void Postfix(ActorInstance __instance, ref bool __result)
        {
            if (__result && Applies(__instance)) __result = false;
        }
    }

    [HarmonyPatch(typeof(ActorInstance), "CalculateWillHaveDeathsDoor")]
    private static class NoWayIn
    {
        private static bool Prefix(ActorInstance __instance, ref DeathsDoorCalculationResult __result)
        {
            if (!Applies(__instance)) return true;
            __result = null;
            return false;
        }
    }
}
