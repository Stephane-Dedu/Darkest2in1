// The attributes of xunit 2 that the project's tests use, and a small runner for them (NuGet cannot be reached here).
using System; using System.Collections; using System.Collections.Concurrent; using System.Collections.Generic; using System.Diagnostics; using System.Globalization; using System.IO; using System.Linq; using System.Reflection; using System.Text; using System.Threading; using System.Threading.Tasks;
namespace Xunit
{
    [AttributeUsage(AttributeTargets.Method)] public class FactAttribute : Attribute { public virtual string DisplayName { get; set; } public virtual string Skip { get; set; } public virtual int Timeout { get; set; } }
    [AttributeUsage(AttributeTargets.Method)] public class TheoryAttribute : FactAttribute { }
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)] public abstract class DataAttribute : Attribute { public virtual string Skip { get; set; } public abstract IEnumerable<object[]> GetData(MethodInfo m); }
    public sealed class InlineDataAttribute : DataAttribute { readonly object[] data; public InlineDataAttribute(params object[] data) => this.data = data ?? new object[] { null }; public override IEnumerable<object[]> GetData(MethodInfo m) => new[] { data }; }
    public sealed class MemberDataAttribute : DataAttribute
    {
        public string MemberName { get; } public object[] Parameters { get; } public Type MemberType { get; set; } public MemberDataAttribute(string name, params object[] parameters) { MemberName = name; Parameters = parameters; }
        public override IEnumerable<object[]> GetData(MethodInfo m)
        {
            const BindingFlags all = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy; var t = MemberType ?? m.DeclaringType;
            object v = t.GetProperty(MemberName, all)?.GetValue(null) ?? t.GetField(MemberName, all)?.GetValue(null) ?? t.GetMethod(MemberName, all)?.Invoke(null, Parameters) ?? throw new ArgumentException("no data " + MemberName);
            foreach (var x in (IEnumerable)v) yield return x as object[] ?? throw new ArgumentException("not object[]: " + MemberName);
        }
    }
    public abstract class TheoryData : IEnumerable<object[]> { readonly List<object[]> rows = new(); protected void AddRow(params object[] v) => rows.Add(v); public IEnumerator<object[]> GetEnumerator() => rows.GetEnumerator(); IEnumerator IEnumerable.GetEnumerator() => rows.GetEnumerator(); }
    public class TheoryData<A> : TheoryData { public void Add(A a) => AddRow(a); } public class TheoryData<A, B> : TheoryData { public void Add(A a, B b) => AddRow(a, b); } public class TheoryData<A, B, C> : TheoryData { public void Add(A a, B b, C c) => AddRow(a, b, c); } public class TheoryData<A, B, C, D> : TheoryData { public void Add(A a, B b, C c, D d) => AddRow(a, b, c, d); } public class TheoryData<A, B, C, D, E> : TheoryData { public void Add(A a, B b, C c, D d, E e) => AddRow(a, b, c, d, e); }
    public enum CollectionBehavior { CollectionPerAssembly, CollectionPerClass }
    [AttributeUsage(AttributeTargets.Assembly)] public sealed class CollectionBehaviorAttribute : Attribute { public CollectionBehaviorAttribute() { } public CollectionBehaviorAttribute(CollectionBehavior b) { Behavior = b; } public CollectionBehavior Behavior = CollectionBehavior.CollectionPerClass; public bool DisableTestParallelization { get; set; } public int MaxParallelThreads { get; set; } }
    [AttributeUsage(AttributeTargets.Class)] public sealed class CollectionAttribute : Attribute { public string Name; public CollectionAttribute(string name) => Name = name; } [AttributeUsage(AttributeTargets.Class)] public sealed class CollectionDefinitionAttribute : Attribute { public CollectionDefinitionAttribute(string name) { } public bool DisableParallelization { get; set; } }
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public sealed class TraitAttribute : Attribute { public TraitAttribute(string name, string value) { } }
    public interface IClassFixture<T> where T : class { } public interface ICollectionFixture<T> where T : class { }
}
namespace Xunit.Abstractions { public interface ITestOutputHelper { void WriteLine(string message); void WriteLine(string format, params object[] args); } }
namespace Xunit.Local
{
    using Xunit; using Xunit.Abstractions;
    public sealed class Said : ITestOutputHelper { public readonly StringBuilder Text = new(); public void WriteLine(string m) { lock (Text) Text.AppendLine(m); } public void WriteLine(string f, params object[] a) { lock (Text) Text.AppendLine(string.Format(f, a)); } }
    /// <summary>run [--filter part of a name] [--list] [--slow n] [--out]: a class at a time, classes side by side unless the assembly forbids it.</summary>
    public static class Runner
    {
        sealed record Case(Type Class, MethodInfo Method, object[] Data, string Name, string Skip);
        public static int Run(Assembly a, string[] args)
        {
            string filter = null; bool list = false, tell = false; int slow = 0, threads = Environment.ProcessorCount; for (int i = 0; i < args.Length; i++) switch (args[i]) { case "--filter": filter = args[++i]; break; case "--list": list = true; break; case "--out": tell = true; break; case "--slow": slow = int.Parse(args[++i]); break; case "--threads": threads = int.Parse(args[++i]); break; }
            var any = (filter ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim().Replace("FullyQualifiedName~", "")).ToArray();
            var classes = new List<List<Case>>(); var broken = new List<string>();
            foreach (var t in a.GetTypes().Where(t => t.IsClass && !t.IsAbstract).OrderBy(t => t.FullName, StringComparer.Ordinal))
            {
                var l = new List<Case>(); foreach (var m in t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)) { var f = m.GetCustomAttribute<FactAttribute>(true); if (f == null) continue; string n = t.FullName + "." + m.Name; if (f is not TheoryAttribute) { l.Add(new(t, m, Array.Empty<object>(), n, f.Skip)); continue; } try { int k = 0; foreach (var d in m.GetCustomAttributes<DataAttribute>(true)) foreach (var row in d.GetData(m)) { l.Add(new(t, m, row, n + "(" + string.Join(", ", row.Select(Show)) + ")", f.Skip ?? d.Skip)); k++; } if (k == 0) broken.Add(n + ": a theory without data"); } catch (Exception e) { broken.Add(n + ": " + (e.InnerException ?? e).Message); } }
                if (any.Length > 0) l.RemoveAll(c => !any.Any(x => c.Name.Contains(x, StringComparison.OrdinalIgnoreCase))); if (l.Count > 0) classes.Add(l);
            }
            if (list) { foreach (var c in classes.SelectMany(x => x)) Console.WriteLine(c.Name); return 0; }
            var rule = a.GetCustomAttribute<CollectionBehaviorAttribute>(); if (rule != null && rule.DisableTestParallelization) threads = 1; int good = 0, skipped = 0; var bad = new ConcurrentQueue<(string, string)>(); var took = new ConcurrentQueue<(double, string)>(); var all = Stopwatch.StartNew();
            Parallel.ForEach(Partitioner.Create(classes, EnumerablePartitionerOptions.NoBuffering), new ParallelOptions { MaxDegreeOfParallelism = threads }, l => { foreach (var c in l) { if (c.Skip != null) { Interlocked.Increment(ref skipped); continue; } var w = Stopwatch.StartNew(); var said = new Said(); var e = One(c, said); took.Enqueue((w.Elapsed.TotalSeconds, c.Name)); if (e == null) Interlocked.Increment(ref good); else bad.Enqueue((c.Name, e)); if (tell && said.Text.Length > 0) lock (all) Console.WriteLine("--- " + c.Name + "\n" + said.Text); } });
            foreach (var b in broken) bad.Enqueue((b, "")); foreach (var (n, e) in bad.OrderBy(x => x.Item1)) Console.WriteLine("FAILED " + n + "\n" + e); if (slow > 0) foreach (var (s, n) in took.OrderByDescending(x => x.Item1).Take(slow)) Console.WriteLine($"{s,7:0.00} s  {n}");
            Console.WriteLine($"{(bad.IsEmpty ? "Passed" : "Failed")}! {a.GetName().Name}: {good} passed, {bad.Count} failed, {skipped} skipped, {good + bad.Count + skipped} in all, {all.Elapsed.TotalSeconds:0.0} s"); return bad.IsEmpty ? 0 : 1;
        }
        static string Show(object v) => v switch { null => "null", string s => "\"" + s + "\"", IFormattable f => f.ToString(null, CultureInfo.InvariantCulture), _ => v.ToString() };
        static string One(Case c, Said said)
        {
            object o = null; try
            {
                if (!c.Method.IsStatic) { var k = c.Class.GetConstructors().Single(); o = k.Invoke(k.GetParameters().Select(p => p.ParameterType == typeof(ITestOutputHelper) ? said : throw new NotSupportedException("constructor wants " + p.ParameterType)).ToArray()); }
                var r = c.Method.Invoke(o, Fit(c.Method, c.Data)); if (r is Task t) t.GetAwaiter().GetResult(); else if (r is ValueTask v) v.GetAwaiter().GetResult(); return null;
            }
            catch (Exception e) { while (e is TargetInvocationException && e.InnerException != null) e = e.InnerException; return "    " + (e.GetType().Name + ": " + e.Message).Replace("\n", "\n    ") + "\n" + string.Join("\n", (e.StackTrace ?? "").Split('\n').Where(x => !x.Contains("Xunit.")).Take(6)); }
            finally { try { (o as IDisposable)?.Dispose(); } catch (Exception e) { Console.WriteLine("dispose " + c.Name + ": " + e.Message); } }
        }
        static object[] Fit(MethodInfo m, object[] d)
        {
            var p = m.GetParameters(); var r = new object[p.Length]; for (int i = 0; i < p.Length; i++) { if (i == p.Length - 1 && p[i].IsDefined(typeof(ParamArrayAttribute)) && !(d.Length == p.Length && (d[i] == null || p[i].ParameterType.IsInstanceOfType(d[i])))) { var t = p[i].ParameterType.GetElementType(); var x = Array.CreateInstance(t, Math.Max(0, d.Length - i)); for (int k = i; k < d.Length; k++) x.SetValue(To(d[k], t), k - i); r[i] = x; } else r[i] = i < d.Length ? To(d[i], p[i].ParameterType) : p[i].HasDefaultValue ? p[i].DefaultValue : throw new ArgumentException("too little data for " + m.Name); } return r;
        }
        static object To(object v, Type t) { if (v == null || t.IsInstanceOfType(v)) return v; var u = Nullable.GetUnderlyingType(t) ?? t; if (u.IsEnum) return v is string s ? Enum.Parse(u, s) : Enum.ToObject(u, v); if (v is IConvertible && typeof(IConvertible).IsAssignableFrom(u)) return Convert.ChangeType(v, u, CultureInfo.InvariantCulture); return v; }
    }
}
