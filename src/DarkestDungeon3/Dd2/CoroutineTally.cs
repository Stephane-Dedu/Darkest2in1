using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using DarkestDungeon3.Runtime;
using HarmonyLib;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// For the speed report: whose coroutine held a frame up. Unity calls every step of every coroutine, DD2's and the mod's,
/// through one method; a step that took a millisecond or more is told by the name of what it belongs to.
/// </summary>
[HarmonyPatch]
internal static class CoroutineTally
{
    private static readonly long Worth = Stopwatch.Frequency / 1000;
    private static readonly Dictionary<Type, string> Names = new();

    private static MethodBase TargetMethod() => AccessTools.Method("UnityEngine.SetupCoroutine:InvokeMoveNext");

    private static bool Prepare() => Plugin.SceneryReport?.Value == true && TargetMethod() != null;

    private static void Prefix(out long __state) => __state = Stopwatch.GetTimestamp();

    private static void Postfix(IEnumerator enumerator, long __state)
    {
        long took = Stopwatch.GetTimestamp() - __state;
        if (took >= Worth && enumerator != null) FrameTally.Add(NameOf(enumerator.GetType()), took);
    }

    // "RunBhv+<WaitForRoad>d__12" is RunBhv.WaitForRoad.
    private static string NameOf(Type type)
    {
        if (Names.TryGetValue(type, out string name)) return name;
        string step = type.Name;
        int open = step.IndexOf('<'), close = step.IndexOf('>');
        if (open >= 0 && close > open + 1) step = step.Substring(open + 1, close - open - 1);
        return Names[type] = "coroutine " + (type.DeclaringType == null ? "" : type.DeclaringType.Name + ".") + step;
    }
}
