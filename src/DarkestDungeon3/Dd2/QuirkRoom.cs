using System.Collections.Generic;
using Assets.Code.Quirk;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Runtime;
using HarmonyLib;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// DD2 leaves a hero three good quirks, three bad ones and one disease, and takes the oldest away beyond that. The Hamlet's heroes have
/// DD1's five, five and three: with DD2's numbers they lost what was too much the moment they set out, and came home without it.
/// </summary>
[HarmonyPatch(typeof(QuirkContainerDefinition), nameof(QuirkContainerDefinition.TagLimits), MethodType.Getter)]
internal static class QuirkRoom
{
    private static QuirkLimits _of;
    private static IReadOnlyDictionary<string, int> _room;

    private static void Postfix(ref IReadOnlyDictionary<string, int> __result)
    {
        if (!Dd2Run.Hosting || Session.Current?.Campaign?.QuirkLimits is not { } dd1) return;
        if (_of != dd1) (_of, _room) = (dd1, new Dictionary<string, int> { ["positive"] = dd1.MaxPositive, ["negative"] = dd1.MaxNegative, ["disease"] = dd1.MaxDiseases });
        __result = _room;
    }
}
