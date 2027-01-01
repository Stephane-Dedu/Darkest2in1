using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.ResourceManagement.AsyncOperations;
using Object = UnityEngine.Object;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// One private boss mesh. DrawnFoes keeps the original poses, sounds and bursts for this actor. There are two kinds: a skeleton with clips
/// of its own (<c>&lt;family&gt;/figure/moves.json</c> beside it, <see cref="BossBones"/>, in DD2's own figure paint), and where that is not
/// there, thirteen poses in one picture (<see cref="BossLife"/>).
/// </summary>
internal sealed class BossFigure
{
    private readonly string _name;
    private readonly float _height;

    private BossFigure(string name, float height) => (_name, _height) = (name, height);

    // What several of them share in one fight: the model as it was read, and the paint on the card.
    private sealed class Stock
    {
        public Task<(GltfModel Model, PaintedPicture Colour, PaintedPicture Ink)> Read;
        public BossPaint Paint;
    }

    private static readonly Dictionary<string, Stock> Stocks = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, bool> Finished = new(StringComparer.Ordinal);

    // The Hag's pot is two monsters in DD1. It is one figure with two sets of moves.
    private static (string Folder, string Moves) Place(string root, string family) => family is "cauldron_empty" or "cauldron_full"
        ? (Path.Combine(root, "cauldron", "figure"), family + ".json") : (Path.Combine(root, family, "figure"), "moves.json");

    /// <summary>Whether a finished figure (skeleton, clips, DD2's paint) lies there for this family. Such a one stands in every fight.</summary>
    internal static bool Stands(string family)
    {
        if (Finished.TryGetValue(family, out bool there)) return there;
        string root = Plugin.HeroModelPath?.Value;
        if (!string.IsNullOrEmpty(root) && Known(family).Name != null)
        {
            var (folder, moves) = Place(root, family);
            there = File.Exists(Path.Combine(folder, moves)) && File.Exists(Path.Combine(folder, "colour.dd3t")) && File.Exists(Path.Combine(folder, "ink.dd3t"))
                && SystemInfo.SupportsTextureFormat(TextureFormat.BC7);
        }
        return Finished[family] = there;
    }

    /// <summary>The fight is over: nothing of theirs stays on the card.</summary>
    internal static void Forget()
    {
        foreach (var stock in Stocks.Values) stock.Paint?.Release();
        Stocks.Clear();
        Finished.Clear();
    }

    private const int Shares = 6;
    private static int _made;

    private Task<(BossMotion Motion, BossLife Life, byte[] Picture)> _reading;
    private Task<BossBones> _waking;
    private BossBones _awake, _bones;
    private BossScore _score;
    private Stock _stock;
    private bool _broken;
    private Vector3[] _normals, _around;
    private Mesh _contour;
    private IBossLife _life;
    private float[] _places;
    private Action<int> _share;
    private int _frame = -1;
    private Mesh _mesh;
    private Texture2D _picture;
    private Material _solid, _fade;
    private MaterialPropertyBlock _tint;
    private Vector3[] _points;

    // Only known families can resolve private files. Heights stay fixed throughout each fight.
    private static (string Stem, string Name, float Height) Known(string family) => family switch
        {
            "swine_prince" => ("prince", "Swine Prince", 3.3f),
            "necromancer" => ("necromancer", "Necromancer", 2.85f),
            // As tall as DD1's four drawings at BossMotion.Share. The heart's mesh is slimmer than its drawing: between the two.
            "formless_melee" => ("head", "Flesh head", 1.65f),
            "formless_guard" => ("spine", "Flesh spine", 1.82f),
            "formless_weak" => ("heart", "Flesh heart", 1.4f),
            "formless_ranged" => ("rear", "Flesh rear", 1.75f),
            "prophet" => ("prophet", "Prophet", 3f),     // as tall as DD1 draws them, SpineFigure.Unit
            "siren" => ("siren", "Siren", 2.62f),
            "hag" => ("hag", "Hag", 3.2f),
            WitchModel.Family => (WitchModel.Stem, "Cultist Witch", 1.9f),
            "cauldron_empty" or "cauldron_full" => (null, "Cauldron", 0f),
            _ => (null, null, 0f)
        };

    internal static BossFigure Begin(string family)
    {
        var (stem, name, height) = Known(family);
        if (name == null) return null;
        try
        {
            PaintReady();
            string root = Plugin.HeroModelPath?.Value;
            if (string.IsNullOrEmpty(root)) return null;
            string folder = Path.Combine(root, family);
            float own = _made++ * .618f % 1f;
            var (bones, moves) = Place(root, family);
            if (Boned(bones, moves, name, own) is { } boned) return boned;
            if (stem == null) return null;
            string mesh = Path.Combine(folder, stem + ".bin"), png = Path.Combine(folder, stem + ".png");
            if (!File.Exists(mesh) || !File.Exists(png)) return null;
            // Read while the fight is coming in. Only the main thread touches Unity objects.
            return new BossFigure(name, height) { _reading = Task.Run(() =>
            {
                using var file = File.OpenRead(mesh);
                var motion = BossMotion.Read(file);
                if (new FileInfo(png).Length > 20L << 20) throw new InvalidDataException("Boss picture is too large");
                var bytes = File.ReadAllBytes(png);
                int Size(int at) => bytes[at] << 24 | bytes[at + 1] << 16 | bytes[at + 2] << 8 | bytes[at + 3];
                if (bytes.Length < 33 || Size(0) != unchecked((int)0x89504e47) || Size(4) != 0x0d0a1a0a
                    || Size(8) != 13 || Size(12) != 0x49484452 || Size(16) is < 1 or > 2048 || Size(20) is < 1 or > 2048)
                    throw new InvalidDataException("Expected a boss PNG at most 2048 pixels per side");
                return (motion, new BossLife(motion, own), bytes);
            }) };
        }
        catch (Exception e) { Warn(e); return null; }
    }

    // The figure with a skeleton. Where a file of it is missing or the card cannot read its pictures, the other kind stands there.
    private static BossFigure Boned(string folder, string file, string name, float own)
    {
        string moves = Path.Combine(folder, file), colour = Path.Combine(folder, "colour.dd3t"), ink = Path.Combine(folder, "ink.dd3t");
        if (!File.Exists(moves) || !File.Exists(colour) || !File.Exists(ink) || !SystemInfo.SupportsTextureFormat(TextureFormat.BC7)) return null;
        BossScore score;
        try { score = BossScore.Parse(File.ReadAllText(moves)); }
        catch (Exception e) { Plugin.Log.LogWarning($"[drawn] {name}: {e.Message}; his older figure stands there"); return null; }
        string model = Path.Combine(folder, score.Model);
        if (!File.Exists(model)) return null;
        if (!Stocks.TryGetValue(folder, out var stock))
            Stocks[folder] = stock = new Stock { Read = Task.Run(() => (GltfModel.Load(model), BossPaint.Read(colour), BossPaint.Read(ink))) };
        var read = stock.Read;
        return new BossFigure(name, score.Tall * score.Size)
        {
            _score = score, _stock = stock, _waking = Task.Run(async () => new BossBones((await read).Model, score, own)),
        };
    }

    // One thing a frame: its pictures alone are forty megabytes.
    private bool Wake()
    {
        if (_bones != null) return true;
        if (_awake == null)
        {
            if (!_waking.IsCompleted) return false;
            _awake = _waking.GetAwaiter().GetResult();
        }
        if (_stock.Paint == null)
        {
            if (!BossPaint.Ready) return false;
            var (model, colour, ink) = _stock.Read.GetAwaiter().GetResult();
            using (FrameTally.Time("a boss's pictures")) _stock.Paint = new BossPaint(_name, colour, ink);
            _stock.Read = Task.FromResult((model, (PaintedPicture)null, (PaintedPicture)null));       // forty megabytes that nobody needs twice
            return false;
        }
        using (FrameTally.Time("a boss's mesh"))
        {
            var bones = _awake;
            bones.Step(Time.unscaledTime);
            _points = new Vector3[bones.Corners];
            _normals = new Vector3[bones.Corners];
            _around = new Vector3[bones.Corners];
            _places = new float[bones.Corners * 3];
            var uv = new Vector2[bones.Corners];
            var red = new Color32[bones.Corners];                                   // as DD2's own figures have it: red is their shading
            for (int i = 0; i < uv.Length; i++) (uv[i], red[i]) = (new Vector2(bones.Uv[i * 2], bones.Uv[i * 2 + 1]), new Color32(255, 0, 0, 255));
            _life = bones;
            _bones = bones;
            for (int part = 0; part < Shares; part++) Shape(part);
            _mesh = new Mesh { name = _name, hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 };
            _mesh.MarkDynamic();
            _mesh.vertices = _points;
            _mesh.normals = _normals;
            _mesh.uv = uv;
            _mesh.colors32 = red;
            _mesh.triangles = bones.Triangles;
            _mesh.bounds = new Bounds(BossPaint.Middle + new Vector3(0f, bones.Score.Tall * .5f, 0f), Vector3.one * bones.Score.Tall * 4f);   // no clip leaves it
            // What is seen of it is its inside, wherever it stands out behind the figure.
            var inside = (int[])bones.Triangles.Clone();
            for (int i = 0; i + 2 < inside.Length; i += 3) (inside[i + 1], inside[i + 2]) = (inside[i + 2], inside[i + 1]);
            _contour = new Mesh { name = _name + " line", hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 };
            _contour.MarkDynamic();
            _contour.vertices = _around;
            _contour.normals = _normals;
            _contour.uv = new Vector2[bones.Corners];
            _contour.triangles = inside;
            _contour.bounds = _mesh.bounds;
            Plugin.Log.LogInfo($"[drawn] {_name} in 3D with {bones.Score.Deeds.Count + 3} moves of his own, {_points.Length} vertices and {bones.Triangles.Length / 3} triangles");
        }
        (_awake, _waking) = (null, null);
        return true;
    }

    /// <summary>One more step towards being ready, before anybody sees it. True once it is.</summary>
    internal bool Warm()
    {
        if (_bones != null) return true;
        if (_waking == null || _broken) return false;
        try { return Wake(); }
        catch (Exception e) { _broken = true; Warn(e); return false; }
    }

    /// <summary>Whether it has a clip of its own for this pose, also where DD1's drawing shows somebody else in it.</summary>
    internal bool Has(string pose) => pose != null && _score != null && _score.Deeds.ContainsKey(pose);

    /// <summary>It has clips for coming out of what it was before, and for going into what it will be.</summary>
    internal bool Arrives => _score?.Comes != null;
    internal bool Departs => _score?.Leaves != null;
    internal float ComesFor => _bones?.ComesFor ?? 0f;
    internal float LeavesFor => _bones?.LeavesFor ?? 0f;

    private static Shader _shader;
    private static AsyncOperationHandle<Shader> _shaderAsset;

    /// <summary>
    /// DD2 has the paint among its assets, not in memory: asking for it by name alone finds nothing in a fight, and every
    /// boss stayed a drawing. It is read once and kept. False while it is on its way.
    /// </summary>
    private static bool PaintReady()
    {
        if (_shader != null && _shader.isSupported) return true;
        if (!_shaderAsset.IsValid())
        {
            _shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (_shader != null && _shader.isSupported) return true;
            _shaderAsset = NativeAssets.Load<Shader>("Packages/com.unity.render-pipelines.universal/Shaders/Unlit.shader");
        }
        if (!_shaderAsset.IsDone) return false;
        if (_shaderAsset.Status == AsyncOperationStatus.Succeeded) _shader = _shaderAsset.Result;
        if (_shader != null && _shader.isSupported) return true;
        _shader = null;
        throw new InvalidOperationException("Missing unlit paint shader");
    }

    private void Build(BossMotion motion, BossLife life, byte[] png)
    {
        var shader = _shader;
        _picture = new Texture2D(2, 2, TextureFormat.RGBA32, true, false)
        {
            name = _name + " paint", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear, anisoLevel = 4
        };
        if (!_picture.LoadImage(png, markNonReadable: true) || _picture.width > 2048 || _picture.height > 2048)
            throw new InvalidDataException("Cannot load boss paint");
        _solid = new Material(shader) { name = _name, hideFlags = HideFlags.HideAndDontSave };
        if (!_solid.HasProperty("_BaseMap") || !_solid.HasProperty("_BaseColor"))
            throw new InvalidOperationException("Missing unlit paint properties");
        _solid.SetTexture("_BaseMap", _picture);
        _solid.SetFloat("_Cull", (float)CullMode.Off);
        _solid.SetFloat("_ZWrite", 1f);
        // Only the entrance and departure blend with the curtain. Keep depth for the limbs in both passes.
        _fade = new Material(_solid) { name = _name + " fade", renderQueue = FightDark.MonstersQueue };
        _fade.SetFloat("_Surface", 1f);
        _fade.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        _fade.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        _fade.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        _fade.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        _fade.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        _tint = new MaterialPropertyBlock();

        _life = life;
        _points = new Vector3[motion.UV.Length / 2];
        _places = new float[motion.UV.Length / 2 * 3];
        var uv = new Vector2[_points.Length];
        for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(motion.UV[i * 2], motion.UV[i * 2 + 1]);
        _mesh = new Mesh { name = _name, hideFlags = HideFlags.HideAndDontSave };
        _mesh.MarkDynamic();
        for (int i = 0, j = 0; i < _points.Length; i++, j += 3) _points[i] = new Vector3(motion.Poses[0][j], motion.Poses[0][j + 1], motion.Poses[0][j + 2]);
        _mesh.vertices = _points;
        _mesh.uv = uv;
        _mesh.triangles = motion.Indices;
        _mesh.bounds = new Bounds(new Vector3(0f, .6f, 0f), Vector3.one * 5f);      // no pose leaves it
        Plugin.Log.LogInfo($"[drawn] {_name} in 3D, {_points.Length} vertices and {motion.Indices.Length / 3} triangles");
    }

    /// <summary>The mesh is what is seen, not DD1's drawing.</summary>
    internal bool Lives => _mesh != null && _life != null;

    /// <summary>It steps into its blows and falls by itself.</summary>
    internal bool HasBones => _bones != null;

    /// <summary>How far behind its place it stands.</summary>
    internal float Back => _bones?.Score.Back ?? 0f;

    /// <summary>How long its fall is seen, where that is longer than DD1's.</summary>
    internal float? Falls => _bones?.Score.Falls;

    internal void LetGo(float at) => _life?.LetGo(at);

    /// <summary>A blow meets it. Large ones are moved less than a man, though one of a man's size is moved as he is.</summary>
    /// <param name="at">When the weapon is there.</param>
    internal void Struck(float at, BlowKind kind, float share, bool crit, bool blocked, bool kill)
    {
        var (units, degrees) = BlowRules.Throw(kind, share, crit, blocked);
        float large = Mathf.InverseLerp(Man, Man * 1.35f, _height);
        _round = -_round;
        _life?.Struck(at, units * Mathf.Lerp(1f, .7f, large) / _height, degrees * Mathf.Lerp(1f, .6f, large), BlowRules.Stands(kind, crit, kill), kind, _round);
    }

    private const float Man = 1.9f;
    private int _round = 1;

    /// <summary>It waits for another turn in this fight, and comes back as if it had never moved.</summary>
    internal void Rest() => _life?.Reset();

    // Once a frame, whichever camera asks first. Sixty thousand corners are shared out among the processor's threads.
    private void Pose(string action, string pose, float since)
    {
        _life.Act(action, pose, since);
        if (_frame == Time.frameCount) return;
        _frame = Time.frameCount;
        _life.Step(Time.unscaledTime);
        Parallel.For(0, Shares, _share ??= Shape);
        _mesh.SetVertices(_points, 0, _points.Length, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
        if (_bones == null) return;
        _mesh.SetNormals(_normals, 0, _normals.Length, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
        _contour.SetVertices(_around, 0, _around.Length, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
    }

    private void Shape(int part)
    {
        int from = (int)((long)_points.Length * part / Shares), to = (int)((long)_points.Length * (part + 1) / Shares);
        _life.Shape(from, to, _places);
        if (_bones == null)
        {
            for (int i = from, j = from * 3; i < to; i++, j += 3) _points[i] = new Vector3(_places[j], _places[j + 1], _places[j + 2]);
            return;
        }
        var (middle, normals, around) = (BossPaint.Middle, _bones.Normals, _bones.Contour);
        for (int i = from, j = from * 3; i < to; i++, j += 3)
        {
            _points[i] = new Vector3(_places[j] + middle.x, _places[j + 1] + middle.y, _places[j + 2] + middle.z);
            _normals[i] = new Vector3(normals[j], normals[j + 1], normals[j + 2]);
            _around[i] = new Vector3(around[j] + middle.x, around[j + 1] + middle.y, around[j + 2] + middle.z);
        }
    }

    /// <summary>False keeps DD1's drawing visible while loading or if this one figure fails.</summary>
    /// <param name="pose">DD1's pose that stands for what it does: a figure with a skeleton has a clip for each.</param>
    /// <param name="lit">How much of the place's light is left. The other kind has it in its light already.</param>
    internal bool Draw(string action, string pose, float since, Vector3 feet, HeroLight light, float lit, float seen, Camera camera, int layer)
    {
        try
        {
            if (_waking != null || _bones != null)
            {
                if (!Wake()) return false;
                if (seen <= .004f) return true;
                Pose(action, pose, since);
                _stock.Paint.Draw(_mesh, _contour, feet, _bones.Score.Size, _height, light, lit, seen, camera, layer);
                return true;
            }
            light = light.Dimmed(lit);
            if (_reading != null)
            {
                if (!_reading.IsCompleted || !PaintReady()) return false;
                var data = _reading.GetAwaiter().GetResult();
                _reading = null;
                Build(data.Motion, data.Life, data.Picture);
            }
            if (_life == null) return false;
            if (seen <= .004f) return true;
            var paint = seen < 1f ? _fade : _solid;
            if (_mesh == null || _picture == null || paint == null || paint.shader == null || !paint.shader.isSupported)
                throw new InvalidOperationException("Boss mesh or paint became unavailable");
            Pose(action, pose, since);
            var (r, g, b) = light.Even(.9f, .225f, 0f, 1.6f);
            float exposure = Mathf.Pow(2f, -FightEffects.RestExposure);
            _tint.SetColor("_BaseColor", new Color(r * exposure, g * exposure, b * exposure, seen).gamma);
            // The export faces left in the arena's own axes. Let the moving fight camera see its other angles.
            Graphics.DrawMesh(_mesh, Matrix4x4.TRS(feet, Quaternion.identity, Vector3.one * _height),
                paint, layer, camera, 0, _tint, ShadowCastingMode.Off, receiveShadows: false);
            return true;
        }
        catch (Exception e) { Release(); Warn(e); return false; }
    }

    private static void Warn(Exception e) => Plugin.Log.LogWarning("[drawn] Using DD1's boss drawing: " + e.Message);

    internal void Release()
    {
        if (_mesh != null) Object.Destroy(_mesh);
        if (_contour != null) Object.Destroy(_contour);
        if (_fade != null) Object.Destroy(_fade);
        if (_solid != null) Object.Destroy(_solid);
        if (_picture != null) Object.Destroy(_picture);
        _reading = null;
        (_waking, _awake, _bones, _normals, _around) = (null, null, null, null, null);
        _life = null;
        _points = null;
        _places = null;
    }
}
