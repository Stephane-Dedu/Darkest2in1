using System; using System.Collections.Generic; using System.Linq; using UnityEngine; using UObj = UnityEngine.Object;
namespace Sim
{
    /// <summary>One frame of the game, in the engine's own order.</summary>
    public static class Loop
    {
        public class Input { public EventType type; public int button; public KeyCode key; public char ch; public Vector2 delta; public EventModifiers mods; }
        public static readonly Queue<Input> Inputs = new(); public static Action<float> Animate; public static Action Before, After; static readonly Dictionary<SMono, int> depth = new(); static readonly Dictionary<SMono, int> ids = new(); public static readonly Dictionary<string, double> Cost = new(); static readonly System.Diagnostics.Stopwatch watch = new(); public static bool Interface = true, Picture = true;
        static void Timed(string n, Action a) { double t = watch.Elapsed.TotalMilliseconds; a(); Cost[n] = watch.Elapsed.TotalMilliseconds - t; }
        public static void Frame(float dt)
        {
            watch.Start(); Clock.Frame++; Clock.UnscaledDelta = dt; Clock.Unscaled += dt; Clock.Delta = dt * Clock.Scale; Clock.Scaled += Clock.Delta; Before?.Invoke();
            Timed("Update", () => World.Each("Update")); Timed("coroutines", () => World.Coroutines(false)); Timed("animation", () => Animate?.Invoke(Clock.Delta)); Timed("LateUpdate", () => World.Each("LateUpdate"));
            Timed("particles", () => { foreach (var p in Reg.Snapshot().OfType<SPart>()) if (p.go.Live) p.Tick(p.unscaled ? Clock.UnscaledDelta : Clock.Delta); });
            if (Picture) Timed("cameras", Painter.Frame); else Painter.Queue.Clear(); if (Interface) Timed("interface", Pages); World.Coroutines(true); World.Sweep(); After?.Invoke(); Meter.Frame();
        }
        static void Pages()
        {
            Gpu.SetActive(null); var list = World.Order().Where(m => !m.dead && m.on && m.gui != null).ToList(); if (list.Count == 0) { Inputs.Clear(); return; }
            Pass(list, new SEvent { type = EventType.Layout, raw = EventType.Layout }, true); while (Inputs.Count > 0) { var i = Inputs.Dequeue(); Pass(list, new SEvent { type = i.type, raw = i.type, button = i.button, key = i.key, ch = i.ch, delta = i.delta, mods = i.mods, clicks = 1 }, false); Pass(list, new SEvent { type = EventType.Layout, raw = EventType.Layout }, true); }
            Pass(list, new SEvent { type = EventType.Repaint, raw = EventType.Repaint }, true); Gui.Now = null; Gui.Clips.Clear(); Event.s_Current = null; Gpu.SetActive(null);
        }
        // SLOWUI=<ms>: tells of every pass of a page that takes longer.
        static readonly double Slow = double.TryParse(Environment.GetEnvironmentVariable("SLOWUI"), out double ms) ? ms : double.MaxValue;
        static void Pass(List<SMono> list, SEvent e, bool all)
        {
            int D(SMono m) => depth.TryGetValue(m, out var d) ? d : 0; var order = e.type == EventType.Repaint ? list.OrderByDescending(D) : list.OrderBy(D); foreach (var m in order.ToList())
            {
                if (m.dead || !m.on || (e.type == EventType.Layout && !m.layout)) continue; if (!ids.TryGetValue(m, out int id)) ids[m] = id = ids.Count + 1; Gpu.SetActive(null); Gui.Script = id; Gui.Reset(); Gui.SetEvent(e, Gui.Mouse); Gui.Retarget(); var ev = new Event(); ev.m_Ptr = Reg.Box(e); Event.s_Current = ev; GUIUtility.BeginGUI(0, m.id, m.layout ? 1 : 0);
                long since = System.Diagnostics.Stopwatch.GetTimestamp();
                World.Run(m.gui, m.managed.GetType().Name + ".OnGUI " + e.type); if (!m.dead) depth[m] = Gui.Depth;
                double took = (System.Diagnostics.Stopwatch.GetTimestamp() - since) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                if (took >= Slow) Console.WriteLine($"slow page: {took:0} ms, ended {(DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMilliseconds:0} ms after the start, {m.managed.GetType().Name} {e.type} at {Gui.Mouse.x * 1920f / Gpu.Width:0},{Gui.Mouse.y * 1080f / Gpu.Height:0}"); World.Run(() => GUIUtility.EndGUI(m.layout ? 1 : 0), "end of the interface pass"); if (!all && e.type == EventType.Used) break;
            }
        }
        /// <summary>The engine's own plain skin.</summary>
        public static void MakeSkin(Font font)
        {
            Gui.Default = font; var k = ScriptableObject.CreateInstance<GUISkin>(); k.m_Font = null; GUIStyle S(string n, bool wrap, TextAnchor a, int[] pad, int[] margin, TextClipping clip, float grey) { var s = new GUIStyle { name = n, wordWrap = wrap, alignment = a, clipping = clip, richText = true, padding = new RectOffset(pad[0], pad[1], pad[2], pad[3]), margin = new RectOffset(margin[0], margin[1], margin[2], margin[3]) }; s.normal.textColor = new Color(grey, grey, grey, 1); return s; }
            var m4 = new[] { 4, 4, 4, 4 }; k.label = S("label", true, TextAnchor.UpperLeft, new[] { 0, 0, 3, 3 }, m4, TextClipping.Clip, 1f); k.box = S("box", false, TextAnchor.UpperCenter, m4, m4, TextClipping.Clip, .8f); k.button = S("button", false, TextAnchor.MiddleCenter, new[] { 6, 6, 3, 3 }, m4, TextClipping.Clip, .9f); k.textField = S("textfield", false, TextAnchor.UpperLeft, new[] { 3, 3, 3, 3 }, m4, TextClipping.Clip, .79f); k.textArea = S("textarea", true, TextAnchor.UpperLeft, new[] { 3, 3, 3, 3 }, m4, TextClipping.Clip, .9f); k.toggle = S("toggle", false, TextAnchor.UpperLeft, new[] { 15, 0, 3, 0 }, m4, TextClipping.Clip, .89f); k.window = S("window", false, TextAnchor.UpperCenter, new[] { 10, 10, 20, 10 }, new[] { 0, 0, 0, 0 }, TextClipping.Clip, 1f); k.name = "GameSkin"; UObj.DontDestroyOnLoad(k); Gui.Skin = k;
        }
    }
}
