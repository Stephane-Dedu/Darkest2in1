using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

/// <summary>What a fight does to the place behind it: a shot that misses knocks a piece out of the wall it flies into. The scars are drawn with the
/// place itself, on the wall's own surface, and are gone when the fight is over.</summary>
internal sealed partial class ExpeditionViewStage
{
    private const float FarthestWall = 1.75f, ChipSize = 1.2f;      // so many times as far as the party; so large in the place's units
    private const int MostChips = 24;
    internal const int ScarsAt = SeeThrough;                       // after the walls, before flames and light

    private SceneSolids _solids, _gateSolids, _postSolids;
    private List<SceneSolids> _boardSolids;
    private readonly List<(Matrix4x4 Stands, Material Paint, Color Light)> _chips = new();
    private static Mesh _chipSheet;

    /// <summary>A place on the wall that is seen at a point of the page.</summary>
    internal readonly struct WallSpot
    {
        /// <summary>How far away it is, for the party's own distance.</summary>
        public readonly float Away;
        internal readonly Matrix4x4 Stands;
        internal readonly float Across;

        internal WallSpot(float away, Matrix4x4 stands, float across) => (Away, Stands, Across) = (away, stands, across);
    }

    private static SceneSolids SolidsOf(SceneBytes content) => content?.Model == null ? null : new SceneSolids(content.Model.Primitives
        .Where(part => part.Material >= 0 && !content.Model.Materials[part.Material].Blend).Select(part => (part.Positions, part.Triangles)));

    // Off the main thread, with the reading: a gate has tens of thousands of triangles.
    private static GateData WithSolids(GateData data)
    {
        data.GateSolids = SolidsOf(data.Gate);
        data.PostSolids = SolidsOf(data.Post);
        data.BoardSolids = data.Board?.Model.Primitives.Select(part => new SceneSolids(new[] { (part.Positions, part.Triangles) })).ToList();
        return data;
    }

    /// <summary>The wall behind a point of the page (0 to 1 from the left and from the bottom); null for the sky, the ground and what is far off.</summary>
    internal WallSpot? WallAt(Vector2 page)
    {
        float up = (page.y * FightBackdropLayout.CanvasHeight - (FightBackdropLayout.CanvasHeight - FightBackdropLayout.SceneHeight)) / FightBackdropLayout.SceneHeight;
        if (_solids == null || _geometry == null || _camera == null || page.x is < 0f or > 1f || up is < 0f or > 1f) return null;
        var back = (_camera.projectionMatrix * _camera.worldToCameraMatrix).inverse;
        Vector3 from = back.MultiplyPoint(new Vector3(page.x * 2f - 1f, up * 2f - 1f, -1f)), eye = _camera.transform.position - Origin;
        var way = (back.MultiplyPoint(new Vector3(page.x * 2f - 1f, up * 2f - 1f, 1f)) - from).normalized;
        float party = Mathf.Max(1f, Mathf.Abs(eye.z)), best = party * FarthestWall;           // the party walks along z = 0 of every place
        bool lies = true, thin = false;
        var looks = Vector3.zero;

        void Look(SceneSolids solids, Matrix4x4 stands, bool board = false)
        {
            if (solids == null) return;
            var home = stands.inverse;
            Vector3 a = home.MultiplyPoint3x4(from), b = home.MultiplyVector(way);
            if (solids.Meets(a.x, a.y, a.z, (b.x, b.y, b.z), best) is not { } spot) return;
            best = spot.Far;
            (lies, thin) = (spot.Lies, board);
            looks = stands.MultiplyVector(new Vector3(spot.X, spot.Y, spot.Z)).normalized;
        }

        var (first, last) = CopiesInView();
        for (int n = first; n <= last; n++) Look(_solids, Matrix4x4.Translate(Origin) * CopyPose(n));
        if (Runtime.Driver.Instance?.Expedition is { } exp && GatesStand && !_atCamp)
            foreach (bool ahead in new[] { false, true })
            {
                if (!Stands(exp, ahead)) continue;
                var gate = Matrix4x4.Translate(Origin + Vector3.right * GatePassage.X(_choice, Squares(exp), ahead));
                Look(_gateSolids, gate);
                if (!ahead || !SignStands(exp)) continue;
                Look(_postSolids, gate * Matrix4x4.Translate(new Vector3(PaintedGates.SignX, 0f, PaintedGates.SignZ)), board: true);
                for (int i = 0; _boardSolids?.Count > 0 && i < WaysOn(exp).Count; i++) Look(_boardSolids[i % _boardSolids.Count], gate * Board(i), board: true);
            }
        // A signpost, the ground, or a wall seen from the side, where a scar would be a line.
        if (thin || lies || Vector3.Dot(looks, way) > -.25f) return null;
        var at = from + way * best - Origin;
        float away = Mathf.Max(party, Mathf.Abs(at.z - eye.z)) / party;
        var turn = Quaternion.LookRotation(-looks, Vector3.up) * Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
        return new WallSpot(away, Matrix4x4.TRS(at + looks * .02f, turn, Vector3.one * (ChipSize * UnityEngine.Random.Range(.85f, 1.2f))), page.x * FightBackdropLayout.CanvasWidth);
    }

    /// <summary>Leaves a scar there.</summary>
    internal void Scar(in WallSpot spot, Material paint)
    {
        if (paint == null) return;
        if (_chips.Count >= MostChips) _chips.RemoveAt(0);
        var (r, g, b) = LightAt(spot.Across).Calm(.35f, .35f).Even(.55f, .3f, .12f, 1.1f);      // broken stone, not brown wood
        _chips.Add((spot.Stands, paint, new Color(r, g, b)));
    }

    internal void Heal() => _chips.Clear();

    private void DrawChips(Matrix4x4 from, Camera cam)
    {
        if (_chips.Count == 0) return;
        if (_chipSheet == null)
            _chipSheet = new Mesh { name = "DD3 scar", hideFlags = HideFlags.HideAndDontSave, vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f), new Vector3(.5f, -.5f) },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
        foreach (var (stands, paint, light) in _chips)
            Graphics.DrawMesh(_chipSheet, from * stands, paint, Layer, cam, 0, Strength(light, 1f), ShadowCastingMode.Off, receiveShadows: false);
    }
}
