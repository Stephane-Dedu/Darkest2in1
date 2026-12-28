using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text; using Assets.Code.Actor; using Assets.Code.Combat; using DarkestDungeon3.Dd2; using Sim; using UnityEngine; using UnityEngine.Rendering;
namespace Run
{
    /// <summary>
    /// Two figures of our own (tools/artkit/practice.py writes them) in place of heroes and enemies, for films of what the mod does to a fight: a wooden
    /// fighter and a hooded brute. PRACTICE=file, then practice before fight. They are lit and inked here; DD2's shaders are for DD2's own.
    /// play=fighter|brute,clip and hit=skill,how,share: the mod's own blows between them (how as in blow=).
    /// </summary>
    public static class Practice
    {
        public static bool On; public static Puppet Fighter, Brute; static bool hooked;
        sealed class Shape { public string Name; public float Spread; public Vector3[] P, N; public Color[] C; public BoneWeight[] W; public int[] F; }
        static (string Name, int Parent, Vector3 At)[] bones; static readonly Dictionary<string, Shape> shapes = new(); static Material paint, ink;
        static void Read()
        {
            if (bones != null) return; using var r = new BinaryReader(File.OpenRead(Environment.GetEnvironmentVariable("PRACTICE") ?? "/home/user/art/practice/figures.bin")); string Text() => Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
            float[] Floats(int n) { var a = new float[n]; Buffer.BlockCopy(r.ReadBytes(n * 4), 0, a, 0, n * 4); return a; } int[] Ints(int n) { var a = new int[n]; Buffer.BlockCopy(r.ReadBytes(n * 4), 0, a, 0, n * 4); return a; }
            bones = new (string, int, Vector3)[r.ReadInt32()]; for (int i = 0; i < bones.Length; i++) bones[i] = (Text(), r.ReadInt32(), new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle())); int parts = r.ReadInt32();
            for (int k = 0; k < parts; k++)
            {
                var s = new Shape { Name = Text(), Spread = r.ReadSingle() }; int n = r.ReadInt32(), f = r.ReadInt32(); Vector3[] V() { var a = Floats(n * 3); var v = new Vector3[n]; for (int i = 0; i < n; i++) v[i] = new Vector3(a[i * 3], a[i * 3 + 1], a[i * 3 + 2]); return v; } s.P = V(); s.N = V(); s.C = V().Select(c => new Color(c.x, c.y, c.z, 1)).ToArray();
                var b = Ints(n * 4); var w = Floats(n * 4); s.W = Enumerable.Range(0, n).Select(i => new BoneWeight { boneIndex0 = b[i * 4], boneIndex1 = b[i * 4 + 1], boneIndex2 = b[i * 4 + 2], boneIndex3 = b[i * 4 + 3], weight0 = w[i * 4], weight1 = w[i * 4 + 1], weight2 = w[i * 4 + 2], weight3 = w[i * 4 + 3] }).ToArray(); s.F = Ints(f * 3); shapes[s.Name] = s;
            }
            Shaders.Get("Practice/Paint", "practice"); Shaders.Get("Practice/Ink", "practice ink"); paint = new Material(Shaders.Get("Practice/Paint")) { name = "practice paint", renderQueue = 2000 }; ink = new Material(Shaders.Get("Practice/Ink")) { name = "practice ink", renderQueue = 2001 };
            var before = Shaders.Custom; Shaders.Custom = (m, b, model, vp, cam) => m.sh.kind.StartsWith("practice") ? Draw(m, model, vp, cam) : before != null && before(m, b, model, vp, cam);
        }
        public static Vector4 Around = new(.40f, .385f, .41f, 0), Lamp = new(.80f, .74f, .64f, 0), From = new(-.50f, .72f, -.55f, 0), Edge = new(1.05f, .52f, .20f, 0), EdgeFrom = new(.80f, .25f, .55f, 0); public static float Line = .0075f;
        const string Vs = "layout(location=0) in vec3 p; layout(location=1) in vec3 n; layout(location=3) in vec4 c; uniform mat4 M, VP; uniform float Out; out vec4 col; out vec3 wn, wp; void main(){ wn=normalize(mat3(M)*n); vec4 w=M*vec4(p,1); w.xyz+=wn*Out; wp=w.xyz; gl_Position=VP*w; col=c; }";
        const string Head = "in vec4 col; in vec3 wn, wp; out vec4 o; uniform vec4 Eye, Around, Lamp, From, Edge, EdgeFrom;";
        const string Paint = "void main(){ vec3 n=normalize(wn), v=normalize(Eye.xyz-wp); float f=dot(n,v); vec3 a=pow(col.rgb,vec3(2.2)); float k=dot(n,normalize(From.xyz)); float s=.62*smoothstep(.00,.09,k)+.38*smoothstep(.50,.58,k); vec3 c=a*(Around.rgb+Lamp.rgb*s); float r=smoothstep(.50,.60,1.-f)*smoothstep(.10,.35,dot(n,normalize(EdgeFrom.xyz))); c+=a*Edge.rgb*r*1.3; c*=.06+.94*smoothstep(.08,.24,f); o=vec4(c,1.); }";
        const string Ink = "void main(){ if (dot(normalize(wn),Eye.xyz-wp) > 0.) discard; o=vec4(.004,.003,.003,1.); }";
        static bool Draw(SMat m, Matrix4x4 model, Matrix4x4 vp, SCam cam)
        {
            bool line = m.sh.kind == "practice ink"; Gpu.Use(m.sh.kind, Vs, Head + (line ? Ink : Paint)); Gpu.U("M", model); Gpu.U("VP", vp); Gpu.U("Out", line ? Line : 0f); Vector3 eye = cam.go.tr.World.GetColumn(3); Gpu.U("Eye", new Vector4(eye.x, eye.y, eye.z, 1)); if (!line) { Gpu.U("Around", Around); Gpu.U("Lamp", Lamp); Gpu.U("From", From); Gpu.U("Edge", Edge); Gpu.U("EdgeFrom", EdgeFrom); }
            Gpu.Blend(BlendMode.One, BlendMode.Zero, BlendMode.One, BlendMode.Zero); Gpu.gl.DepthMask(true); Gpu.gl.Disable(Silk.NET.OpenGL.EnableCap.CullFace); return true;
        }
        // Where the bones were when a part was modelled.
        static Matrix4x4[] Drawn(float spread) { var m = new Matrix4x4[bones.Length]; for (int i = 0; i < m.Length; i++) { var own = Matrix4x4.TRS(bones[i].Parent < 0 ? bones[i].At : bones[i].At - bones[bones[i].Parent].At, Quaternion.Euler(0, 0, bones[i].Name == "R_Arm" ? spread : bones[i].Name == "L_Arm" ? -spread : 0), Vector3.one); m[i] = bones[i].Parent < 0 ? own : m[bones[i].Parent] * own; } return m; }
        /// <summary>A figure with DD2's own components, as the mod expects them, and nothing of DD2's behind them.</summary>
        static Puppet Make(string name, uint guid, Transform team, float rank, params string[] parts)
        {
            Read(); var go = new GameObject("actor_" + name); go.transform.SetParent(team, false); go.transform.localPosition = new Vector3(0, 0, rank); var art = new GameObject("art"); art.transform.SetParent(go.transform, false); var tree = new Transform[bones.Length];
            for (int i = 0; i < bones.Length; i++) { var t = new GameObject(bones[i].Name).transform; t.SetParent(bones[i].Parent < 0 ? art.transform : tree[bones[i].Parent], false); t.localPosition = bones[i].Parent < 0 ? bones[i].At : bones[i].At - bones[bones[i].Parent].At; tree[i] = t; }
            foreach (var part in parts)
            {
                var s = shapes[part]; var mesh = new Mesh { name = part, indexFormat = IndexFormat.UInt32, vertices = s.P, normals = s.N, colors = s.C, triangles = s.F }; mesh.boneWeights = s.W; mesh.bindposes = Drawn(s.Spread).Select(m => m.inverse).ToArray(); mesh.RecalculateBounds();
                var g = new GameObject(part) { layer = 10 }; g.transform.SetParent(art.transform, false); var r = g.AddComponent<SkinnedMeshRenderer>(); r.sharedMesh = mesh; r.bones = tree; r.rootBone = tree[0]; r.sharedMaterials = new[] { paint, ink };
            }
            var a = go.AddComponent<ActorBhv>(); a.m_ActorGuid = guid; var f = go.AddComponent<CombatActorBhv>(); f.m_ActorGuid = guid; return new Puppet { Actor = a, Fights = f, Bones = tree.ToDictionary(t => t.name), Name = name };
        }
        public static void Enter(Transform heroes, Transform foes)
        {
            if (!hooked) { hooked = true; var before = Loop.Animate; Loop.Animate = dt => { before?.Invoke(dt); if (Fighter?.Actor != null) Fighter.Tick(dt); if (Brute?.Actor != null) Brute.Tick(dt); }; }
            Fighter = Make("practice_fighter", DarkestDungeon3.Runtime.Driver.Instance.Party.Guids.First(g => g != 0), heroes, -.95f, "msh_practice_fighter", "msh_practice_fighter_wpn_blade", "msh_practice_fighter_wpn_pistol"); Brute = Make("practice_brute", 901, foes, -.80f, "msh_practice_brute", "msh_practice_brute_wpn_shield"); Fighter.Play("guard"); Brute.Play("stand"); Fighter.Tick(0); Brute.Tick(.6f);
        }
        public static void Hit(string[] a)
        {
            if (a[0] is "burn" or "blight") { Blows.Strike(null, Brute.Fights, a[0], true, false, false, false, .1f, a[0] == "burn", a[0] == "blight"); Brute.Play("reel"); return; }     // from somebody else
            var how = a[1].Split('+'); float share = a.Length > 2 ? float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture) : .25f; bool lands = !how.Contains("miss"); string skill = a[0]; bool shot = DarkestDungeon3.Core.Presentation.BlowRules.KindOf(skill) == DarkestDungeon3.Core.Presentation.BlowKind.Shot;
            Blows.Strike(Fighter.Fights, Brute.Fights, skill, lands, how.Contains("crit"), how.Contains("kill"), how.Contains("block"), share, how.Contains("burn"), how.Contains("blight"));
            Fighter.Play(shot ? "fire" : skill.Contains("robbery") || skill.Contains("advance") ? "thrust" : "cut"); Brute.Play(!lands ? "dodge" : how.Contains("block") ? "block" : "hurt"); Fighter.Tick(0); Brute.Tick(.03f);
        }
    }
    /// <summary>Poses by hand, a few to a clip, eased from one to the next; DD2's figures move from pose to pose the same way.</summary>
    public sealed class Puppet
    {
        public string Name; public ActorBhv Actor; public CombatActorBhv Fights; public Dictionary<string, Transform> Bones; string clip; float at;
        public void Play(string name) { clip = name; at = 0; }
        // bone x y z; "@" moves the hips
        static readonly Dictionary<string, string> Text = new()
        {
            ["guard"] = "@ 0 0 0; Hips 0 42 0; Spine 7 4 0; Chest 8 8 0; Neck 0 -16 0; Head -6 -36 0; R_Arm -30 -8 13; R_Elbow -66 0 0; R_Hand 52 0 0; L_Arm -44 -30 -8; L_Elbow -52 0 0; L_Hand 74 0 0; L_Leg -30 -36 -5; L_Knee 36 0 0; L_Foot -6 0 0; R_Leg 20 -6 6; R_Knee 24 0 0; R_Foot -42 10 0",
            ["wind"] = "@ 0 0 -.12; Hips -2 60 0; Spine -5 12 0; Chest -8 24 -5; Neck 0 -34 0; Head 2 -54 4; R_Arm -168 28 34; R_Elbow -72 0 0; R_Hand 24 0 0; L_Arm -72 -76 -8; L_Elbow -44 0 0; L_Hand 66 0 0; L_Leg -30 -52 -5; L_Knee 20 0 0; L_Foot 10 0 0; R_Leg 14 -14 6; R_Knee 44 0 0; R_Foot -54 8 0",
            ["cut"] = "@ 0 0 .20; Hips 8 6 0; Spine 14 -8 0; Chest 16 -24 6; Neck -10 6 0; Head -14 10 0; R_Arm -30 -52 -6; R_Elbow -20 0 0; R_Hand 46 0 0; L_Arm 40 -8 -30; L_Elbow -46 0 0; L_Hand 40 0 0; R_Leg -62 -6 4; R_Knee 58 0 0; R_Foot -4 0 0; L_Leg 34 -4 -6; L_Knee 16 0 0; L_Foot -48 10 0",
            ["drawn"] = "@ 0 0 -.08; Hips 0 56 0; Spine 2 8 0; Chest 4 16 0; Neck 0 -28 0; Head -4 -48 0; R_Arm 34 -40 20; R_Elbow -98 0 0; R_Hand 64 0 0; L_Arm -58 -64 -8; L_Elbow -46 0 0; L_Hand 70 0 0; L_Leg -30 -48 -5; L_Knee 26 0 0; L_Foot 4 0 0; R_Leg 16 -12 6; R_Knee 38 0 0; R_Foot -50 8 0",
            ["thrust"] = "@ 0 0 .24; Hips 8 14 0; Spine 12 -4 0; Chest 14 -14 0; Neck -8 2 0; Head -12 6 0; R_Arm -84 -4 0; R_Elbow -8 0 0; R_Hand 88 0 0; L_Arm 36 -10 -28; L_Elbow -52 0 0; L_Hand 40 0 0; R_Leg -62 -12 4; R_Knee 56 0 0; R_Foot -2 0 0; L_Leg 36 -8 -6; L_Knee 14 0 0; L_Foot -48 10 0",
            ["aim"] = "@ 0 0 0; Hips 0 46 0; Spine 2 6 0; Chest 2 12 0; Neck 0 -26 0; Head 2 -38 -4; R_Arm -8 -30 18; R_Elbow -74 0 0; R_Hand 40 0 0; L_Arm -94 -64 0; L_Elbow -4 0 0; L_Hand 92 0 0; L_Leg -24 -40 -5; L_Knee 24 0 0; L_Foot 0 0 0; R_Leg 20 -8 6; R_Knee 20 0 0; R_Foot -38 10 0",
            ["level"] = "@ 0 0 .03; Hips 0 42 0; Spine 5 4 0; Chest 5 8 0; Neck 0 -20 0; Head 0 -34 -4; R_Arm -4 -30 20; R_Elbow -78 0 0; R_Hand 40 0 0; L_Arm -96 -55 0; L_Elbow -2 0 0; L_Hand 88 0 0; L_Leg -29 -36 -5; L_Knee 31 0 0; L_Foot -3 0 0; R_Leg 22 -6 6; R_Knee 20 0 0; R_Foot -40 10 0",
            ["kick"] = "@ 0 0 -.05; Hips -2 47 0; Spine -4 7 0; Chest -7 14 -2; Neck 2 -26 0; Head 3 -38 0; R_Arm -10 -30 24; R_Elbow -70 0 0; R_Hand 40 0 0; L_Arm -110 -60 0; L_Elbow -16 0 0; L_Hand 92 0 0; L_Leg -22 -40 -5; L_Knee 20 0 0; L_Foot 2 0 0; R_Leg 16 -8 6; R_Knee 30 0 0; R_Foot -44 10 0",
            ["stand"] = "@ 0 0 0; Hips 2 48 0; Spine 12 2 0; Chest 13 4 0; Neck 6 -16 0; Head -20 -36 0; R_Arm -14 0 24; R_Elbow -38 0 0; R_Hand -8 0 0; L_Arm -10 -20 -26; L_Elbow -22 0 26; L_Hand 0 0 0; L_Leg -24 -42 -5; L_Knee 28 0 0; L_Foot -6 0 0; R_Leg 17 -8 8; R_Knee 20 0 0; R_Foot -34 10 0",
            ["hurt"] = "@ 0 0 -.18; Hips -9 42 0; Spine -15 4 0; Chest -18 10 0; Neck -12 -10 0; Head -18 -22 10; R_Arm -48 0 52; R_Elbow -62 0 0; R_Hand 14 0 0; L_Arm -52 -10 -44; L_Elbow -30 0 24; L_Hand 0 0 0; L_Leg -42 -38 -5; L_Knee 22 0 0; L_Foot 28 0 0; R_Leg 26 -8 8; R_Knee 30 0 0; R_Foot -46 10 0",
            ["reel"] = "@ 0 0 -.12; Hips -3 44 0; Spine 2 4 0; Chest 6 8 0; Neck 6 -12 0; Head 2 -20 12; R_Arm -26 0 36; R_Elbow -74 0 0; R_Hand 10 0 0; L_Arm -22 -14 -34; L_Elbow -34 0 24; L_Hand 0 0 0; L_Leg -32 -40 -5; L_Knee 26 0 0; L_Foot 6 0 0; R_Leg 22 -8 8; R_Knee 28 0 0; R_Foot -46 10 0",
            ["dodge"] = "@ 0 0 -.26; Hips -4 36 0; Spine -18 6 -10; Chest -20 12 -10; Neck -6 -8 -8; Head -4 -22 -8; R_Arm -48 0 40; R_Elbow -84 0 0; R_Hand 0 0 0; L_Arm -30 -10 -40; L_Elbow -44 0 20; L_Hand 0 0 0; L_Leg -46 -34 -5; L_Knee 36 0 0; L_Foot 14 0 0; R_Leg 20 -8 8; R_Knee 50 0 0; R_Foot -62 10 0",
            ["block"] = "@ 0 0 -.05; Hips 6 34 0; Spine 14 -2 0; Chest 16 -6 0; Neck 0 -8 0; Head -18 -20 0; R_Arm -4 0 30; R_Elbow -70 0 0; R_Hand 0 0 0; L_Arm -58 -34 -6; L_Elbow 22 30 88; L_Hand 0 0 0; L_Leg -38 -30 -5; L_Knee 46 0 0; L_Foot -8 0 0; R_Leg 24 -8 8; R_Knee 34 0 0; R_Foot -56 10 0",
        };
        // what a clip goes through: seconds, pose
        static readonly Dictionary<string, (float, string)[]> Clips = new()
        {
            ["guard"] = new[] { (0f, "guard") }, ["stand"] = new[] { (0f, "stand") }, ["wind"] = new[] { (0f, "guard"), (.42f, "wind") }, ["drawn"] = new[] { (0f, "guard"), (.42f, "drawn") }, ["aim"] = new[] { (0f, "guard"), (.40f, "aim") }, ["ready"] = new[] { (0f, "stand"), (.30f, "block") },
            ["cut"] = new[] { (0f, "cut"), (.75f, "cut"), (1.25f, "guard") }, ["thrust"] = new[] { (0f, "thrust"), (.75f, "thrust"), (1.25f, "guard") }, ["fire"] = new[] { (0f, "level"), (.055f, "level"), (.14f, "kick"), (.42f, "level"), (.85f, "level"), (1.35f, "guard") },
            ["reel"] = new[] { (0f, "stand"), (.10f, "reel"), (.45f, "reel"), (1f, "stand") }, ["hurt"] = new[] { (0f, "hurt"), (.32f, "hurt"), (.80f, "reel"), (1.45f, "stand") }, ["dodge"] = new[] { (0f, "stand"), (.10f, "dodge"), (.50f, "dodge"), (1.1f, "stand") }, ["block"] = new[] { (0f, "block"), (.55f, "block"), (1.2f, "stand") },
        };
        static readonly Dictionary<string, Dictionary<string, Vector3>> poses = new();
        static Dictionary<string, Vector3> Pose(string n) { if (poses.TryGetValue(n, out var p)) return p; p = new(); foreach (var line in Text[n].Split(';')) { var w = line.Trim().Split(' '); float F(int i) => float.Parse(w[i], System.Globalization.CultureInfo.InvariantCulture); p[w[0]] = new Vector3(F(1), F(2), F(3)); } return poses[n] = p; }
        public void Tick(float dt)
        {
            at += dt; var c = Clips[clip]; int i = 0; while (i + 1 < c.Length && c[i + 1].Item1 <= at) i++; var a = Pose(c[i].Item2); var b = i + 1 < c.Length ? Pose(c[i + 1].Item2) : a; float t = i + 1 < c.Length ? (at - c[i].Item1) / (c[i + 1].Item1 - c[i].Item1) : 0; t = t * t * (3 - 2 * t); float now = Time.time, breath = Mathf.Sin(now * 2.6f + (Name.Length % 3)), sway = Mathf.Sin(now * 1.3f + 1);
            foreach (var (name, bone) in Bones) { if (name == "ROOTSHJnt") { bone.localPosition = Vector3.zero; bone.localRotation = Quaternion.identity; continue; } var q = Quaternion.Slerp(Turn(a, name), Turn(b, name), t); if (name == "Chest") q *= Quaternion.Euler(1.6f * breath, .8f * sway, 0); else if (name is "R_Arm" or "L_Arm") q *= Quaternion.Euler(-1.8f * breath, 0, 0); else if (name == "Head") q *= Quaternion.Euler(-1.2f * breath, 1.2f * sway, 0); bone.localRotation = q; }
            // The lower foot stands on the ground.
            var hips = Bones["Hips"]; hips.localPosition = new Vector3(0, .96f, 0) + Vector3.Lerp(a["@"], b["@"], t); var root = Bones["ROOTSHJnt"]; float low = Mathf.Min(Sole("R_Foot"), Sole("L_Foot")); hips.localPosition += Vector3.down * low; float Sole(string f) => root.InverseTransformPoint(Bones[f].TransformPoint(new Vector3(0, -.085f, .02f))).y;
        }
        static Quaternion Turn(Dictionary<string, Vector3> p, string n) => p.TryGetValue(n, out var v) ? Quaternion.Euler(v) : Quaternion.identity;
    }
}
