using Assets.Code.Buff; // woven
using DarkestDungeon3.Ui; // woven
using System.Diagnostics; // woven
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Assets.Code.Actor;
using Assets.Code.Combat;
using Assets.Code.Rendering.MaterialPropertyBlocks;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;
using UnityEngine.Rendering;
using Newtonsoft.Json;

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
            var array = new[] { "a002_000000", "a002_004000", "a025_030000", "a025_030010", "a025_030100", "a245_038700",
                "a000_042003", "a000_042103", "a000_042303", "a000_005002", "a000_017002", "a000_018002" };
            foreach (var clip in array)
            {
                if (!model.Animations.Any(a => a.Name == clip))
                    throw new FormatException("Missing Vilhelm animation " + clip);
            }
            float num = ExportedGrip.Seat(model);
            if (num > 0f)
                Plugin.Log.LogInfo($"[vilhelm] the export mounts his sword {num:0} degrees out of his grip; it now sits in it");
            var dictionary = new Dictionary<string, byte[]>();
            var dictionary2 = new Dictionary<string, (PaintedPicture, PaintedPicture)>();
            foreach (var current in model.Materials.Select(m => m.BaseColor).Where(p => p != null).Distinct())
            {
                try
                {
                    if (paint != null)
                    {
                        var tuple = ReadPainted(paint, current);
                        if (tuple.HasValue)
                        {
                            var valueOrDefault = tuple.GetValueOrDefault();
                            dictionary2[current] = valueOrDefault;
                            continue;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogWarning("[vilhelm] painted " + Path.GetFileName(current) + ": " + ex.Message
                        + "; using the export's own");
                }
                if (new FileInfo(current).Length > 16777216) throw new FormatException("Oversized hero texture");
                dictionary[current] = File.ReadAllBytes(current);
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
            return new Pack { Model = model, Images = dictionary, Painted = dictionary2, Walk = walk, Pieces = pieces };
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
        foreach (var actor in FindObjectsOfType<ActorBhv>())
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
    private VilhelmBlackflame _flame;
    private AnimatorCullingMode _culling;
    private Vector3[] _fromPosition;
    private Quaternion[] _fromRotation;
    private string _state;
    private float _stateAt, _blendAt, _retryAt, _bodyHeight, _scanAt, _walkClock;

    private HeroGait _gait;
    private readonly Transform[] _leftArm = new Transform[3];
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
        _combat=FindObjectsOfType<CombatActorBhv>().FirstOrDefault(c => c.CachedActorBhv==Actor);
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
        _gait = MakeGait();
        var leftArm = _leftArm;
        var leftArm2 = _leftArm;
        var leftArm3 = _leftArm;
        var transform = N("L_UpperArm");
        var transform2 = N("L_Forearm");
        var transform3 = N("L_Hand");
        leftArm[0] = transform;
        leftArm2[1] = transform2;
        leftArm3[2] = transform3;
        _culling = _animator.cullingMode; _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        Ready = true;
        int weapon=Array.FindIndex(_model.Joints,i => _nodes[i].name=="R_Weapon");
        if (weapon>=0) _flame=VilhelmBlackflame.Create(_nodes[_model.Joints[weapon]],_model,Matrix(_model.InverseBind[weapon]),body.gameObject.layer);
        HideDonor();
        Plugin.Log.LogInfo($"[vilhelm] native model ready for actor {Actor.GetActorGuid()} in {watch.ElapsedMilliseconds} ms, {pack.Painted.Count} painted pictures: {_model.Primitives.Count} meshes, {_model.TriangleCount} triangles, {_nodes.Length} nodes, {_clips.Count} original clips; body {_bodyHeight:0.00}m");
    }

    private void LateUpdate()
    {
        if (!Ready || _animator == null) return;
        HideDonor();
        // Native controllers only discover their prefab renderers. Apply their current
        // overrides to the added meshes too, preserving the export's textures.
        foreach (var block in Actor.MaterialPropertyBlocks)
            if (block != null && block.isActiveAndEnabled) foreach (var renderer in _renderers) block.Apply(renderer,false,false);
        bool stage = HeroStage.Owns(Actor);
        float now = stage ? Time.unscaledTime : Time.time;
        var nativeFrame = stage ? (Name:"crusader_idle_A",Progress:0f,Timeline:false) : _clock.Read(Actor,_animator);
        string native=nativeFrame.Name;
        var split = ExportedMoveset.Split(native,"crusader");
        if (nativeFrame.Timeline && split.Part=="") split=(split.Move,"action");
        var actor=Dd2Api.Actor(Actor.GetActorGuid());
        string selected=VilhelmKit.Find(actor?.GetSelectedSkillId())?.Key;
        string action=VilhelmKit.Find(_combat?.CurrentSkillPresentation?.SkillId)?.Key;
        if (split.Move=="idle") _skill=null;
        else if (action!=null || selected!=null) _skill=action ?? selected;
        bool castingFlame=!stage && _skill=="blackflame" && !split.Move.Contains("impact") && !split.Move.Contains("death");
        if (castingFlame)
            foreach (var block in Actor.MaterialPropertyBlocks.Where(b => b!=null && b.isActiveAndEnabled))
            {
                // Native controllers apply again at beginContextRendering, after
                // LateUpdate. Register an owned override in that same stack.
                foreach (var value in _castPalette) block.AddOverride(value,uint.MaxValue,1,this);
                _castBlocks.Add(block);
            }
        else ClearCastPalette();
        bool walking=stage && Mathf.Abs(HeroStage.WalkDistancePixels)>.0001f;
        bool seated = stage && !walking && _gait != null && HeroStage.Camping;
        string state = seated ? "camp" : (!stage ? native
            : (!walking ? "idle" : (HeroStage.WalkDistancePixels < 0f != HeroStage.TurnedBack > 0.5f ? "walk-back"
            : "walk-forward")));
        bool changed=state!=_state;
        if (changed)
        {
            if (walking) _gait?.Begin(HeroStage.WalkDistancePixels, Time.unscaledDeltaTime);
            for (int i=0;i<_nodes.Length;i++) { _fromPosition[i]=_nodes[i].localPosition; _fromRotation[i]=_nodes[i].localRotation; }
            _blendAt = _state == null ? now-.15f : now; _stateAt = now; _state = state;
        }
        bool impact=split.Move.Contains("impact"), death=split.Move.Contains("death");
        bool healing=_skill=="heal" && !impact && !death;
        string clipName = walking ? _walk?.Clip ?? "a002_004000" : stage || split.Move == "idle" ? "a002_000000"
            : impact ? "a000_005002" : death ? "a000_017002"
            : _skill=="blackflame" ? "a245_038700" : _skill=="sweep" ? "a025_030010"
            : _skill=="advance" ? "a025_030100"
            : healing ? split.Part=="antic" ? "a000_042003" : split.Part=="recover" ? "a000_042303" : "a000_042103"
            : _skill=="slash" ? "a025_030000" : "a002_000000";
        if (!_clips.TryGetValue(clipName,out var clip)) return;
        float duration=clip.Duration;
        bool loop=clipName=="a002_000000" || walking;
        float windup=impact || death ? 0 : clipName=="a245_038700" ? .5f : Mathf.Min(.7f,duration*.3f);
        float strike=death ? duration : clipName=="a245_038700" ? 1.4f : Mathf.Min(1.3f,duration*.65f);
        if (walking && _gait != null) _walkClock = _gait.Arms * duration;
        else if (walking)
        {
            _walkClock = _walk == null ? ExportedHeroMotion.AdvanceWalk(_walkClock, HeroStage.WalkDistancePixels, 100f,
                duration) : ExportedHeroMotion.AdvanceWalkByMotion(_walkClock, HeroStage.WalkDistancePixels,
                _root.transform.TransformVector(Vector3.forward).magnitude * 100f, duration, _walk.Distances);
        }
        float t=walking ? _walkClock%Mathf.Max(.01f,duration)
            : healing && !stage ? nativeFrame.Progress*duration : loop ? Time.unscaledTime%Mathf.Max(.01f,duration)
            : split.Part=="" ? Mathf.Min(now-_stateAt,duration)
            : ExportedHeroMotion.TimeInClip(split.Part,nativeFrame.Progress,windup,strike,duration);
        SampledClip=clipName; SampledTime=t;
        if (changed) Plugin.Log.LogInfo($"[vilhelm pose] {Actor.GetActorGuid()} {state}; {_skill ?? "stance"} -> {clipName} at {t:0.000}s; {split.Part} {nativeFrame.Progress:0.00}; timeline={nativeFrame.Timeline}");
        SetPose(clip, t);
        float blend = Mathf.SmoothStep(0,1,Mathf.Clamp01((now-_blendAt)/.15f));
        if (blend < 1f)
        {
            for (int i2 = 0; i2 < _nodes.Length; i2++)
            {
                _nodes[i2].localPosition = Vector3.Lerp(_fromPosition[i2], _nodes[i2].localPosition, blend);
                _nodes[i2].localRotation = Quaternion.Slerp(_fromRotation[i2], _nodes[i2].localRotation, blend);
            }
        }
        if (walking) _gait?.Pose(HeroStage.WalkDistancePixels, Time.unscaledDeltaTime, blend);
        if (seated) _gait.Sit(_leftArm[0], _leftArm[1], _leftArm[2], blend);
        bool buff=actor?.BuffContainer?.GetInstances().Any(b => b.Definition.Id=="cru_radiance_melee_bonus"
            || b.Definition.Id=="cru_radiance_u_melee_bonus")==true;
        bool ignition=!stage && clipName=="a245_038700" && t>=.5666667f && t<=1.4f;
        _flame?.Update(!stage && buff || ignition,ignition,Time.unscaledDeltaTime);
        SampledFrame=Time.frameCount;
        if (Environment.GetCommandLineArgs().Contains("-dd3-vilhelm-check")) Ui.VilhelmCombatCheck.ObserveModel(this);
    }

    private void SetPose(GltfModel.Clip clip, float t)
    {
        for (int i = 0; i < _nodes.Length; i++)
        {
            _nodes[i].localPosition = V(_model.Nodes[i].Translation);
            _nodes[i].localRotation = Q(_model.Nodes[i].Rotation);
            _nodes[i].localScale = V(_model.Nodes[i].Scale);
        }
        foreach (var channel in clip.Channels)
        {
            GltfModel.Sample(channel, t, _sample);
            var node = _nodes[channel.Node];
            if (channel.Path == 'r') node.localRotation = Q(_sample);
            else if (channel.Path == 't') node.localPosition = V(_sample);
            else node.localScale = V(_sample);
        }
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
                float sign = !(Quaternion.Dot(first[i], q) < 0f) ? 1 : (-1);
                sums[i] += new Vector4(q.x, q.y, q.z, q.w) * sign;
            }
        }
        left.Side = (0f - apart) / 2f;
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
        _flame?.Dispose(); _flame=null;
        foreach (var material in _renderers.Where(r => r!=null).SelectMany(r => r.sharedMaterials).Distinct())
            if (material!=null && !_made.Contains(material)) Destroy(material);
        if (_root != null) Destroy(_root);
        foreach (var item in _made) if (item != null) Destroy(item);
        _made.Clear(); _hidden.Clear(); _renderers.Clear();
    }
    private void OnDestroy() => Release();

    private void ClearCastPalette()
    {
        foreach (var block in _castBlocks)
            if (block!=null) foreach (var value in _castPalette) block.RemoveOverride(value,this);
        _castBlocks.Clear();
    }
}
