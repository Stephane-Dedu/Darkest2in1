using System;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

/// <summary>The dust of a place: two small clouds at every step of a hero who runs, and a great one where a heap of rubble comes down. They swell,
/// rise and thin out (<see cref="FootDust"/>).</summary>
internal sealed class DustClouds
{
    private struct Cloud
    {
        public float X, Z, Born, Force, Size, Way, Side;
    }

    private readonly Cloud[] _clouds = new Cloud[48];
    private int _next, _steps;
    private string _in;
    private Mesh _square;
    private Material _paint;
    private MaterialPropertyBlock _tint;

    /// <summary>Nobody sees the heroes' feet here: the steps they take meanwhile raise nothing afterwards.</summary>
    internal void Skip() => _steps = HeroStage.FootfallCount;

    /// <param name="party">Where the party stands along the place.</param>
    internal void Draw(ExpeditionViewPack.Scene scene, string region, float party, Matrix4x4 space, Camera cam)
    {
        float now = Time.unscaledTime;
        if (_in != scene.File)
        {
            _in = scene.File;
            Array.Clear(_clouds, 0, _clouds.Length);
        }
        Raise(scene, party, now);
        if (!ExpeditionMapEffects.TryGet("mist", out _, out var picture)) return;
        if (_square == null) Make();
        _paint.mainTexture = picture;
        var colour = Colour(region);
        foreach (var cloud in _clouds)
        {
            var (width, height, rise, back, strength) = FootDust.At(now - cloud.Born, cloud.Force);
            if (strength <= 0f) continue;
            var pose = space * Matrix4x4.TRS(new Vector3(cloud.X - cloud.Way * back, rise, cloud.Z), Quaternion.identity,
                new Vector3(width * cloud.Size * cloud.Side, height * cloud.Size, 1f));
            _tint.SetColor("_Color", new Color(colour.r, colour.g, colour.b, colour.a * strength));
            Graphics.DrawMesh(_square, pose, _paint, ExpeditionViewStage.Layer, cam, 0, _tint, ShadowCastingMode.Off, receiveShadows: false, null,
                LightProbeUsage.Off, null);
        }
    }

    /// <summary>What the steps since the last picture have raised.</summary>
    private void Raise(ExpeditionViewPack.Scene scene, float party, float now)
    {
        float unit = scene.Width / 1920f, way = Mathf.Sign(HeroStage.WalkDistancePixels);
        for (_steps = HeroStage.Recent(_steps); _steps < HeroStage.FootfallCount; _steps++)
        {
            var (px, force, _) = HeroStage.Footfall(_steps);
            if (force <= 0f) continue;
            float roll = Mathf.Repeat(_steps * .618f, 1f);
            var cloud = new Cloud { X = party + (px - scene.AnchorX) * unit, Z = -.35f - .25f * roll, Born = now, Force = force, Size = .8f + .4f * roll, Way = way, Side = roll < .5f ? 1 : -1 };
            Add(cloud);
            cloud.X -= way * .1f;
            cloud.Size *= .75f;
            cloud.Side = -cloud.Side;
            Add(cloud);
        }
    }

    /// <summary>A heap that stands at <paramref name="x"/> and reaches so far to both sides comes down in a cloud of dust.</summary>
    internal void Fall(float x, float left, float right)
    {
        const int Clouds = 11;
        for (int i = 0; i < Clouds; i++)
        {
            float roll = Mathf.Repeat(i * .618f, 1f);
            Add(new Cloud
            {
                X = x + Mathf.Lerp(left, right, (i + .5f) / Clouds), Z = -.7f * roll, Born = Time.unscaledTime,
                Force = .22f + .2f * roll, Size = 1.4f + 2.4f * roll, Side = roll < .5f ? 1 : -1,
            });
        }
    }

    private void Add(in Cloud cloud) => _clouds[_next++ % _clouds.Length] = cloud;

    private void Make()
    {
        _square = new Mesh
        {
            name = "DD3 dust",
            vertices = new[] { new Vector3(-.5f, 0f, 0f), new Vector3(.5f, 0f, 0f), new Vector3(-.5f, 1f, 0f), new Vector3(.5f, 1f, 0f) },
            uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
            colors32 = Enumerable.Repeat(new Color32(255, 255, 255, 255), 4).ToArray(),
            triangles = new[] { 0, 2, 1, 1, 2, 3 },
        };
        _paint = new Material(Shader.Find("Sprites/Default")) { name = "DD3 dust", renderQueue = 2995 };
        _tint = new MaterialPropertyBlock();
    }

    private static Color Colour(string region) => region switch
    {
        "dd2_city" => new Color(.78f, .6f, .54f, 1f),
        "dd2_farm" => new Color(.8f, .6f, .42f, 1f),
        "dd2_forest" => new Color(.5f, .64f, .66f, .9f),
        "darkestdungeon_1" or "darkestdungeon_2" => new Color(.62f, .46f, .5f, .9f),
        "darkestdungeon_3" => new Color(.6f, .36f, .42f, .8f),
        "darkestdungeon_4" => new Color(.6f, .44f, .54f, .8f),
        _ => new Color(.72f, .78f, .86f, .9f),
    };

    internal void Release()
    {
        if (_square != null) UnityEngine.Object.Destroy(_square);
        if (_paint != null) UnityEngine.Object.Destroy(_paint);
        _square = null;
        _paint = null;
    }
}
