using Assets.Code.Condition;
using Assets.Code.Quirk;
using Assets.Code.Source;
using DarkestDungeon3.Runtime;
using HarmonyLib;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// The beasts, the witches and the courtiers of DD2's Kingdoms are the second bosses of three regions. What they do grows
/// there with the war's "escalation" (more dodge, stronger poison, the Chevalier's dives); here that is the quest's level:
/// 1 for apprentices, 2 for veterans, 3 for champions. Their life and damage are the business of zones.json.
/// </summary>
[HarmonyPatch(typeof(ConditionCalculation), "GetGameValueForConditionType")]
internal static class GangsGrowWithTheQuest
{
    /// <summary>The quest's difficulty for a fight that belongs to none (the bench).</summary>
    internal static int Otherwise = 1;

    private static bool Prefix(ConditionType conditionType, string conditionString, ref float __result)
    {
        if (conditionType != ConditionType.RUN_VALUE || conditionString != "escalation" || !Dd2Combat.InFight) return true;
        int difficulty = Session.Current?.Save?.Expedition?.Quest?.Difficulty ?? Otherwise;
        __result = difficulty >= 5 ? 3 : difficulty >= 3 ? 2 : 1;
        return false;
    }
}

/// <summary>
/// The courtiers carry the Crimson Curse, which only DD2's Kingdoms know what to do with: it changes by the day, takes the
/// place of every disease and is spread by inns. In our fights nobody catches it.
/// </summary>
[HarmonyPatch(typeof(QuirkContainer), nameof(QuirkContainer.Add), typeof(QuirkDefinition), typeof(SourceType), typeof(string), typeof(uint))]
internal static class CurseStaysAtCourt
{
    private static bool Prefix(QuirkDefinition quirkDefinition) => !Dd2Combat.InFight || quirkDefinition?.IsCurse != true;
}
