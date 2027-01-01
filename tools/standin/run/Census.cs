using System; using System.Collections; using System.Collections.Generic; using System.Linq; using System.Reflection; using System.Runtime.CompilerServices; using DarkestDungeon3; using DarkestDungeon3.Core.Campaign; using UnityEngine;
namespace Run
{
    /// <summary>
    /// What the mod holds in the computer's memory, by who holds it: from every static of its two libraries and every component of its own, through all they point to.
    /// The engine's side (pictures on the card, meshes) is not in it; "memory" tells of the pictures.
    /// </summary>
    public static class Census
    {
        private sealed class Same : IEqualityComparer<object> { bool IEqualityComparer<object>.Equals(object a, object b) => ReferenceEquals(a, b); int IEqualityComparer<object>.GetHashCode(object o) => RuntimeHelpers.GetHashCode(o); }
        private static readonly Dictionary<Type, FieldInfo[]> Fields = new(); private static readonly Dictionary<Type, int> Sizes = new();

        private static FieldInfo[] Of(Type t)
        {
            if (Fields.TryGetValue(t, out var f)) return f;
            var all = new List<FieldInfo>(); for (var b = t; b != null && b != typeof(object); b = b.BaseType) all.AddRange(b.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Where(x => !x.FieldType.IsPrimitive && !x.FieldType.IsEnum && !x.FieldType.IsPointer));
            return Fields[t] = all.ToArray();
        }

        private static int Size(Type t)
        {
            if (t.IsPrimitive) return t == typeof(byte) || t == typeof(bool) || t == typeof(sbyte) ? 1 : t == typeof(short) || t == typeof(char) || t == typeof(ushort) ? 2 : t == typeof(int) || t == typeof(float) || t == typeof(uint) ? 4 : 8;
            if (!t.IsValueType) return 8; if (t.IsEnum) return 4; if (Sizes.TryGetValue(t, out int s)) return s; s = 0;
            foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)) s += Size(f.FieldType); return Sizes[t] = Math.Max(1, s);
        }

        private static bool Foreign(Type t) { string n = t.Assembly.GetName().Name; return n is "SimNative" or "SimGame" or "run" || n.StartsWith("UnityEngine") || n.StartsWith("Unity.") || n.StartsWith("IronCrown") || n.StartsWith("0Harmony") || n.StartsWith("BepInEx") || n.StartsWith("FMOD") || n.StartsWith("MonoMod") || typeof(MemberInfo).IsAssignableFrom(t) || typeof(Delegate).IsAssignableFrom(t) || t.Namespace?.StartsWith("System.Threading") == true || t.Namespace?.StartsWith("System.Reflection") == true; }

        public static void Tell(int lines)
        {
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); var seen = new HashSet<object>(new Same()); var holders = new List<(string Who, object What)>();
            foreach (var library in new[] { typeof(Plugin).Assembly, typeof(SaveFile).Assembly }) foreach (var t in library.GetTypes().Where(t => !t.ContainsGenericParameters)) foreach (var f in t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                if (!f.IsLiteral && !f.FieldType.IsPrimitive) { try { if (f.GetValue(null) is { } v && v is not string) holders.Add((t.FullName.Replace("DarkestDungeon3.", "") + "." + f.Name, v)); } catch { } }
            foreach (var c in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>().Where(c => c.GetType().Assembly == typeof(Plugin).Assembly)) foreach (var f in Of(c.GetType())) if (f.GetValue(c) is { } v && v is not string) holders.Add((c.GetType().Name + "." + f.Name, v));
            var of = new List<(string Who, long Bytes, int Count, Dictionary<Type, long> Kinds)>();
            foreach (var (who, what) in holders.OrderBy(h => h.Who.Contains("Session") ? 0 : 1))
            {
                long bytes = 0; int count = 0; var kinds = new Dictionary<Type, long>(); var open = new Stack<object>(); open.Push(what);
                while (open.Count > 0)
                {
                    var o = open.Pop(); var t = o.GetType(); if (!t.IsValueType && !seen.Add(o)) continue; if (Foreign(t) && !t.IsValueType) continue; long own;
                    if (o is string s) own = 22 + 2L * s.Length;
                    else if (o is Array a)
                    {
                        var e = t.GetElementType(); own = 24 + a.LongLength * Size(e); if (!e.IsPrimitive && !e.IsEnum && e != typeof(Vector3) && e != typeof(Vector2) && e != typeof(Color) && e != typeof(Color32) && e != typeof(Vector4)) foreach (var x in a) if (x != null && (!x.GetType().IsValueType || Of(x.GetType()).Length > 0)) open.Push(x);
                    }
                    else { own = t.IsValueType ? 0 : 16 + t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Sum(f => (long)Size(f.FieldType)); foreach (var f in Of(t)) { object x; try { x = f.GetValue(o); } catch { continue; } if (x != null && !(x.GetType().IsValueType && Of(x.GetType()).Length == 0)) open.Push(x); } }
                    bytes += own; count++; kinds[t] = kinds.GetValueOrDefault(t) + own;
                }
                of.Add((who, bytes, count, kinds));
            }
            Console.WriteLine($"census: all managed {GC.GetTotalMemory(false) >> 20} MB, the mod's {of.Sum(x => x.Bytes) >> 20} MB in {of.Sum(x => x.Count)} objects");
            foreach (var x in of.OrderByDescending(x => x.Bytes).Take(lines)) Console.WriteLine($"  {x.Bytes / 1048576.0,8:0.00} MB {x.Count,8} objects  {x.Who}: " + string.Join(", ", x.Kinds.OrderByDescending(k => k.Value).Take(4).Select(k => $"{k.Key.Name} {k.Value / 1048576.0:0.0}")));
        }
    }
}
