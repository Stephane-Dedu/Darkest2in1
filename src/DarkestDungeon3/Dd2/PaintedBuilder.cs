using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

/// <summary>Builds a painted place of what <see cref="PaintedReader"/> has read: picture by picture and part by part, so that the game's own thread can spread
/// it over as many frames as it likes.</summary>
internal static class PaintedBuilder
{
    /// <summary>One page more on the graphics card; those that are there already come with it. True when the place has them all.</summary>
    internal static bool Upload(SceneBytes content, List<UnityEngine.Object> owned)
    {
        if (content?.Pictures == null) return true;
        content.Uploaded ??= new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        bool brought = false;
        while (content.Pictures.Count > 0 && !brought)
        {
            var (path, page) = content.Pictures.Select(p => (p.Key, p.Value)).First();
            var texture = page.Show(out brought);
            content.Pictures.Remove(path);
            owned.Add(texture);            // the place's hold goes on with what it owns
            content.Uploaded.Add(path, texture);
        }
        return content.Pictures.Count == 0;
    }

    internal static GameObject New(List<UnityEngine.Object> owned, Transform parent)
    {
        var geometry = new GameObject("DD3 painted expedition scene");
        owned.Add(geometry);
        geometry.transform.SetParent(parent, worldPositionStays: false);
        return geometry;
    }

    internal static GameObject Build(SceneBytes content, List<UnityEngine.Object> owned, Transform parent, Shader plain)
    {
        while (!Upload(content, owned)) { }
        var geometry = New(owned, parent);
        int order = 0;
        for (int i = 0; i < content.Model.Primitives.Count; i++)
            Part(content, i, owned, geometry.transform, ref order, plain);
        return geometry;
    }

    /// <summary>One of its shapes with its paint. What burns or flies moves by itself.</summary>
    internal static void Part(SceneBytes content, int index, List<UnityEngine.Object> owned, Transform parent, ref int order, Shader plain)
    {
        var veil = Shader.Find("Sprites/Default");
        if (veil == null || !veil.isSupported)
            throw new InvalidOperationException("DD2's sprite shader is unavailable");
        var part = content.Model.Primitives[index];
        var info = content.Model.Materials[part.Material];
        var paint = new Material(info.Blend ? veil : plain) { name = info.Name };
        owned.Add(paint);
        var c = info.BaseColorFactor;
        if (c.Length != 4) throw new InvalidDataException("Invalid 3D material color");
        paint.SetColor(info.Blend ? "_Color" : "_BaseColor", new Color(c[0], c[1], c[2], c[3]));
        if (info.BaseColor != null)
            paint.SetTexture(info.Blend ? "_MainTex" : "_BaseMap", content.Uploaded[info.BaseColor]);
        var mesh = new Mesh { name = part.Mesh, indexFormat = part.VertexCount > 65535 ? IndexFormat.UInt32
            : IndexFormat.UInt16 };
        owned.Add(mesh);
        var (points, uv) = content.Shapes[index];
        mesh.vertices = points;
        mesh.uv = uv;
        mesh.triangles = part.Triangles;
        if (info.Blend)
        {
            if (info.BaseColor == null) PaintVeil(mesh, uv);
            else mesh.colors32 = Enumerable.Repeat(new Color32(255, 255, 255, 255), uv.Length).ToArray();
        }
        mesh.RecalculateBounds();
        if (info.Blend)
            paint.renderQueue = (mesh.bounds.max.z < -0.5f ? ExpeditionViewStage.AtTheLens : ExpeditionViewStage.SeeThrough) + Math.Min(order++, 299);
        var live = PaintedScenery.Read(info.Name);
        var place = new GameObject(part.Mesh) { layer = ExpeditionViewStage.Layer };
        place.transform.SetParent(parent, worldPositionStays: false);
        place.AddComponent<MeshFilter>().sharedMesh = mesh;
        if (live.Kind == PaintedScenery.Kind.Fire) place.AddComponent<PaintedFire>().Light(mesh, uv, live);
        else if (live.Kind == PaintedScenery.Kind.Sparks)
            place.AddComponent<PaintedSparks>().Light(mesh, points, live.Clump);
        else mesh.UploadMeshData(markNoLongerReadable: true);
        var meshRenderer = place.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = paint;
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        if (live.Kind == PaintedScenery.Kind.Flame && live.Drawing > 0) place.SetActive(false);
    }

    /// <summary>The alpha ramps live in the mesh, so foreground props cut through each band of haze and neither the heroes nor the HUD take on a fullscreen
    /// colour wash.</summary>
    internal static void PaintVeil(Mesh mesh, Vector2[] uv)
    {
        if (uv == null) return;
        var colors = new Color32[uv.Length];
        for (int i = 0; i < uv.Length; i++)
            colors[i] = new Color(1, 1, 1, Mathf.Clamp01(uv[i].x));
        mesh.colors32 = colors;
    }

    /// <summary>Its parts one by one, for the cameras they are drawn into by hand.</summary>
    internal static void Cache(GameObject root, List<SceneMesh> into, List<UnityEngine.Object> owned)
    {
        var toRoot = root.transform.worldToLocalMatrix;
        var list = root.GetComponentsInChildren<MeshFilter>(true)
            .Select(f => (Filter: f, Paint: f.GetComponent<MeshRenderer>().sharedMaterial))
            .Select(p => (Filter: p.Filter, Paint: p.Paint, Part: PaintedScenery.Read(p.Paint.name))).ToList();
        var drawings = list.Where(p => p.Part.Kind == PaintedScenery.Kind.Flame).GroupBy(p => p.Part.Clump)
            .ToDictionary(g => g.Key, g => g.Max(p => p.Part.Drawing) + 1);
        foreach (var (filter, paint, part) in list)
            into.Add(new SceneMesh(filter.sharedMesh, paint, Turn(paint, owned), toRoot * filter.transform.localToWorldMatrix,
                part, into.Count, part.Kind == PaintedScenery.Kind.Flame ? drawings[part.Clump] : 0,
                filter.GetComponent<IPaintedMotion>()));
    }

    /// <summary>
    /// A solid paint for a place that stands the other way round. In a mirror image every triangle runs the other way:
    /// Unity allows for that with its own scene objects, but not with what is drawn by hand, which it then takes for back
    /// sides and leaves out (the ground and the houses vanished, only the two-sided cut-outs stayed). So this paint shows
    /// the other side.
    /// </summary>
    private static Material Turn(Material paint, List<UnityEngine.Object> owned)
    {
        if (!paint.HasProperty("_Cull") || paint.GetFloat("_Cull") != (float)CullMode.Back) return paint;
        var turned = new Material(paint) { name = paint.name };
        turned.SetFloat("_Cull", (float)CullMode.Front);
        owned.Add(turned);
        return turned;
    }
}
