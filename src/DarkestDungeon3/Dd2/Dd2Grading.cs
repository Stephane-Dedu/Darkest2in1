using System.Reflection;
using Assets.Code.Actor;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DarkestDungeon3.Dd2;

/// <summary>DD2's last colour step (its LUT render feature): whether it runs, and the colour table it reads.</summary>
internal static class Dd2Grading
{
    // The feature's base class lives in a URP library the plugin isn't built against, hence by name.
    private static readonly FieldInfo Switch =
        typeof(ActorBhv).Assembly.GetType("Assets.Code.Rendering.LUT")?.GetField("LutPassEnabled", BindingFlags.Public | BindingFlags.Static);
    private static readonly object Yes = true, No = false;   // set several times a frame: nothing to collect
    private static readonly int CurrentTable = Shader.PropertyToID("_CurrentLUT");

    internal static bool Known => Switch != null;

    internal static bool On
    {
        get => Switch != null && (bool)Switch.GetValue(null);
        set => Switch?.SetValue(null, value ? Yes : No);
    }

    internal static Texture Table
    {
        get => Shader.GetGlobalTexture(CurrentTable);
        set => Shader.SetGlobalTexture(CurrentTable, value);
    }
}

/// <summary>
/// DD2 colours the last camera of its stack, or any camera while nothing is stacked. Its fight stacks cameras from the
/// moment its scene loads, so the party under the cover lost the road's colours there and turned yellow until the fight
/// showed. The party's own cameras always get them.
/// </summary>
[HarmonyPatch(typeof(global::Code.Rendering.Shaders.RenderUtils), nameof(global::Code.Rendering.Shaders.RenderUtils.ShouldRenderLastCameraPass))]
internal static class ColourThePartysCameras
{
    private static void Postfix(ref RenderingData renderingData, ref bool __result)
    {
        if (!__result) __result = HeroStage.Films(renderingData.cameraData.camera);
    }
}
