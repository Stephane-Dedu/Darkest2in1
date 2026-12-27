using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Assets.Code.Actor;
using Assets.Code.Dot;
using Assets.Code.Effect;
using Assets.Code.UI;
using Assets.Code.UI.Tooltips;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace DarkestDungeon3.Dd2;

[HarmonyPatch]
internal static class ResolveNativeTooltip
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(ActorInfoUiBhv),"PopulateStatusBarTooltips");
        yield return AccessTools.Method(typeof(ActorStatusUiBhv),"PopulateStatusBarTooltips");
    }
    private static bool Prefix(object __instance,object[] __args)
    {
        var actor=__args.Length>0 ? __args[0] as ActorInstance : AccessTools.Field(typeof(ActorStatusUiBhv),"m_actor").GetValue(__instance) as ActorInstance;
        if(!Dd1Stress.Owns(actor))return true;
        var tooltips=AccessTools.Field(__instance.GetType(),"m_statusBarTooltips").GetValue(__instance) as List<TextTooltipBhv>;
        foreach(var tip in tooltips ?? new()) tip.AddPostStartCallback(()=>tip.Populate(
            actor.ActorName+"\nHealth "+actor.DisplayedHp+"/"+actor.DisplayedHpMax+"\n"+Dd1Stress.Description(actor)));
        return false;
    }
}
[HarmonyPatch(typeof(StressBarBhv),nameof(StressBarBhv.SetValue))]
internal static class ResolveNativePips
{
    private static void Postfix(StressBarBhv __instance)
    {
        var actor=AccessTools.Field(typeof(StressBarBhv),"m_actor").GetValue(__instance) as ActorInstance;
        if(!Dd1Stress.Owns(actor))return;
        var pips=(List<Image>)AccessTools.Field(typeof(StressBarBhv),"m_stressPips").GetValue(__instance);
        for(int i=0;i<pips.Count;i++)
        {
            var normal=Color.Lerp(new Color(.23f,.23f,.23f),new Color(.75f,.73f,.67f),Mathf.Clamp01(actor.Stress-i));
            pips[i].color=Color.Lerp(normal,new Color(1f,.85f,.62f),Mathf.Clamp01(actor.Stress-10-i));
        }
    }
}

// Rescale presentation only: native event listeners and stress calculations still receive compatible units.
[HarmonyPatch(typeof(PopTextManager),"AddToQueue")]
internal static class ResolveNativeStressNumbers
{
    private static void Prefix(PopTextQueueElement element)
    {
        var type=element.EffectDisplayType;
        if (Dd1Stress.Owns(Dd2Api.Actor(element.ActorGuid)) && element.NumberData.HasValue
            && (type==EffectDisplayType.STRESS_DAMAGE || type==EffectDisplayType.STRESS_DAMAGE_SMALL
                || type==EffectDisplayType.STRESS_HEAL || type==EffectDisplayType.STRESS_HEAL_SMALL))
            element.NumberData*=Core.Expedition.ResolveStress.Dd1PerUnit;
    }
}

/// <summary>What DD2 writes about its skills and effects gives stress in its own points, a tenth of what our heroes carry.</summary>
[HarmonyPatch]
internal static class ResolveStressInWords
{
    internal static bool Ours => Driver.Instance is { } driver && driver.Phase != Phase.Off;

    private static IEnumerable<MethodBase> TargetMethods() =>
        AccessTools.GetDeclaredMethods(typeof(EffectDescription)).Where(m => m.Name.Contains("g__nameAndFloatRange|"));

    private static void Prefix(string __0, ref float __1, ref float __2)
    {
        if (!Ours || !__0.StartsWith("effect_tooltip_stress_", System.StringComparison.Ordinal)) return;
        __1 = ResolveStress.Dd1(__1);
        __2 = ResolveStress.Dd1(__2);
    }
}

/// <summary>The same for a dot that eats at the mind: DD2 rounds to its own points and would call half of one nothing.</summary>
[HarmonyPatch(typeof(DotDescription), nameof(DotDescription.GetDotMagnitude), new[] { typeof(DotDefinition) })]
internal static class ResolveStressOfADot
{
    private static void Postfix(DotDefinition dotDefinition, ref int __result)
    {
        float stress = dotDefinition.m_Effects.Sum(e => e.m_StressDamage + e.m_StressHeal);
        if (stress > 0f && ResolveStressInWords.Ours) __result = Mathf.RoundToInt(ResolveStress.Dd1(stress));
    }
}
