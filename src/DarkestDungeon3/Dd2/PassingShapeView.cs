using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

/// <summary>What goes by close before the eye while the party runs down a painted hall. They stand along the hall where its map's seed puts them, and fade
/// as soon as the party no longer runs (<see cref="PassingShapes"/>).</summary>
internal sealed class PassingShapeView
{
    // They stand on the line from the eye (4.5 above the ground and 23 before the party) to the party's feet, upright to it: so far along it, so far
    // above it, and as large as their pictures are in points of the page (PassingShapes.PixelsPerUnit).
    private const float EyeHeight = 4.5f, EyeDistance = 23f, Down = .19201228f, Ahead = .9813961f;
    private const float Away = 9.565715f, Up = 1.3061224f, Size = .40816328f;

    private const float Runs = 90f;             // points of the page in a second: from here on it is running

    private List<(float X, int Shape, bool Mirrored)> _along = new();
    private (float Strength, bool Barred)[] _shown = Array.Empty<(float, bool)>();
    private (ExpeditionState Exp, int Hall, int Squares, int Shapes) _for;
    private MaterialPropertyBlock _tint;

    /// <param name="shapes">The region's own shapes.</param>
    /// <param name="running">The party runs whatever its feet do: through a gate.</param>
    /// <param name="view">Where along the hall the camera is.</param>
    internal void Draw(ExpeditionState exp, ExpeditionViewPack.Scene scene, int squares, List<SceneMesh> shapes, bool running, float view, Matrix4x4 space, Camera cam)
    {
        if (!scene.IsHall || shapes.Count == 0 || exp.InRoom) return;
        var here = (exp, exp.CorridorId, squares, shapes.Count);
        if (_for != here)
        {
            _for = here;
            _along = PassingShapes.Along(exp.Seed, exp.CorridorId, scene.ViewX(0, squares, reverse: false, 0f), scene.ViewX(squares - 1, squares, reverse: false, 0f), shapes.Count);
            _shown = Enumerable.Repeat((0f, true), _along.Count).ToArray();
        }
        var upright = Quaternion.LookRotation(new Vector3(0f, -Down, Ahead), new Vector3(0f, Ahead, Down));
        float passed = Mathf.Min(Time.unscaledDeltaTime, .1f);
        running |= passed > 0f && Mathf.Abs(HeroStage.WalkDistancePixels) / passed > Runs;
        for (int i = 0; i < _along.Count; i++)
        {
            var (x, shape, mirrored) = _along[i];
            bool inView = PassingShapes.InView(x, view);
            _shown[i] = PassingShapes.Next(_shown[i].Strength, _shown[i].Barred, inView, running, passed);
            if (!inView || _shown[i].Strength <= 0f) continue;
            var part = shapes[shape];
            _tint ??= new MaterialPropertyBlock();
            _tint.SetColor("_Color", new Color(1f, 1f, 1f, _shown[i].Strength));
            var at = new Vector3(x, EyeHeight - Down * Away + Ahead * Up, -EyeDistance + Ahead * Away + Down * Up);
            Graphics.DrawMesh(part.Mesh, space * Matrix4x4.TRS(at, upright, new Vector3(mirrored ? -Size : Size, Size, Size)) * part.Local, part.Paint, ExpeditionViewStage.Layer, cam, 0, _tint,
                ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off, null);
        }
    }
}
