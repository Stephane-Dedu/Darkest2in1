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

/// <summary>
/// A painted place that stands by itself and lives: the Hamlet, and the valley of the quest map. Its pack is read and its corners are laid
/// out beside the game; Unity's own thread hands the graphics card one page a frame, and then the parts for some milliseconds a frame.
/// </summary>
internal sealed class PaintedScene
{
    internal const int Layer = 31;
    private const int MostParts = 700, FirstVeil = 2501, MostVeils = 480, BirdsOverVeils = 2982, PagesAtOnce = 2;
    private const long LargestPage = 32L << 20;
    private const float Patience = 90f, Slice = .006f;
    private static readonly int VeilColour = Shader.PropertyToID("_Color");

    private readonly string _name, _pagesName;
    private readonly int _mostPages, _mostCorners;
    private readonly long _mostBytes;
    private readonly float _drift;
    private readonly List<UnityEngine.Object> _owned = new();
    private readonly Dictionary<string, Texture2D> _pages = new(StringComparer.Ordinal);
    private readonly Queue<(string Path, Task<PaintedPicture> Read)> _reading = new();
    private readonly List<Living> _living = new();
    private readonly List<(Transform Place, PaintedTown.Turn Turn)> _turning = new();
    private readonly List<Crow> _crows = new();
    private AsyncOperationHandle<Shader> _surfaceAsset;
    private Task<Pack> _packRead;
    private Pack _pack;
    private Transform _root;
    private MaterialPropertyBlock _tint;
    private int _nextPage, _nextPart, _nextVeil;
    private long _bytes;
    private float _waited;

    private sealed class Pack
    {
        public IPaintedPlace Manifest;
        public List<string> Pages;
        public List<Part> Parts;                // let go of once they stand
        public int Triangles;
        public readonly TownPicker Picker = new();
    }

    private sealed class Part
    {
        public GltfModel.MaterialInfo Paint;
        public PaintedScenery.Part Kind;
        public PaintedTown.Turn Turn;
        public string Place;
        public Vector3[] Corners;
        public Vector2[] Uv;
        public Color32[] Veil;                  // how much of a see-through part is seen at each corner
        public int[] Triangles;
    }

    private sealed class Living
    {
        public Transform Place;
        public MeshRenderer Renderer;
        public Color Colour;
        public PaintedScenery.Part Kind;
        public int Index, Drawings;
        public PaintedFire Fire;
    }

    /// <param name="name">What it is called where it is refused ("painted town").</param>
    /// <param name="pagesName">What its pages are called on the graphics card.</param>
    /// <param name="drift">How far its mist wanders.</param>
    internal PaintedScene(string name, string pagesName, int mostPages, long mostBytes, int mostCorners, float drift)
    {
        (_name, _pagesName) = (name, pagesName);
        (_mostPages, _mostBytes, _mostCorners, _drift) = (mostPages, mostBytes, mostCorners, drift);
    }

    /// <summary>What the pack says of the place. Null until it is read.</summary>
    internal IPaintedPlace Manifest => _pack?.Manifest;

    /// <summary>The first of its parts stand.</summary>
    internal bool Rises => _nextPart > 0;

    /// <summary>Its own time, in seconds: what moves in it goes by that.</summary>
    internal double Clock { get; private set; }

    /// <summary>What one can point at, each with its parts.</summary>
    internal Dictionary<string, List<MeshRenderer>> Places { get; } = new(StringComparer.Ordinal);

    /// <summary>What it is made of, for the log.</summary>
    internal string Told { get; private set; }
    internal int Crows => _crows.Count;

    /// <param name="open">Brings the manifest and the model. It runs on a thread of its own.</param>
    internal void Begin(Transform root, Func<(IPaintedPlace Manifest, GltfModel Model)> open)
    {
        _root = root;
        _surfaceAsset = NativeAssets.Load<Shader>("Packages/com.unity.render-pipelines.universal/Shaders/Unlit.shader");
        _packRead = Task.Run(() =>
        {
            var (manifest, model) = open();
            return LayOut(manifest, model);
        });
    }

    private Pack LayOut(IPaintedPlace manifest, GltfModel model)
    {
        if (model.Joints.Length != 0 || model.Animations.Count > 0 || model.Primitives.Count is 0 or > MostParts
            || model.Nodes.Any(n => n.Parent >= 0) || model.Primitives.Sum(p => (long)p.VertexCount) > _mostCorners)
            throw new InvalidDataException($"The {_name} exceeds its mesh budget");
        var pack = new Pack { Manifest = manifest, Triangles = model.TriangleCount, Parts = new List<Part>(model.Primitives.Count),
            Pages = model.Materials.Select(m => m.BaseColor).Where(p => p != null).Distinct(StringComparer.Ordinal).ToList() };
        if (pack.Pages.Count > _mostPages || pack.Pages.Any(p => PackFiles.Length(p) is < 0 or > LargestPage))
            throw new InvalidDataException($"A page of the {_name} is missing or over budget");
        foreach (var part in model.Primitives)
        {
            if (part.VertexCount == 0 || part.Triangles.Length == 0 || part.Uv == null || part.Material < 0 || part.Material >= model.Materials.Count)
                throw new InvalidDataException($"A part of the {_name} has no surface or no paint");
            var paint = model.Materials[part.Material];
            string owner = PaintedTown.Owner(paint.Name), place = manifest.PlaceOf(paint.Name);
            if (place != null) pack.Picker.Add(place, part.Positions, part.Triangles);
            pack.Parts.Add(LayOut(part, paint, owner == null ? null : manifest.Turns.FirstOrDefault(t => t.Part == owner), place));
        }
        return pack;
    }

    private static Part LayOut(GltfModel.Primitive part, GltfModel.MaterialInfo paint, PaintedTown.Turn turn, string place)
    {
        var at = turn == null ? Vector3.zero : At(turn.At);
        float[] from = part.Positions, on = part.Uv;
        var corners = new Vector3[part.VertexCount];
        var uv = new Vector2[corners.Length];
        for (int i = 0; i < corners.Length; i++)
        {
            corners[i] = new Vector3(from[i * 3] - at.x, from[i * 3 + 1] - at.y, from[i * 3 + 2] - at.z);
            uv[i] = new Vector2(on[i * 2], on[i * 2 + 1]);
        }
        Color32[] veil = null;
        if (paint.Blend)
        {
            veil = new Color32[corners.Length];
            for (int i = 0; i < veil.Length; i++)      // without a picture the corner itself says how much of it is seen
                veil[i] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, paint.BaseColor == null ? (byte)(255f * Mathf.Clamp01(uv[i].x)) : byte.MaxValue);
        }
        return new Part { Paint = paint, Kind = PaintedScenery.Read(paint.Name), Turn = turn, Place = place, Corners = corners, Uv = uv, Veil = veil,
            Triangles = part.Triangles };
    }

    /// <summary>One frame's share of the work. True once the whole place stands.</summary>
    internal bool Advance()
    {
        if ((_waited += Mathf.Min(Time.unscaledDeltaTime, .5f)) > Patience) throw new TimeoutException("it did not finish loading");
        if (_pack == null)
        {
            if (!_packRead.IsCompleted) return false;
            _pack = _packRead.GetAwaiter().GetResult();
            _packRead = null;
        }
        while (_reading.Count < PagesAtOnce && _nextPage < _pack.Pages.Count)
        {
            string path = _pack.Pages[_nextPage++];
            _reading.Enqueue((path, Task.Run(() => PaintedPicture.Load(path))));
        }
        if (_reading.Count > 0)
        {
            if (_reading.Peek().Read.IsCompleted) Hand(_reading.Dequeue());
            return false;
        }
        if (!_surfaceAsset.IsDone) return false;
        var surface = _surfaceAsset.Status == AsyncOperationStatus.Succeeded ? _surfaceAsset.Result : null;
        var veil = Shader.Find("Sprites/Default");
        if (surface == null || !surface.isSupported || veil == null || !veil.isSupported)
            throw new InvalidOperationException("DD2's paint shaders are unavailable");
        float until = Time.realtimeSinceStartup + Slice;
        while (_nextPart < _pack.Parts.Count)
        {
            Build(_pack.Parts[_nextPart++], surface, veil);
            if (Time.realtimeSinceStartup > until) return false;
        }
        foreach (var flame in _living.Where(p => p.Kind.Kind == PaintedScenery.Kind.Flame).GroupBy(p => p.Kind.Clump))
            foreach (var drawing in flame) drawing.Drawings = flame.Max(p => p.Kind.Drawing) + 1;
        _crows.AddRange(Crow.Fly(_pack.Manifest.Birds, _root, Layer, BirdsOverVeils, veil, _owned));
        Told = $"{_pack.Parts.Count} parts, {_pack.Triangles} triangles, {_pages.Count} pages, {_living.Count} live parts";
        _pack.Parts = null;
        return true;
    }

    private void Hand((string Path, Task<PaintedPicture> Read) page)
    {
        var picture = page.Read.GetAwaiter().GetResult();
        if ((_bytes += picture.Blocks.Length) > _mostBytes) { picture.Dispose(); throw new InvalidDataException("the pages exceed their budget"); }
        var texture = Pictures.Show(picture, _pagesName + " " + Path.GetFileName(page.Path));
        _owned.Add(texture);
        _pages.Add(page.Path, texture);
    }

    private void Build(Part part, Shader surface, Shader veil)
    {
        var info = part.Paint;
        var paint = new Material(info.Blend ? veil : surface) { name = info.Name };
        _owned.Add(paint);
        var c = info.BaseColorFactor;
        var colour = new Color(c[0], c[1], c[2], c[3]);
        paint.SetColor(info.Blend ? "_Color" : "_BaseColor", colour);
        if (info.BaseColor != null) paint.SetTexture(info.Blend ? "_MainTex" : "_BaseMap", _pages[info.BaseColor]);
        if (info.Mask)
        {
            paint.SetFloat("_AlphaClip", 1f);
            paint.SetFloat("_Cutoff", info.Cutoff);
            paint.SetFloat("_Cull", 0f);
            paint.EnableKeyword("_ALPHATEST_ON");
            paint.renderQueue = 2450;
        }
        else if (info.Blend) paint.renderQueue = FirstVeil + Math.Min(_nextVeil++, MostVeils);
        var mesh = new Mesh { name = info.Name, indexFormat = part.Corners.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        _owned.Add(mesh);
        mesh.vertices = part.Corners;
        mesh.uv = part.Uv;
        if (part.Veil != null) mesh.colors32 = part.Veil;
        mesh.triangles = part.Triangles;
        mesh.RecalculateBounds();
        bool burns = part.Kind.Kind == PaintedScenery.Kind.Fire;
        if (!burns) mesh.UploadMeshData(markNoLongerReadable: true);
        var place = new GameObject(info.Name) { layer = Layer };
        place.transform.SetParent(_root, worldPositionStays: false);
        place.transform.localPosition = part.Turn == null ? Vector3.zero : At(part.Turn.At);
        place.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = place.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = paint;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        if (part.Turn != null) _turning.Add((place.transform, part.Turn));
        PaintedFire fire = null;
        if (burns) (fire = place.AddComponent<PaintedFire>()).Light(mesh, part.Uv, part.Kind);
        if (part.Kind.Kind != PaintedScenery.Kind.Still)
            _living.Add(new Living { Place = place.transform, Renderer = renderer, Colour = colour, Kind = part.Kind, Index = _living.Count, Fire = fire });
        if (part.Place == null) return;
        if (!Places.TryGetValue(part.Place, out var parts)) Places.Add(part.Place, parts = new List<MeshRenderer>());
        parts.Add(renderer);
    }

    /// <summary>Its flames, lamps, mist, wheels and birds, so many seconds later.</summary>
    internal void Animate(float elapsed)
    {
        Clock += elapsed;
        float now = (float)(Clock % 7200.0);
        _tint ??= new MaterialPropertyBlock();
        foreach (var part in _living)
        {
            float strength;
            switch (part.Kind.Kind)
            {
                case PaintedScenery.Kind.Fire: part.Fire.Show(now); continue;
                case PaintedScenery.Kind.Flame:
                    bool shown = PaintedScenery.Drawing(now, part.Kind.Clump, part.Drawings) == part.Kind.Drawing;
                    if (part.Renderer.enabled != shown) part.Renderer.enabled = shown;
                    continue;
                case PaintedScenery.Kind.Glow:
                    strength = PaintedScenery.Glow(now, part.Index, part.Colour.b > part.Colour.r);
                    break;
                case PaintedScenery.Kind.Mist:
                    var (x, thickness) = PaintedScenery.Drift(now, part.Index);
                    part.Place.localPosition = new Vector3(x * _drift, 0f, 0f);
                    strength = thickness;
                    break;
                case PaintedScenery.Kind.Shaft: strength = PaintedScenery.Shaft(now, part.Index); break;
                default: continue;
            }
            var colour = part.Colour;
            colour.a *= strength;
            _tint.SetColor(VeilColour, colour);
            part.Renderer.SetPropertyBlock(_tint);
        }
        foreach (var (place, turn) in _turning) place.localRotation = Quaternion.AngleAxis(turn.Degrees(Clock), At(turn.Axis));
        foreach (var crow in _crows) crow.Move(Clock);
    }

    /// <summary>What stands under this point of the page, or null.</summary>
    internal string At(Camera camera, float x, float y)
    {
        var ray = camera.ViewportPointToRay(new Vector3(x / 1920f, 1f - y / 1080f, 0f));
        var from = ray.origin - _root.position;
        return _pack.Picker.Pick(new HamletLayout.Point(from.x, from.y, from.z), new HamletLayout.Point(ray.direction.x, ray.direction.y, ray.direction.z));
    }

    internal static Vector3 At(HamletLayout.Point p) => new(p.X, p.Y, p.Z);

    /// <summary>Its pages, paints and meshes go. Its objects are its root's, which is the owner's.</summary>
    internal void Clear()
    {
        _packRead?.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
        foreach (var page in _reading) Pictures.Drop(page.Read);
        foreach (var thing in _owned) if (thing != null) UnityEngine.Object.Destroy(thing);
        if (_surfaceAsset.IsValid()) Addressables.Release(_surfaceAsset);
        _surfaceAsset = default;
        _owned.Clear();
        _pages.Clear();
        _reading.Clear();
        Places.Clear();
        _living.Clear();
        _turning.Clear();
        _crows.Clear();
        (_packRead, _pack, _root, Told) = (null, null, null, null);
        _nextPage = _nextPart = _nextVeil = 0;
        _bytes = 0L;
        _waited = 0f;
    }
}
