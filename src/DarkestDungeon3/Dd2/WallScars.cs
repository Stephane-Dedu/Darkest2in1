using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

/// <summary>A place on the wall that is seen at a point of the page.</summary>
internal readonly struct WallSpot
{
    /// <summary>How far away it is, for the party's own distance.</summary>
    public readonly float Away;
    internal readonly Matrix4x4 Stands;
    internal readonly float Across;

    internal WallSpot(float away, Matrix4x4 stands, float across) => (Away, Stands, Across) = (away, stands, across);
}

/// <summary>What a fight does to the place behind it: a shot that misses knocks a piece out of the wall it flies into. The scars are drawn with the
/// place itself, on the wall's own surface, and are gone when the fight is over.</summary>
internal sealed class WallScars
{
    internal const float Size = 1.2f;                                       // in the place's units
    internal const int At = ExpeditionViewStage.SeeThrough;                 // after the walls, before flames and light
    private const int Most = 24;

    private static Mesh _sheet;
    private readonly List<(Matrix4x4 Stands, Material Paint, Color Light)> _all = new();
    private MaterialPropertyBlock _tint;

    /// <summary>One more; the oldest goes when there are too many.</summary>
    internal void Add(Matrix4x4 stands, Material paint, Color light)
    {
        if (paint == null) return;
        if (_all.Count >= Most) _all.RemoveAt(0);
        _all.Add((stands, paint, light));
    }

    internal void Clear() => _all.Clear();

    internal void Draw(Matrix4x4 from, Camera cam)
    {
        if (_all.Count == 0) return;
        if (_sheet == null)
            _sheet = new Mesh { name = "DD3 scar", hideFlags = HideFlags.HideAndDontSave, vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f), new Vector3(.5f, -.5f) },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
        _tint ??= new MaterialPropertyBlock();
        foreach (var (stands, paint, light) in _all)
        {
            _tint.SetColor("_Color", light);
            Graphics.DrawMesh(_sheet, from * stands, paint, ExpeditionViewStage.Layer, cam, 0, _tint, ShadowCastingMode.Off, receiveShadows: false);
        }
    }
}
