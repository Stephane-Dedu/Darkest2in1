using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

internal sealed partial class ExpeditionViewStage
{
    private List<(float X, int Shape, bool Mirrored)> _shapes = new();
    private (float Strength, bool Barred)[] _shapesShown = Array.Empty<(float, bool)>();
    private (ExpeditionState, int, int, int) _shapesFor;
    private readonly Puff[] _puffs = new Puff[48];
    private int _nextPuff, _dusted;
    private string _puffsIn;
    private Mesh _puffMesh;
    private Material _puffPaint;

    private struct Puff
    {
        public float X, Z, Born, Force, Size, Way, Side;
    }

    private void DrawRun(ExpeditionState exp, ExpeditionViewPack.Scene scene, float party, float view, Matrix4x4 space)
    {
        if (!scene.Painted || _atCamp)
        {
            _dusted = HeroStage.FootfallCount;
            return;
        }
        ExpeditionMapEffects.Prepare();
        DrawDust(scene, party, space);
        DrawShapes(exp, scene, view, space);
    }

    private void DrawDust(ExpeditionViewPack.Scene scene, float party, Matrix4x4 space)
    {
        float now = Time.unscaledTime;
        float unit = scene.Width / 1920f;
        if (_puffsIn != scene.File)
        {
            _puffsIn = scene.File;
            Array.Clear(_puffs, 0, _puffs.Length);
        }
        float way = Mathf.Sign(HeroStage.WalkDistancePixels);
        for (_dusted = HeroStage.Recent(_dusted); _dusted < HeroStage.FootfallCount; _dusted++)
        {
            var (px, force, _) = HeroStage.Footfall(_dusted);
            if (!(force <= 0f))
            {
                float roll = Mathf.Repeat((float)_dusted * 0.618f, 1f);
                float x = party + (px - scene.AnchorX) * unit;
                var puff = new Puff { X = x, Z = -0.35f - 0.25f * roll, Born = now, Force = force,
                    Size = 0.8f + 0.4f * roll, Way = way, Side = roll < 0.5f ? 1 : -1 };
                _puffs[_nextPuff++ % _puffs.Length] = puff;
                puff.X -= way * 0.1f;
                puff.Size *= 0.75f;
                puff.Side = -puff.Side;
                _puffs[_nextPuff++ % _puffs.Length] = puff;
            }
        }
        if (!ExpeditionMapEffects.TryGet("mist", out var _, out var cloud)) return;
        if (_puffMesh == null)
        {
            _puffMesh = new Mesh { name = "DD3 dust" };
            _puffMesh.vertices = new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(-0.5f, 1f, 0f),
                new Vector3(0.5f, 1f, 0f) };
            _puffMesh.uv = new Vector2[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
            _puffMesh.colors32 = Enumerable.Repeat(new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue),
                4).ToArray();
            _puffMesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            _puffPaint = new Material(Shader.Find("Sprites/Default")) { name = "DD3 dust", renderQueue = 2995 };
        }
        _puffPaint.mainTexture = cloud;
        var colour = DustColour(_region);
        var puffs = _puffs;
        for (int i = 0; i < puffs.Length; i++)
        {
            var puff2 = puffs[i];
            var(width, height, rise, back, strength) = FootDust.At(now - puff2.Born, puff2.Force);
            if (!(strength <= 0f))
            {
                var pose = space * Matrix4x4.TRS(new Vector3(puff2.X - puff2.Way * back, rise, puff2.Z),
                    Quaternion.identity, new Vector3(width * puff2.Size * puff2.Side, height * puff2.Size, 1f));
                Graphics.DrawMesh(_puffMesh, pose, _puffPaint, Layer, PartyCamera, 0, Strength(colour, strength),
                    ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off, null);
            }
        }
    }

    /// <summary>The heap on this square comes down in a cloud of dust.</summary>
    internal void Collapse(int spot)
    {
        if (!TryStand(spot, out var stand) || PropIndex?.TryGet(stand.Name, out var size) != true) return;
        const int Clouds = 11;
        for (int i = 0; i < Clouds; i++)
        {
            float roll = Mathf.Repeat(i * .618f, 1f);
            _puffs[_nextPuff++ % _puffs.Length] = new Puff
            {
                X = stand.X + Mathf.Lerp(size.Left, size.Right, (i + .5f) / Clouds), Z = -.7f * roll, Born = Time.unscaledTime,
                Force = .22f + .2f * roll, Size = 1.4f + 2.4f * roll, Side = roll < .5f ? 1 : -1,
            };
        }
    }

    private static Color DustColour(string region) =>
        region switch { "dd2_city" => new Color(0.78f, 0.6f, 0.54f, 1f), "dd2_farm" => new Color(0.8f, 0.6f, 0.42f, 1f),
            "dd2_forest" => new Color(0.5f, 0.64f, 0.66f, 0.9f), "darkestdungeon_1" or "darkestdungeon_2" => new Color(0.62f, 0.46f, 0.5f, 0.9f),
            "darkestdungeon_3" => new Color(0.6f, 0.36f, 0.42f, 0.8f), "darkestdungeon_4" => new Color(0.6f, 0.44f, 0.54f, 0.8f), _ => new Color(0.72f, 0.78f, 0.86f, 0.9f) };

    private void DrawShapes(ExpeditionState exp, ExpeditionViewPack.Scene scene, float view, Matrix4x4 space)
    {
        if (!scene.IsHall || _shapeMeshes.Count == 0 || exp.InRoom) return;
        int squares = Squares(exp);
        (ExpeditionState, int, int, int) here = (exp, exp.CorridorId, squares, _shapeMeshes.Count);
        var(expeditionState, num, num2, num3) = _shapesFor;
        var(expeditionState2, num4, num5, num6) = here;
        if (expeditionState != expeditionState2 || num != num4 || num2 != num5 || num3 != num6)
        {
            _shapesFor = here;
            _shapes = PassingShapes.Along(exp.Seed, exp.CorridorId, scene.ViewX(0, squares, reverse: false, 0f),
                scene.ViewX(squares - 1, squares, reverse: false, 0f), _shapeMeshes.Count);
            _shapesShown = Enumerable.Repeat((0f, true), _shapes.Count).ToArray();
        }
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        bool running = RunsThroughGate || dt > 0f && Mathf.Abs(HeroStage.WalkDistancePixels) / dt > 90f;
        float away = 9.565715f;
        float up = 1.3061224f;
        float size = 0.40816328f;
        var turn = Quaternion.LookRotation(new Vector3(0f, -0.19201228f, 0.9813961f),
            new Vector3(0f, 0.9813961f, 0.19201228f));
        for (int i = 0; i < _shapes.Count; i++)
        {
            var tuple3 = _shapes[i];
            float x = tuple3.X;
            int shape = tuple3.Shape;
            bool mirrored = tuple3.Mirrored;
            bool inView = PassingShapes.InView(x, view);
            _shapesShown[i] = PassingShapes.Next(_shapesShown[i].Strength, _shapesShown[i].Barred, inView, running, dt);
            if (inView && !(_shapesShown[i].Strength <= 0f))
            {
                var part = _shapeMeshes[shape];
                Graphics.DrawMesh(matrix: space
                    * Matrix4x4.TRS(new Vector3(x, 4.5f - 0.19201228f * away + 0.9813961f * up,
                    -23f + 0.9813961f * away + 0.19201228f * up), turn,
                    new Vector3(mirrored ? -size : size, size, size)) * part.Local, mesh: part.Mesh,
                    material: part.Paint, layer: Layer, camera: PartyCamera, submeshIndex: 0,
                    properties: Strength(Color.white, _shapesShown[i].Strength), castShadows: ShadowCastingMode.Off,
                    receiveShadows: false, probeAnchor: null, lightProbeUsage: LightProbeUsage.Off,
                    lightProbeProxyVolume: null);
            }
        }
    }

    private void ReleaseRun()
    {
        if (_puffMesh != null) UnityEngine.Object.Destroy(_puffMesh);
        if (_puffPaint != null) UnityEngine.Object.Destroy(_puffPaint);
        _puffMesh = null;
        _puffPaint = null;
    }
}
