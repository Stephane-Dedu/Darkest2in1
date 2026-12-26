using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Assets.Code.Game;
using Assets.Code.Map.Triggers;
using Assets.Code.Utils;
using DarkestDungeon3.Runtime;
using HarmonyLib;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// DD2's own world goes on behind the mod's pages: its menu's valley behind the Hamlet, the road of our host run
/// behind the dungeon. A page covers the whole window, yet DD2 drew that world in full every frame. Its cameras are
/// left out of the drawing while a page covers them; everything else about them stays as DD2 set it (Camera.main,
/// their layers, their moves). A fight is drawn as usual from the moment DD2 turns to it.
/// </summary>
internal static class HiddenWorld
{
    private static int _leftOut = -1;
    private static readonly Dictionary<int, string> Names = new();
    private static readonly HashSet<string> Drawn = new(), Spared = new();

    private static bool Covered => (Driver.Instance?.Phase ?? Phase.Off) switch
    {
        Phase.Off => false,
        Phase.Fighting => Dd2Combat.RoadCovered,
        _ => true,
    };

    /// <summary>DD2's view is missing from this frame: the window still holds an older one, so black goes under the
    /// page (which leaves bars on a window that isn't 16:9).</summary>
    public static bool LeftOut => _leftOut == Time.frameCount;

    /// <summary>For the report: which cameras drew since the last call, and which were left out.</summary>
    public static string Tell()
    {
        string told = $"drawn by {(Drawn.Count > 0 ? string.Join(", ", Drawn.OrderBy(n => n)) : "no camera")}"
            + (Spared.Count > 0 ? $"; left out {string.Join(", ", Spared.OrderBy(n => n))}" : "");
        Drawn.Clear();
        Spared.Clear();
        return told;
    }

    private static string NameOf(Camera camera)
    {
        int id = camera.GetInstanceID();
        if (!Names.TryGetValue(id, out string name)) Names[id] = name = camera.name;
        return name;
    }

    /// <summary>The render pipeline draws one camera with the interface cameras stacked on it. A camera that paints a
    /// texture (our own scenes, DD2's portraits) is never left out.</summary>
    [HarmonyPatch]
    private static class LeaveOut
    {
        // Named with its library: at the time patches go in, Unity may not have loaded the pipeline yet.
        private static MethodBase TargetMethod() =>
            Type.GetType("UnityEngine.Rendering.Universal.UniversalRenderPipeline, Unity.RenderPipelines.Universal.Runtime")
                ?.GetMethod("RenderCameraStack", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

        private static bool Prepare(MethodBase original)
        {
            if (original != null || TargetMethod() != null) return true;
            Plugin.Log.LogWarning("[hidden world] this render pipeline can't leave a camera out; DD2 keeps drawing behind the pages");
            return false;
        }

        private static bool Prefix(Camera baseCamera, out long __state)
        {
            __state = 0;
            if (baseCamera == null) return true;
            if (baseCamera.targetTexture != null || !Covered)
            {
                Drawn.Add(NameOf(baseCamera));
                __state = Stopwatch.GetTimestamp();
                return true;
            }
            Spared.Add(NameOf(baseCamera));
            _leftOut = Time.frameCount;
            return false;
        }

        // How long the processor prepared this camera's picture, for the speed report.
        private static void Postfix(Camera baseCamera, long __state)
        {
            if (__state != 0) FrameTally.Add(NameOf(baseCamera), Stopwatch.GetTimestamp() - __state);
        }
    }
}

/// <summary>
/// DD2 begins its road with the choice of a Confession. Our host run has none to make, but the panel opened behind
/// the mod's pages and stayed there; the first fight cleared DD2's screens, and the panel played its closing over the
/// enemies just as they appeared. The road now waits at that choice without the panel, as it always waited with it.
/// </summary>
[HarmonyPatch(typeof(TriggerShowBossSelect), nameof(TriggerShowBossSelect.Execute))]
internal static class NoConfessionOnTheHostRoad
{
    private static readonly AccessTools.FieldRef<TriggerShowBossSelect, bool> Waiting =
        AccessTools.FieldRefAccess<TriggerShowBossSelect, bool>("m_waitingToShow");

    private static bool Prefix(TriggerShowBossSelect __instance)
    {
        if (!Dd2Run.Hosting) return true;
        SingletonMonoBehaviour<GameUIBhv>.Instance?.SetDrivingUIActive(active: false);
        Waiting(__instance) = true;
        Plugin.Log.LogInfo("[run] DD2's choice of a Confession left out");
        return false;
    }
}
