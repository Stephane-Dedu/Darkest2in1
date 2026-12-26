using System; // woven
using System.Collections; // woven
using System.Collections.Generic; // woven
using System.Diagnostics; // woven
using System.IO; // woven
using System.Linq; // woven
using System.Reflection; // woven
using System.Security.Cryptography; // woven
using System.Threading; // woven
using System.Threading.Tasks; // woven
using DarkestDungeon3.Core.Dd1; // woven
using DarkestDungeon3.Core.Dungeon; // woven
using DarkestDungeon3.Core.Presentation; // woven
using DarkestDungeon3.Runtime; // woven
using DarkestDungeon3.Ui; // woven
using Newtonsoft.Json.Linq; // woven
using UnityEngine; // woven
using UnityEngine.AddressableAssets; // woven
using UnityEngine.Rendering; // woven
using UnityEngine.ResourceManagement.AsyncOperations; // woven

namespace DarkestDungeon3.Dd2;

internal sealed partial class HamletStage
{
    private bool _paintedWanted;
    private static bool _paintedRefused;
    private Task<PaintedPack> _packTask;
    private PaintedPack _pack;
    private readonly Queue<(string Path, Task<PaintedPicture> Read)> _pages = new();
    private readonly Dictionary<string, Texture2D> _townPages = new(StringComparer.Ordinal);
    private int _nextPage, _nextPart, _nextVeil;
    private long _townBytes;
    private readonly List<LivePart> _live = new();
    private readonly List<(Transform Place, PaintedTown.Turn Turn)> _turning = new();
    private readonly List<Crow> _crows = new();
    private double _townClock;
    private MaterialPropertyBlock _townTint;

    private static readonly Vector2[] Around = { Vector2.zero, new Vector2(-9f, 0f), new Vector2(9f, 0f),
        new Vector2(0f, -9f), new Vector2(0f, 9f) };

    private (Vector2 Point, Vector3 Eye, string Id) _picked;

    private sealed class LivePart
    {
        public Transform Place;
        public MeshRenderer Renderer;
        public Color Colour;
        public PaintedScenery.Part Kind;
        public int Index, Drawings;
        public PaintedFire Fire;
    }

    private sealed class PaintedPack
    {
        public PaintedTown Town;
        public GltfModel Model;
        public List<string> Pages;
        public readonly TownPicker Picker = new();
    }

    internal bool ShowsPainted => _painted;

    private bool BeginPainted()
    {
        _painted = false;
        _paintedWanted = Plugin.PaintedScenery?.Value ?? false;
        if (!_paintedWanted || _paintedRefused || !SystemInfo.SupportsTextureFormat(TextureFormat.BC7)) return false;
        string packs = ExpeditionViewStage.PaintedRoot;
        try
        {
            if (!PackFiles.Exists(Path.Combine(packs, "hamlet", "town.json"))) return false;
        }
        catch (Exception ex) { RefusePainted(ex.Message); return false; }
        _painted = true;
        _camera.nearClipPlane = 4f;
        _camera.farClipPlane = 1200f;
        _camera.cullingMask = int.MinValue;
        _camera.backgroundColor = new Color(0.1f, 0.075f, 0.07f);
        _surfaceShaderAsset = NativeAssets.Load<Shader>("Packages/com.unity.render-pipelines.universal/Shaders/Unlit.shader");
        _packTask = Task.Run(() => ReadPaintedTown(packs));
        Plugin.Log.LogInfo("[hamlet 3d] loading the painted town");
        return true;
    }

    private static void RefusePainted(string why)
    {
        _paintedRefused = true;
        Plugin.Log.LogWarning("[hamlet 3d] painted town: " + why + "; building it the earlier way");
    }

    private bool PaintedChoiceChanged() => (Plugin.PaintedScenery?.Value ?? false) != _paintedWanted;

    private static PaintedPack ReadPaintedTown(string packs)
    {
        string folder = Path.Combine(packs, "hamlet");
        var pack = new PaintedPack { Town = PaintedTown.Load(packs)
            ?? throw new FileNotFoundException("The painted town has no manifest"),
            Model = GltfModel.Load(Path.Combine(folder, "town.gltf")) };
        var model = pack.Model;
        if (model.Joints.Length != 0 || model.Animations.Count > 0 || model.Primitives.Count == 0
            || model.Primitives.Count > MaxTownParts || model.Nodes.Any(n => n.Parent >= 0)
            || ((IEnumerable<GltfModel.Primitive>)model.Primitives)
            .Sum((Func<GltfModel.Primitive, long>)(p => p.VertexCount)) > 1200000)
            throw new InvalidDataException("The painted town exceeds its mesh budget");
        pack.Pages = model.Materials.Select(m => m.BaseColor).Where(p => p != null).Distinct(StringComparer.Ordinal)
            .ToList();
        if (pack.Pages.Count > 24 || pack.Pages.Any(p => 
        {
            long num = PackFiles.Length(p);
            return num < 0 || num > 33554432 ? true : false;
        }))
            throw new InvalidDataException("A page of the painted town is missing or over budget");
        foreach (var part in model.Primitives)
        {
            if (part.VertexCount == 0 || part.Triangles.Length == 0 || part.Uv == null || part.Material < 0
                || part.Material >= model.Materials.Count)
                throw new InvalidDataException("A part of the painted town has no surface or no paint");
            string owner = PaintedTown.Owner(model.Materials[part.Material].Name);
            if (owner != null && pack.Town.Services.ContainsKey(owner))
                pack.Picker.Add(owner, part.Positions, part.Triangles);
        }
        return pack;
    }

    private static PaintedPicture ReadPage(string path)
    {
        using var stream = new BufferedStream(PackFiles.OpenRead(path), 1048576);
        return PaintedPicture.Read(stream, ExpeditionViewStage.Lend);
    }

    private bool AdvancePainted()
    {
        if (Time.unscaledTime - _started > 90f) throw new TimeoutException("it did not finish loading");
        if (_pack == null)
        {
            if (!_packTask.IsCompleted) return false;
            _pack = _packTask.GetAwaiter().GetResult();
            _packTask = null;
        }
        while (_pages.Count < 2 && _nextPage < _pack.Pages.Count)
        {
            string path = _pack.Pages[_nextPage++];
            _pages.Enqueue((path, Task.Run(() => ReadPage(path))));
        }
        if (_pages.Count > 0)
        {
            if (_pages.Peek().Read.IsCompleted) UploadPage(_pages.Dequeue());
            return false;
        }
        if (!_surfaceShaderAsset.IsDone) return false;
        var surface = _surfaceShaderAsset.Status == AsyncOperationStatus.Succeeded ? _surfaceShaderAsset.Result : null;
        var veil = Shader.Find("Sprites/Default");
        if (surface == null || !surface.isSupported || veil == null || !veil.isSupported)
            throw new InvalidOperationException("DD2's paint shaders are unavailable");
        float until = Time.realtimeSinceStartup + 0.006f;
        while (_nextPart < _pack.Model.Primitives.Count)
        {
            BuildPart(_pack.Model.Primitives[_nextPart++], surface, veil);
            if (Time.realtimeSinceStartup > until) return false;
        }
        FinishPainted(veil);
        return true;
    }

    private void UploadPage((string Path, Task<PaintedPicture> Read) page)
    {
        var picture = page.Read.GetAwaiter().GetResult();
        if ((_townBytes += picture.Blocks.Length) > 482344960)
            throw new InvalidDataException("the pages exceed their budget");
        var texture = new Texture2D(picture.Width, picture.Height, TextureFormat.BC7, picture.Mips,
            linear: false) { name = "Hamlet " + Path.GetFileName(page.Path), wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear, anisoLevel = 8 };
        _details.Add(texture);
        texture.LoadRawTextureData(picture.Blocks);
        texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        _townPages.Add(page.Path, texture);
        ExpeditionViewStage.TakeBack(picture.Blocks);
    }

    private void BuildPart(GltfModel.Primitive part, Shader surface, Shader veil)
    {
        var info = _pack.Model.Materials[part.Material];
        var paint = new Material(info.Blend ? veil : surface) { name = info.Name };
        _details.Add(paint);
        var c = info.BaseColorFactor;
        var colour = new Color(c[0], c[1], c[2], c[3]);
        paint.SetColor(info.Blend ? "_Color" : "_BaseColor", colour);
        if (info.BaseColor != null) paint.SetTexture(info.Blend ? "_MainTex" : "_BaseMap", _townPages[info.BaseColor]);
        if (info.Mask)
        {
            paint.SetFloat("_AlphaClip", 1f);
            paint.SetFloat("_Cutoff", info.Cutoff);
            paint.SetFloat("_Cull", 0f);
            paint.EnableKeyword("_ALPHATEST_ON");
            paint.renderQueue = 2450;
        }
        else if (info.Blend) paint.renderQueue = TownVeils + Math.Min(_nextVeil++, 480);
        var turn = _pack.Town.Turns.FirstOrDefault(t => PaintedTown.Owner(info.Name) == t.Part);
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
        _details.Add(mesh);
        mesh.vertices = points;
        mesh.uv = uv;
        if (info.Blend)
        {
            var white = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue);
            mesh.colors32 = info.BaseColor == null
                ? uv.Select(p => new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue,
                (byte)(255f * Mathf.Clamp01(p.x)))).ToArray() : Enumerable.Repeat(white, uv.Length).ToArray();
        }
        mesh.triangles = part.Triangles;
        mesh.RecalculateBounds();
        var kind = PaintedScenery.Read(info.Name);
        if (kind.Kind != PaintedScenery.Kind.Fire) mesh.UploadMeshData(markNoLongerReadable: true);
        var place = new GameObject(info.Name) { layer = TownLayer };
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
        string owner = PaintedTown.Owner(info.Name);
        if (owner != null && _pack.Town.Services.TryGetValue(owner, out var box))
        {
            var building = _buildings.FirstOrDefault(b => b.Id == owner);
            if (building == null)
            {
                building = new Building { Id = owner };
                building.Bounds.SetMinMax(At(box.Min) + Origin, At(box.Max) + Origin);
                _buildings.Add(building);
            }
            building.Renderers.Add(renderer);
        }
    }

    private static Vector3 At(HamletLayout.Point p) => new Vector3(p.X, p.Y, p.Z);

    private void FinishPainted(Shader veil)
    {
        if (_buildings.Count != Services.Length)
        {
            throw new InvalidDataException("no picture of "
                + string.Join(", ", Services.Where(s => _buildings.All(b => b.Id != s))));
        }
        foreach (var clump in _live.Where(p => p.Kind.Kind == PaintedScenery.Kind.Flame).GroupBy(p => p.Kind.Clump))
            foreach (var item in clump) item.Drawings = clump.Max(p => p.Kind.Drawing) + 1;
        var(red, green, blue) = _pack.Town.SmokeColour;
        foreach (var top in _pack.Town.Smoke)
            AddChimneySmoke(_root, At(top), TownLayer, new Color(red, green, blue, 0.2f));
        _crows.AddRange(Crow.Fly(_pack.Town.Birds, _root, TownLayer, 2982, veil, _details));
        AnimatePainted(0f);
        Plugin.Log.LogInfo($"[hamlet 3d] painted town: {_pack.Model.Primitives.Count} parts, {_pack.Model.TriangleCount} triangles, {_townPages.Count} pages, "
            + $"{_live.Count} live parts, {_pack.Town.Smoke.Count} chimneys, {_crows.Count} crows in {Time.unscaledTime - _started:0.0} s; target {_texture.width}x{_texture.height}/{_texture.graphicsFormat}");
        _pack.Model = null;
    }

    private void AnimatePainted(float elapsed)
    {
        _townClock += elapsed;
        float now = (float)(_townClock % 7200.0);
        if (_townTint == null) _townTint = new MaterialPropertyBlock();
        foreach (var part in _live)
        {
            float strength;
            switch (part.Kind.Kind)
            {
                case PaintedScenery.Kind.Fire: part.Fire.Show(now); continue;
                case PaintedScenery.Kind.Flame:
                {
                    bool shown = PaintedScenery.Drawing(now, part.Kind.Clump, part.Drawings) == part.Kind.Drawing;
                    if (part.Renderer.enabled != shown) part.Renderer.enabled = shown;
                    continue;
                }
                case PaintedScenery.Kind.Glow:
                    strength = PaintedScenery.Glow(now, part.Index, part.Colour.b > part.Colour.r);
                    break;
                case PaintedScenery.Kind.Mist:
                    var(x, num) = PaintedScenery.Drift(now, part.Index);
                    part.Place.localPosition = new Vector3(x * 3f, 0f, 0f);
                    strength = num;
                    break;
                case PaintedScenery.Kind.Shaft: strength = PaintedScenery.Shaft(now, part.Index); break;
                default: continue;
            }
            var colour = part.Colour;
            colour.a *= strength;
            _townTint.SetColor("_Color", colour);
            part.Renderer.SetPropertyBlock(_townTint);
        }
        foreach (var item in _turning)
        {
            var place = item.Place;
            var turn = item.Turn;
            place.localRotation = Quaternion.AngleAxis(turn.Degrees(_townClock), At(turn.Axis));
        }
        foreach (var crow in _crows) crow.Move(_townClock);
    }

    private string PickPainted(Vector2 point)
    {
        var eye = _camera.transform.localPosition;
        if (point == _picked.Point && eye == _picked.Eye) return _picked.Id;
        _picked = (Point: point, Eye: eye, Id: FindPainted(point));
        return _picked.Id;
    }

    private string FindPainted(Vector2 point)
    {
        Vector2[] around = Around;
        for (int i = 0; i < around.Length; i++)
        {
            var offset = around[i];
            var ray = _camera.ViewportPointToRay(new Vector3((point.x + offset.x) / 1920f,
                1f - (point.y + offset.y) / 1080f, 0f));
            var from = ray.origin - Origin;
            string id = _pack.Picker.Pick(new HamletLayout.Point(from.x, from.y, from.z),
                new HamletLayout.Point(ray.direction.x, ray.direction.y, ray.direction.z));
            if (id != null) return id;
        }
        return null;
    }

    private Vector2? VisiblePainted(string id)
    {
        var array = _pack.Town.Faces[id];
        foreach (var face in array)
        {
            var p = _camera.WorldToViewportPoint(At(face) + Origin);
            var point = new Vector2(p.x * 1920f, (1f - p.y) * 1080f);
            if (point.x > 120f && point.x < 1540f && point.y > 100f && point.y < 950f && FindPainted(point) == id)
                return point;
        }
        return null;
    }

    private void ClearPainted()
    {
        _packTask?.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
        foreach (var page in _pages)
        {
            page.Read.ContinueWith(t => 
            {
                if (t.Exception == null) ExpeditionViewStage.TakeBack(t.Result.Blocks);
            }, TaskScheduler.Default);
        }
        _pages.Clear();
        _townPages.Clear();
        _live.Clear();
        _turning.Clear();
        _crows.Clear();
        _packTask = null;
        _pack = null;
        _painted = false;
        _nextPage = (_nextPart = (_nextVeil = 0));
        _picked = default;
        _townBytes = 0L;
    }
}
