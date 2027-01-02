using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

    // What all figures of one folder share: the model as it was read, its two pages on the card, and the paint.
    private sealed class Stock
    {
        private readonly string _folder;
        private Task<PaintedPicture> _colourRead, _inkRead;
        private Texture2D _colour, _ink;
        private int _users;

        public readonly Task<GltfModel> Model;
        public BossPaint Paint { get; private set; }

        public Stock(string folder, string model)
        {
            _folder = folder;
            Model = Task.Run(() => BossCloth.Calm(GltfModel.Load(model)));
            (_colourRead, _inkRead) = (Task.Run(() => PaintedPicture.Load(Path.Combine(folder, Colour))), Task.Run(() => PaintedPicture.Load(Path.Combine(folder, Ink))));
        }

        public Stock Hold() { _users++; return this; }

        /// <summary>One step a call: a page, the other page, and the paint, for which one of DD2's fighters has to be there. True once all of it is.</summary>
        public bool Bring(string name)
        {
            if (Paint != null) return true;
            if (_colour == null) { _colour = Page(ref _colourRead, name + " paint", linear: false); return false; }
            if (_ink == null) { _ink = Page(ref _inkRead, name + " ink", linear: true); return false; }
            if (!BossPaint.Ready) return false;
            Paint = new BossPaint(name, _colour, _ink);
            return true;
        }

        /// <summary>So many of its steps are done.</summary>
        public int Steps => (_colour != null ? 1 : 0) + (_ink != null ? 1 : 0) + (Paint != null ? 1 : 0);

        private static Texture2D Page(ref Task<PaintedPicture> read, string name, bool linear)
        {
            if (read is not { IsCompleted: true }) return null;
            using var _ = FrameTally.Time("a boss's pictures");
            var picture = read.GetAwaiter().GetResult();
            read = null;
            return Pictures.Show(picture, name, linear, aniso: 4, flags: HideFlags.HideAndDontSave);
        }

        /// <summary>The paint is DD2's, and one of this fight's fighters lent it: the next fight brings its own.</summary>
        public void Undress()
        {
            Paint?.Release();
            Paint = null;
        }

        /// <summary>With the last figure that wears it, it goes from the card.</summary>
        public void LetGo()
        {
            if (--_users > 0) return;
            if (Stocks.TryGetValue(_folder, out var known) && known == this) Stocks.Remove(_folder);
            Undress();
            foreach (var page in new[] { _colour, _ink }) if (page != null) Object.Destroy(page);
            Pictures.Drop(_colourRead);
            Pictures.Drop(_inkRead);
            (_colour, _ink, _colourRead, _inkRead) = (null, null, null, null);
        }
    }

    private const string Colour = "colour.dd3t", Ink = "ink.dd3t";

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
            there = File.Exists(Path.Combine(folder, moves)) && File.Exists(Path.Combine(folder, Colour)) && File.Exists(Path.Combine(folder, Ink))
                && SystemInfo.SupportsTextureFormat(TextureFormat.BC7);
        }
        return Finished[family] = there;
    }

    /// <summary>Which figures are finished is looked up anew.</summary>
    internal static void Forget() => Finished.Clear();

    // Its corners are shared out among the processor's threads. Unity and DD2 have work for two of them in the meantime.
    private const int Shares = 12;
    private static readonly int Helpers = Mathf.Clamp(SystemInfo.processorCount - 2, 1, 10);
    private static int _made;

    // A figure with a skeleton as it is made in the background: all that Unity only has to be handed.
    private sealed class Made
    {
        public BossBones Bones;
        public Vector3[] Points, Normals, Around;
        public Vector2[] Uv;
        public Color32[] Red;
        public int[] Inside;
        public Dictionary<string, (float Reach, float Behind, float High)> Poses;
    }

    private Task<(BossMotion Motion, BossLife Life, byte[] Picture)> _reading;
    private Task<Made> _waking;
    private BossBones _bones;
    private BossScore _score;
    private Stock _stock;
    private bool _broken;
    private Vector3[] _normals, _around;
    private Mesh _contour;
    private IBossLife _life;
    private SharedWork _shaping;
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
            "drowned_captain" => (null, "Drowned Crew", 0f),
            "brigand_sapper" => (null, "Brigand Vvulf", 0f),
            "brigand_barrel" => (null, "Powder keg", 0f),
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
                if (PngImage.Head(bytes) is not (> 0 and <= 2048, <= 2048, _, _))
                    throw new InvalidDataException("Expected a boss PNG at most 2048 pixels per side");
                return (motion, new BossLife(motion, own), bytes);
            }) };
        }
        catch (Exception e) { Warn(e); return null; }
    }

    // The figure with a skeleton. Where a file of it is missing or the card cannot read its pictures, the other kind stands there.
    private static BossFigure Boned(string folder, string file, string name, float own)
    {
        string moves = Path.Combine(folder, file);
        if (!File.Exists(moves) || !File.Exists(Path.Combine(folder, Colour)) || !File.Exists(Path.Combine(folder, Ink)) || !SystemInfo.SupportsTextureFormat(TextureFormat.BC7)) return null;
        BossScore score;
        try { score = BossScore.Parse(File.ReadAllText(moves)); }
        catch (Exception e) { Plugin.Log.LogWarning($"[drawn] {name}: {e.Message}; his older figure stands there"); return null; }
        string model = Path.Combine(folder, score.Model);
        if (!File.Exists(model)) return null;
        if (!Stocks.TryGetValue(folder, out var stock)) Stocks[folder] = stock = new Stock(folder, model);
        float now = Time.unscaledTime;
        return new BossFigure(name, score.Tall * score.Size) { _score = score, _stock = stock.Hold(), _waking = Task.Run(async () => Make(new BossBones(await stock.Model, score, own), now)) };
    }

    private static unsafe Made Make(BossBones bones, float now)
    {
        bones.Moved = (BossPaint.Middle.x, BossPaint.Middle.y, BossPaint.Middle.z);
        var made = new Made
        {
            Bones = bones, Points = new Vector3[bones.Corners], Normals = new Vector3[bones.Corners], Around = new Vector3[bones.Corners],
            Uv = new Vector2[bones.Corners], Red = new Color32[bones.Corners], Inside = (int[])bones.Triangles.Clone(),
        };
        for (int i = 0; i < made.Uv.Length; i++) (made.Uv[i], made.Red[i]) = (new Vector2(bones.Uv[i * 2], bones.Uv[i * 2 + 1]), new Color32(255, 0, 0, 255));       // as DD2's own figures have it: red is their shading
        // What is seen of the line round it is its inside, wherever it stands out behind the figure.
        for (int i = 0; i + 2 < made.Inside.Length; i += 3) (made.Inside[i + 1], made.Inside[i + 2]) = (made.Inside[i + 2], made.Inside[i + 1]);
        // What DD2's close-up needs to know of it in every pose: how far it reaches over whoever stands before it, how far to the other side, and how high it is.
        // While it is struck it still counts as it stands at rest, and as somewhat wider than its clip is: the blow throws it back.
        var rests = bones.Extent("idle", null, .5f);
        made.Poses = new Dictionary<string, (float, float, float)>(StringComparer.Ordinal) { [Rests] = rests };
        (float Reach, float Behind, float High) Most(string action, string pose, float soon, float late)
        {
            var (one, other) = (bones.Extent(action, pose, soon), bones.Extent(action, pose, late));
            return (Mathf.Max(one.Reach, other.Reach), Mathf.Max(one.Behind, other.Behind), Mathf.Max(one.High, other.High));
        }
        foreach (var (pose, action, soon, late) in new[] { ("defend", "hurt", .15f, .5f), ("death", "death", .15f, .4f) })
        {
            var most = Most(action, "defend", soon, late);
            made.Poses[pose] = (rests.Reach, Mathf.Max(rests.Behind, most.Behind) + Thrown, Mathf.Max(rests.High, most.High));
        }
        foreach (string deed in bones.Score.Deeds.Keys) made.Poses[deed] = Most("melee", deed, BossLife.Lands + .02f, .5f);
        bones.Step(now);
        fixed (Vector3* points = made.Points, normals = made.Normals, around = made.Around) bones.Shape(0, bones.Corners, (float*)points, (float*)normals, (float*)around);
        return made;
    }

    // One thing a frame: its pictures alone are forty megabytes. Only the paint has to wait for a fight.
    private bool Wake()
    {
        if (_bones == null && _waking.IsCompleted)
        {
            Hand(_waking.GetAwaiter().GetResult());
            _waking = null;
            return false;
        }
        return _stock.Bring(_name) && _bones != null;
    }

    private void Hand(Made made)
    {
        using var _ = FrameTally.Time("a boss's mesh");
        var bones = made.Bones;
        (_points, _normals, _around) = (made.Points, made.Normals, made.Around);
        _mesh = new Mesh { name = _name, hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 };
        _mesh.MarkDynamic();
        _mesh.vertices = _points;
        _mesh.normals = _normals;
        _mesh.uv = made.Uv;
        _mesh.colors32 = made.Red;
        _mesh.triangles = bones.Triangles;
        _mesh.bounds = new Bounds(BossPaint.Middle + new Vector3(0f, bones.Score.Tall * .5f, 0f), Vector3.one * bones.Score.Tall * 4f);   // no clip leaves it
        _contour = new Mesh { name = _name + " line", hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 };
        _contour.MarkDynamic();
        _contour.vertices = _around;
        _contour.normals = _normals;
        _contour.uv = new Vector2[bones.Corners];
        _contour.triangles = made.Inside;
        _contour.bounds = _mesh.bounds;
        _shaping = new SharedWork(Shares, Shape, Helpers);
        _life = _bones = bones;
        _poses = made.Poses;
        Plugin.Log.LogInfo($"[drawn] {_name} in 3D with {bones.Score.Deeds.Count + 3} moves of his own, {_points.Length} vertices and {bones.Triangles.Length / 3} triangles");
    }

    /// <summary>One more step towards being ready, before anybody sees it. True once it is.</summary>
    internal bool Warm()
    {
        if (_broken) return false;
        try { return _stock != null ? Wake() : Built(); }
        catch (Exception e) { _broken = true; Warn(e); return false; }
    }

    /// <summary>It is still being read, and nothing has gone wrong so far.</summary>
    internal bool Coming => !_broken && (_stock != null || _reading != null);

    /// <summary>The same, and whether there was anything to do: enough for one frame.</summary>
    internal bool Steps()
    {
        int before = Done;
        Warm();
        return Done != before;
    }

    private int Done => (_mesh != null ? 1 : 0) + (_stock?.Steps ?? 0);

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

        _points = new Vector3[motion.UV.Length / 2];
        var uv = new Vector2[_points.Length];
        for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(motion.UV[i * 2], motion.UV[i * 2 + 1]);
        _mesh = new Mesh { name = _name, hideFlags = HideFlags.HideAndDontSave };
        _mesh.MarkDynamic();
        for (int i = 0, j = 0; i < _points.Length; i++, j += 3) _points[i] = new Vector3(motion.Poses[0][j], motion.Poses[0][j + 1], motion.Poses[0][j + 2]);
        _mesh.vertices = _points;
        _mesh.uv = uv;
        _mesh.triangles = motion.Indices;
        _mesh.bounds = new Bounds(new Vector3(0f, .6f, 0f), Vector3.one * 5f);      // no pose leaves it
        _shaping = new SharedWork(Shares, Shape, Helpers);
        _life = life;
        Plugin.Log.LogInfo($"[drawn] {_name} in 3D, {_points.Length} vertices and {motion.Indices.Length / 3} triangles");
    }

    /// <summary>The mesh is what is seen, not DD1's drawing.</summary>
    internal bool Lives => _mesh != null && _life != null;

    /// <summary>It steps into its blows and falls by itself.</summary>
    internal bool HasBones => _bones != null;

    /// <summary>How far behind its place it stands.</summary>
    internal float Back => _bones?.Score.Back ?? 0f;

    /// <summary>How long its fall is seen, where that is longer than DD1's.</summary>
    internal float? Falls => _bones?.Falls;

    private const string Rests = "";
    private const float Thrown = .3f;
    private Dictionary<string, (float Reach, float Behind, float High)> _poses;

    /// <summary>In this pose of DD1's: how far its arms and weapons are before its place, how far all of it goes to the other side, and how high it is at the most.</summary>
    internal (float Reach, float Behind, float High) Room(string pose)
    {
        if (_poses == null) return (0f, 1f, _height * 1.04f);
        var (reach, behind, high) = _poses.TryGetValue(pose ?? Rests, out var room) ? room : _poses[Rests];
        return (reach - Back, behind + Back, high);
    }

    internal void LetGo(float at) => _life?.LetGo(at);

    /// <summary>A blow meets it. What runs through its body comes on top of the throw.</summary>
    /// <param name="at">When the weapon is there.</param>
    internal void Struck(float at, BlowKind kind, float share, bool crit, bool blocked, bool kill)
    {
        var (heights, degrees) = BlowRules.ThrowBoss(kind, share, crit, blocked, _height);
        _round = -_round;
        _life?.Struck(at, heights, degrees, BlowRules.Stands(kind, crit, kill), kind, _round);
    }

    private int _round = 1;

    /// <summary>It waits for another turn in this fight, and comes back as if it had never moved.</summary>
    internal void Rest()
    {
        _shaping?.Finish();
        _life?.Reset();
    }

    /// <summary>The fight is over, and it is kept for the next one.</summary>
    internal void Undress() => _stock?.Undress();

    /// <summary>
    /// As soon as it is known what it does in this frame, the processor's other threads begin with its eighty thousand corners. By the time
    /// a camera asks for them (<see cref="Draw"/>) they are there.
    /// </summary>
    internal void BeginPose(string action, string pose, float since)
    {
        try { if (Lives && !_broken) Foresee(action, pose, since); }
        catch (Exception e) { Release(); Warn(e); }
    }

    private void Foresee(string action, string pose, float since)
    {
        if (_frame == Time.frameCount) return;
        _shaping.Finish();                       // the last picture of it was not wanted after all
        _frame = Time.frameCount;
        _life.Act(action, pose, since);
        _life.Step(Time.unscaledTime);
        _shaping.Begin();
    }

    // Once a frame, whichever camera asks first.
    private void Pose(string action, string pose, float since)
    {
        Foresee(action, pose, since);
        if (!_shaping.Open) return;
        _shaping.Finish();
        const MeshUpdateFlags AsItIs = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
        _mesh.SetVertices(_points, 0, _points.Length, AsItIs);
        if (_bones != null)
        {
            _mesh.SetNormals(_normals, 0, _normals.Length, AsItIs);
            _contour.SetVertices(_around, 0, _around.Length, AsItIs);
        }
        _life.Act(action, pose, since);          // what has come up since the frame began is seen from the next one on
    }

    private unsafe void Shape(int part)
    {
        int from = (int)((long)_points.Length * part / Shares), to = (int)((long)_points.Length * (part + 1) / Shares);
        fixed (Vector3* points = _points, normals = _normals, around = _around) _life.Shape(from, to, (float*)points, (float*)normals, (float*)around);
    }

    /// <summary>False keeps DD1's drawing visible while loading or if this one figure fails.</summary>
    /// <param name="pose">DD1's pose that stands for what it does: a figure with a skeleton has a clip for each.</param>
    /// <param name="lit">How much of the place's light is left. The other kind has it in its light already.</param>
    internal bool Draw(string action, string pose, float since, Vector3 feet, HeroLight light, float lit, float seen, Camera camera, int layer)
    {
        try
        {
            if (_stock != null)
            {
                if (_broken || !Wake()) return false;
                if (seen <= .004f) return true;
                Pose(action, pose, since);
                _stock.Paint.Draw(_mesh, _contour, feet, _bones.Score.Size, _height, light, lit, seen, camera, layer);
                return true;
            }
            light = light.Dimmed(lit);
            if (_broken || !Built()) return false;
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

    // The older kind: all but its picture was done in the background.
    private bool Built()
    {
        if (_reading == null) return _life != null;
        if (!_reading.IsCompleted || !PaintReady()) return false;
        var (motion, life, picture) = _reading.GetAwaiter().GetResult();
        _reading = null;
        Build(motion, life, picture);
        return true;
    }

    private static void Warn(Exception e) => Plugin.Log.LogWarning("[drawn] Using DD1's boss drawing: " + e.Message);

    internal void Release()
    {
        try { _shaping?.Finish(); }
        catch (Exception e) { Warn(e); }
        if (_mesh != null) Object.Destroy(_mesh);
        if (_contour != null) Object.Destroy(_contour);
        if (_fade != null) Object.Destroy(_fade);
        if (_solid != null) Object.Destroy(_solid);
        if (_picture != null) Object.Destroy(_picture);
        _stock?.LetGo();
        _reading = null;
        (_stock, _waking, _bones, _shaping, _life) = (null, null, null, null, null);
        (_points, _normals, _around) = (null, null, null);
    }
}
