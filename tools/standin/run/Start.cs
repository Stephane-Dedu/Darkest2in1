using System; using System.IO; using System.Reflection; using System.Runtime.Loader;
namespace Run
{
    /// <summary>Finds the joined libraries first, then hands over.</summary>
    public static class Start
    {
        /// <summary>The joined libraries: SIMLIB names another folder, such as the one of the fight bench (bench.sh).</summary>
        public static readonly string Libraries = Environment.GetEnvironmentVariable("SIMLIB") ?? "/home/user/sim/lib/";
        public static int Main(string[] args) { AssemblyLoadContext.Default.Resolving += (c, n) => { var p = Libraries + n.Name + ".dll"; return File.Exists(p) ? c.LoadFromAssemblyPath(p) : null; }; try { return Go(args); } catch (Exception e) { for (var x = e; x != null; x = x.InnerException) { Console.WriteLine(x.GetType().FullName + ": " + Safe(() => x.Message)); foreach (var f in new System.Diagnostics.StackTrace(x, false).GetFrames()) Console.WriteLine("   " + Safe(() => f.GetMethod()?.DeclaringType?.FullName + "." + f.GetMethod()?.Name + " +" + f.GetILOffset().ToString("x"))); } return 1; } }
        static string Safe(Func<string> f) { try { return f(); } catch (Exception e) { return "?" + e.GetType().Name; } }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] static int Go(string[] a) { if (File.Exists(Libraries + "SimSwitches.dll")) Assembly.Load("SimSwitches").GetType("Sim.Switches").GetMethod("Install").Invoke(null, null); return Stage.Run(a); }
    }
}
