using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Assets.Code.Game;
using DarkestDungeon3.Dd2;

namespace DarkestDungeon3.Runtime;

/// <summary>
/// Mono compiles a method when it is called for the first time. So whatever a player does first after starting the game, opens a page or walks
/// into a fight, stutters a little more than it ever will again: what the mod does at a fight's start takes 50 ms to compile. All of the mod's
/// methods are compiled before they are wanted instead, a little in every frame in which nothing moves: about a second of work altogether.
/// </summary>
/// <remarks>Not in the background: Mono sets a class up while it compiles what uses it, and Unity wants some of that on its own thread.
/// A compiler that fell over one of them would take the game with it; a mark on the disk says so to the next start, which goes without.</remarks>
internal static class CompiledAhead
{
    private const double Covered = 3.0, Open = 1.0;         // ms a frame, under a page that hides the world and in sight of it
    private const BindingFlags Its = BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

    private static Task<List<MethodBase>> _listing;
    private static List<MethodBase> _methods;
    private static int _next, _frames, _refused;
    private static double _spent;
    private static string _first;
    private static bool _done;

    internal static void Update(Driver driver)
    {
        if (_done) return;
        double budget = Budget(driver);
        if (budget <= 0.0) return;
        _listing ??= Task.Run(Methods);
        if (_methods == null)
        {
            if (!_listing.IsCompleted) return;
            if (_listing.IsFaulted) { _done = true; Plugin.Log.LogWarning("[compiled ahead] " + _listing.Exception?.GetBaseException().Message); return; }
            if (!Begins()) { _done = true; Plugin.Log.LogWarning("[compiled ahead] the game did not come back from it the last time: left alone"); return; }
            _methods = _listing.Result;
        }
        using var _ = FrameTally.Time("methods compiled ahead");
        long from = Stopwatch.GetTimestamp();
        double took = 0.0;
        while (_next < _methods.Count && took < budget)
        {
            Compile(_methods[_next++]);
            took = (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency;
        }
        _spent += took;
        _frames++;
        if (_next < _methods.Count) return;
        _done = true;
        Ends();
        Plugin.Log.LogInfo($"[compiled ahead] {_methods.Count} methods in {_frames} frames, {_spent:0} ms{(_refused > 0 ? $"; {_refused} refused, first {_first}" : "")}");
        _methods = null;
        _listing = null;
    }

    private static string Mark => Path.Combine(BepInEx.Paths.CachePath, "piral.darkestdungeon3.compiling");

    // False when the mark of this very build is still there from the last time.
    private static bool Begins()
    {
        string build = typeof(CompiledAhead).Module.ModuleVersionId.ToString();
        try
        {
            if (File.Exists(Mark) && File.ReadAllText(Mark) == build) return false;
            Directory.CreateDirectory(BepInEx.Paths.CachePath);
            File.WriteAllText(Mark, build);
            UnityEngine.Application.quitting += Ends;
        }
        catch (Exception e) { Plugin.Log.LogWarning("[compiled ahead] no mark: " + e.Message); }
        return true;
    }

    private static void Ends()
    {
        UnityEngine.Application.quitting -= Ends;
        try { File.Delete(Mark); }
        catch (Exception e) { Plugin.Log.LogWarning("[compiled ahead] the mark stays: " + e.Message); }
    }

    // Nothing of ours has to wait for it: no frame of a walk, of a fight or of a change of scenes.
    private static double Budget(Driver driver)
    {
        if (Dd2Api.Modes?.IsChangingState() != false) return 0.0;
        if (Ui.LoadingPage.Visible) return Covered;
        return driver.Phase switch
        {
            Phase.Off => GameModeMgr.CurrentMode == GameModeType.MAIN_MENU ? Covered : 0.0,
            Phase.Hamlet or Phase.Homecoming => Open,
            Phase.Crawling => driver.PartyStands && !driver.FightComing ? Open : 0.0,
            _ => 0.0,
        };
    }

    private static void Compile(MethodBase method)
    {
        try { method.MethodHandle.GetFunctionPointer(); }
        catch (Exception e)
        {
            e = e.GetBaseException();
            if (_refused++ == 0) _first = $"{method.DeclaringType?.Name}.{method.Name}: {e.GetType().Name} {e.Message}";
        }
    }

    /// <summary>The pages first: they are what a player opens first.</summary>
    private static List<MethodBase> Methods()
    {
        static IEnumerable<Type> Types(Assembly assembly)
        {
            try { return assembly.GetTypes(); }
            catch (ReflectionTypeLoadException e) { return e.Types.Where(type => type != null); }
        }
        static bool HasBody(MethodBase method) => !method.IsAbstract && !method.ContainsGenericParameters
            && (method.Attributes & MethodAttributes.PinvokeImpl) == 0
            && (method.GetMethodImplementationFlags() & (MethodImplAttributes.CodeTypeMask | MethodImplAttributes.InternalCall)) == MethodImplAttributes.IL;
        return Types(typeof(Driver).Assembly).Concat(Types(typeof(Core.Rng).Assembly))
            .Where(type => !type.ContainsGenericParameters)
            .OrderBy(type => type.Namespace == typeof(Ui.Gui).Namespace ? 0 : type.Namespace == typeof(Dd1Backdrop).Namespace ? 2 : 1)
            .SelectMany(type => type.GetMethods(Its).Cast<MethodBase>().Concat(type.GetConstructors(Its & ~BindingFlags.Static)))
            .Where(HasBody).ToList();
    }
}
