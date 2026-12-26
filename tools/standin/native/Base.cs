using System; using System.Collections.Concurrent; using System.Collections.Generic; using System.Runtime.InteropServices; using System.Threading; using UnityEngine; using UObj = UnityEngine.Object;
namespace Sim
{
    public static class Log
    {
        public static readonly List<string> Errors = new(); public static bool Quiet; public static Action<string> Out = Console.WriteLine;
        public static void Note(string s) { if (!Quiet) Out("[sim] " + s); }
        public static void Error(string s) { lock (Errors) Errors.Add(s); Out("[ERROR] " + s); }
    }
    public static class Missing
    {
        static readonly ConcurrentDictionary<string, int> Seen = new();
        public static void Hit(string name) { if (Seen.TryAdd(name, 1)) Log.Note("no stand-in: " + name); }
    }
    /// <summary>What the engine keeps for an object, behind the managed one.</summary>
    public class S { public UObj managed; public int id; public string name = ""; public HideFlags flags; public bool dead; public IntPtr ptr; public bool asset; }
    public static unsafe class Reg
    {
        static int next = 1000; public static readonly Dictionary<int, S> All = new();
        public static T Attach<T>(UObj o, T s) where T : S
        {
            byte* p = (byte*)NativeMemory.AllocZeroed(32); s.id = Interlocked.Add(ref next, 2); *(int*)(p + 8) = s.id;
            *(IntPtr*)(p + 16) = GCHandle.ToIntPtr(GCHandle.Alloc(s)); s.managed = o; s.ptr = (IntPtr)p; o.m_CachedPtr = (IntPtr)p; lock (All) All[s.id] = s; return s;
        }
        public static S Of(UObj o) => o is null || o.m_CachedPtr == IntPtr.Zero ? null : (S)GCHandle.FromIntPtr(*(IntPtr*)((byte*)o.m_CachedPtr + 16)).Target;
        public static T Of<T>(UObj o) where T : S => Of(o) as T;
        public static T Need<T>(UObj o) where T : S => Of(o) as T ?? throw new MissingReferenceException($"The object of type '{o?.GetType().Name}' has been destroyed but you are still trying to access it.");
        public static void Drop(S s) { if (s == null || s.dead) return; s.dead = true; s.managed.m_CachedPtr = IntPtr.Zero; lock (All) All.Remove(s.id); }
        public static List<S> Snapshot() { lock (All) return new List<S>(All.Values); }
        // plain engine structs behind a pointer (styles, curves, events...)
        public static IntPtr Box(object o) => GCHandle.ToIntPtr(GCHandle.Alloc(o));
        public static T Unbox<T>(IntPtr p) where T : class => p == IntPtr.Zero ? null : (T)GCHandle.FromIntPtr(p).Target;
    }
    public static class Clock
    {
        public static double Unscaled, Scaled; public static float Delta, UnscaledDelta, Scale = 1f; public static int Frame = 1;
    }
}
namespace N
{
    using Sim;
    public static class UnityEngine_Time
    {
        public static float get_time() => (float)Clock.Scaled; public static double get_timeAsDouble() => Clock.Scaled; public static float get_timeSinceLevelLoad() => (float)Clock.Scaled;
        public static float get_deltaTime() => Clock.Delta; public static float get_unscaledTime() => (float)Clock.Unscaled; public static double get_unscaledTimeAsDouble() => Clock.Unscaled;
        public static float get_unscaledDeltaTime() => Clock.UnscaledDelta; public static float get_smoothDeltaTime() => Clock.Delta; public static float get_timeScale() => Clock.Scale; public static void set_timeScale(float v) => Clock.Scale = v;
        public static int get_frameCount() => Clock.Frame; public static int get_renderedFrameCount() => Clock.Frame; public static float get_realtimeSinceStartup() => (float)Clock.Unscaled; public static double get_realtimeSinceStartupAsDouble() => Clock.Unscaled;
        public static float get_fixedDeltaTime() => .02f; public static float get_fixedTime() => (float)Clock.Scaled; public static float get_maximumDeltaTime() => .3333f;
    }
    public static class UnityEngine_Mathf
    {
        public static int NextPowerOfTwo(int v) { int p = 1; while (p < v) p <<= 1; return p; } public static bool IsPowerOfTwo(int v) => v > 0 && (v & (v - 1)) == 0; public static int ClosestPowerOfTwo(int v) { int n = NextPowerOfTwo(v), l = n >> 1; return v - l < n - v ? l : n; }
        public static float GammaToLinearSpace(float v) => v <= .04045f ? v / 12.92f : v < 1 ? MathF.Pow((v + .055f) / 1.055f, 2.4f) : MathF.Pow(v, 2.2f); public static float LinearToGammaSpace(float v) => v <= .0031308f ? MathF.Max(0, v) * 12.92f : v < 1 ? 1.055f * MathF.Pow(v, 1 / 2.4f) - .055f : MathF.Pow(v, .45454545f);
        static readonly int[] P = Perm(); static int[] Perm() { var r = new System.Random(7); var p = new int[512]; var a = new int[256]; for (int i = 0; i < 256; i++) a[i] = i; for (int i = 255; i > 0; i--) { int j = r.Next(i + 1); (a[i], a[j]) = (a[j], a[i]); } for (int i = 0; i < 512; i++) p[i] = a[i & 255]; return p; }
        static float Fade(float t) => t * t * t * (t * (t * 6 - 15) + 10); static float Grad(int h, float x, float y) => ((h & 1) == 0 ? x : -x) + ((h & 2) == 0 ? y : -y);
        public static float PerlinNoise(float x, float y) { int X = (int)MathF.Floor(x) & 255, Y = (int)MathF.Floor(y) & 255; x -= MathF.Floor(x); y -= MathF.Floor(y); float u = Fade(x), v = Fade(y); int A = P[X] + Y, B = P[X + 1] + Y; float a = Grad(P[A], x, y), b = Grad(P[B], x - 1, y), c = Grad(P[A + 1], x, y - 1), d = Grad(P[B + 1], x - 1, y - 1); float l1 = a + u * (b - a), l2 = c + u * (d - c); return Math.Clamp((l1 + v * (l2 - l1) + .69f) / 1.48f, 0, 1); }
        public static float PerlinNoise1D(float x) => PerlinNoise(x, 0);
    }
    public static class UnityEngine_ColorUtility
    {
        public static bool DoTryParseHtmlColor(string s, out Color32 c)
        {
            c = new Color32(255, 255, 255, 255); if (string.IsNullOrEmpty(s)) return false; if (s[0] != '#') { switch (s.ToLowerInvariant()) { case "red": c = new Color32(255, 0, 0, 255); return true; case "white": return true; case "black": c = new Color32(0, 0, 0, 255); return true; case "yellow": c = new Color32(255, 235, 4, 255); return true; case "green": c = new Color32(0, 128, 0, 255); return true; case "grey": case "gray": c = new Color32(128, 128, 128, 255); return true; case "orange": c = new Color32(255, 165, 0, 255); return true; } return false; }
            s = s.Substring(1); if (s.Length is 3 or 4) { var e = ""; foreach (var ch in s) e += new string(ch, 2); s = e; } if (s.Length == 6) s += "ff"; if (s.Length != 8 || !uint.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out uint v)) return false; c = new Color32((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v); return true;
        }
    }
    public static class UnityEngine_Vector3
    {
        public static void Slerp_Injected(ref Vector3 a, ref Vector3 b, float t, out Vector3 r) => SlerpUnclamped_Injected(ref a, ref b, Mathf.Clamp01(t), out r);
        public static void SlerpUnclamped_Injected(ref Vector3 a, ref Vector3 b, float t, out Vector3 r)
        {
            float la = a.magnitude, lb = b.magnitude; if (la < 1e-6f || lb < 1e-6f) { r = Vector3.LerpUnclamped(a, b, t); return; } float d = Mathf.Clamp(Vector3.Dot(a, b) / (la * lb), -1, 1); float l = Mathf.LerpUnclamped(la, lb, t);
            if (d > .9999f) { r = Vector3.LerpUnclamped(a, b, t); return; } var ax = Vector3.Cross(a, b); if (ax.sqrMagnitude < 1e-10f) ax = Mathf.Abs(a.x) < Mathf.Abs(a.y) ? Vector3.Cross(a, Vector3.right) : Vector3.Cross(a, Vector3.up); r = Quaternion.AngleAxis(Mathf.Acos(d) * Mathf.Rad2Deg * t, ax.normalized) * (a / la) * l;
        }
        public static void RotateTowards_Injected(ref Vector3 a, ref Vector3 b, float rad, float mag, out Vector3 r) { float an = Vector3.Angle(a, b) * Mathf.Deg2Rad; float t = an < 1e-6f ? 1 : Mathf.Min(1, rad / an); var d = Vector3.Slerp(a.normalized, b.normalized, t); r = d * Mathf.MoveTowards(a.magnitude, b.magnitude, mag); }
    }
    public static class UnityEngine_Quaternion
    {
        public static void Inverse_Injected(ref Quaternion q, out Quaternion r) { float n = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w; if (n < 1e-12f) { r = q; return; } n = 1 / n; r = new Quaternion(-q.x * n, -q.y * n, -q.z * n, q.w * n); }
        public static void FromToRotation_Injected(ref Vector3 a, ref Vector3 b, out Quaternion r) { var f = a.normalized; var t = b.normalized; float d = Vector3.Dot(f, t); if (d >= .999999f) { r = Quaternion.identity; return; } if (d <= -.999999f) { var ax = Vector3.Cross(Vector3.right, f); if (ax.sqrMagnitude < 1e-6f) ax = Vector3.Cross(Vector3.up, f); r = Quaternion.AngleAxis(180, ax.normalized); return; } var c = Vector3.Cross(f, t); r = Quaternion.Normalize(new Quaternion(c.x, c.y, c.z, 1 + d)); }
        public static void Slerp_Injected(ref Quaternion a, ref Quaternion b, float t, out Quaternion r) => SlerpUnclamped_Injected(ref a, ref b, Mathf.Clamp01(t), out r);
        public static void SlerpUnclamped_Injected(ref Quaternion a, ref Quaternion b, float t, out Quaternion r) { float d = Quaternion.Dot(a, b); var e = b; if (d < 0) { d = -d; e = new Quaternion(-b.x, -b.y, -b.z, -b.w); } float s0, s1; if (d < .9995f) { float an = MathF.Acos(d), si = MathF.Sin(an); s0 = MathF.Sin((1 - t) * an) / si; s1 = MathF.Sin(t * an) / si; } else { s0 = 1 - t; s1 = t; } r = Quaternion.Normalize(new Quaternion(a.x * s0 + e.x * s1, a.y * s0 + e.y * s1, a.z * s0 + e.z * s1, a.w * s0 + e.w * s1)); }
        public static void Lerp_Injected(ref Quaternion a, ref Quaternion b, float t, out Quaternion r) => LerpUnclamped_Injected(ref a, ref b, Mathf.Clamp01(t), out r);
        public static void LerpUnclamped_Injected(ref Quaternion a, ref Quaternion b, float t, out Quaternion r) { float s = Quaternion.Dot(a, b) < 0 ? -t : t, u = 1 - t; r = Quaternion.Normalize(new Quaternion(a.x * u + b.x * s, a.y * u + b.y * s, a.z * u + b.z * s, a.w * u + b.w * s)); }
        public static void Internal_FromEulerRad_Injected(ref Vector3 e, out Quaternion r) { float cx = MathF.Cos(e.x / 2), sx = MathF.Sin(e.x / 2), cy = MathF.Cos(e.y / 2), sy = MathF.Sin(e.y / 2), cz = MathF.Cos(e.z / 2), sz = MathF.Sin(e.z / 2); r = new Quaternion(0, sy, 0, cy) * new Quaternion(sx, 0, 0, cx) * new Quaternion(0, 0, sz, cz); }
        public static void Internal_ToEulerRad_Injected(ref Quaternion q0, out Vector3 r) { var q = Quaternion.Normalize(q0); float s = 2 * (q.w * q.x - q.y * q.z); if (s > .99999f) { r = new Vector3(MathF.PI / 2, 2 * MathF.Atan2(q.y, q.w), 0); } else if (s < -.99999f) { r = new Vector3(-MathF.PI / 2, -2 * MathF.Atan2(q.y, q.w), 0); } else r = new Vector3(MathF.Asin(s), MathF.Atan2(2 * (q.w * q.y + q.z * q.x), 1 - 2 * (q.x * q.x + q.y * q.y)), MathF.Atan2(2 * (q.w * q.z + q.x * q.y), 1 - 2 * (q.z * q.z + q.x * q.x))); }
        public static void Internal_ToAxisAngleRad_Injected(ref Quaternion q0, out Vector3 axis, out float angle) { var q = Quaternion.Normalize(q0); angle = 2 * MathF.Acos(Mathf.Clamp(q.w, -1, 1)); float s = MathF.Sqrt(MathF.Max(0, 1 - q.w * q.w)); axis = s < 1e-5f ? Vector3.right : new Vector3(q.x / s, q.y / s, q.z / s); }
        public static void AngleAxis_Injected(float angle, ref Vector3 axis, out Quaternion r) { float m = axis.magnitude; if (m < 1e-6f) { r = Quaternion.identity; return; } float h = angle * Mathf.Deg2Rad / 2, s = MathF.Sin(h) / m; r = new Quaternion(axis.x * s, axis.y * s, axis.z * s, MathF.Cos(h)); }
        public static void LookRotation_Injected(ref Vector3 f, ref Vector3 u, out Quaternion r) { var z = f.normalized; if (z.sqrMagnitude < 1e-8f) { r = Quaternion.identity; return; } var x = Vector3.Cross(u, z); if (x.sqrMagnitude < 1e-10f) { r = Quaternion.FromToRotation(Vector3.forward, z); return; } x.Normalize(); var y = Vector3.Cross(z, x); r = Rot(x, y, z); }
        public static Quaternion Rot(Vector3 x, Vector3 y, Vector3 z)
        {
            float tr = x.x + y.y + z.z; Quaternion q; if (tr > 0) { float s = MathF.Sqrt(tr + 1) * 2; q = new Quaternion((y.z - z.y) / s, (z.x - x.z) / s, (x.y - y.x) / s, .25f * s); } else if (x.x > y.y && x.x > z.z) { float s = MathF.Sqrt(1 + x.x - y.y - z.z) * 2; q = new Quaternion(.25f * s, (y.x + x.y) / s, (z.x + x.z) / s, (y.z - z.y) / s); } else if (y.y > z.z) { float s = MathF.Sqrt(1 + y.y - x.x - z.z) * 2; q = new Quaternion((y.x + x.y) / s, .25f * s, (z.y + y.z) / s, (z.x - x.z) / s); } else { float s = MathF.Sqrt(1 + z.z - x.x - y.y) * 2; q = new Quaternion((z.x + x.z) / s, (z.y + y.z) / s, .25f * s, (x.y - y.x) / s); } return Quaternion.Normalize(q);
        }
    }
    public static class UnityEngine_Matrix4x4
    {
        public static void GetRotation_Injected(ref Matrix4x4 m, out Quaternion r) { Vector3 x = m.GetColumn(0), y = m.GetColumn(1), z = m.GetColumn(2); if (Vector3.Dot(Vector3.Cross(x, y), z) < 0) x = -x; r = UnityEngine_Quaternion.Rot(x.normalized, y.normalized, z.normalized); }
        public static void GetLossyScale_Injected(ref Matrix4x4 m, out Vector3 r) { Vector3 x = m.GetColumn(0), y = m.GetColumn(1), z = m.GetColumn(2); r = new Vector3(x.magnitude, y.magnitude, z.magnitude); if (Vector3.Dot(Vector3.Cross(x, y), z) < 0) r.x = -r.x; }
        public static bool IsIdentity_Injected(ref Matrix4x4 m) => m == Matrix4x4.identity; public static bool ValidTRS_Injected(ref Matrix4x4 m) => true;
        public static void TRS_Injected(ref Vector3 p, ref Quaternion q, ref Vector3 s, out Matrix4x4 r)
        {
            float x = q.x * 2, y = q.y * 2, z = q.z * 2, xx = q.x * x, yy = q.y * y, zz = q.z * z, xy = q.x * y, xz = q.x * z, yz = q.y * z, wx = q.w * x, wy = q.w * y, wz = q.w * z; r = default;
            r.m00 = (1 - (yy + zz)) * s.x; r.m10 = (xy + wz) * s.x; r.m20 = (xz - wy) * s.x; r.m01 = (xy - wz) * s.y; r.m11 = (1 - (xx + zz)) * s.y; r.m21 = (yz + wx) * s.y; r.m02 = (xz + wy) * s.z; r.m12 = (yz - wx) * s.z; r.m22 = (1 - (xx + yy)) * s.z; r.m03 = p.x; r.m13 = p.y; r.m23 = p.z; r.m33 = 1;
        }
        static System.Numerics.Matrix4x4 Num(in Matrix4x4 m) => new(m.m00, m.m01, m.m02, m.m03, m.m10, m.m11, m.m12, m.m13, m.m20, m.m21, m.m22, m.m23, m.m30, m.m31, m.m32, m.m33);
        public static float GetDeterminant_Injected(ref Matrix4x4 m) => Num(m).GetDeterminant();
        public static void Inverse_Injected(ref Matrix4x4 m, out Matrix4x4 r)
        {
            var a = new double[4, 8]; for (int i = 0; i < 4; i++) { for (int j = 0; j < 4; j++) a[i, j] = m[i, j]; a[i, 4 + i] = 1; }
            for (int c = 0; c < 4; c++) { int p = c; for (int i = c + 1; i < 4; i++) if (Math.Abs(a[i, c]) > Math.Abs(a[p, c])) p = i; if (Math.Abs(a[p, c]) < 1e-30) { r = default; return; } if (p != c) for (int j = 0; j < 8; j++) (a[p, j], a[c, j]) = (a[c, j], a[p, j]); double d = 1 / a[c, c]; for (int j = 0; j < 8; j++) a[c, j] *= d; for (int i = 0; i < 4; i++) if (i != c) { double f = a[i, c]; if (f != 0) for (int j = 0; j < 8; j++) a[i, j] -= f * a[c, j]; } }
            r = default; for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) r[i, j] = (float)a[i, 4 + j];
        }
        public static bool Inverse3DAffine_Injected(ref Matrix4x4 m, ref Matrix4x4 r) { Inverse_Injected(ref m, out r); return true; }
        public static void Transpose_Injected(ref Matrix4x4 m, out Matrix4x4 r) { r = default; for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) r[i, j] = m[j, i]; }
        public static void Ortho_Injected(float l, float r, float b, float t, float n, float f, out Matrix4x4 m) { m = Matrix4x4.identity; m.m00 = 2 / (r - l); m.m11 = 2 / (t - b); m.m22 = -2 / (f - n); m.m03 = -(r + l) / (r - l); m.m13 = -(t + b) / (t - b); m.m23 = -(f + n) / (f - n); }
        public static void Frustum_Injected(float l, float r, float b, float t, float n, float f, out Matrix4x4 m) { m = default; m.m00 = 2 * n / (r - l); m.m11 = 2 * n / (t - b); m.m02 = (r + l) / (r - l); m.m12 = (t + b) / (t - b); m.m22 = -(f + n) / (f - n); m.m23 = -2 * f * n / (f - n); m.m32 = -1; }
        public static void Perspective_Injected(float fov, float a, float n, float f, out Matrix4x4 m) { float t = n * MathF.Tan(fov * Mathf.Deg2Rad / 2), r = t * a; Frustum_Injected(-r, r, -t, t, n, f, out m); }
        public static void LookAt_Injected(ref Vector3 from, ref Vector3 to, ref Vector3 up, out Matrix4x4 r) => r = Matrix4x4.TRS(from, Quaternion.LookRotation(to - from, up), Vector3.one);
        public static void DecomposeProjection_Injected(ref Matrix4x4 m, out FrustumPlanes r) { r = default; if (m.m32 == 0) { r.zNear = (m.m23 + 1) / m.m22; r.zFar = (m.m23 - 1) / m.m22; r.right = (1 - m.m03) / m.m00; r.left = (-1 - m.m03) / m.m00; r.top = (1 - m.m13) / m.m11; r.bottom = (-1 - m.m13) / m.m11; } else { r.zNear = m.m23 / (m.m22 - 1); r.zFar = m.m23 / (m.m22 + 1); r.right = r.zNear * (1 + m.m02) / m.m00; r.left = r.zNear * (m.m02 - 1) / m.m00; r.top = r.zNear * (1 + m.m12) / m.m11; r.bottom = r.zNear * (m.m12 - 1) / m.m11; } }
        public static bool CompareApproximately_Injected(ref Matrix4x4 a, ref Matrix4x4 b, float t) { for (int i = 0; i < 16; i++) if (Mathf.Abs(a[i] - b[i]) > t) return false; return true; }
    }
    public static class UnityEngine_Bounds
    {
        public static bool Contains_Injected(ref Bounds b, ref Vector3 p) { var a = b.min; var c = b.max; return p.x >= a.x && p.y >= a.y && p.z >= a.z && p.x <= c.x && p.y <= c.y && p.z <= c.z; }
        public static float SqrDistance_Injected(ref Bounds b, ref Vector3 p) { ClosestPoint_Injected(ref b, ref p, out var c); return (c - p).sqrMagnitude; }
        public static void ClosestPoint_Injected(ref Bounds b, ref Vector3 p, out Vector3 r) => r = Vector3.Max(b.min, Vector3.Min(b.max, p));
        public static bool IntersectRayAABB_Injected(ref Ray ray, ref Bounds b, out float dist) { dist = 0; float t0 = float.NegativeInfinity, t1 = float.PositiveInfinity; var o = ray.origin; var d = ray.direction; var mn = b.min; var mx = b.max; for (int i = 0; i < 3; i++) { if (Mathf.Abs(d[i]) < 1e-9f) { if (o[i] < mn[i] || o[i] > mx[i]) return false; continue; } float a = (mn[i] - o[i]) / d[i], c = (mx[i] - o[i]) / d[i]; if (a > c) (a, c) = (c, a); t0 = Mathf.Max(t0, a); t1 = Mathf.Min(t1, c); } if (t0 > t1 || t1 < 0) return false; dist = t0 < 0 ? t1 : t0; return true; }
    }
}
