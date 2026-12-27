using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Assets.Code.Actor;
using Assets.Code.Combat;
using Assets.Code.Rendering.MaterialPropertyBlocks;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Presentation;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

/// <summary>Attaches an owner's animated export to its separate test hero, in both crawl and combat.</summary>
internal sealed class ExportedHeroes : MonoBehaviour
{
    internal sealed class Pack
    {
        internal GltfModel Model;
        internal Dictionary<string, byte[]> Images;
        internal Dictionary<string, (PaintedPicture Base, PaintedPicture Ink)> Painted;
        internal WalkMotion Walk;
        internal Piece[] Pieces;
        internal readonly Dictionary<string, Texture2D> Textures = new();
    }

    internal sealed class Piece
    {
        internal string Name;
        internal int Material;
        internal Vector3[] Points, Normals;
        internal Vector2[] Uv;
        internal Color[] Colors;
        internal BoneWeight[] Weights;
        internal int[] Triangles;
        internal Mesh Mesh;

        internal static Piece From(GltfModel.Primitive p)
        {
            int count = p.VertexCount;
            var piece = new Piece { Name = p.Mesh, Material = p.Material, Triangles = p.Triangles,
                Points = new Vector3[count], Normals = p.Normals == null ? null : new Vector3[count], Uv = p.Uv == null
                ? null : new Vector2[count], Colors = new Color[count], Weights = new BoneWeight[count] };
            for (int i = 0; i < count; i++)
            {
                piece.Points[i] = new Vector3(p.Positions[i * 3], p.Positions[i * 3 + 1], p.Positions[i * 3 + 2]);
                if (p.Normals != null)
                    piece.Normals[i] = new Vector3(p.Normals[i * 3], p.Normals[i * 3 + 1], p.Normals[i * 3 + 2]);
                if (p.Uv != null) piece.Uv[i] = new Vector2(p.Uv[i * 2], p.Uv[i * 2 + 1]);
                piece.Colors[i] = new Color(1f, 0f, 0f, 1f);
                piece.Weights[i] = Weight(p, i);
            }
            return piece;
        }

        private static BoneWeight Weight(GltfModel.Primitive p, int i)
        {
            if (p.Joints == null || p.Weights == null) return new BoneWeight { boneIndex0 = 0, weight0 = 1f };
            float sum = p.Weights[i * 4] + p.Weights[i * 4 + 1] + p.Weights[i * 4 + 2] + p.Weights[i * 4 + 3];
            if (sum <= 0f) return new BoneWeight { boneIndex0 = 0, weight0 = 1f };
            return new BoneWeight { boneIndex0 = p.Joints[i * 4], boneIndex1 = p.Joints[i * 4 + 1],
                boneIndex2 = p.Joints[i * 4 + 2], boneIndex3 = p.Joints[i * 4 + 3], weight0 = p.Weights[i * 4] / sum,
                weight1 = p.Weights[i * 4 + 1] / sum, weight2 = p.Weights[i * 4 + 2] / sum,
                weight3 = p.Weights[i * 4 + 3] / sum };
        }

        internal Mesh Shared(Matrix4x4[] binds)
        {
            if (Mesh != null) return Mesh;
            var mesh = new Mesh { name = "Vilhelm " + Name, hideFlags = HideFlags.DontUnloadUnusedAsset,
                indexFormat = IndexFormat.UInt32, vertices = Points };
            if (Normals != null) mesh.normals = Normals;
            if (Uv != null) mesh.uv = Uv;
            mesh.colors = Colors;
            mesh.boneWeights = Weights;
            mesh.bindposes = binds;
            mesh.triangles = Triangles;
            mesh.RecalculateBounds();
            if (Normals == null) mesh.RecalculateNormals();
            Points = (Normals = null);
            Uv = null;
            Colors = null;
            Weights = null;
            Triangles = null;
            return Mesh = mesh;
        }
    }

    private static (PaintedPicture Base, PaintedPicture Ink)? ReadPainted(string folder, string image)
    {
        string text = Path.Combine(folder, Path.GetFileNameWithoutExtension(image));
        string paint = text + ".base.dd3t";
        string ink = text + ".ink.dd3t";
        if (!PackFiles.Exists(paint) || !PackFiles.Exists(ink)) return null;
        return (Read(paint), Read(ink));
        static PaintedPicture Read(string file)
        {
            using var stream = new BufferedStream(PackFiles.OpenRead(file), 1048576);
            return PaintedPicture.Read(stream);
        }
    }
    internal sealed class WalkMotion
    {
        public string Clip { get; set; }
        public float Duration { get; set; }
        public float[] Distances { get; set; }
    }
    private static Task<Pack> _reading;
    private static Pack _pack;
    private static string _path;
    private static bool _failed;
    private float _next;

    internal static void Prepare()
    {
        string path = SoulsHeroClasses.ModelPath;
        if (_path != path) { _path = path; _reading = null; _pack = null; _failed = false; }
        if (_pack != null || _failed || _reading != null || !File.Exists(path)) return;
        string paint = SystemInfo.SupportsTextureFormat(TextureFormat.BC7)
            ? Path.Combine(ExpeditionViewStage.PaintedRoot, "sir_vilhelm") : null;
        _reading = Task.Run(delegate 
        {
            var model = GltfModel.Load(path);
            foreach (var clip in VilhelmMoves.Clips)
                if (!model.Animations.Any(a => a.Name == clip)) throw new FormatException("Missing Vilhelm animation " + clip);
            float num = ExportedGrip.Seat(model);
            if (num > 0f)
                Plugin.Log.LogInfo($"[vilhelm] the export mounts his sword {num:0} degrees out of his grip; it now sits in it");
            var own = new Dictionary<string, byte[]>();
            var painted = new Dictionary<string, (PaintedPicture, PaintedPicture)>();
            foreach (var picture in model.Materials.Select(m => m.BaseColor).Where(p => p != null).Distinct())
            {
                try
                {
                    if (paint != null && ReadPainted(paint, picture) is { } both) { painted[picture] = both; continue; }
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogWarning("[vilhelm] painted " + Path.GetFileName(picture) + ": " + ex.Message
                        + "; using the export's own");
                }
                if (new FileInfo(picture).Length > 16777216) throw new FormatException("Oversized hero texture");
                own[picture] = File.ReadAllBytes(picture);
            }
            WalkMotion walk = null;
            string text = Path.Combine(Path.GetDirectoryName(path), "motion.json");
            if (File.Exists(text))
            {
                if (new FileInfo(text).Length > 65536) throw new FormatException("Oversized walk calibration");
                walk = JsonConvert.DeserializeObject<WalkMotion>(File.ReadAllText(text));
                if (walk?.Clip != "a002_020000" || walk.Distances == null || walk.Distances.Length > 512
                    || !model.Animations.Any(a => a.Name == walk.Clip && Math.Abs(a.Duration - walk.Duration) < 0.01f))
                    throw new FormatException("Invalid native walk clip");
                ExportedHeroMotion.AdvanceWalkByMotion(0f, 0f, 100f, walk.Duration, walk.Distances);
            }
            if (walk == null && model.Animations.Any(a => a.Name == "a002_020000"))
                throw new FormatException("Native walk calibration is missing");
            var pieces = model.Primitives.Select(p => 
            {
                if (p.Material < 0 || p.Material >= model.Materials.Count) return Piece.From(p);
                var materialInfo = model.Materials[p.Material];
                return !materialInfo.Mask ? Piece.From(materialInfo.DoubleSided ? p.WithBackFaces() : p) : null;
            }).ToArray();
            return new Pack { Model = model, Images = own, Painted = painted, Walk = walk, Pieces = pieces };
        });
    }

    internal static Pack Data()
    {
        Prepare();
        if (_pack != null || _failed || _reading == null || !_reading.IsCompleted) return _pack;
        try { _pack = _reading.GetAwaiter().GetResult(); }
        catch (Exception e) { _failed = true; Plugin.Log.LogError("[vilhelm] private model: "+e.Message); }
        return _pack;
    }

    private void Update()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime+.25f;
        foreach (var actor in Dd2Figures.All)
            if (SoulsHeroClasses.IsVilhelm(actor) && actor.GetComponent<ExportedHeroModel>() == null)
                actor.gameObject.AddComponent<ExportedHeroModel>().Actor = actor;
    }
}

[DefaultExecutionOrder(32500)]
internal sealed class ExportedHeroModel : MonoBehaviour
{
    internal ActorBhv Actor;
    internal bool Ready { get; private set; }
    internal string SampledClip { get; private set; }
    internal float SampledTime { get; private set; }
    internal bool FlameVisible => _flame?.Visible==true;
    internal int FlameParticles => _flame?.ParticleCount ?? 0;
    internal bool FlameMaterialReady => _flame?.MaterialReady==true;
    internal bool NativeWalkReady => _walk!=null;
    internal bool BorrowedCastRim => _renderers.Any(r => r!=null && (r.sharedMaterial.IsKeywordEnabled("_RIM") || r.sharedMaterial.IsKeywordEnabled("_SOFT_RIM")));
    internal int SampledFrame { get; private set; }
    internal float BodyHeight => _root != null ? _root.transform.TransformVector(Vector3.up*_bodyHeight).magnitude : 0;
    private GameObject _root;
    private Transform[] _nodes;
    private GltfModel _model;
    private ExportedHeroes.WalkMotion _walk;
    private Dictionary<string,GltfModel.Clip> _clips;
    private readonly List<UnityEngine.Object> _made = new();
    private readonly Dictionary<Renderer,bool> _hidden = new();
    private Animator _animator;
    private CombatActorBhv _combat;
    private string _skill;
    private readonly List<SkinnedMeshRenderer> _renderers = new();
    private readonly ExportedHeroClock _clock = new();
    private readonly HashSet<MaterialPropertyBhv> _castBlocks=new();
    private readonly MaterialPropertyOverride[] _castPalette={ new("_RIM",false,true),new("_UseRim",0f),new("_RimLight",0f),
        new("_SOFT_RIM",false,true),new("_Use_Soft_Rim",0f),new("_Soft_Rim_Blend",0f) };
    private VilhelmBlackflame _flame, _handFlame, _looseFlame;
    private AnimatorCullingMode _culling;
    private Vector3[] _fromPosition, _restPosition, _position;
    private Quaternion[] _fromRotation, _restRotation, _rotation;
    private string _state;
    private float _stateAt, _blendAt, _retryAt, _bodyHeight, _scanAt, _walkClock;

    private HeroGait _gait;
    private readonly Transform[] _leftArm = new Transform[3];
    private Transform _carrier, _fingers;
    private Transform[] _chest = Array.Empty<Transform>(), _head = Array.Empty<Transform>();
    private Vector3 _looks;
    private readonly float[] _sample = new float[4];
    private bool _failed;

    private void Update()
    {
        if (Ready || _failed || Actor == null || Actor.IsLoading || Time.unscaledTime < _retryAt) return;
        _retryAt = Time.unscaledTime+.25f;
        var pack = ExportedHeroes.Data();
        if (pack == null) return;
        _animator = Actor.GetCurrentAnimator();
        var candidates = _animator?.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .Where(r => r.sharedMesh != null && r.bones.Length > 20).ToArray();
        var body = candidates?.Where(r => r.enabled && r.gameObject.activeInHierarchy)
            .OrderByDescending(r => r.sharedMesh.vertexCount).FirstOrDefault();
        if (body == null || body.bounds.size.y < .1f) return;
        try { Build(pack,body); }
        catch (Exception e) { _failed = true; Plugin.Log.LogError("[vilhelm] model build: "+e); Release(); }
    }

    private void Build(ExportedHeroes.Pack pack, SkinnedMeshRenderer body)
    {
        var watch = Stopwatch.StartNew();
        _model = pack.Model;
        _walk = pack.Walk;
        _clips = _model.Animations.GroupBy(c => c.Name).ToDictionary(g => g.Key,g => g.First());
        _root = new GameObject("DD3 Sir Vilhelm");
        _root.layer = body.gameObject.layer;
        _nodes = _model.Nodes.Select(n => new GameObject(n.Name).transform).ToArray();
        for (int i=0;i<_nodes.Length;i++)
        {
            var n = _model.Nodes[i]; var t = _nodes[i];
            t.SetParent(n.Parent >= 0 ? _nodes[n.Parent] : _root.transform,false);
            t.localPosition = V(n.Translation); t.localRotation = Q(n.Rotation); t.localScale = V(n.Scale);
            t.gameObject.layer = body.gameObject.layer;
        }
        var bones = _model.Joints.Select(i => _nodes[i]).ToArray();
        var binds = _model.InverseBind.Select(Matrix).ToArray();
        var materials = new Dictionary<int,Material>();
        for (int part = 0; part < _model.Primitives.Count; part++)
        {
            var p = _model.Primitives[part];
            var info = p.Material >= 0 && p.Material < _model.Materials.Count ? _model.Materials[p.Material] : null;
            var texture = Texture(info?.BaseColor, pack);
            if (pack.Pieces[part] == null)
            {
                if (info != null && info.Mask && texture != null && texture.isReadable)
                {
                    var pixels = texture.GetPixels32();
                    int width = texture.width;
                    int height = texture.height;
                    p = p.CutOut((u, v) => (float)(int)pixels[Mathf.Clamp((int)((v - Mathf.Floor(v)) * (float)height), 0,
                        height - 1) * width + Mathf.Clamp((int)((u - Mathf.Floor(u)) * (float)width), 0,
                        width - 1)].a / 255f, info.Cutoff);
                }
                pack.Pieces[part] = ExportedHeroes.Piece.From(info != null && info.DoubleSided ? p.WithBackFaces() : p);
            }
            var mesh = pack.Pieces[part].Shared(binds);
            if (!materials.TryGetValue(p.Material, out var material))
            {
                material = new Material(body.sharedMaterial) { name = "Vilhelm " + info?.Name };
                if (material.HasProperty("_Base")) material.SetTexture("_Base", texture ?? Texture2D.whiteTexture);
                if (material.HasProperty("_Ink")) material.SetTexture("_Ink", Ink(info?.BaseColor, texture, pack));
                if (material.HasProperty("_MainTex"))
                    material.SetTexture("_MainTex", texture ?? Texture2D.whiteTexture);
                materials[p.Material] = material;
                _made.Add(material);
            }
            var obj2 = new GameObject(p.Mesh);
            obj2.layer = body.gameObject.layer;
            obj2.transform.SetParent(_root.transform, worldPositionStays: false);
            var renderer = obj2.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;
            renderer.sharedMaterial = material;
            renderer.bones = bones;
            renderer.rootBone = bones.FirstOrDefault() ?? _root.transform;
            renderer.updateWhenOffscreen = true;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderers.Add(renderer);
        }
        var extent = _model.Extent(p => !p.Mesh.Contains("Onyx"));
        _bodyHeight = extent.Height;
        _root.transform.localScale = Vector3.one*(body.bounds.size.y/Mathf.Max(.01f,_bodyHeight));
        Transform N(string name) => _nodes.FirstOrDefault(t => t.name == name);
        Transform D(string name) => body.bones.FirstOrDefault(t => t != null && t.name == name);
        Vector3 Forward(Transform left,Transform right)
        {
            if (left == null || right == null) return Vector3.forward;
            var f = Vector3.Cross(right.position-left.position,Vector3.up); f.y=0;
            return f.sqrMagnitude>.001f ? f.normalized : Vector3.forward;
        }
        _root.transform.rotation = Quaternion.FromToRotation(Forward(N("L_Thigh"),N("R_Thigh")),Forward(D("l_Leg_HipSHJnt"),D("r_Leg_HipSHJnt")));
        var ground = D("TrajectorySHJnt") ?? Actor.transform;
        _root.transform.position = new Vector3(body.bounds.center.x,ground.position.y-extent.Bottom*_root.transform.localScale.y,body.bounds.center.z);
        _root.transform.SetParent(ground,true);
        _fromPosition = new Vector3[_nodes.Length]; _fromRotation = new Quaternion[_nodes.Length];
        _position = new Vector3[_nodes.Length]; _rotation = new Quaternion[_nodes.Length];
        _restPosition = _model.Nodes.Select(n => V(n.Translation)).ToArray();
        _restRotation = _model.Nodes.Select(n => Q(n.Rotation)).ToArray();
        _gait = MakeGait();
        (_leftArm[0], _leftArm[1], _leftArm[2]) = (N("L_UpperArm"), N("L_Forearm"), N("L_Hand"));
        (_carrier, _fingers) = (N("Master"), N("L_Finger2"));
        _chest = new[] { N("Spine"), N("Spine1"), N("Spine2") }.Where(t => t != null).ToArray();
        _head = new[] { N("Neck"), N("Head") }.Where(t => t != null).ToArray();
        // As he was modelled he looks straight ahead: that says which way a turned head looks.
        if (_head.Length > 0) _looks = Quaternion.Inverse(_head[_head.Length - 1].rotation) * Forward(N("L_Thigh"), N("R_Thigh"));
        _culling = _animator.cullingMode; _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        Ready = true;
        int weapon=Array.FindIndex(_model.Joints,i => _nodes[i].name=="R_Weapon");
        if (weapon>=0) _flame=VilhelmBlackflame.Create(_nodes[_model.Joints[weapon]],_model,Matrix(_model.InverseBind[weapon]));
        if (_leftArm[2]!=null)
        {
            _handFlame=VilhelmBlackflame.InHand(_leftArm[2],_fingers!=null ? _fingers.localPosition*.8f : Vector3.zero);
            _looseFlame=VilhelmBlackflame.Loose(_root.transform);
        }
        HideDonor();
        Plugin.Log.LogInfo($"[vilhelm] native model ready for actor {Actor.GetActorGuid()} in {watch.ElapsedMilliseconds} ms, {pack.Painted.Count} painted pictures: {_model.Primitives.Count} meshes, {_model.TriangleCount} triangles, {_nodes.Length} nodes, {_clips.Count} original clips; body {_bodyHeight:0.00}m");
    }

    private void LateUpdate()
    {
        if (!Ready || _animator == null) return;
        bool stage = HeroStage.Owns(Actor);
        if (stage && !HeroStage.Presenting) return;
        HideDonor();
        // Native controllers only discover their prefab renderers. Apply their picture
        // overrides to the added meshes too, preserving the export's textures.
        foreach (var block in Actor.MaterialPropertyBlocks)
            if (block != null && block.isActiveAndEnabled) foreach (var renderer in _renderers) block.Apply(renderer,false,false);
        float now = stage ? Time.unscaledTime : Time.time;
        var moment = stage ? ExportedHeroClock.Standing : _clock.Read(Actor, _animator);
        if (moment.Name != _splitOf) (_splitOf, _split) = (moment.Name, ExportedMoveset.Split(moment.Name, "crusader"));
        var (move, part) = _split;
        if (moment.Timeline && part == "") part = "action";
        bool impact = move.Contains("impact"), death = move.Contains("death");
        var actor = Dd2Api.Actor(Actor.GetActorGuid());
        string selected = VilhelmKit.Find(actor?.GetSelectedSkillId())?.Key;
        string action = stage ? null : PerformedSkill?.Key;
        if (move == "idle") _skill = null;
        else if (action != null || selected != null) _skill = action ?? selected;
        KeepCastPalette(!stage && _skill == "blackflame" && !impact && !death);

        bool walking = stage && Mathf.Abs(HeroStage.WalkDistancePixels) > .0001f;
        bool seated = stage && !walking && _gait != null && HeroStage.Camping;
        string state = seated ? "camp" : !stage ? moment.Name : !walking ? "idle"
            : HeroStage.WalkDistancePixels < 0f != HeroStage.TurnedBack > 0.5f ? "walk-back" : "walk-forward";
        bool resting = stage || move == "idle";
        var strike = resting || impact || death ? null : VilhelmMoves.Of(_skill);
        bool struck = strike != null && part is "action" or "recover";
        bool changed = state != _state || _skill != _posed;
        if (changed)
        {
            if (walking) _gait?.Begin(HeroStage.WalkDistancePixels, Time.unscaledDeltaTime);
            for (int i = 0; i < _nodes.Length; i++) { _fromPosition[i] = _nodes[i].localPosition; _fromRotation[i] = _nodes[i].localRotation; }
            // DD2 changes from the drawn-back stance to the blow in one picture: his sword must be there as soon.
            _blendFor = struck && part == "action" ? .05f : .15f;
            _blendAt = _state == null ? now - _blendFor : now;
            (_stateAt, _state, _posed) = (now, state, _skill);
        }

        float since = !struck ? now - _stateAt : moment.Timeline ? moment.Since : part == "recover" ? 1f + 2f * moment.Progress : moment.Progress;
        float total = struck && moment.Timeline ? moment.Total : 3f;
        var (clipName, t) = walking ? Walked(HeroStage.WalkDistancePixels)
            : resting ? (VilhelmMoves.Stance, -1f)
            : impact || death ? Timed(impact ? VilhelmMoves.Struck : VilhelmMoves.Falls, part, moment.Progress, impact ? .65f : 1f)
            : _skill == "heal" ? Prayed(part, moment.Progress)
            : strike == null ? (VilhelmMoves.Stance, -1f)
            : struck ? strike.Struck(since, total) : strike.Drawn(since);
        if (!_clips.TryGetValue(clipName, out var clip)) return;
        if (t < 0f) t = Time.unscaledTime % Mathf.Max(.01f, clip.Duration);
        SampledClip = clipName; SampledTime = t;
        if (changed) Plugin.Log.LogInfo($"[vilhelm pose] {Actor.GetActorGuid()} {state}; {_skill ?? "stance"} -> {clipName} at {t:0.000}s; {part} {moment.Progress:0.00}; timeline={moment.Timeline}");
        float blend = Mathf.SmoothStep(0, 1, Mathf.Clamp01((now - _blendAt) / _blendFor));
        SetPose(clip, t, blend);
        if (walking) _gait?.Pose(HeroStage.WalkDistancePixels, Time.unscaledDeltaTime, blend);
        if (seated) _gait.Sit(_leftArm[0], _leftArm[1], _leftArm[2], blend);
        var hand = strike == null ? default : DarkHandPose.Of(_skill, struck, since, total);
        LayDarkHand(hand, struck ? 1f : blend);
        if (!stage && Time.unscaledTime >= _buffAt)
        {
            _buffAt = Time.unscaledTime + .2f;
            _burning = actor?.BuffContainer?.GetInstances().Any(b => b.Definition.Id is "cru_radiance_melee_bonus" or "cru_radiance_u_melee_bonus") == true;
            _sigils = actor?.TokenContainer?.GetNumberOfTokensWithId(VilhelmKit.Sigil, false) ?? 0;
        }
        bool ignition = struck && VilhelmMoves.Ignites(_skill, t);
        _flame?.Update(!stage && _burning || ignition ? 1f : 0f, ignition, Time.unscaledDeltaTime);
        _handFlame?.Update(stage ? 0f : Mathf.Max(hand.Fire, .6f * _sigils / VilhelmKit.SigilLimit), struck && hand.Fire > .9f, Time.unscaledDeltaTime);
        _looseFlame?.Update(0f, false, Time.unscaledDeltaTime);
        if (struck) LetFlame(changed ? 0f : _flowed, since, total, _combat?.CurrentSkillPresentation?.TargetActors);
        _flowed = since;
        SampledFrame = Time.frameCount;
        if (SoulsHeroClasses.Checking) Ui.VilhelmCombatCheck.ObserveModel(this);
    }

    private string _splitOf, _posed;
    private (string Move, string Part) _split = ("", "");
    private float _blendFor = .15f, _buffAt, _combatAt, _flowed;
    private bool _burning;
    private int _sigils;

    // In a fight his side stands on the left and strikes to the right, however far his stance turns him to the viewer.
    private static readonly Vector3 Foe = Vector3.right;

    /// <summary>Lays the pose of the Dark Hand over the clip: his step, the turn of his chest, the arm, and a palm that
    /// opens towards the foe.</summary>
    private void LayDarkHand(DarkHandPose at, float weight)
    {
        var (upper, fore, hand) = (_leftArm[0], _leftArm[1], _leftArm[2]);
        if (at.Weight <= 0f || weight <= 0f || upper == null || fore == null || hand == null) return;
        Vector3 ahead = Foe, up = Vector3.up, left = Vector3.Cross(Foe, Vector3.up);
        float arm = Vector3.Distance(upper.position, fore.position) + Vector3.Distance(fore.position, hand.position);
        if (_carrier != null) _carrier.position += ahead * (at.Step * arm * weight);
        foreach (var bone in _chest) bone.Rotate(up, at.Twist * weight / _chest.Length, Space.World);
        var target = upper.position + (ahead * at.Ahead + up * at.Up + left * at.Out) * arm;
        HeroGait.Bend(upper, fore, hand, Vector3.Lerp(hand.position, target, at.Weight * weight), left * .6f - up - ahead * .3f);
        // The sword's clips look after the sword; here he looks at the one he reaches for, a little to the viewer's side.
        foreach (var bone in _head)
        {
            var last = _head[_head.Length - 1];
            var turn = Quaternion.FromToRotation(last.rotation * _looks, (ahead - left * .35f - up * .06f).normalized);
            bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, (bone == last ? .85f : .4f) * at.Weight * weight) * bone.rotation;
        }
        if (_fingers == null) return;
        var opened = Quaternion.FromToRotation(_fingers.position - hand.position, up * .9f + ahead * .45f) * hand.rotation;
        hand.rotation = Quaternion.Slerp(hand.rotation, opened, at.Weight * weight * Mathf.Clamp01(at.Ahead * 1.2f));
    }

    /// <summary>Flame that leaves him between two moments of a skill: the serpent runs along the ground to everyone it
    /// strikes; the hand bursts, and what it takes out of its victim streams into it.</summary>
    private void LetFlame(float before, float since, float total, IReadOnlyList<CombatActorBhv> targets)
    {
        if (_looseFlame == null || targets == null || targets.Count == 0 || _skill is not ("serpent" or "hand")) return;
        var up = Vector3.up;
        float size = BodyHeight, ground = _root.transform.parent.position.y;
        var ahead = Foe;
        if (_skill == "hand")
        {
            if (_leftArm[2] == null) return;
            var palm = _leftArm[2].position;
            if (before < .06f && since >= .06f) _looseFlame.Let(palm, ahead * (size * .5f), size * .30f, .45f, 8);
            for (float moment = Mathf.Max(.12f, Mathf.Ceil(before / .04f) * .04f); moment <= Mathf.Min(since, total - 1.5f); moment += .04f)
            {
                var victim = targets[0].transform.position + up * (size * UnityEngine.Random.Range(.35f, .8f));
                const float way = .4f;
                _looseFlame.Let(victim, (palm - victim) / way, size * .13f, way);
            }
            return;
        }
        var start = _root.transform.position + ahead * (size * .45f);
        var end = targets.Select(t => t.transform.position).OrderByDescending(p => Vector3.Dot(p, ahead)).First() + ahead * (size * .2f);
        float leaves = VilhelmMoves.Of("serpent").Lag;
        const float run = .32f, step = .045f;
        for (float way = Mathf.Ceil(Mathf.Clamp01((before - leaves) / run) / step) * step; way < Mathf.Clamp01((since - leaves) / run); way += step)
        {
            var at = Vector3.Lerp(start, end, way);
            at = new Vector3(at.x, ground, at.z) + Vector3.forward * (Mathf.Sin(way * 10f) * size * .07f);
            _looseFlame.Let(at + up * (size * .10f), up * (size * .35f), size * Mathf.Lerp(.24f, .36f, way), .6f, 2);
        }
        if (before - leaves < run && since - leaves >= run)
            foreach (var victim in targets) _looseFlame.Let(victim.transform.position + up * (size * .35f), up * (size * .6f), size * .38f, .7f, 7);
    }

    /// <summary>The skill of his own that DD2 shows him perform right now.</summary>
    internal VilhelmKit.Skill PerformedSkill
    {
        get
        {
            if (_combat == null && Time.unscaledTime >= _combatAt)
            {
                _combatAt = Time.unscaledTime + .5f;
                _combat = Dd2Figures.Fighting.FirstOrDefault(c => c.CachedActorBhv == Actor);
            }
            return VilhelmKit.Find(_combat?.CurrentSkillPresentation?.SkillId);
        }
    }

    private (string, float) Walked(float pixels)
    {
        string name = _walk?.Clip ?? "a002_004000";
        if (!_clips.TryGetValue(name, out var clip)) return (name, 0f);
        float duration = Mathf.Max(.01f, clip.Duration);
        _walkClock = _gait != null ? _gait.Arms * duration
            : _walk == null ? ExportedHeroMotion.AdvanceWalk(_walkClock, pixels, 100f, duration)
            : ExportedHeroMotion.AdvanceWalkByMotion(_walkClock, pixels, _root.transform.TransformVector(Vector3.forward).magnitude * 100f, duration, _walk.Distances);
        return (name, _walkClock % duration);
    }

    // Being hit and falling keep to DD2's own parts.
    private (string, float) Timed(string name, string part, float progress, float strike) => _clips.TryGetValue(name, out var clip)
        ? (name, ExportedHeroMotion.TimeInClip(part, progress, 0f, clip.Duration * strike, clip.Duration)) : (name, 0f);

    private (string, float) Prayed(string part, float progress)
    {
        string name = part switch { "antic" => VilhelmMoves.Kneels, "recover" => VilhelmMoves.Rises, _ => VilhelmMoves.Prays };
        return (name, _clips.TryGetValue(name, out var clip) ? progress * clip.Duration : 0f);
    }

    private void SetPose(GltfModel.Clip clip, float t, float blend = 1f)
    {
        for (int i = 0; i < _nodes.Length; i++) (_position[i], _rotation[i]) = (_restPosition[i], _restRotation[i]);
        foreach (var channel in clip.Channels)
        {
            GltfModel.Sample(channel, t, _sample);
            if (channel.Path == 'r') _rotation[channel.Node] = Q(_sample);
            else if (channel.Path == 't') _position[channel.Node] = V(_sample);
            else _nodes[channel.Node].localScale = V(_sample);
        }
        for (int i = 0; i < _nodes.Length; i++)
            if (blend >= 1f) _nodes[i].SetLocalPositionAndRotation(_position[i], _rotation[i]);
            else _nodes[i].SetLocalPositionAndRotation(Vector3.Lerp(_fromPosition[i], _position[i], blend),
                Quaternion.Slerp(_fromRotation[i], _rotation[i], blend));
    }

    private HeroGait MakeGait()
    {
        if (_walk == null || !_clips.TryGetValue(_walk.Clip, out var clip)) return null;
        var root = _root.transform;
        var left = Leg("L");
        var right = Leg("R");
        var body = new Transform[] { N("Pelvis"), N("Spine"), N("Spine2"), N("Head") };
        var toes = new Transform[] { N("L_Toe0"), N("R_Toe0") };
        var master = N("Master");
        if (master == null || body.Concat(toes)
            .Concat(new Transform[] { left.Hip, left.Knee, left.Ankle, right.Hip, right.Knee, right.Ankle })
            .Any(t => t == null))
            return null;
        var legs = new HeroGait.Leg[] { left, right };
        var sums = new Vector4[body.Length];
        var first = new Quaternion[body.Length];
        var centre = Vector3.zero;
        float apart = 0f;
        var lowest = new float[] { float.MaxValue, float.MaxValue };
        for (int moment = 0; moment < 48; moment++)
        {
            SetPose(clip, clip.Duration * (float)moment / 48f);
            var l = root.InverseTransformPoint(left.Hip.position);
            var r = root.InverseTransformPoint(right.Hip.position);
            centre += (l + r) / 96f;
            apart += (r.x - l.x) / 48f;
            for (int side = 0; side < legs.Length; side++)
            {
                var ankle = root.InverseTransformPoint(legs[side].Ankle.position);
                if (!(ankle.y >= lowest[side]))
                {
                    lowest[side] = ankle.y;
                    legs[side].AnkleY = ankle.y;
                    legs[side].FlatRotation = Quaternion.Inverse(root.rotation) * legs[side].Ankle.rotation;
                    var toe = root.InverseTransformPoint(toes[side].position) - ankle;
                    legs[side].ToeLocal = Quaternion.Inverse(legs[side].FlatRotation) * toe;
                    legs[side].FlatToeY = toe.y;
                }
            }
            for (int i = 0; i < body.Length; i++)
            {
                var q = Quaternion.Inverse(root.rotation) * body[i].rotation;
                if (moment == 0) first[i] = q;
                float sign = !(Quaternion.Dot(first[i], q) < 0f) ? 1 : -1;
                sums[i] += new Vector4(q.x, q.y, q.z, q.w) * sign;
            }
        }
        left.Side = (-apart) / 2f;
        right.Side = apart / 2f;
        return new HeroGait(root, master, body, left, right, Vector3.forward, Vector3.right, centre, null, null,
            sums.Select(vector => Quaternion.Normalize(new Quaternion(vector.x, vector.y, vector.z, vector.w))).ToArray());
        HeroGait.Leg Leg(string text) =>
            new HeroGait.Leg { Hip = N(text + "_Thigh"), Knee = N(text + "_Calf"), Ankle = N(text + "_Foot") };
        Transform N(string name) => _nodes.FirstOrDefault(t => t.name == name);
    }

    private void HideDonor()
    {
        if (Time.unscaledTime >= _scanAt)
        {
            _scanAt = Time.unscaledTime+.5f;
            foreach (var renderer in Actor.GetComponentsInChildren<Renderer>(true))
                if ((renderer is SkinnedMeshRenderer || renderer is MeshRenderer) && !renderer.transform.IsChildOf(_root.transform) && !_hidden.ContainsKey(renderer))
                    _hidden.Add(renderer,renderer.enabled);
        }
        foreach (var renderer in _hidden.Keys) if (renderer != null) renderer.enabled=false;
    }

    private static Texture2D Upload(PaintedPicture picture, string name, bool linear)
    {
        var texture2D = new Texture2D(picture.Width, picture.Height, TextureFormat.BC7, picture.Mips, linear);
        texture2D.name = name;
        texture2D.hideFlags = HideFlags.DontUnloadUnusedAsset;
        texture2D.wrapMode = TextureWrapMode.Repeat;
        texture2D.filterMode = FilterMode.Trilinear;
        texture2D.anisoLevel = 4;
        texture2D.LoadRawTextureData(picture.Blocks);
        texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        return texture2D;
    }

    private static Texture2D Texture(string path, ExportedHeroes.Pack pack)
    {
        if (path == null) return null;
        if (pack.Textures.TryGetValue(path, out var cached) && cached != null) return cached;
        if (pack.Painted.TryGetValue(path, out (PaintedPicture, PaintedPicture) painted))
        {
            pack.Textures["ink|" + path] = Upload(painted.Item2, "Vilhelm ink", linear: true);
            return pack.Textures[path] = Upload(painted.Item1, "Vilhelm paint", linear: false);
        }
        if (!pack.Images.TryGetValue(path, out var bytes)) return null;
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32,
            mipChain: true) { hideFlags = HideFlags.DontUnloadUnusedAsset };
        if (!texture.LoadImage(bytes)) throw new FormatException("Invalid hero texture " + path);
        if (texture.width > 4096 || texture.height > 4096) throw new FormatException("Oversized decoded hero texture");
        var pixels = texture.GetPixels32();
        var tone = Enumerable.Range(0, 256).Select(num => (byte)(216.75f * Mathf.Pow((float)num / 255f, 0.6f))).ToArray();
        for (int i = 0; i < pixels.Length; i++)
        {
            var p = pixels[i];
            pixels[i] = new Color32(Paint(p.r), Paint(p.g), Paint(p.b), p.a);
        }
        texture.SetPixels32(pixels);
        texture.Apply(updateMipmaps: true, makeNoLongerReadable: false);
        return pack.Textures[path] = texture;
        byte Paint(byte value) => tone[value];
    }

    private static Texture2D Ink(string path, Texture2D original, ExportedHeroes.Pack pack)
    {
        if (original == null) return Texture2D.whiteTexture;
        string key = "ink|" + path;
        if (pack.Textures.TryGetValue(key, out var cached) && cached != null) return cached;
        var pixels = original.GetPixels32();
        for (int i = 0; i < pixels.Length; i++)
        {
            var p = pixels[i];
            float luma = ((float)(int)p.r * 0.2126f + (float)(int)p.g * 0.7152f + (float)(int)p.b * 0.0722f) / 255f;
            byte shade = (byte)(255f * (0.35f + 0.65f * Mathf.Sqrt(luma)));
            pixels[i] = new Color32(shade, shade, shade, byte.MaxValue);
        }
        var texture = new Texture2D(original.width, original.height, TextureFormat.RGBA32,
            mipChain: true) { name = "Vilhelm painted shading", hideFlags = HideFlags.DontUnloadUnusedAsset };
        texture.SetPixels32(pixels);
        texture.Apply(updateMipmaps: true, makeNoLongerReadable: true);
        return pack.Textures[key] = texture;
    }
    private static Vector3 V(float[] a) => new(a[0],a[1],a[2]);
    private static Quaternion Q(float[] a) => new(a[0],a[1],a[2],a[3]);
    private static Matrix4x4 Matrix(float[] a) => new(new Vector4(a[0],a[1],a[2],a[3]),new Vector4(a[4],a[5],a[6],a[7]),
        new Vector4(a[8],a[9],a[10],a[11]),new Vector4(a[12],a[13],a[14],a[15]));
    private void Release()
    {
        Ready=false;
        ClearCastPalette();
        foreach (var renderer in _hidden) if (renderer.Key != null) renderer.Key.enabled=renderer.Value;
        if (_animator != null) _animator.cullingMode=_culling;
        _flame?.Dispose(); _handFlame?.Dispose(); _looseFlame?.Dispose(); _flame=_handFlame=_looseFlame=null;
        foreach (var material in _renderers.Where(r => r!=null).SelectMany(r => r.sharedMaterials).Distinct())
            if (material!=null && !_made.Contains(material)) Destroy(material);
        if (_root != null) Destroy(_root);
        foreach (var item in _made) if (item != null) Destroy(item);
        _made.Clear(); _hidden.Clear(); _renderers.Clear();
    }
    private void OnDestroy() => Release();

    private void KeepCastPalette(bool casting)
    {
        if (!casting) { if (_castBlocks.Count > 0) ClearCastPalette(); return; }
        foreach (var block in Actor.MaterialPropertyBlocks)
        {
            if (block == null || !block.isActiveAndEnabled) continue;
            // Native controllers apply again at beginContextRendering, after
            // LateUpdate. Register an owned override in that same stack.
            foreach (var value in _castPalette) block.AddOverride(value, uint.MaxValue, 1, this);
            _castBlocks.Add(block);
        }
    }

    private void ClearCastPalette()
    {
        foreach (var block in _castBlocks)
            if (block!=null) foreach (var value in _castPalette) block.RemoveOverride(value,this);
        _castBlocks.Clear();
    }
}
