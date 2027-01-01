using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using DarkestDungeon3.Runtime;
using HarmonyLib;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// For the speed report: the mod's own part in a long frame, and Unity's asset library handing over what it has loaded (DD2 builds its
/// figures there). What is left of Unity's "ScriptRunBehaviourUpdate" without a name is DD2's own.
/// </summary>
[HarmonyPatch]
internal static class UpdateTally
{
    private static readonly long Worth = Stopwatch.Frequency / 1000;
    private static readonly Dictionary<Type, string> Names = new();

    private static MethodBase Assets => AccessTools.Method("MonoBehaviourCallbackHooks:Update");    // Unity keeps it in no namespace

    private static bool Prepare() => Plugin.SceneryReport?.Value == true;

    private static IEnumerable<MethodBase> TargetMethods()
    {
        var own = AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly).Where(type => typeof(MonoBehaviour).IsAssignableFrom(type) && type != typeof(Ui.SpeedReport));
        foreach (var type in own)
            foreach (string step in new[] { "Update", "LateUpdate" })
                if (type.GetMethod(step, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null) is { } method)
                    yield return method;
        if (Assets is { } hands) yield return hands;
    }

    [HarmonyPriority(Priority.First)]
    private static void Prefix(out long __state) => __state = Stopwatch.GetTimestamp();

    [HarmonyPriority(Priority.Last)]
    private static void Postfix(object __instance, long __state)
    {
        long took = Stopwatch.GetTimestamp() - __state;
        if (took < Worth || __instance == null) return;
        var type = __instance.GetType();
        if (!Names.TryGetValue(type, out string name))
            Names[type] = name = type.Assembly == typeof(Plugin).Assembly ? "the mod's " + type.Name : "loaded assets handed over";
        FrameTally.Add(name, took);
    }
}
