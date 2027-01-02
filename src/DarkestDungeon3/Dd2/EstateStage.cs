using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

/// <summary>The valley of the quest map: its camera, its light on the region pointed at, its embers. The place itself is a <see cref="PaintedScene"/>.</summary>
internal sealed class EstateStage : MonoBehaviour
{
    private const float NearPlane = 5f, Sparks = .45f;
    private static readonly Vector3 Origin = new(30000f, 26000f, 0f);
    private readonly HamletSceneLease _lease = new();
    private readonly NativeCameraTarget _nativeTarget = new();
    private readonly EstateCamera _eye = new();
    private readonly PaintedScene _scene = new("painted estate", "Estate", mostPages: 16, mostBytes: 314572800L, mostCorners: 1500000, drift: 4f);
    private readonly Dictionary<string, float> _light = new(StringComparer.Ordinal);
    private PaintedEstate _estate;
    private Transform _root;
    private Camera _camera;
    private RenderTexture _texture;
    private Texture2D _dot;
    private Material _glow;
    private MaterialPropertyBlock _tint;
    private bool _built, _rendered, _refused, _resting, _sceneFog;
    private bool? _there;
    private float _started;
    private string _hover;
    private Vector2 _tilt, _wantedTilt;
    private (Vector2 Point, Vector3 Eye, string Location) _picked;
    private int _shownFrame = -10;

    public static EstateStage Instance { get; private set; }

    internal bool Available
    {
        get
        {
            if (_refused || Plugin.PaintedScenery?.Value != true || !SystemInfo.SupportsTextureFormat(TextureFormat.BC7))
                return false;
            try { return _there ??= PackFiles.Exists(Path.Combine(PaintedPacks.Root, PaintedEstate.Folder, PaintedEstate.Manifest)); }
            catch (Exception ex) { Refuse(ex.Message); return false; }
        }
    }

    internal bool Ready => _built && _rendered;

    internal string ShownPlace =>
        !Ready || Time.frameCount - _shownFrame > 2 ? null : "estate" + (Location == null ? "" : ("-" + Location));

    internal Texture Texture => _texture;
    internal PaintedEstate Estate => _estate;
    internal string Location => _eye.Location;

    private void Awake()
    {
        Instance = this;
        RenderPipelineManager.beginCameraRendering += BeforeCamera;
        RenderPipelineManager.endCameraRendering += AfterCamera;
    }

    private void OnDestroy()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;
        RenderPipelineManager.endCameraRendering -= AfterCamera;
        Clear();
        if (Instance == this) Instance = null;
    }

    internal void Request() => Ask(visible: true);
    internal void Prewarm() => Ask(visible: false);

    internal void KeepWarm()
    {
        if (_root != null) Ask(visible: false);
    }

    private void Ask(bool visible)
    {
        if (!Available) return;
        if (visible || Time.frameCount - _shownFrame > 2) _lease.Request(Time.frameCount, visible);
        if (visible) _shownFrame = Time.frameCount;
        if (_root != null) return;
        try { Begin(); }
        catch (Exception ex) { Refuse(ex.Message); }
    }

    /// <summary>Flies to a region, or back over the whole valley.</summary>
    internal void Fly(string location)
    {
        _eye.Fly(location);
        if (!HamletStage.MotionEnabled) _eye.Settle();
    }

    /// <summary>The map has just been opened: at a region the eye is there already, to the whole valley it comes down.</summary>
    internal void Open(string location)
    {
        _eye.Enter();
        if (location == null && HamletStage.MotionEnabled) return;
        _eye.Fly(location);
        _eye.Settle();
    }

    /// <summary>How close the eye is to a region, from 0 to 1.</summary>
    internal float Near(string location) => _eye.Near(location);

    /// <summary>Where on the page the middle of the view lies: what covers the page's sides moves it.</summary>
    internal float Middle { get; set; } = 960f;

    /// <summary>The eye gives way a little to the side the cursor is on, so that near and far things part.</summary>
    internal void Follow(Vector2 cursor) =>
        _wantedTilt = new Vector2(Mathf.Clamp(cursor.x / 960f - 1f, -1f, 1f), Mathf.Clamp(1f - cursor.y / 540f, -1f, 1f));

    internal void Hover(string location) => _hover = location;

    private void Begin()
    {
        _started = Time.unscaledTime;
        _root = new GameObject("DD3 painted estate").transform;
        DontDestroyOnLoad(_root.gameObject);
        _root.position = Origin;
        _texture = new RenderTexture(Screen.width, Screen.height, 24) { name = "DD3 painted estate",
            graphicsFormat = _nativeTarget.Format(_nativeTarget.View(_camera)) };
        _texture.Create();
        var cameraObject = new GameObject("DD3 estate camera");
        cameraObject.transform.SetParent(_root, worldPositionStays: false);
        _camera = cameraObject.AddComponent<Camera>();
        _camera.clearFlags = CameraClearFlags.Color;
        _camera.backgroundColor = new Color(0.03f, 0.03f, 0.05f);
        _camera.aspect = 1.7777778f;
        _camera.cullingMask = int.MinValue;
        _camera.targetTexture = _texture;
        var native = _nativeTarget.View(_camera);
        _camera.allowHDR = native != null && native.allowHDR;
        _camera.allowMSAA = false;
        _camera.depth = -21f;
        _camera.enabled = false;
        PaintRenderer.Use(cameraObject);
        string packs = PaintedPacks.Root;
        var estate = _estate = PaintedEstate.Load(packs) ?? throw new FileNotFoundException("The painted estate has no manifest");
        _camera.fieldOfView = estate.FieldOfView;
        _camera.nearClipPlane = NearPlane;
        _camera.farClipPlane = estate.Far;
        _eye.Fly(null);
        _scene.Begin(_root, () => (estate, GltfModel.Load(Path.Combine(packs, PaintedEstate.Folder, PaintedEstate.Scene))));
    }

    private void Update()
    {
        if (_root == null) return;
        var activity = _lease.Activity(Time.frameCount);
        if (activity == HamletSceneActivity.Release || !Available)
        {
            Clear();
            return;
        }
        try
        {
            if (!_built)
            {
                bool whole = _scene.Advance();
                if (_scene.Rises)
                {
                    MatchNativeTarget();
                    PlaceCamera();
                    _camera.enabled = true;
                }
                if (!whole) return;
                Finish();
                _built = true;
                _rendered = false;
            }
            bool rest = activity == HamletSceneActivity.Park && _rendered;
            if (rest != _resting)
            {
                _resting = rest;
                foreach (Transform child in _root) if (child != _camera.transform) child.gameObject.SetActive(!rest);
            }
            _camera.enabled = !rest;
            if (rest) return;
            if (MatchNativeTarget()) _rendered = false;
            _scene.Animate(HamletStage.MotionEnabled ? Time.unscaledDeltaTime : 0f);
            if (HamletStage.MotionEnabled) _eye.Step(Time.unscaledDeltaTime);
            else _eye.Settle();
            PlaceCamera();
            Light();
        }
        catch (Exception ex) { Refuse(ex.Message); Clear(); }
    }

    private bool MatchNativeTarget() => _nativeTarget.Match(_camera, _texture, PaintedPacks.Detail, 16, 9);

    private void Finish()
    {
        string missing = _estate.Places.Keys.FirstOrDefault(l => !_scene.Places.ContainsKey(l));
        if (missing != null) throw new InvalidDataException("no picture of " + missing);
        foreach (var location in _scene.Places.Keys) _light[location] = 1f;
        foreach (var ember in _estate.Embers) AddSparks(ember);
        _scene.Animate(0f);
        Plugin.Log.LogInfo($"[estate] painted valley: {_scene.Told}, {_scene.Crows} crows in {Time.unscaledTime - _started:0.0} s");
    }

    private void PlaceCamera()
    {
        Vector3 eye = PaintedScene.At(_eye.View.Eye), look = PaintedScene.At(_eye.View.Look);
        if (HamletStage.MotionEnabled)
        {
            float now = (float)(_scene.Clock % 7200.0), reach = (look - eye).magnitude;
            _tilt = Vector2.Lerp(_tilt, _wantedTilt, 1f - Mathf.Exp(-2.5f * Time.unscaledDeltaTime));
            eye += reach * new Vector3(.012f * _tilt.x + .0025f * Mathf.Sin(now * 0.23f), .006f * _tilt.y + .001f * Mathf.Sin(now * 0.31f + 1.3f), 0f);
        }
        _camera.transform.localPosition = eye;
        _camera.transform.LookAt(Origin + look);
        float high = _camera.nearClipPlane * Mathf.Tan(_camera.fieldOfView * Mathf.Deg2Rad / 2f), wide = high * 16f / 9f;
        float aside = wide * (Middle / 960f - 1f);
        _camera.projectionMatrix = Matrix4x4.Frustum(-wide - aside, wide - aside, -high, high, _camera.nearClipPlane, _camera.farClipPlane);
    }

    private void AddSparks(PaintedEstate.Ember ember)
    {
        var obj = new GameObject("Estate sparks");
        obj.layer = PaintedScene.Layer;
        obj.transform.SetParent(_root, worldPositionStays: false);
        obj.transform.localPosition = PaintedScene.At(ember.At);
        var sparks = obj.AddComponent<ParticleSystem>();
        sparks.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = sparks.main;
        main.playOnAwake = HamletStage.MotionEnabled;
        main.loop = true;
        main.prewarm = true;
        main.duration = 8f;
        int count = Mathf.CeilToInt(ember.Count * Sparks);
        main.maxParticles = count;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.useUnscaledTime = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(ember.Height * 0.1f, ember.Height * 0.19f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.95f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.62f, 0.2f, 0.95f),
            new Color(1f, 0.3f, 0.07f, 0.85f));
        var emission = sparks.emission;
        emission.rateOverTime = count / 6f;
        var shape = sparks.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(ember.Width, 18f, 1f);
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var wind = sparks.velocityOverLifetime;
        wind.enabled = true;
        wind.space = ParticleSystemSimulationSpace.Local;
        wind.x = new ParticleSystem.MinMaxCurve(-3.4f, -0.6f);
        wind.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        wind.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var drift = sparks.noise;
        drift.enabled = true;
        drift.strength = 1.6f;
        drift.frequency = 0.12f;
        drift.scrollSpeed = 0.3f;
        var fade = sparks.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f),
            new GradientColorKey(new Color(1f, 0.55f, 0.4f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.8f, 0.55f),
            new GradientAlphaKey(0f, 1f) });
        fade.color = new ParticleSystem.MinMaxGradient(gradient);
        var component = sparks.GetComponent<ParticleSystemRenderer>();
        component.sharedMaterial = _glow != null ? _glow : _glow = Glow();
        component.renderMode = ParticleSystemRenderMode.Billboard;
        component.shadowCastingMode = ShadowCastingMode.Off;
        component.receiveShadows = false;
        if (HamletStage.MotionEnabled) sparks.Play();
    }

    /// <summary>A soft round point of light, for every ember of the valley.</summary>
    private Material Glow()
    {
        const int size = 16;
        _dot = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false) { name = "Estate spark", wrapMode = TextureWrapMode.Clamp };
        var points = new Color32[size * size];
        for (int i = 0; i < points.Length; i++)
        {
            float x = (i % size + .5f) / size * 2f - 1f, y = (i / size + .5f) / size * 2f - 1f;
            float near = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y));
            points[i] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(255f * Mathf.Clamp01(near * 1.8f)));
        }
        _dot.SetPixels32(points);
        _dot.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        return new Material(Shader.Find("Sprites/Default")) { name = "Estate sparks", mainTexture = _dot, renderQueue = 2983 };
    }

    /// <summary>What is pointed at or stood before is lit; the rest of the valley steps back a little and stays clear.</summary>
    private void Light()
    {
        _tint ??= new MaterialPropertyBlock();
        // The Hamlet has no ground of its own here: for it nothing steps back.
        string hover = Painted(_hover), there = Painted(_eye.Location);
        string Painted(string location) => location != null && _scene.Places.ContainsKey(location) ? location : null;
        foreach (var place in _scene.Places)
        {
            string location = place.Key;
            bool chosen = location == hover || location == there;
            float wanted = chosen ? 1.3f : hover == null && there == null ? 1f : there == null ? .86f : .72f;
            float light = Mathf.MoveTowards(_light[location], wanted, Time.unscaledDeltaTime * 2.2f);
            if (light == _light[location]) continue;
            _light[location] = light;
            _tint.SetColor("_BaseColor", new Color(light, light, light, 1f));
            foreach (var part in place.Value) part.SetPropertyBlock(_tint);
        }
    }

    internal string Pick(Vector2 point)
    {
        if (!Ready) return null;
        var eye = _camera.transform.localPosition;
        if (point == _picked.Point && (eye - _picked.Eye).sqrMagnitude < 0.04f) return _picked.Location;
        _picked = (Point: point, Eye: eye, Location: _scene.At(_camera, point.x, point.y) ?? Around(point));
        return _picked.Location;
    }

    /// <summary>The region on whose ground this point lies, where nothing of a region stands under it.</summary>
    private string Around(Vector2 point)
    {
        string found = null;
        float nearest = 1f;
        foreach (var place in _estate.Places.Values)
        {
            var (x, y, scale) = PaintedEstate.Project(_eye.View, _estate.FieldOfView, place.Hub);
            float across = (point.x - (x + Middle - 960f)) / (place.Reach * scale), down = (point.y - y) / (place.Reach * scale * 0.38f);
            float distance = across * across + down * down;
            if (distance >= nearest) continue;
            nearest = distance;
            found = place.Location;
        }
        return found;
    }

    /// <summary>Where on the page a region's name hangs over it.</summary>
    internal Vector2 Sign(string location)
    {
        var (x, y, _) = PaintedEstate.Project(_eye.View, _estate.FieldOfView, EstateViews.Sign(location));
        return new Vector2(x + Middle - 960f, y);
    }

    private void BeforeCamera(ScriptableRenderContext context, Camera camera)
    {
        if (camera != _camera) return;
        _sceneFog = RenderSettings.fog;
        RenderSettings.fog = false;
    }

    private void AfterCamera(ScriptableRenderContext context, Camera camera)
    {
        if (camera != _camera) return;
        RenderSettings.fog = _sceneFog;
        _rendered = true;
    }

    private void Refuse(string why)
    {
        _refused = true;
        Plugin.Log.LogWarning("[estate] painted valley: " + why + "; using the earlier quest map");
    }

    private void Clear()
    {
        if (_camera != null) _camera.enabled = false;
        if (_root != null)
        {
            _root.gameObject.SetActive(false);
            Destroy(_root.gameObject);
        }
        if (_texture != null)
        {
            _texture.Release();
            Destroy(_texture);
        }
        if (_glow != null) Destroy(_glow);
        if (_dot != null) Destroy(_dot);
        _scene.Clear();
        _light.Clear();
        (_estate, _root, _camera, _texture, _glow, _dot) = (null, null, null, null, null, null);
        _built = _rendered = _resting = false;
        _there = null;
        _hover = null;
        _tilt = _wantedTilt = default;
        _picked = default;
        _eye.Reset();
        _lease.Reset();
    }
}
