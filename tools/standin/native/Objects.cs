using System; using System.Collections; using System.Collections.Generic; using System.Linq; using System.Reflection; using System.Runtime.CompilerServices; using UnityEngine; using UnityEngine.SceneManagement; using UObj = UnityEngine.Object;
namespace Sim
{
    public class SGo : S { public readonly List<Component> comps = new(); public STr tr; public int layer; public bool active = true; public string tag = "Untagged"; public bool keep; public bool prefab; public GameObject go => (GameObject)managed;
        public bool Live { get { for (var t = tr; t != null; t = t.parent) if (!t.go.active) return false; return !prefab; } } }
    public class SComp : S { public SGo go; public bool enabled = true; }
    public class STr : SComp
    {
        public STr parent; public readonly List<STr> kids = new(); public Vector3 lp, ls = Vector3.one; public Quaternion lr = Quaternion.identity; Matrix4x4 world; bool fresh;
        public bool rect; public Vector2 amin = new(.5f, .5f), amax = new(.5f, .5f), apos, size = new(100, 100), pivot = new(.5f, .5f);
        public void Moved() { if (!fresh) return; fresh = false; foreach (var k in kids) k.Moved(); }
        public Matrix4x4 World { get { if (!fresh) { var p = lp; if (rect) p = RectPos(); Matrix4x4 l; N.UnityEngine_Matrix4x4.TRS_Injected(ref p, ref lr, ref ls, out l); world = parent == null ? l : Mul(parent.World, l); fresh = true; } return world; } }
        public Vector3 RectPos() { var pr = ParentRect(); var a = new Vector2(Mathf.Lerp(amin.x, amax.x, pivot.x), Mathf.Lerp(amin.y, amax.y, pivot.y)); return new Vector3(pr.x + pr.width * a.x + apos.x, pr.y + pr.height * a.y + apos.y, lp.z); }
        public Rect ParentRect() => parent is { rect: true } ? parent.Rect() : new Rect(0, 0, 0, 0);
        public Rect Rect() { var pr = ParentRect(); float w = (amax.x - amin.x) * pr.width + size.x, h = (amax.y - amin.y) * pr.height + size.y; return new Rect(-pivot.x * w, -pivot.y * h, w, h); }
        public Quaternion Rotation { get { var r = lr; for (var p = parent; p != null; p = p.parent) { if (p.ls.x * p.ls.y * p.ls.z < 0) { /* mirrored parents turn the other way */ var m = p.World * Matrix4x4.Rotate(r); return m.rotation; } r = p.lr * r; } return r; } }
        public static Matrix4x4 Mul(in Matrix4x4 a, in Matrix4x4 b)
        {
            Matrix4x4 r = default; r.m00 = a.m00 * b.m00 + a.m01 * b.m10 + a.m02 * b.m20; r.m01 = a.m00 * b.m01 + a.m01 * b.m11 + a.m02 * b.m21; r.m02 = a.m00 * b.m02 + a.m01 * b.m12 + a.m02 * b.m22; r.m03 = a.m00 * b.m03 + a.m01 * b.m13 + a.m02 * b.m23 + a.m03;
            r.m10 = a.m10 * b.m00 + a.m11 * b.m10 + a.m12 * b.m20; r.m11 = a.m10 * b.m01 + a.m11 * b.m11 + a.m12 * b.m21; r.m12 = a.m10 * b.m02 + a.m11 * b.m12 + a.m12 * b.m22; r.m13 = a.m10 * b.m03 + a.m11 * b.m13 + a.m12 * b.m23 + a.m13;
            r.m20 = a.m20 * b.m00 + a.m21 * b.m10 + a.m22 * b.m20; r.m21 = a.m20 * b.m01 + a.m21 * b.m11 + a.m22 * b.m21; r.m22 = a.m20 * b.m02 + a.m21 * b.m12 + a.m22 * b.m22; r.m23 = a.m20 * b.m03 + a.m21 * b.m13 + a.m22 * b.m23 + a.m23; r.m33 = 1; return r;
        }
    }
    public class SMono : SComp { public bool awake, on, started, layout = true; public Msgs msg; public Action update, late, gui, fixedUpdate; public readonly List<Co> running = new(); }
    public class Msgs { public MethodInfo Awake, OnEnable, Start, Update, LateUpdate, OnGUI, OnDisable, OnDestroy; public int order; static readonly Dictionary<Type, Msgs> all = new();
        public static Msgs For(Type t) { if (all.TryGetValue(t, out var m)) return m; m = new Msgs(); MethodInfo F(string n) { for (var c = t; c != null && c != typeof(MonoBehaviour) && c != typeof(ScriptableObject); c = c.BaseType) { var f = c.GetMethod(n, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null); if (f != null) return f; } return null; } m.Awake = F("Awake"); m.OnEnable = F("OnEnable"); m.Start = F("Start"); m.Update = F("Update"); m.LateUpdate = F("LateUpdate"); m.OnGUI = F("OnGUI"); m.OnDisable = F("OnDisable"); m.OnDestroy = F("OnDestroy"); m.order = t.GetCustomAttribute<DefaultExecutionOrder>()?.order ?? 0; return all[t] = m; } }
    public class Co { public IEnumerator it; public object wait; public Coroutine handle; public bool done; public double until; public Co child; }
    public static class World
    {
        public static readonly List<SMono> Monos = new(); public static readonly List<S> Doomed = new(); static bool unsorted; public static readonly List<string> Failures = new();
        // SLOWRUN=<ms>: tells of every call of the game's that takes longer.
        static readonly double Slow = double.TryParse(Environment.GetEnvironmentVariable("SLOWRUN"), out double ms) ? ms : double.MaxValue;
        public static void Run(Action a, string what)
        {
            long from = System.Diagnostics.Stopwatch.GetTimestamp(); Try(a, what);
            double took = (System.Diagnostics.Stopwatch.GetTimestamp() - from) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (took >= Slow) Console.WriteLine($"slow call: {what} {took:0} ms, at {Clock.Unscaled:0.00}; this frame so far{(Tally ??= Told())(0)}");
        }
        static Func<int, string> Tally;
        /// <summary>The mod's own account of a frame.</summary>
        static Func<int, string> Told()
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                if (assembly.GetType("DarkestDungeon3.Runtime.FrameTally") is { } type && type.GetMethod("Of") is { } of) return (Func<int, string>)of.CreateDelegate(typeof(Func<int, string>));
            return _ => "";
        }
        static void Try(Action a, string what) { try { a(); } catch (Exception e) { while ((e is TargetInvocationException || e is TypeInitializationException) && e.InnerException != null) e = e.InnerException; if (e is ExitGUIException) return; var s = what + ": " + e.GetType().Name + ": " + e.Message; if (!Failures.Contains(s)) { Failures.Add(s); Log.Error(s + "\n" + string.Join("\n", (e.StackTrace ?? "").Split('\n').Take(9))); } } }
        static void Call(SMono m, MethodInfo f) { if (f == null) return; Run(() => { var r = f.Invoke(m.managed, null); if (r is IEnumerator e) Begin(m, e); }, m.managed.GetType().Name + "." + f.Name); }
        public static SMono Mono(UObj o, SGo go) { var s = new SMono { go = go, msg = Msgs.For(o.GetType()) }; return s; }
        public static void Wake(SMono m) { if (m.dead || !m.go.Live) return; if (!m.awake) { m.awake = true; Monos.Add(m); unsorted = true; Bind(m); Call(m, m.msg.Awake); } if (m.enabled && !m.on && !m.dead) { m.on = true; Call(m, m.msg.OnEnable); } }
        static void Bind(SMono m) { Action A(MethodInfo f) => f == null || f.ReturnType != typeof(void) ? null : (Action)Delegate.CreateDelegate(typeof(Action), m.managed, f); m.update = A(m.msg.Update); m.late = A(m.msg.LateUpdate); m.gui = A(m.msg.OnGUI); }
        public static void Sleep(SMono m) { if (m.on) { m.on = false; Call(m, m.msg.OnDisable); } }
        public static void Refresh(SGo g) { bool live = g.Live; foreach (var c in g.comps.ToArray()) if (Reg.Of(c) is SMono m) { if (live) Wake(m); else { Sleep(m); m.running.Clear(); } } foreach (var k in g.tr.kids.ToArray()) if (k.go.active) Refresh(k.go); }
        public static List<SMono> Order() { if (unsorted) { unsorted = false; var l = Monos.Select((m, i) => (m, i)).OrderBy(x => x.m.msg.order).ThenBy(x => x.i).Select(x => x.m).ToList(); Monos.Clear(); Monos.AddRange(l); } return Monos.ToList(); }
        public static void Each(string stage) { foreach (var m in Order()) { if (m.dead || !m.on) continue; if (!m.started) { m.started = true; Call(m, m.msg.Start); if (m.dead || !m.on) continue; } var a = stage == "Update" ? m.update : m.late; if (a != null) Run(a, m.managed.GetType().Name + "." + stage); } }
        public static Coroutine Begin(SMono m, IEnumerator e) { var h = (Coroutine)RuntimeHelpers.GetUninitializedObject(typeof(Coroutine)); GC.SuppressFinalize(h); var c = new Co { it = e, handle = h }; m.running.Add(c); Step(m, c); return h; }
        static void Step(SMono m, Co c) { Run(() => { bool more; try { more = c.it.MoveNext(); } catch { c.done = true; m.running.Remove(c); throw; } if (!more) { c.done = true; m.running.Remove(c); return; } c.wait = c.it.Current; c.child = null; if (c.wait is WaitForSeconds w) c.until = Clock.Scaled + w.m_Seconds; else if (c.wait is IEnumerator n && c.wait is not CustomYieldInstruction) { var k = new Co { it = n }; c.child = k; m.running.Add(k); Step(m, k); } else if (c.wait is Coroutine other) c.child = Monos.SelectMany(x => x.running).FirstOrDefault(x => x.handle == other); }, m.managed.GetType().Name + " coroutine"); }
        public static void Coroutines(bool endOfFrame) { foreach (var m in Order()) { if (m.dead) continue; foreach (var c in m.running.ToArray()) { if (c.done || !m.running.Contains(c)) continue; bool eof = c.wait is WaitForEndOfFrame; if (eof != endOfFrame) continue; if (c.wait is WaitForSeconds && Clock.Scaled < c.until) continue; if (c.wait is CustomYieldInstruction cy && cy.keepWaiting) continue; if (c.wait is AsyncOperation ao && !ao.isDone) continue; if (c.child is { done: false }) continue; Step(m, c); } } }
        public static void Kill(S s)
        {
            if (s == null || s.dead) return; if (s is SGo g) { foreach (var k in g.tr.kids.ToArray()) Kill(k.go); foreach (var c in g.comps.ToArray()) if (c is not Transform) Kill(Reg.Of(c)); g.tr.parent?.kids.Remove(g.tr); Reg.Drop(g.tr); Reg.Drop(g); return; }
            if (s is STr t) { Kill(t.go); return; } if (s is SMono m) { Sleep(m); if (m.awake) Call(m, m.msg.OnDestroy); m.running.Clear(); Monos.Remove(m); } if (s is SComp sc && sc.go != null) sc.go.comps.Remove((Component)s.managed); (s as IDisposable)?.Dispose(); if (s.managed is ScriptableObject so) { var f = Msgs.For(so.GetType()); if (f.OnDestroy != null) Run(() => f.OnDestroy.Invoke(so, null), so.GetType().Name + ".OnDestroy"); } Reg.Drop(s);
        }
        public static void Sweep() { while (Doomed.Count > 0) { var l = Doomed.ToArray(); Doomed.Clear(); foreach (var s in l) Kill(s); } }
        public static Component Add(SGo g, Type t)
        {
            if (t.IsAbstract) { if (t == typeof(Behaviour)) t = typeof(MonoBehaviour); else throw new ArgumentException("abstract component " + t); } if (t == typeof(Transform)) return (Component)g.tr.managed;
            if (t == typeof(RectTransform)) { if (g.tr.managed is RectTransform) return (Component)g.tr.managed; var old = (Component)g.tr.managed; var rt = (RectTransform)RuntimeHelpers.GetUninitializedObject(typeof(RectTransform)); unsafe { rt.m_CachedPtr = old.m_CachedPtr; } g.tr.managed = rt; g.tr.rect = true; g.comps[0] = rt; return rt; }
            foreach (RequireComponent r in t.GetCustomAttributes(typeof(RequireComponent), true)) foreach (var need in new[] { r.m_Type0, r.m_Type1, r.m_Type2 }) if (need != null && !g.comps.Any(c => need.IsInstanceOfType(c))) Add(g, need);
            if (typeof(ParticleSystem) == t && !g.comps.Any(c => c is ParticleSystemRenderer)) Add(g, typeof(ParticleSystemRenderer));
            var o = (Component)Activator.CreateInstance(t, true); var s = Make(o, g); s.name = null; Reg.Attach(o, s); g.comps.Add(o); if (s is SMono m) Wake(m); return o;
        }
        static SComp Make(Component o, SGo g) => o switch { Camera => new SCam { go = g }, SkinnedMeshRenderer => new SRend { go = g, kind = 'k' }, ParticleSystemRenderer => new SRend { go = g, kind = 'p' }, SpriteRenderer => new SRend { go = g, kind = 's' }, Renderer => new SRend { go = g, kind = 'm' }, MeshFilter => new SFilter { go = g }, Light => new SLight { go = g }, ParticleSystem => new SPart { go = g }, Animator => new SAnim { go = g }, LODGroup => new SLod { go = g }, MonoBehaviour => Mono(o, g), _ => new SComp { go = g } };
        public static SGo NewGo(GameObject self, string name) { var g = Reg.Attach(self, new SGo { name = name ?? "New Game Object" }); var t = (Transform)Activator.CreateInstance(typeof(Transform), true); g.tr = Reg.Attach(t, new STr { go = g, name = null }); g.comps.Add(t); return g; }
        public static void Parent(STr t, STr p, bool stay)
        {
            if (t.parent == p) return; Matrix4x4 w = default; Quaternion wr = default; if (stay) { w = t.World; wr = t.Rotation; } t.parent?.kids.Remove(t); t.parent = p; p?.kids.Add(t);
            if (stay && !t.rect) { if (p == null) { t.lp = w.GetColumn(3); t.lr = wr; t.ls = w.lossyScale; } else { var l = p.World.inverse * w; t.lp = l.GetColumn(3); t.lr = Quaternion.Inverse(p.Rotation) * wr; t.ls = Abs(l.lossyScale); } } t.Moved(); Refresh(t.go);
        }
        static Vector3 Abs(Vector3 v) => v;
        public static IEnumerable<SGo> Under(SGo g) { yield return g; foreach (var k in g.tr.kids.ToArray()) foreach (var x in Under(k.go)) yield return x; }
        // copies a tree: engine parts by state, scripts by their saved fields, links inside the tree follow the copy
        public static UObj Clone(UObj src, STr parent, bool stay)
        {
            var s = Reg.Of(src); if (s == null) throw new ArgumentException("The Object you want to instantiate is null."); if (s is not (SGo or SComp)) return CloneAsset(src, s);
            var root = s as SGo ?? ((SComp)s).go; var map = new Dictionary<UObj, UObj>(ReferenceEqualityComparer.Instance); var made = new List<(Component from, Component to)>(); var top = Copy(root, null); top.name = root.name + "(Clone)"; foreach (var (f, t) in made) Fill(f, t); foreach (var g in Under(top)) g.prefab = false; if (parent != null) Parent(top.tr, parent, stay); if (top.active) Refresh(top); return map[src];
            SGo Copy(SGo a, SGo under)
            {
                var o = (GameObject)RuntimeHelpers.GetUninitializedObject(typeof(GameObject)); var b = NewGo(o, a.name); b.prefab = true; b.layer = a.layer; b.active = a.active; b.tag = a.tag; map[a.managed] = o; if (a.tr.rect) Add(b, typeof(RectTransform)); map[a.tr.managed] = b.tr.managed; var x = b.tr; var y = a.tr; x.lp = y.lp; x.lr = y.lr; x.ls = y.ls; x.amin = y.amin; x.amax = y.amax; x.apos = y.apos; x.size = y.size; x.pivot = y.pivot; if (under != null) { x.parent = under.tr; under.tr.kids.Add(x); }
                foreach (var c in a.comps) { if (c is Transform) continue; var had = b.comps.FirstOrDefault(q => q.GetType() == c.GetType() && !map.ContainsValue(q)); var d = had ?? Add(b, c.GetType()); map[c] = d; made.Add((c, d)); } foreach (var k in a.tr.kids) Copy(k.go, b); return b;
            }
            UObj Link(UObj o) => o is null ? null : map.TryGetValue(o, out var n) ? n : o;
            void Fill(Component f, Component t)
            {
                var a = (SComp)Reg.Of(f); var b = (SComp)Reg.Of(t); b.enabled = a.enabled; if (a is ICopy ic) ic.CopyTo(b, Link); else if (f is MonoBehaviour) CopyFields(f, t, Link);
            }
        }
        public static void CopyFields(object f, object t, Func<UObj, UObj> link)
        {
            for (var c = f.GetType(); c != null && c != typeof(MonoBehaviour) && c != typeof(ScriptableObject) && c != typeof(object); c = c.BaseType)
                foreach (var fi in c.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (Kept(fi)) fi.SetValue(t, Twin(fi.GetValue(f), link));
        }
        // as Unity does: only what it would save goes along; everything else is what the new object's constructor made
        static bool Kept(FieldInfo fi) => !fi.IsInitOnly && !fi.IsNotSerialized && (fi.IsPublic || fi.GetCustomAttributes(typeof(SerializeField), true).Length > 0) && Saved(fi.FieldType);
        static bool Saved(Type t)
        {
            if (t.IsArray) return t.GetArrayRank() == 1 && Saved(t.GetElementType()); if (t.IsPrimitive || t.IsEnum || t == typeof(string) || typeof(UObj).IsAssignableFrom(t)) return true;
            if (t.IsGenericType) return t.GetGenericTypeDefinition() == typeof(List<>) && Saved(t.GetGenericArguments()[0]) || t.GetGenericTypeDefinition() != typeof(Dictionary<,>) && t.GetGenericTypeDefinition() != typeof(HashSet<>) && t.IsSerializable;
            if (typeof(Delegate).IsAssignableFrom(t) || t.IsInterface || t.IsAbstract || t == typeof(object)) return false; return t.IsSerializable || t.Namespace != null && t.Namespace.StartsWith("UnityEngine") && t.IsValueType || t == typeof(AnimationCurve) || t == typeof(Gradient) || t == typeof(RectOffset) || t == typeof(GUIStyle);
        }
        static object Twin(object v, Func<UObj, UObj> link)
        {
            if (v == null) return null; if (v is UObj u) return link(u); var t = v.GetType(); if (t.IsPrimitive || t.IsEnum || v is string) return v;
            if (v is Array ar) { var n = (Array)ar.Clone(); var e = t.GetElementType(); if (!e.IsPrimitive && !e.IsEnum && e != typeof(string)) for (int i = 0; i < n.Length; i++) n.SetValue(Twin(n.GetValue(i), link), i); return n; }
            if (v is IList li && t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>)) { var n = (IList)Activator.CreateInstance(t); foreach (var x in li) n.Add(Twin(x, link)); return n; }
            if (v is AnimationCurve cu) return new AnimationCurve(cu.keys) { preWrapMode = cu.preWrapMode, postWrapMode = cu.postWrapMode }; if (t.Namespace != null && t.Namespace.StartsWith("UnityEngine")) return v;
            if (t.IsValueType) { object q = v; foreach (var fi in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)) if (!fi.FieldType.IsPrimitive && !fi.FieldType.IsEnum && fi.FieldType != typeof(string)) fi.SetValue(q, Twin(fi.GetValue(q), link)); return q; }
            if (!t.IsSerializable) return v; var made = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(t);
            for (var c = t; c != null && c != typeof(object); c = c.BaseType) foreach (var fi in c.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)) if (!fi.IsNotSerialized) fi.SetValue(made, Twin(fi.GetValue(v), link)); return made;
        }
        static UObj CloneAsset(UObj src, S s) { switch (src) { case Material m: return new Material(m); case Mesh m: { var c = new Mesh { name = m.name + "(Clone)" }; ((SMesh)Reg.Of(c)).CopyFrom((SMesh)s); return c; } case ScriptableObject so: { var c = ScriptableObject.CreateInstance(so.GetType()); CopyFields(so, c, x => x); c.name = so.name + "(Clone)"; return c; } case Texture2D t: { var c = new Texture2D(t.width, t.height, t.format, t.mipmapCount > 1); Graphics.CopyTexture(t, c); return c; } } throw new NotSupportedException("clone of " + src.GetType()); }
    }
    public interface ICopy { void CopyTo(SComp to, Func<UObj, UObj> link); }
}
namespace N
{
    using Sim;
    public static unsafe class UnityEngine_Object
    {
        public static int GetOffsetOfInstanceIDInCPlusPlusObject() => 8; public static bool CurrentThreadIsMainThread() => Environment.CurrentManagedThreadId == Main; public static int Main = Environment.CurrentManagedThreadId;
        public static void Destroy(UObj o, float t) { var s = Reg.Of(o); if (s != null && !World.Doomed.Contains(s)) { if (s is SMono m) { World.Sleep(m); m.running.Clear(); } World.Doomed.Add(s); } } public static void DestroyImmediate(UObj o, bool a) => World.Kill(Reg.Of(o));
        public static string GetName(UObj o) { var s = Reg.Of(o); return s is SComp c ? c.go.name : s?.name ?? ""; } public static void SetName(UObj o, string n) { var s = Reg.Need<S>(o); if (s is SComp c) c.go.name = n; else s.name = n; }
        public static string ToString(UObj o) => o == null ? "null" : GetName(o) + " (" + o.GetType().FullName + ")"; public static HideFlags get_hideFlags(UObj o) => Reg.Of(o)?.flags ?? 0; public static void set_hideFlags(UObj o, HideFlags f) { var s = Reg.Of(o); if (s != null) s.flags = f; }
        public static void DontDestroyOnLoad(UObj o) { if (Reg.Of(o) is SGo g) g.keep = true; } public static bool IsPersistent(UObj o) => false; public static bool DoesObjectWithInstanceIDExist(int id) { lock (Reg.All) return Reg.All.ContainsKey(id); } public static UObj FindObjectFromInstanceID(int id) { lock (Reg.All) return Reg.All.TryGetValue(id, out var s) ? s.managed : null; }
        public static UObj[] FindObjectsOfType(Type t, bool inactive) => Pack(t, Reg.Snapshot().Where(s => t.IsInstanceOfType(s.managed) && (s is SGo g ? inactive ? !g.prefab : g.Live : s is SComp c ? !c.go.prefab && (inactive || c.go.Live) : false))); public static UObj[] FindObjectsByType(Type t, FindObjectsInactive i, FindObjectsSortMode m) => FindObjectsOfType(t, i == FindObjectsInactive.Include);
        public static UObj[] FindObjectsOfTypeIncludingAssets(Type t) => Pack(t, Reg.Snapshot().Where(s => t.IsInstanceOfType(s.managed))); static UObj[] Pack(Type t, IEnumerable<S> l) { var a = l.Select(s => s.managed).ToArray(); var r = (UObj[])Array.CreateInstance(t, a.Length); Array.Copy(a, r, a.Length); return r; }
        public static UObj Internal_CloneSingle(UObj o) => World.Clone(o, null, false); public static UObj Internal_CloneSingleWithParent(UObj o, Transform p, bool stay) => World.Clone(o, Reg.Of<STr>(p), stay);
        public static UObj Internal_InstantiateSingle_Injected(UObj o, ref Vector3 p, ref Quaternion r) { var c = World.Clone(o, null, false); Place(c, p, r); return c; } public static UObj Internal_InstantiateSingleWithParent_Injected(UObj o, Transform t, ref Vector3 p, ref Quaternion r) { var c = World.Clone(o, Reg.Of<STr>(t), false); Place(c, p, r); return c; }
        static void Place(UObj c, Vector3 p, Quaternion r) => (c as GameObject ?? ((Component)c).gameObject).transform.SetPositionAndRotation(p, r);
    }
    public static unsafe class UnityEngine_GameObject
    {
        public static void Internal_CreateGameObject(GameObject self, string name) => World.NewGo(self, name); static SGo G(GameObject g) => Reg.Need<SGo>(g);
        public static Component GetComponent(GameObject g, Type t) => Find(G(g), t); public static Component Find(SGo g, Type t) { foreach (var c in g.comps) if (t.IsInstanceOfType(c)) return c; return null; }
        public static void GetComponentFastPath(GameObject g, Type t, IntPtr one) => Put(one, Find(G(g), t)); public static void Put(IntPtr one, object o) => Unsafe.AsRef<object>((byte*)one - sizeof(IntPtr)) = o; public static Component TryGetComponentInternal(GameObject g, Type t) => Find(G(g), t); public static void TryGetComponentFastPath(GameObject g, Type t, IntPtr one) => Put(one, Find(G(g), t));
        public static Component GetComponentInChildren(GameObject g, Type t, bool inactive) { foreach (var x in World.Under(G(g))) if (inactive || x.Live) { var c = Find(x, t); if (c is not null) return c; } return null; }
        public static Component GetComponentInParent(GameObject g, Type t, bool inactive) { for (var x = G(g).tr; x != null; x = x.parent) if (inactive || x.go.Live) { var c = Find(x.go, t); if (c is not null) return c; } return null; }
        public static Array GetComponentsInternal(GameObject g, Type t, bool asArray, bool recursive, bool inactive, bool reverse, object list)
        {
            var l = new List<Component>(); if (!recursive) l.AddRange(G(g).comps.Where(t.IsInstanceOfType)); else if (reverse) { for (var x = G(g).tr; x != null; x = x.parent) if (inactive || x.go.Live) l.AddRange(x.go.comps.Where(t.IsInstanceOfType)); } else foreach (var x in World.Under(G(g))) if (inactive || x.Live) l.AddRange(x.comps.Where(t.IsInstanceOfType));
            if (list is IList o) { o.Clear(); foreach (var c in l) o.Add(c); return null; } var a = Array.CreateInstance(asArray ? t : typeof(Component), l.Count); for (int i = 0; i < l.Count; i++) a.SetValue(l[i], i); return a;
        }
        public static Component Internal_AddComponentWithType(GameObject g, Type t) => World.Add(G(g), t); public static int GetComponentCount(GameObject g) => G(g).comps.Count; public static Transform get_transform(GameObject g) => (Transform)G(g).tr.managed;
        public static int get_layer(GameObject g) => G(g).layer; public static void set_layer(GameObject g, int v) => G(g).layer = v; public static bool get_activeSelf(GameObject g) => G(g).active; public static bool get_activeInHierarchy(GameObject g) => G(g).Live; public static string get_tag(GameObject g) => G(g).tag; public static void set_tag(GameObject g, string v) => G(g).tag = v; public static bool CompareTag(GameObject g, string v) => G(g).tag == v;
        public static void SetActive(GameObject o, bool v) { var g = G(o); if (g.active == v) return; g.active = v; World.Refresh(g); } public static bool get_isStatic(GameObject g) => false; public static void set_isStatic(GameObject g, bool v) { }
        public static GameObject Find(string n) => Reg.Snapshot().OfType<SGo>().FirstOrDefault(g => g.Live && g.name == n)?.go; public static void get_scene_Injected(GameObject g, out Scene s) { s = default; s.m_Handle = G(g).prefab ? 0 : G(g).keep ? 2 : 1; } public static void GetScene_Injected(int id, out Scene s) { s = default; s.m_Handle = 1; }
    }
    public static unsafe class UnityEngine_Component
    {
        static SComp C(Component c) => Reg.Need<SComp>(c); public static Transform get_transform(Component c) => (Transform)C(c).go.tr.managed; public static GameObject get_gameObject(Component c) => C(c).go.go;
        public static void GetComponentFastPath(Component c, Type t, IntPtr one) => UnityEngine_GameObject.Put(one, UnityEngine_GameObject.Find(C(c).go, t)); public static void GetComponentsForListInternal(Component c, Type t, object list) => UnityEngine_GameObject.GetComponentsInternal(C(c).go.go, t, false, false, true, false, list);
    }
    public static class UnityEngine_Behaviour
    {
        public static bool get_enabled(Behaviour b) => Reg.Need<SComp>(b).enabled; public static bool get_isActiveAndEnabled(Behaviour b) { var s = Reg.Need<SComp>(b); return s.enabled && s.go.Live; }
        public static void set_enabled(Behaviour b, bool v) { var s = Reg.Need<SComp>(b); if (s.enabled == v) return; s.enabled = v; if (s is SMono m) { if (v) World.Wake(m); else World.Sleep(m); } }
    }
    public static class UnityEngine_MonoBehaviour
    {
        public static bool get_useGUILayout(MonoBehaviour m) => Reg.Of<SMono>(m) is SMono s && s.layout; public static void set_useGUILayout(MonoBehaviour m, bool v) { if (Reg.Of<SMono>(m) is SMono s) s.layout = v; } public static bool IsObjectMonoBehaviour(UObj o) => o is MonoBehaviour; public static void OnCancellationTokenCreated(MonoBehaviour m) { }
        public static Coroutine StartCoroutineManaged2(MonoBehaviour m, IEnumerator e) => World.Begin(Reg.Need<SMono>(m), e); public static void StopAllCoroutines(MonoBehaviour m) => Reg.Need<SMono>(m).running.Clear(); public static void StopCoroutineManaged(MonoBehaviour m, Coroutine c) => Reg.Need<SMono>(m).running.RemoveAll(x => x.handle == c); public static void StopCoroutineFromEnumeratorManaged(MonoBehaviour m, IEnumerator e) => Reg.Need<SMono>(m).running.RemoveAll(x => x.it == e);
    }
    public static class UnityEngine_ScriptableObject
    {
        public static void CreateScriptableObject(ScriptableObject s) => Reg.Attach(s, new S()); public static ScriptableObject CreateScriptableObjectInstanceFromType(Type t, bool apply) { var o = (ScriptableObject)Activator.CreateInstance(t, true); if (o.m_CachedPtr == IntPtr.Zero) Reg.Attach(o, new S()); var m = Msgs.For(t); foreach (var f in new[] { m.Awake, m.OnEnable }) if (f != null) World.Run(() => f.Invoke(o, null), t.Name + "." + f.Name); return o; }
    }
    public static class UnityEngine_SceneManagement_SceneManager { public static int get_sceneCount() => 1; public static int get_loadedSceneCount() => 1; public static void GetActiveScene_Injected(out Scene s) { s = default; s.m_Handle = 1; } public static void GetSceneAt_Injected(int i, out Scene s) { s = default; s.m_Handle = 1; } }
    public static class UnityEngine_SceneManagement_SceneManagerAPIInternal { public static int GetNumScenesInBuildSettings() => 1; }
    public static class UnityEngine_SceneManagement_Scene { public static bool IsValidInternal(int h) => h != 0; public static string GetNameInternal(int h) => h == 2 ? "DontDestroyOnLoad" : "Sim"; public static bool GetIsLoadedInternal(int h) => h != 0; public static int GetRootCountInternal(int h) => Roots(h).Count; static List<SGo> Roots(int h) => Reg.Snapshot().OfType<SGo>().Where(g => !g.prefab && g.tr.parent == null && g.keep == (h == 2)).ToList(); public static void GetRootGameObjectsInternal(int h, object l) { foreach (var g in Roots(h)) ((IList)l).Add(g.go); } }
    public static class UnityEngine_Transform
    {
        static STr T(Transform t) => Reg.Need<STr>(t); public static Transform GetParent(Transform t) => (Transform)T(t).parent?.managed; public static void SetParent(Transform t, Transform p, bool stay) => World.Parent(T(t), Reg.Of<STr>(p), stay); public static Transform GetRoot(Transform t) { var x = T(t); while (x.parent != null) x = x.parent; return (Transform)x.managed; }
        public static int get_childCount(Transform t) => T(t).kids.Count; public static int GetChildCount(Transform t) => T(t).kids.Count; public static Transform GetChild(Transform t, int i) => (Transform)T(t).kids[i].managed; public static bool IsChildOf(Transform t, Transform p) { var q = T(p); for (var x = T(t); x != null; x = x.parent) if (x == q) return true; return false; }
        public static void DetachChildren(Transform t) { foreach (var k in T(t).kids.ToArray()) World.Parent(k, null, true); } public static int GetSiblingIndex(Transform t) => T(t).parent?.kids.IndexOf(T(t)) ?? 0; public static void SetSiblingIndex(Transform t, int i) { var x = T(t); var l = x.parent?.kids; if (l == null) return; l.Remove(x); l.Insert(Math.Clamp(i, 0, l.Count), x); } public static void SetAsFirstSibling(Transform t) => SetSiblingIndex(t, 0); public static void SetAsLastSibling(Transform t) => SetSiblingIndex(t, int.MaxValue);
        public static Transform FindRelativeTransformWithPath(Transform t, string path, bool act) { var x = T(t); foreach (var part in path.Split('/')) { if (part == "..") { x = x.parent; if (x == null) return null; continue; } x = x.kids.FirstOrDefault(k => k.go.name == part); if (x == null) return null; } return (Transform)x.managed; }
        public static void get_position_Injected(Transform t, out Vector3 r) => r = T(t).World.GetColumn(3); public static void set_position_Injected(Transform t, ref Vector3 v) { var x = T(t); x.lp = x.parent == null ? v : x.parent.World.inverse.MultiplyPoint3x4(v); x.Moved(); }
        public static void get_localPosition_Injected(Transform t, out Vector3 r) { var x = T(t); r = x.rect ? x.RectPos() : x.lp; } public static void set_localPosition_Injected(Transform t, ref Vector3 v) { var x = T(t); if (x.rect) { var c = x.RectPos(); x.apos += new Vector2(v.x - c.x, v.y - c.y); x.lp.z = v.z; } else x.lp = v; x.Moved(); }
        public static void get_rotation_Injected(Transform t, out Quaternion r) => r = T(t).Rotation; public static void set_rotation_Injected(Transform t, ref Quaternion v) { var x = T(t); x.lr = x.parent == null ? v : Quaternion.Normalize(Quaternion.Inverse(x.parent.Rotation) * v); x.Moved(); }
        public static void get_localRotation_Injected(Transform t, out Quaternion r) => r = T(t).lr; public static void set_localRotation_Injected(Transform t, ref Quaternion v) { var x = T(t); x.lr = Quaternion.Normalize(v); x.Moved(); } public static void get_localScale_Injected(Transform t, out Vector3 r) => r = T(t).ls; public static void set_localScale_Injected(Transform t, ref Vector3 v) { var x = T(t); x.ls = v; x.Moved(); }
        public static void GetLocalEulerAngles_Injected(Transform t, RotationOrder o, out Vector3 r) => r = T(t).lr.eulerAngles; public static void SetLocalEulerAngles_Injected(Transform t, ref Vector3 e, RotationOrder o) { var x = T(t); x.lr = Quaternion.Euler(e); x.Moved(); }
        public static void get_localToWorldMatrix_Injected(Transform t, out Matrix4x4 r) => r = T(t).World; public static void get_worldToLocalMatrix_Injected(Transform t, out Matrix4x4 r) => r = T(t).World.inverse; public static void get_lossyScale_Injected(Transform t, out Vector3 r) => r = T(t).World.lossyScale;
        public static void SetPositionAndRotation_Injected(Transform t, ref Vector3 p, ref Quaternion q) { set_position_Injected(t, ref p); set_rotation_Injected(t, ref q); } public static void SetLocalPositionAndRotation_Injected(Transform t, ref Vector3 p, ref Quaternion q) { set_localPosition_Injected(t, ref p); set_localRotation_Injected(t, ref q); }
        public static void GetPositionAndRotation(Transform t, out Vector3 p, out Quaternion q) { get_position_Injected(t, out p); get_rotation_Injected(t, out q); } public static void GetLocalPositionAndRotation(Transform t, out Vector3 p, out Quaternion q) { get_localPosition_Injected(t, out p); q = T(t).lr; }
        public static void RotateAroundInternal_Injected(Transform t, ref Vector3 axis, float angle) { var r = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, axis) * T(t).Rotation; set_rotation_Injected(t, ref r); } public static void RotateAround_Injected(Transform t, ref Vector3 axis, float angle) { var a = axis; RotateAroundInternal_Injected(t, ref a, angle); }
        public static void Internal_LookAt_Injected(Transform t, ref Vector3 p, ref Vector3 up) { get_position_Injected(t, out var me); if ((p - me).sqrMagnitude < 1e-12f) return; var r = Quaternion.LookRotation(p - me, up); set_rotation_Injected(t, ref r); }
        public static void TransformDirection_Injected(Transform t, ref Vector3 v, out Vector3 r) => r = T(t).Rotation * v; public static void InverseTransformDirection_Injected(Transform t, ref Vector3 v, out Vector3 r) => r = Quaternion.Inverse(T(t).Rotation) * v; public static void TransformVector_Injected(Transform t, ref Vector3 v, out Vector3 r) => r = T(t).World.MultiplyVector(v); public static void InverseTransformVector_Injected(Transform t, ref Vector3 v, out Vector3 r) => r = T(t).World.inverse.MultiplyVector(v);
        public static void TransformPoint_Injected(Transform t, ref Vector3 v, out Vector3 r) => r = T(t).World.MultiplyPoint3x4(v); public static void InverseTransformPoint_Injected(Transform t, ref Vector3 v, out Vector3 r) => r = T(t).World.inverse.MultiplyPoint3x4(v); public static bool get_hasChanged(Transform t) => true; public static void set_hasChanged(Transform t, bool v) { }
    }
    public static class UnityEngine_RectTransform
    {
        static STr T(RectTransform t) => Reg.Need<STr>(t); public static void get_rect_Injected(RectTransform t, out Rect r) => r = T(t).Rect(); public static void get_anchorMin_Injected(RectTransform t, out Vector2 r) => r = T(t).amin; public static void set_anchorMin_Injected(RectTransform t, ref Vector2 v) { T(t).amin = v; T(t).Moved(); } public static void get_anchorMax_Injected(RectTransform t, out Vector2 r) => r = T(t).amax; public static void set_anchorMax_Injected(RectTransform t, ref Vector2 v) { T(t).amax = v; T(t).Moved(); }
        public static void get_anchoredPosition_Injected(RectTransform t, out Vector2 r) => r = T(t).apos; public static void set_anchoredPosition_Injected(RectTransform t, ref Vector2 v) { T(t).apos = v; T(t).Moved(); } public static void get_sizeDelta_Injected(RectTransform t, out Vector2 r) => r = T(t).size; public static void set_sizeDelta_Injected(RectTransform t, ref Vector2 v) { T(t).size = v; T(t).Moved(); } public static void get_pivot_Injected(RectTransform t, out Vector2 r) => r = T(t).pivot; public static void set_pivot_Injected(RectTransform t, ref Vector2 v) { T(t).pivot = v; T(t).Moved(); }
    }
}
