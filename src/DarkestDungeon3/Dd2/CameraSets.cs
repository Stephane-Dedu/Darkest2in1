using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Assets.Code.Rendering.RendererFeatures;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// DD2's pipeline draws each camera on pictures in between (the colours twice, the depth, its copies). It keeps one set of them for all cameras, and makes the whole set anew when a camera comes along that has
/// another size than the one before. Ours are larger than the window (<see cref="PaintedPacks.Detail"/>): in a fight, the place behind it and DD2's own camera took the set from each other thirty times a second,
/// and now and then a fight stood still for up to half a second over it.
/// So each size of ours has a set of its own, which lies in the place of DD2's while such a camera is drawn.
/// </summary>
internal static class CameraSets
{
    // Ours stays for the time between two fights. 3200 by 1200 are about 60 MB of the card's memory.
    private const float Patience = 20f, EverySeconds = 2f;

    private static readonly SetsBySize<RTHandle[][]> Ours = new(Patience);
    private static FieldInfo[] _places;
    private static RTHandle[][] _theirs;
    private static float _next;
    private static bool _lent, _failed;

    /// <summary>A camera of ours is about to be drawn: its own set takes the place of DD2's.</summary>
    internal static void Lend(Camera camera)
    {
        GiveBack();                                          // a camera that broke off never did
        if (_failed) return;
        try
        {
            float now = Time.unscaledTime;
            if (now >= _next)
            {
                _next = now + EverySeconds;
                while (Ours.Forgotten(now) is { } set) Release(set);
            }
            // One as large as the window gets on with DD2's own set.
            if (camera.targetTexture is not { } target || target.width == Screen.width && target.height == Screen.height) return;
            Lend(target.width, target.height, (int)target.graphicsFormat, now);
        }
        catch (Exception e) { Fail(e); }
    }

    internal static void Lend(int width, int height, int format, float now)
    {
        _places ??= Places();
        _theirs ??= new RTHandle[_places.Length][];
        var ours = Ours.Of(width, height, format, now, () => new RTHandle[_places.Length][]);
        for (int i = 0; i < _places.Length; i++) _theirs[i] = (RTHandle[])_places[i].GetValue(null);
        _lent = true;
        for (int i = 0; i < _places.Length; i++)
            if (_theirs[i] != null)                          // null: nothing of DD2's has drawn with this one yet
                _places[i].SetValue(null, ours[i] ??= new RTHandle[_theirs[i].Length]);
    }

    /// <summary>The camera is drawn: DD2's set lies where it was.</summary>
    internal static void GiveBack()
    {
        if (!_lent) return;
        _lent = false;
        for (int i = 0; i < _places.Length; i++)
            if (_theirs[i] != null) _places[i].SetValue(null, _theirs[i]);
    }

    /// <summary>Where DD2 keeps its set, one list for each of the three that draw on it.</summary>
    internal static FieldInfo[] Places()
    {
        var pipeline = typeof(UniversalRenderer).Assembly;
        return new[] { typeof(UniversalRenderer), pipeline.GetType("UnityEngine.Rendering.Universal.PostProcessPass"), typeof(DeferredRenderPass) }.Select(of =>
            of?.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Select(field => field.FieldType)
                .FirstOrDefault(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(RTHandlesAccessWrapper<>))
                ?.GetField("s_texHandles", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new MissingFieldException(of?.Name ?? "PostProcessPass", "s_texHandles")).ToArray();
    }

    private static void Release(IEnumerable<RTHandle[]> set)
    {
        foreach (var handle in set.Where(list => list != null).SelectMany(list => list)) handle?.Release();
    }

    private static void Fail(Exception e)
    {
        _failed = true;
        GiveBack();
        Plugin.Log.LogWarning("[cameras] DD2's cameras and ours go on sharing one set of pictures: " + e);
    }
}
