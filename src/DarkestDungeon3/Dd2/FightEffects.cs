using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// DD2 mixes its screen effects anew for every camera and every frame, and each skill brings its own: blur, tilted
/// colours, a flash. A fight in front of the party's scene takes none of them (the owner's word: no blur), only a softer
/// flash that lights the scenery as much as the fighters. The mix itself is corrected, so no skill can be too quick.
/// </summary>
[HarmonyPatch(typeof(VolumeManager), nameof(VolumeManager.Update), typeof(VolumeStack), typeof(Transform), typeof(LayerMask))]
internal static class FightEffects
{
    private const float Flash = 0.3f;

    private static readonly Type[] Unwanted =
    {
        typeof(DepthOfField), typeof(MotionBlur), typeof(LensDistortion), typeof(ChromaticAberration), typeof(PaniniProjection),
        typeof(FilmGrain), typeof(ColorLookup), typeof(ChannelMixer), typeof(ColorCurves), typeof(LiftGammaGain),
        typeof(ShadowsMidtonesHighlights), typeof(SplitToning), typeof(WhiteBalance), typeof(Bloom), typeof(Vignette),
    };

    private static readonly Dictionary<Type, VolumeComponent> Neutral = new();
    private static readonly HashSet<Type> Met = new();
    private static float _rest = float.NaN;
    private static bool _failed;

    /// <summary>The exposure DD2 shows this fight with while nothing happens (EV): the scene behind it is drawn as much
    /// darker, to come out in its own colours.</summary>
    internal static float RestExposure => float.IsNaN(_rest) ? 0f : _rest;

    /// <summary>The next fight finds its own resting light.</summary>
    internal static void Forget() => _rest = float.NaN;

    private static void Postfix(VolumeStack stack)
    {
        if (_failed || stack == null || !Dd1Backdrop.Ready) return;
        try
        {
            foreach (var type in Unwanted) Quiet(stack.GetComponent(type));
            // The party's own scene has its colours already: no tone curve either.
            if (Dd1Backdrop.Snapshot != null) Quiet(stack.GetComponent(typeof(Tonemapping)));
            if (stack.GetComponent(typeof(ColorAdjustments)) is not ColorAdjustments colours) return;
            float exposure = colours.active ? colours.postExposure.value : 0f;
            if (float.IsNaN(_rest)) _rest = exposure;
            Quiet(colours);
            colours.postExposure.value = _rest + (exposure - _rest) * Flash;
        }
        catch (Exception e)
        {
            _failed = true;
            Plugin.Log.LogWarning("[backdrop] DD2's screen effects stay as they are: " + e);
        }
    }

    private static void Quiet(VolumeComponent effect)
    {
        if (effect == null) return;
        var type = effect.GetType();
        if (!Neutral.TryGetValue(type, out var still))
        {
            still = (VolumeComponent)ScriptableObject.CreateInstance(type);
            still.hideFlags = HideFlags.HideAndDontSave;
            Neutral.Add(type, still);
        }
        for (int i = 0; i < effect.parameters.Count; i++)
        {
            var now = effect.parameters[i];
            if (now.overrideState && Met.Add(type)) Plugin.Log.LogInfo("[backdrop] kept out of the fight: " + type.Name);
            now.SetValue(still.parameters[i]);
        }
    }
}
