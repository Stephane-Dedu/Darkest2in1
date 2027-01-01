using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkestDungeon3.Dd2;

/// <summary>DD2's plain renderer for the mod's own cameras: what they show is painted already, and none of DD2's effects belong on it.</summary>
internal static class PaintRenderer
{
    private const string Name = "Universal_Featureless_ForwardRenderer";

    /// <summary>The camera draws with it from now on.</summary>
    internal static void Use(GameObject camera)
    {
        int index = Find();
        if (index < 0) throw new InvalidOperationException("DD2's plain renderer is unavailable");
        var data = camera.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = false;
        data.renderShadows = false;
        data.requiresDepthTexture = false;      // DD2 copies the depth for every camera; no paint asks for it
        data.SetRenderer(index);
    }

    private static int Find()
    {
        var pipeline = GraphicsSettings.currentRenderPipeline;
        var renderers = pipeline?.GetType().GetField("m_RendererDataList", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(pipeline) as Array;
        for (int i = 0; i < renderers?.Length; i++)
            if (renderers.GetValue(i) is UnityEngine.Object { name: Name }) return i;
        return -1;
    }
}
