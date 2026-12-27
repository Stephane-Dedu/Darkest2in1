using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Rendering;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace DarkestDungeon3.Dd2;

internal sealed class EstateStage : MonoBehaviour
{
    private const int Layer = 31, MaxPages = 16, MaxParts = 700, Veils = 2501;
    private const float NearPlane = 5f, Sparks = .45f;
    private const long MaxBytes = 314572800L;
    private static readonly Vector3 Origin = new(30000f, 26000f, 0f);
    private readonly HamletSceneLease _lease = new();
    private readonly NativeCameraTarget _nativeTarget = new();
    private readonly EstateCamera _eye = new();
    private readonly List<UnityEngine.Object> _owned = new();
    private readonly Dictionary<string, Texture2D> _textures = new(StringComparer.Ordinal);
    private readonly Queue<(string Path, Task<PaintedPicture> Read)> _reading = new();
    private readonly Dictionary<string, Region> _regions = new(StringComparer.Ordinal);
    private readonly List<LivePart> _live = new();
    private readonly List<(Transform Place, PaintedTown.Turn Turn)> _turning = new();
    private readonly List<Crow> _crows = new();
    private AsyncOperationHandle<Shader> _surfaceAsset;
    private Task<Pack> _packTask;
    private Pack _pack;
    private PaintedEstate _estate;
    private Transform _root;
    private Camera _camera;
    private RenderTexture _texture;
    private MaterialPropertyBlock _tint;
    private bool _built, _rendered, _refused, _resting, _sceneFog;
    private bool? _there;
    private int _nextPage, _nextPart, _nextVeil;
    private long _bytes;
    private float _started, _waited;
    private double _clock;
    private string _hover;
    private Vector2 _tilt, _wantedTilt;
    private (Vector2 Point, Vector3 Eye, string Location) _picked;
    private int _shownFrame = -10;

    private sealed class LivePart
    {
        public Transform Place;
        public MeshRenderer Renderer;
        public Color Colour;
        public PaintedScenery.Part Kind;
        public int Index;
        public PaintedFire Fire;
    }

    public static EstateStage Instance { get; private set; }

    private sealed class Pack
    {
        public GltfModel Model;
        public List<string> Pages;
        public readonly TownPicker Picker = new();
    }

    private sealed class Region
    {
        public readonly List<MeshRenderer> Renderers = new();
        public float Light = 1f;
    }

    internal bool Available
    {
        get
        {
            if (_refused || Plugin.PaintedScenery?.Value != true || !SystemInfo.SupportsTextureFormat(TextureFormat.BC7))
                return false;
            try { return _there ??= PackFiles.Exists(Path.Combine(ExpeditionViewStage.PaintedRoot, "estate", "estate.json")); }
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
        _waited = 0f;
        _root = new GameObject("DD3 painted estate").transform;
        UnityEngine.Object.DontDestroyOnLoad(_root.gameObject);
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
        HamletStage.UsePaintRenderer(cameraObject);
        _surfaceAsset = NativeAssets.Load<Shader>("Packages/com.unity.render-pipelines.universal/Shaders/Unlit.shader");
        string packs = ExpeditionViewStage.PaintedRoot;
        var estate = (_estate = PaintedEstate.Load(packs)
            ?? throw new FileNotFoundException("The painted estate has no manifest"));
        _camera.fieldOfView = estate.FieldOfView;
        _camera.nearClipPlane = NearPlane;
        _camera.farClipPlane = estate.Far;
        _eye.Fly(null);
        _packTask = Task.Run(() => Read(packs, estate));
    }

    private static Pack Read(string packs, PaintedEstate estate)
    {
        string folder = Path.Combine(packs, "estate");
        var pack = new Pack { Model = GltfModel.Load(Path.Combine(folder, "estate.gltf")) };
        var model = pack.Model;
        if (model.Joints.Length != 0 || model.Animations.Count > 0 || model.Primitives.Count == 0
            || model.Primitives.Count > MaxParts || model.Nodes.Any(n => n.Parent >= 0)
            || ((IEnumerable<GltfModel.Primitive>)model.Primitives)
            .Sum((Func<GltfModel.Primitive, long>)(p => p.VertexCount)) > 1500000)
            throw new InvalidDataException("The painted estate exceeds its mesh budget");
        pack.Pages = model.Materials.Select(m => m.BaseColor).Where(p => p != null).Distinct(StringComparer.Ordinal)
            .ToList();
        if (pack.Pages.Count > 16 || pack.Pages.Any(p => 
        {
            long num = PackFiles.Length(p);
            return num < 0 || num > 33554432;
        }))
            throw new InvalidDataException("A page of the painted estate is missing or over budget");
        foreach (var part in model.Primitives)
        {
            if (part.VertexCount == 0 || part.Triangles.Length == 0 || part.Uv == null || part.Material < 0
                || part.Material >= model.Materials.Count)
                throw new InvalidDataException("A part of the painted estate has no surface or no paint");
            string location = LocationOf(model.Materials[part.Material].Name);
            if (location != null && estate.Places.ContainsKey(location))
                pack.Picker.Add(location, part.Positions, part.Triangles);
        }
        return pack;
    }

    private static string LocationOf(string material)
    {
        string owner = PaintedTown.Owner(material);
        int dash = owner?.IndexOf('-') ?? (-1);
        if (dash <= 0) return owner;
        return owner.Substring(0, dash);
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
                bool num = Advance();
                if (_nextPart > 0)
                {
                    _nativeTarget.Match(_camera, _texture, Mathf.Clamp(Plugin.SceneryDetail?.Value ?? 2f, 1f, 3f), 16, 9);
                    PlaceCamera();
                    _camera.enabled = true;
                }
                if (!num) return;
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
            if (!rest)
            {
                if (_nativeTarget.Match(_camera, _texture, Mathf.Clamp(Plugin.SceneryDetail?.Value ?? 2f, 1f, 3f), 16, 9))
                    _rendered = false;
                float elapsed = HamletStage.MotionEnabled ? Time.unscaledDeltaTime : 0f;
                Animate(elapsed);
                if (HamletStage.MotionEnabled) _eye.Step(Time.unscaledDeltaTime);
                else _eye.Settle();
                PlaceCamera();
                Light();
            }
        }
        catch (Exception ex) { Refuse(ex.Message); Clear(); }
    }

    private static Vector3 At(HamletLayout.Point p) => new Vector3(p.X, p.Y, p.Z);

    private void PlaceCamera()
    {
        Vector3 eye = At(_eye.View.Eye), look = At(_eye.View.Look);
        if (HamletStage.MotionEnabled)
        {
            float now = (float)(_clock % 7200.0), reach = (look - eye).magnitude;
            _tilt = Vector2.Lerp(_tilt, _wantedTilt, 1f - Mathf.Exp(-2.5f * Time.unscaledDeltaTime));
            eye += reach * new Vector3(.012f * _tilt.x + .0025f * Mathf.Sin(now * 0.23f), .006f * _tilt.y + .001f * Mathf.Sin(now * 0.31f + 1.3f), 0f);
        }
        _camera.transform.localPosition = eye;
        _camera.transform.LookAt(Origin + look);
        float high = _camera.nearClipPlane * Mathf.Tan(_camera.fieldOfView * Mathf.Deg2Rad / 2f), wide = high * 16f / 9f;
        float aside = wide * (Middle / 960f - 1f);
        _camera.projectionMatrix = Matrix4x4.Frustum(-wide - aside, wide - aside, -high, high, _camera.nearClipPlane, _camera.farClipPlane);
    }

    private bool Advance()
    {
        if ((_waited += Mathf.Min(Time.unscaledDeltaTime, 0.5f)) > 90f)
            throw new TimeoutException("it did not finish loading");
        if (_pack == null)
        {
            if (!_packTask.IsCompleted) return false;
            _pack = _packTask.GetAwaiter().GetResult();
            _packTask = null;
        }
        while (_reading.Count < 2 && _nextPage < _pack.Pages.Count)
        {
            string path = _pack.Pages[_nextPage++];
            _reading.Enqueue((path, Task.Run(() => ReadPage(path))));
        }
        if (_reading.Count > 0)
        {
            if (_reading.Peek().Read.IsCompleted) Upload(_reading.Dequeue());
            return false;
        }
        if (!_surfaceAsset.IsDone) return false;
        var surface = _surfaceAsset.Status == AsyncOperationStatus.Succeeded ? _surfaceAsset.Result : null;
        var veil = Shader.Find("Sprites/Default");
        if (surface == null || !surface.isSupported || veil == null || !veil.isSupported)
            throw new InvalidOperationException("DD2's paint shaders are unavailable");
        float until = Time.realtimeSinceStartup + 0.006f;
        while (_nextPart < _pack.Model.Primitives.Count)
        {
            BuildPart(_pack.Model.Primitives[_nextPart++], surface, veil);
            if (Time.realtimeSinceStartup > until) return false;
        }
        string missing = _estate.Places.Keys.FirstOrDefault(l => !_regions.ContainsKey(l));
        if (missing != null) throw new InvalidDataException("no picture of " + missing);
        _crows.AddRange(Crow.Fly(_estate.Birds, _root, Layer, 2982, veil, _owned));
        foreach (var ember in _estate.Embers) AddSparks(ember, veil);
        Animate(0f);
        Plugin.Log.LogInfo($"[estate] painted valley: {_pack.Model.Primitives.Count} parts, {_pack.Model.TriangleCount} triangles, {_textures.Count} pages, "
            + $"{_live.Count} live parts, {_crows.Count} crows in {Time.unscaledTime - _started:0.0} s");
        _pack.Model = null;
        return true;
    }

    private static PaintedPicture ReadPage(string path)
    {
        using var stream = new BufferedStream(PackFiles.OpenRead(path), 1048576);
        return PaintedPicture.Read(stream, ExpeditionViewStage.Lend);
    }

    private void Upload((string Path, Task<PaintedPicture> Read) page)
    {
        var picture = page.Read.GetAwaiter().GetResult();
        if ((_bytes += picture.Blocks.Length) > 314572800)
            throw new InvalidDataException("the pages exceed their budget");
        var texture = new Texture2D(picture.Width, picture.Height, TextureFormat.BC7, picture.Mips,
            linear: false) { name = "Estate " + Path.GetFileName(page.Path), wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear, anisoLevel = 8 };
        _owned.Add(texture);
        texture.LoadRawTextureData(picture.Blocks);
        texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        _textures.Add(page.Path, texture);
        ExpeditionViewStage.TakeBack(picture.Blocks);
    }

    private void BuildPart(GltfModel.Primitive part, Shader surface, Shader veil)
    {
        var info = _pack.Model.Materials[part.Material];
        var paint = new Material(info.Blend ? veil : surface) { name = info.Name };
        _owned.Add(paint);
        var c = info.BaseColorFactor;
        var colour = new Color(c[0], c[1], c[2], c[3]);
        paint.SetColor(info.Blend ? "_Color" : "_BaseColor", colour);
        if (info.BaseColor != null) paint.SetTexture(info.Blend ? "_MainTex" : "_BaseMap", _textures[info.BaseColor]);
        if (info.Mask)
        {
            paint.SetFloat("_AlphaClip", 1f);
            paint.SetFloat("_Cutoff", info.Cutoff);
            paint.SetFloat("_Cull", 0f);
            paint.EnableKeyword("_ALPHATEST_ON");
            paint.renderQueue = 2450;
        }
        else if (info.Blend) paint.renderQueue = Veils + Math.Min(_nextVeil++, 480);
        string owner = PaintedTown.Owner(info.Name);
        var turn = owner == null ? null : _estate.Turns.FirstOrDefault(t => t.Part == owner);
        var origin = turn == null ? Vector3.zero : At(turn.At);
        var points = new Vector3[part.VertexCount];
        var uv = new Vector2[part.VertexCount];
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = new Vector3(part.Positions[i * 3], part.Positions[i * 3 + 1], part.Positions[i * 3 + 2]) - origin;
            uv[i] = new Vector2(part.Uv[i * 2], part.Uv[i * 2 + 1]);
        }
        var mesh = new Mesh { name = info.Name, indexFormat = points.Length > 65535 ? IndexFormat.UInt32
            : IndexFormat.UInt16 };
        _owned.Add(mesh);
        mesh.vertices = points;
        mesh.uv = uv;
        if (info.Blend)
        {
            mesh.colors32 = uv.Select(p => new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, info.BaseColor == null
                ? ((byte)(255f * Mathf.Clamp01(p.x))) : byte.MaxValue)).ToArray();
        }
        mesh.triangles = part.Triangles;
        mesh.RecalculateBounds();
        var kind = PaintedScenery.Read(info.Name);
        if (kind.Kind != PaintedScenery.Kind.Fire) mesh.UploadMeshData(markNoLongerReadable: true);
        var place = new GameObject(info.Name) { layer = Layer };
        place.transform.SetParent(_root, worldPositionStays: false);
        place.transform.localPosition = origin;
        place.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = place.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = paint;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        if (turn != null) _turning.Add((place.transform, turn));
        PaintedFire fire = null;
        if (kind.Kind == PaintedScenery.Kind.Fire) (fire = place.AddComponent<PaintedFire>()).Light(mesh, uv, kind);
        if (kind.Kind != PaintedScenery.Kind.Still)
        {
            _live.Add(new LivePart { Place = place.transform, Renderer = renderer, Colour = colour, Kind = kind,
                Index = _live.Count, Fire = fire });
        }
        string location = LocationOf(info.Name);
        if (location != null && _estate.Places.ContainsKey(location))
        {
            if (!_regions.TryGetValue(location, out var region)) _regions.Add(location, region = new Region());
            region.Renderers.Add(renderer);
        }
    }

    private void AddSparks(PaintedEstate.Ember ember, Shader veil)
    {
        var dot = new Texture2D(16, 16, TextureFormat.RGBA32, mipChain: false) { name = "Estate spark",
            wrapMode = TextureWrapMode.Clamp };
        _owned.Add(dot);
        dot.SetPixels32(Enumerable.Range(0, 256).Select(i => 
        {
            float num = ((float)(i % 16) + 0.5f) / 16f * 2f - 1f;
            float num2 = ((float)(i / 16) + 0.5f) / 16f * 2f - 1f;
            float num3 = Mathf.Clamp01(1f - Mathf.Sqrt(num * num + num2 * num2));
            return new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(255f * Mathf.Clamp01(num3 * 1.8f)));
        }).ToArray());
        dot.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        var glow = new Material(veil) { name = "Estate sparks", mainTexture = dot, renderQueue = 2983 };
        _owned.Add(glow);
        var obj = new GameObject("Estate sparks");
        obj.layer = Layer;
        obj.transform.SetParent(_root, worldPositionStays: false);
        obj.transform.localPosition = At(ember.At);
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
        component.sharedMaterial = glow;
        component.renderMode = ParticleSystemRenderMode.Billboard;
        component.shadowCastingMode = ShadowCastingMode.Off;
        component.receiveShadows = false;
        if (HamletStage.MotionEnabled) sparks.Play();
    }

    private void Animate(float elapsed)
    {
        _clock += elapsed;
        float now = (float)(_clock % 7200.0);
        if (_tint == null) _tint = new MaterialPropertyBlock();
        foreach (var part in _live)
        {
            float strength;
            switch (part.Kind.Kind)
            {
                case PaintedScenery.Kind.Fire: part.Fire.Show(now); continue;
                case PaintedScenery.Kind.Glow:
                    strength = PaintedScenery.Glow(now, part.Index, part.Colour.b > part.Colour.r);
                    break;
                case PaintedScenery.Kind.Mist:
                    var(x, num) = PaintedScenery.Drift(now, part.Index);
                    part.Place.localPosition = new Vector3(x * 4f, 0f, 0f);
                    strength = num;
                    break;
                case PaintedScenery.Kind.Shaft: strength = PaintedScenery.Shaft(now, part.Index); break;
                default: continue;
            }
            var colour = part.Colour;
            colour.a *= strength;
            _tint.SetColor("_Color", colour);
            part.Renderer.SetPropertyBlock(_tint);
        }
        foreach (var item in _turning)
        {
            var place = item.Place;
            var turn = item.Turn;
            place.localRotation = Quaternion.AngleAxis(turn.Degrees(_clock), At(turn.Axis));
        }
        foreach (var crow in _crows) crow.Move(_clock);
    }

    private void Light()
    {
        foreach (var pair in _regions)
        {
            var region = pair.Value;
            // What is pointed at or stood before is lit; the rest of the valley steps back a little and stays clear.
            bool chosen = pair.Key == _hover || pair.Key == _eye.Location;
            float wanted = chosen ? 1.3f : _hover == null && _eye.Location == null ? 1f : _eye.Location == null ? .86f : .72f;
            float light = Mathf.MoveTowards(region.Light, wanted, Time.unscaledDeltaTime * 2.2f);
            if (light == region.Light) continue;
            region.Light = light;
            _tint.Clear();
            _tint.SetColor("_BaseColor", new Color(light, light, light, 1f));
            foreach (var renderer in region.Renderers) renderer.SetPropertyBlock(_tint);
        }
    }

    internal string Pick(Vector2 point)
    {
        if (!Ready || _pack == null) return null;
        var eye = _camera.transform.localPosition;
        if (point == _picked.Point && (eye - _picked.Eye).sqrMagnitude < 0.04f) return _picked.Location;
        var ray = _camera.ViewportPointToRay(new Vector3(point.x / 1920f, 1f - point.y / 1080f, 0f));
        var from = ray.origin - Origin;
        string found = _pack.Picker.Pick(new HamletLayout.Point(from.x, from.y, from.z),
            new HamletLayout.Point(ray.direction.x, ray.direction.y, ray.direction.z));
        if (found == null)
        {
            float nearest = 1f;
            foreach (var place in _estate.Places.Values)
            {
                var tuple = PaintedEstate.Project(_eye.View, _estate.FieldOfView, place.Hub);
                float x = tuple.X + Middle - 960f;
                float y = tuple.Y;
                float scale = tuple.Scale;
                float num = (point.x - x) / (place.Reach * scale);
                float dy = (point.y - y) / (place.Reach * scale * 0.38f);
                float distance = num * num + dy * dy;
                if (distance < nearest)
                {
                    nearest = distance;
                    found = place.Location;
                }
            }
        }
        _picked = (Point: point, Eye: eye, Location: found);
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
        if (!(camera != _camera))
        {
            _sceneFog = RenderSettings.fog;
            RenderSettings.fog = false;
        }
    }

    private void AfterCamera(ScriptableRenderContext context, Camera camera)
    {
        if (!(camera != _camera))
        {
            RenderSettings.fog = _sceneFog;
            _rendered = true;
        }
    }

    private void Refuse(string why)
    {
        _refused = true;
        Plugin.Log.LogWarning("[estate] painted valley: " + why + "; using the earlier quest map");
    }

    private void Clear()
    {
        if (_camera != null) _camera.enabled = false;
        _packTask?.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
        foreach (var item in _reading)
        {
            item.Read.ContinueWith(t => 
            {
                if (t.Exception == null) ExpeditionViewStage.TakeBack(t.Result.Blocks);
            }, TaskScheduler.Default);
        }
        if (_root != null)
        {
            _root.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(_root.gameObject);
        }
        if (_texture != null)
        {
            _texture.Release();
            UnityEngine.Object.Destroy(_texture);
        }
        foreach (var thing in _owned) if (thing != null) UnityEngine.Object.Destroy(thing);
        if (_surfaceAsset.IsValid()) Addressables.Release(_surfaceAsset);
        _surfaceAsset = default;
        _owned.Clear();
        _reading.Clear();
        _textures.Clear();
        _regions.Clear();
        _live.Clear();
        _turning.Clear();
        _crows.Clear();
        _packTask = null;
        _pack = null;
        _estate = null;
        _root = null;
        _camera = null;
        _texture = null;
        _built = (_rendered = (_resting = false));
        _there = null;
        _nextPage = (_nextPart = (_nextVeil = 0));
        _bytes = 0L;
        _hover = null;
        _tilt = _wantedTilt = default;
        _picked = default;
        _eye.Reset();
        _lease.Reset();
    }
}
