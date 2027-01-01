using System; using System.Collections.Generic; using System.Linq; using System.Runtime.CompilerServices; using System.Text; using AssetsTools.NET; using AssetsTools.NET.Extra; using UnityEngine; using UObj = UnityEngine.Object; using F = AssetsTools.NET.AssetTypeValueField;
namespace Sim
{
    public class SControl : S { public AssetsFileInstance file; public F data; public RuntimeAnimatorController under; public readonly List<(AnimationClip, AnimationClip)> swaps = new(); public Graph graph; }
    public class SAvatar : S { public readonly Dictionary<uint, string> paths = new(); }
    /// <summary>One clip: every curve in one flat list of values, as the game stores them.</summary>
    public class SClip : S
    {
        public float length, rate, start; public bool loop; public int count; public Bind[] binds; public (float[] t, float[] c)[] keys; public int dense, denseFrames; public float denseRate, denseStart; public float[] samples, constant; int[] at;
        public struct Bind { public uint path; public int kind, type; public uint attr; public int from, order; } // kind 1 place, 2 turn, 3 size, 4 euler, 0 other
        public void Sample(float t, float[] into)
        {
            int n = keys.Length; at ??= new int[n]; for (int i = 0; i < n; i++) { var (kt, kc) = keys[i]; if (kt.Length == 0) { into[i] = 0; continue; } int k = at[i]; if (k >= kt.Length || kt[k] > t) k = 0; while (k + 1 < kt.Length && kt[k + 1] <= t) k++; at[i] = k; float d = MathF.Max(0, t - kt[k]); int c = k * 4; into[i] = ((kc[c] * d + kc[c + 1]) * d + kc[c + 2]) * d + kc[c + 3]; }
            if (dense > 0) { float f = Math.Clamp((t - denseStart) * denseRate, 0, denseFrames - 1); int a = (int)f, b = Math.Min(a + 1, denseFrames - 1); float w = f - a; for (int i = 0; i < dense; i++) into[n + i] = samples[a * dense + i] * (1 - w) + samples[b * dense + i] * w; } Array.Copy(constant, 0, into, n + dense, constant.Length);
        }
    }
    public static class Clips
    {
        public static AnimationClip Read(AssetsFileInstance f, F b)
        {
            var o = (AnimationClip)RuntimeHelpers.GetUninitializedObject(typeof(AnimationClip)); GC.SuppressFinalize(o); var m = b["m_MuscleClip"]; var c = m["m_Clip"]["data"]; var s = Reg.Attach(o, new SClip { name = b["m_Name"].AsString, rate = b["m_SampleRate"].AsFloat, start = m["m_StartTime"].AsFloat, length = m["m_StopTime"].AsFloat - m["m_StartTime"].AsFloat, loop = m["m_LoopTime"].AsBool });
            var st = c["m_StreamedClip"]; int ns = (int)st["curveCount"].AsUInt; var raw = st["data.Array"].Children; var words = new uint[raw.Count]; for (int i = 0; i < words.Length; i++) words[i] = raw[i].AsUInt; var kt = new List<float>[ns]; var kc = new List<float>[ns]; for (int i = 0; i < ns; i++) { kt[i] = new(); kc[i] = new(); }
            for (int p = 0; p + 1 < words.Length;) { float t = BitConverter.UInt32BitsToSingle(words[p]); int n = (int)words[p + 1]; p += 2; for (int i = 0; i < n; i++, p += 5) { int id = (int)words[p]; if (float.IsInfinity(t) && t > 0 || id >= ns) continue; if (float.IsNegativeInfinity(t) || t < -1e6f) t = 0; if (kt[id].Count > 0 && kt[id][^1] == t) { for (int j = 0; j < 4; j++) kc[id][kc[id].Count - 4 + j] = BitConverter.UInt32BitsToSingle(words[p + 1 + j]); continue; } kt[id].Add(t); for (int j = 0; j < 4; j++) kc[id].Add(BitConverter.UInt32BitsToSingle(words[p + 1 + j])); } }
            s.keys = Enumerable.Range(0, ns).Select(i => (kt[i].ToArray(), kc[i].ToArray())).ToArray(); var d = c["m_DenseClip"]; s.dense = (int)d["m_CurveCount"].AsUInt; s.denseFrames = d["m_FrameCount"].AsInt; s.denseRate = d["m_SampleRate"].AsFloat; s.denseStart = d["m_BeginTime"].AsFloat; s.samples = d["m_SampleArray.Array"].Children.Select(x => x.AsFloat).ToArray(); s.constant = c["m_ConstantClip"]["data.Array"].Children.Select(x => x.AsFloat).ToArray(); s.count = ns + s.dense + s.constant.Length;
            var binds = new List<SClip.Bind>(); int at = 0; foreach (var g in b["m_ClipBindingConstant"]["genericBindings.Array"].Children) { int type = g["typeID"].AsInt; uint attr = g["attribute"].AsUInt; int kind = type == 4 ? (int)attr : 0; binds.Add(new SClip.Bind { path = g["path"].AsUInt, type = type, attr = attr, kind = kind, from = at, order = g["customType"].AsInt }); at += kind == 2 ? 4 : kind is 1 or 3 or 4 ? 3 : 1; } s.binds = binds.ToArray(); if (at != s.count) Missing.Hit($"clip {s.name}: {at} bound of {s.count}"); return o;
        }
        static readonly uint[] crc = Enumerable.Range(0, 256).Select(i => { uint c = (uint)i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1; return c; }).ToArray(); public static uint Hash(string s) { uint c = 0xFFFFFFFF; foreach (var b in Encoding.UTF8.GetBytes(s)) c = crc[(c ^ b) & 255] ^ (c >> 8); return c ^ 0xFFFFFFFF; }
    }
    /// <summary>The states of an animator controller, with the moves between them.</summary>
    public class Graph
    {
        public class State { public uint name, path, full; public string label; public SClip clip; public AnimationClip managed; public bool loop; public float speed = 1; public List<Move> moves = new(); } public class Move { public int to; public float exit, length, offset; public bool hasExit, fixedTime; public List<(int mode, uint par, float at)> need = new(); }
        public readonly List<State> states = new(); public int first; public readonly List<Move> any = new(); public readonly Dictionary<uint, (int type, float value)> pars = new();
        public static Graph Of(RuntimeAnimatorController c)
        {
            var s = Reg.Of(c) as SControl; if (s == null) return null; if (s.graph != null) return s.graph; if (s.under != null) { var b = Of(s.under); if (b == null) return null; var g = new Graph { first = b.first }; g.any.AddRange(b.any); foreach (var p in b.pars) g.pars[p.Key] = p.Value; foreach (var x in b.states) { var m = x.managed; foreach (var (a, r) in s.swaps) if (a == m && r != null) m = r; g.states.Add(new State { name = x.name, path = x.path, full = x.full, label = x.label, managed = m, clip = Reg.Of(m) as SClip, loop = x.loop, speed = x.speed, moves = x.moves }); } return s.graph = g; }
            var t = s.data["m_Controller"]; var names = s.data["m_TOS.Array"].Children.ToDictionary(e => e["first"].AsUInt, e => e["second"].AsString); var clips = s.data["m_AnimationClips.Array"].Children; var r2 = new Graph(); var vals = t["m_Values"]["data"]["m_ValueArray.Array"].Children; var dv = t["m_DefaultValues"]["data"]; foreach (var v in vals) { int type = (int)v["m_Type"].AsUInt, i = (int)v["m_Index"].AsUInt; float x = 0; try { x = type switch { 1 => dv["m_FloatValues.Array"].Children[i].AsFloat, 3 => dv["m_IntValues.Array"].Children[i].AsInt, 4 or 9 => dv["m_BoolValues.Array"].Children[i].AsBool ? 1 : 0, _ => 0 }; } catch (Exception) { } r2.pars[v["m_ID"].AsUInt] = (type, x); }
            var machines = t["m_StateMachineArray.Array"].Children; if (machines.Count == 0) return null; var sm = machines[0]["data"]; r2.first = (int)sm["m_DefaultState"].AsUInt;
            Move M(F x) { var m = new Move { to = (int)x["m_DestinationState"].AsUInt, exit = x["m_ExitTime"].AsFloat, length = x["m_TransitionDuration"].AsFloat, offset = x["m_TransitionOffset"].AsFloat, hasExit = x["m_HasExitTime"].AsBool, fixedTime = x["m_HasFixedDuration"].AsBool }; foreach (var c2 in x["m_ConditionConstantArray.Array"].Children) { var q = c2["data"]; m.need.Add(((int)q["m_ConditionMode"].AsUInt, q["m_EventID"].AsUInt, q["m_EventThreshold"].AsFloat)); } return m; }
            foreach (var e in sm["m_StateConstantArray.Array"].Children) { var x = e["data"]; var st = new State { name = x["m_NameID"].AsUInt, path = x["m_PathID"].AsUInt, full = x["m_FullPathID"].AsUInt, loop = x["m_Loop"].AsBool, speed = x["m_Speed"].AsFloat }; st.label = names.TryGetValue(st.name, out var nm) ? nm : st.name.ToString(); foreach (var bt in x["m_BlendTreeConstantArray.Array"].Children) foreach (var node in bt["data"]["m_NodeArray.Array"].Children) { uint id = node["data"]["m_ClipID"].AsUInt; if (st.managed == null && id < clips.Count) { var p = clips[(int)id]; st.managed = Store.Follow(s.file, p) as AnimationClip; st.clip = Reg.Of(st.managed) as SClip; } } foreach (var m in x["m_TransitionConstantArray.Array"].Children) st.moves.Add(M(m["data"])); r2.states.Add(st); }
            foreach (var m in sm["m_AnyStateTransitionConstantArray.Array"].Children) r2.any.Add(M(m["data"])); return s.graph = r2;
        }
        public int Find(int hash) { uint h = (uint)hash; for (int i = 0; i < states.Count; i++) if (states[i].name == h || states[i].path == h || states[i].full == h) return i; return -1; }
    }
    /// <summary>Plays a controller on a tree of bones.</summary>
    public class Player
    {
        public readonly SAnim a; public Graph g; object source; public int now = -1, next = -1; public double t, tn; public float fade, fadeLen; public float speed = 1; readonly Dictionary<uint, STr> bones = new(); readonly Dictionary<STr, (Vector3 p, Quaternion r, Vector3 s)> rest = new(); float[] va = new float[2048], vb = new float[2048]; readonly Dictionary<uint, float> pars = new(); bool bound;
        public Player(SAnim s) { a = s; } public static Player Of(Animator x) => Of(Reg.Need<SAnim>(x)); public static Player Of(SAnim s) { if (s.player is not Player p) s.player = p = new Player(s); p.Ready(); return p; }
        public void Ready()
        {
            if (!ReferenceEquals(source, a.controller)) { source = a.controller; g = Graph.Of(a.controller as RuntimeAnimatorController); now = g == null || g.states.Count == 0 ? -1 : Math.Clamp(g.first, 0, g.states.Count - 1); next = -1; t = 0; pars.Clear(); if (g != null) foreach (var p in g.pars) pars[p.Key] = p.Value.value; }
            if (!bound && !a.go.prefab) { bound = true; void Walk(STr x, string path) { bones[Clips.Hash(path)] = x; rest[x] = (x.lp, x.lr, x.ls); foreach (var k in x.kids) Walk(k, path == "" ? k.go.name : path + "/" + k.go.name); } Walk(a.go.tr, ""); }
        }
        public void Rebind() { bound = false; bones.Clear(); rest.Clear(); source = null; Ready(); }
        public bool Play(int hash, float at) { if (g == null) return false; int i = hash == 0 ? now : g.Find(hash); if (i < 0) return false; if (i == now && float.IsNegativeInfinity(at) && hash != 0) return true; now = i; next = -1; t = float.IsNegativeInfinity(at) ? 0 : at; Apply(); return true; }
        public bool Cross(int hash, float seconds, float at) { if (g == null) return false; int i = g.Find(hash); if (i < 0) return false; if (seconds <= 0 || now < 0) return Play(hash, at); next = i; tn = float.IsNegativeInfinity(at) ? 0 : at; fade = 0; fadeLen = seconds; return true; }
        float Len(int i) => i < 0 || g.states[i].clip == null ? 1 : Math.Max(.0001f, g.states[i].clip.length); public float Length(int i) => Len(i) / Math.Max(.0001f, Math.Abs(g.states[i].speed));
        public void Tick(float dt)
        {
            Ready(); if (g == null || now < 0) return; dt *= speed; double before = t; t += dt * g.states[now].speed / Len(now); if (next >= 0) { tn += dt * g.states[next].speed / Len(next); fade += dt; if (fade >= fadeLen) { now = next; t = tn; next = -1; } } else foreach (var m in g.states[now].moves.Concat(g.any)) { if (m.to < 0 || m.to >= g.states.Count) continue; if (m.hasExit) { double e = m.exit; if (e <= 1 && g.states[now].loop) { if (!(before % 1 < e && (t % 1 >= e || t - before >= 1 || Math.Floor(t) > Math.Floor(before)))) continue; } else if (t < e) continue; } else if (m.need.Count == 0) continue; if (!m.need.All(Met)) continue; foreach (var q in m.need) if (g.pars.TryGetValue(q.par, out var pt) && pt.type == 9) pars[q.par] = 0; next = m.to; tn = m.offset; fade = 0; fadeLen = Math.Max(.0001f, m.fixedTime ? m.length : m.length * Len(now)); break; } Apply();
        }
        bool Met((int mode, uint par, float at) q) { pars.TryGetValue(q.par, out var v); return q.mode switch { 1 => v != 0, 2 => v == 0, 3 => v > q.at, 4 => v < q.at, 6 => v == q.at, 7 => v != q.at, _ => false }; } public void Set(int id, float v) => pars[(uint)id] = v; public float Get(int id) => pars.TryGetValue((uint)id, out var v) ? v : 0;
        static float Time(Graph.State s, double t) { double u = s.loop && s.clip.loop ? t - Math.Floor(t) : Math.Clamp(t, 0, 1); return s.clip.start + (float)u * s.clip.length; }
        public void Apply()
        {
            if (!bound || g == null || now < 0) return; foreach (var (x, r) in rest) { x.lp = r.p; x.lr = r.r; x.ls = r.s; } Put(g.states[now], t, ref va, 1); if (next >= 0) Put(g.states[next], tn, ref vb, Math.Clamp(fade / fadeLen, 0, 1)); a.go.tr.Moved(); foreach (var x in rest.Keys) x.Moved(); a.moved = true;
        }
        void Put(Graph.State s, double at, ref float[] v, float w)
        {
            var c = s.clip; if (c == null) return; if (v.Length < c.count) v = new float[c.count]; c.Sample(Time(s, at), v); if (w < 1) foreach (var (x, r) in rest) { if (x == a.go.tr) continue; from[x] = (x.lp, x.lr, x.ls); x.lp = r.p; x.lr = r.r; x.ls = r.s; }
            foreach (var b in c.binds) { if (!bones.TryGetValue(b.path, out var x) || x.dead) continue; int i = b.from; if (x == a.go.tr && b.kind is 1 or 2 && !a.root && b.path == 0) continue; switch (b.kind) { case 1: x.lp = new Vector3(v[i], v[i + 1], v[i + 2]); break; case 2: { float n = MathF.Sqrt(v[i] * v[i] + v[i + 1] * v[i + 1] + v[i + 2] * v[i + 2] + v[i + 3] * v[i + 3]); if (n > 0) x.lr = new Quaternion(v[i] / n, v[i + 1] / n, v[i + 2] / n, v[i + 3] / n); break; } case 3: x.ls = new Vector3(v[i], v[i + 1], v[i + 2]); break; case 4: x.lr = Turned(v[i], v[i + 1], v[i + 2], b.order); break; default: Other(x, b, v[i]); break; } }
            if (w < 1) foreach (var (x, r) in from) { x.lp = Vector3.LerpUnclamped(r.p, x.lp, w); x.lr = Quaternion.SlerpUnclamped(r.r, x.lr, w); x.ls = Vector3.LerpUnclamped(r.s, x.ls, w); } from.Clear();
        } readonly Dictionary<STr, (Vector3 p, Quaternion r, Vector3 s)> from = new();
        // the order a clip was made in: 0 x y z, 1 x z y, 2 y z x, 3 y x z, 4 z x y (the engine's own), 5 z y x; the first named turns first
        static Quaternion Turned(float a, float b, float c, int order)
        {
            var x = Quaternion.AngleAxis(a, Vector3.right); var y = Quaternion.AngleAxis(b, Vector3.up); var z = Quaternion.AngleAxis(c, Vector3.forward);
            return order switch { 0 => z * y * x, 1 => y * z * x, 2 => x * z * y, 3 => z * x * y, 5 => x * y * z, _ => y * x * z };
        }
        static readonly uint Active = Clips.Hash("m_IsActive"), Enabled = Clips.Hash("m_Enabled"); static readonly HashSet<string> told = new();
        static void Other(STr x, SClip.Bind b, float v) { if (b.type == 1 && b.attr == Active) { bool on = v > .5f; if (x.go.active != on) { x.go.active = on; World.Refresh(x.go); } return; } if (b.attr == Enabled && b.type is 23 or 137 or 212) { foreach (var c in x.go.comps) if (Reg.Of(c) is SRend r) r.enabled = v > .5f; return; } var k = "animated value of class " + b.type + " attribute " + b.attr; if (told.Add(k)) Missing.Hit(k); }
    }
}
namespace N
{
    using Sim;
    public static class UnityEngine_AnimationClip { static SClip C(AnimationClip c) => Reg.Need<SClip>(c); public static float get_length(AnimationClip c) => C(c).length; public static float get_frameRate(AnimationClip c) => C(c).rate; public static float get_startTime(AnimationClip c) => C(c).start; public static float get_stopTime(AnimationClip c) => C(c).start + C(c).length; }
    public static class UnityEngine_Animator
    {
        static SAnim A(Animator a) => Reg.Need<SAnim>(a); static Player P(Animator a) => Player.Of(a); public static void set_applyRootMotion(Animator a, bool v) => A(a).root = v; public static bool get_applyRootMotion(Animator a) => A(a).root; public static bool get_isInitialized(Animator a) => true; public static AnimatorCullingMode get_cullingMode(Animator a) => A(a).cull; public static void set_cullingMode(Animator a, AnimatorCullingMode v) => A(a).cull = v; public static void set_updateMode(Animator a, AnimatorUpdateMode v) => A(a).mode = v; public static AnimatorUpdateMode get_updateMode(Animator a) => A(a).mode;
        public static RuntimeAnimatorController get_runtimeAnimatorController(Animator a) => A(a).controller as RuntimeAnimatorController; public static void set_runtimeAnimatorController(Animator a, RuntimeAnimatorController c) { A(a).controller = c; P(a); } public static Avatar get_avatar(Animator a) => A(a).avatar; public static void set_avatar(Animator a, Avatar v) => A(a).avatar = v;
        public static float get_speed(Animator a) => P(a).speed; public static void set_speed(Animator a, float v) => P(a).speed = v; public static int get_layerCount(Animator a) => P(a).g == null ? 0 : 1; public static int StringToHash(string s) => (int)Clips.Hash(s ?? ""); public static bool HasState(Animator a, int layer, int id) => P(a).g != null && P(a).g.Find(id) >= 0; public static string GetLayerName(Animator a, int i) => "Base Layer"; public static bool get_hasBoundPlayables(Animator a) => P(a).g != null;
        public static void Play(Animator a, int hash, int layer, float at) { if (!P(a).Play(hash, at)) Missing.Hit("no animator state " + hash + " on " + a.name); } public static void Play(Animator a, string s, int layer, float at) => Play(a, StringToHash(s), layer, at); public static void PlayInFixedTime(Animator a, int hash, int layer, float at) => P(a).Play(hash, at);
        public static void CrossFadeInFixedTime(Animator a, int hash, float sec, int layer, float offset, float at) => P(a).Cross(hash, sec, offset); public static void CrossFade(Animator a, int hash, float part, int layer, float offset, float at) => P(a).Cross(hash, part * (P(a).now < 0 ? 1 : P(a).Length(P(a).now)), offset); public static void Update(Animator a, float dt) => P(a).Tick(dt); public static void Rebind(Animator a, bool d) => P(a).Rebind();
        static AnimatorStateInfo Info(Player p, int i, double t) { if (p.g == null || i < 0) return default; var s = p.g.states[i]; return new AnimatorStateInfo { m_Name = (int)s.name, m_Path = (int)s.path, m_FullPath = (int)s.full, m_NormalizedTime = (float)t, m_Length = p.Length(i), m_Speed = s.speed, m_SpeedMultiplier = 1, m_Loop = s.loop ? 1 : 0 }; }
        public static void GetAnimatorStateInfo(Animator a, int layer, StateInfoIndex w, out AnimatorStateInfo r) { var p = P(a); r = (int)w == 0 ? Info(p, p.now, p.t) : (int)w == 1 ? Info(p, p.next, p.tn) : default; } public static bool IsInTransition(Animator a, int layer) => P(a).next >= 0;
        static AnimatorClipInfo[] Of(Player p, int i, float w) { if (p.g == null || i < 0 || p.g.states[i].managed == null) return Array.Empty<AnimatorClipInfo>(); return new[] { new AnimatorClipInfo { m_ClipInstanceID = p.g.states[i].managed.GetInstanceID(), m_Weight = w } }; } public static int GetAnimatorClipInfoCount(Animator a, int l, bool cur) => cur ? GetCurrentAnimatorClipInfo(a, l).Length : GetNextAnimatorClipInfo(a, l).Length;
        public static AnimatorClipInfo[] GetCurrentAnimatorClipInfo(Animator a, int l) { var p = P(a); return Of(p, p.now, p.next < 0 ? 1 : 1 - Math.Clamp(p.fade / p.fadeLen, 0, 1)); } public static AnimatorClipInfo[] GetNextAnimatorClipInfo(Animator a, int l) { var p = P(a); return Of(p, p.next, p.next < 0 ? 0 : Math.Clamp(p.fade / p.fadeLen, 0, 1)); }
        public static void SetFloatString(Animator a, string n, float v) => P(a).Set(StringToHash(n), v); public static void SetFloatID(Animator a, int n, float v) => P(a).Set(n, v); public static void SetBoolString(Animator a, string n, bool v) => P(a).Set(StringToHash(n), v ? 1 : 0); public static void SetBoolID(Animator a, int n, bool v) => P(a).Set(n, v ? 1 : 0); public static void SetIntegerString(Animator a, string n, int v) => P(a).Set(StringToHash(n), v); public static void SetIntegerID(Animator a, int n, int v) => P(a).Set(n, v); public static void SetTriggerString(Animator a, string n) => P(a).Set(StringToHash(n), 1); public static void SetTriggerID(Animator a, int n) => P(a).Set(n, 1); public static void ResetTriggerString(Animator a, string n) => P(a).Set(StringToHash(n), 0); public static void ResetTriggerID(Animator a, int n) => P(a).Set(n, 0);
        public static bool get_hasTransformHierarchy(Animator a) => !A(a).packed;
        public static bool GetBoolString(Animator a, string n) => P(a).Get(StringToHash(n)) != 0; public static bool GetBoolID(Animator a, int n) => P(a).Get(n) != 0; public static float GetFloatString(Animator a, string n) => P(a).Get(StringToHash(n)); public static float GetFloatID(Animator a, int n) => P(a).Get(n); public static int GetIntegerString(Animator a, string n) => (int)P(a).Get(StringToHash(n)); public static int GetIntegerID(Animator a, int n) => (int)P(a).Get(n);
    }
    public static class UnityEngine_AnimatorUtility
    {
        /// <summary>The bones that lie side by side under their animator go back into their tree, and the skins find them.</summary>
        public static void DeoptimizeTransformHierarchy(GameObject go)
        {
            var a = Reg.Need<SAnim>(go.GetComponent<Animator>()); if (!a.packed || Reg.Of(a.avatar) is not SAvatar known) return; var top = a.go.tr; var flat = top.kids.GroupBy(k => k.go.name).ToDictionary(k => k.Key, k => k.First()); var tree = new Dictionary<string, STr> { [""] = top };
            foreach (var path in known.paths.Values.Where(p => p != "").OrderBy(p => p.Count(c => c == '/')))
            {
                int cut = path.LastIndexOf('/'); string name = path.Substring(cut + 1); var on = tree[cut < 0 ? "" : path.Substring(0, cut)];
                if (!flat.TryGetValue(name, out var bone)) { bone = Reg.Of<STr>(new GameObject(name).transform); World.Parent(bone, on, false); } else if (on != top) World.Parent(bone, on, true); tree[path] = bone;
            }
            foreach (var skin in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { var r = Reg.Need<SRend>(skin); if (Reg.Of(r.mesh) is not SMesh mesh || mesh.boneNames == null) continue; Transform At(uint hash) => known.paths.TryGetValue(hash, out var p) && tree.TryGetValue(p, out var t) ? (Transform)t.managed : null; r.bones = mesh.boneNames.Select(At).ToArray(); r.root = At(mesh.rootName); }
            a.packed = false; (a.player as Player)?.Rebind();
        }
    }
}
