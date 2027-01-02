using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using BepInEx; using BepInEx.Logging; using DarkestDungeon3; using DarkestDungeon3.Runtime; using Sim; using UnityEngine; using Logger = BepInEx.Logging.Logger;
namespace Run
{
    public class Lines : ILogListener { public readonly List<string> All = new(); readonly HashSet<string> Seen = new(); public void LogEvent(object s, LogEventArgs e) { var t = $"[{e.Level}] {e.Data}"; lock (All) { All.Add(t); if ((e.Level & (LogLevel.Error | LogLevel.Warning | LogLevel.Fatal)) != 0 && !Seen.Add(t)) return; } if (Stage.Loud || (e.Level & (LogLevel.Error | LogLevel.Warning | LogLevel.Fatal)) != 0) Console.WriteLine($"{Stage.Watch.Elapsed.TotalSeconds,6:0.0} {t}"); } public void Dispose() { } }
    /// <summary>Starts the real plugin inside the stand-in engine, and steps it.</summary>
    public static class Stage
    {
        public static bool Loud = true; public static readonly Stopwatch Watch = Stopwatch.StartNew(); public static Lines Book = new(); public static string Out = Environment.GetEnvironmentVariable("LOOK") ?? "/home/user/look/sim";
        public static int Run(string[] args)
        {
            Steady.Begin(); First(); Directory.CreateDirectory(Out); { var window = (Environment.GetEnvironmentVariable("WINDOW") ?? "1920x1080").Split('x'); Gpu.Width = int.Parse(window[0]); Gpu.Height = int.Parse(window[1]); } Gpu.Start(); World.NewGo((GameObject)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(GameObject)), "scene"); { var root = Environment.GetEnvironmentVariable("ROOT") ?? "/home/user/sim/root"; Paths.SetExecutablePath(root + "/Darkest Dungeon II.exe", root + "/BepInEx", "/home/user/sim/lib", null); } Logger.Listeners.Add(Book); Pipe.Make(); N.Assets_Code_DLC_DLCManager.Labels = Bench.AllLabels(); Texts(); Assets.Code.Utils.SingletonMonoBehaviour<Assets.Code.Actor.ActorCreateGameObjectBhv>.s_instance = Pipe.Bare<Assets.Code.Actor.ActorCreateGameObjectBhv>("actors"); Assets.Code.Utils.SingletonMonoBehaviour<Assets.Code.Rendering.RenderingManager>.s_instance = Pipe.Bare<Assets.Code.Rendering.RenderingManager>("rendering"); Loop.MakeSkin(null); Shaders.Own = Native.Paint; Native.Ambient(new Color(.35f, .35f, .35f)); Loop.Animate = Figures.Animate; Loop.Before = () => Depot.Tick(Clock.UnscaledDelta);
            var menu = new GameObject("Main Camera") { tag = "MainCamera" }; var eye = menu.AddComponent<Camera>(); eye.cullingMask = 0; eye.clearFlags = CameraClearFlags.SolidColor; eye.backgroundColor = Color.black; eye.depth = -100; menu.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().SetRenderer(5); UnityEngine.Object.DontDestroyOnLoad(menu);
            var host = new GameObject("BepInEx"); host.AddComponent<Plugin>(); Console.WriteLine($"{Watch.Elapsed.TotalSeconds:0.0}s the plugin is awake; failures {World.Failures.Count}");
            Scenes.Go(args); Console.WriteLine($"{Watch.Elapsed.TotalSeconds:0.0}s done, {World.Failures.Count} kinds of failure"); foreach (var f in World.Failures.Take(20)) Console.WriteLine("  " + f); Environment.Exit(0); return 0;
        }
        /// <summary>DD2's own English texts, read by its own code from the player's files.</summary>
        static void Texts()
        {
            try
            {
                var dlc = Assets.Code.DLC.DLCManager.Instance; dlc.m_dlcConfigs ??= new(); dlc.m_dlcOwnership ??= new();
                var english = new Assets.Code.Locale.EnglishLocalizationData();
                foreach (var folder in Directory.GetDirectories(UnityEngine.Application.streamingAssetsPath + "/Localization/Sources")) english.AddLoadPath(folder, 1);
                var texts = Assets.Code.Utils.Singleton<Assets.Code.Locale.Localization>.m_instance ??= new Assets.Code.Locale.Localization(); texts.m_loadedLocData = english; texts.m_languageDef = Assets.Code.Locale.LanguageDefinition.CreateISO("en");
                Console.WriteLine("DD2's texts: " + (texts.TryGetString("skill_name_leper_combat_1_advisor_occlusion", false) ?? "none"));
            }
            catch (Exception e) { Console.WriteLine("no DD2 texts: " + (e.InnerException ?? e)); }
        }
        static void First() { var want = Environment.GetEnvironmentVariable("FIRST"); if (want == null) return; int left = 8; AppDomain.CurrentDomain.FirstChanceException += (o, e) => { if (left <= 0 || !e.Exception.GetType().Name.Contains(want)) return; left--; try { Console.WriteLine("first: " + e.Exception.GetType().Name + " " + e.Exception.Message); foreach (var f in new StackTrace(1, false).GetFrames().Take(14)) { var m = f.GetMethod(); Console.WriteLine("    " + m?.DeclaringType?.FullName + "." + m?.Name + " +" + f.GetILOffset()); } } catch { } }; }
        public static bool Real = true; static void Frame(float dt) { var w = Stopwatch.StartNew(); Loop.Frame(dt); if (Steady.On) { Steady.Settle(); return; } if (Real) { double rest = dt * 1000 - w.Elapsed.TotalMilliseconds; if (rest > 1) System.Threading.Thread.Sleep((int)rest); } } /// <summary>Steps without drawing the 3D pictures.</summary>
        public static bool Live; public static void Step(int n = 1, float dt = 1 / 30f) { if (Live) { Film(n, dt); return; } Loop.Picture = false; for (int i = 0; i < n; i++) Frame(dt); Loop.Picture = true; }
        /// <summary>Steps with every picture drawn.</summary>
        public static void Film(int n = 2, float dt = 1 / 30f) { Loop.Picture = true; for (int i = 0; i < n; i++) Frame(dt); }
        public static bool Until(Func<bool> done, float seconds, string what, float dt = 1 / 30f) { double end = Clock.Unscaled + seconds; var w = Stopwatch.StartNew(); int n = 0; try { while (!done()) { if (Clock.Unscaled > end || w.Elapsed.TotalSeconds > 100) { Console.WriteLine("gave up waiting: " + what); return false; } Loop.Picture = Pictures || ++n % 20 == 0; Frame(dt); } return true; } finally { Loop.Picture = true; } }
        public static bool Pictures;
        public static void Shot(string name, STex t = null) { var s = t ?? Gpu.Screen; var rgb = Gpu.Shot(s); var p = Path.Combine(Out, name + ".png"); using var f = File.Create(p); new StbImageWriteSharp.ImageWriter().WritePng(rgb, s.w, s.h, StbImageWriteSharp.ColorComponents.RedGreenBlue, f); Console.WriteLine($"{Watch.Elapsed.TotalSeconds,6:0.0} picture {name} ({string.Join(", ", Loop.Cost.Where(c => c.Value > 1).Select(c => $"{c.Key} {c.Value:0}ms"))})"); }
    }
}
