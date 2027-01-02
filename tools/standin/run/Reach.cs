using System; using System.Collections.Generic; using System.Diagnostics; using System.Linq; using System.Reflection; using Sim; using UnityEngine;
namespace Run
{
    /// <summary>
    /// The order `reach`: does every button on the page get the clicks on it? In Unity's pages the button that is drawn first takes a press, and the one drawn
    /// last is the one the player sees, so a page that lies over something clickable may have buttons that do nothing. The mouse goes to five points of every
    /// button and the pages are asked who would take a press there. Nothing is pressed.
    /// </summary>
    static class Reach
    {
        record struct Spot(Rect Box, string Who);
        static readonly int Button = (int)typeof(GUI).GetField("s_ButonHash", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);

        public static void Check(string name)
        {
            Move(-100, -100); var all = Listen(); int tried = 0; var told = new HashSet<string>(); if (Environment.GetEnvironmentVariable("TELL") != null) foreach (var b in all) Console.WriteLine($"  button {b.Who} {Say(b.Box)}");
            foreach (var b in all)
            {
                if (b.Box.width < 4 || b.Box.height < 4) continue;
                foreach (var (fx, fy) in new[] { (.5f, .5f), (.12f, .15f), (.88f, .15f), (.12f, .85f), (.88f, .85f) })
                {
                    float x = b.Box.x + b.Box.width * fx, y = b.Box.y + b.Box.height * fy; if (x < 0 || y < 0 || x > 1920 || y > 1080) continue;
                    Move(x, y); tried++; var here = Listen().Where(s => s.Box.Contains(new Vector2(x, y))).ToList(); if (here.Count == 0) { if (told.Add(b.Who + " nobody")) Console.WriteLine($"reach: nobody takes a press at {x:0},{y:0} on {b.Who} {Say(b.Box)}"); continue; }
                    if (here.Count > 1 && here[0].Who != here[^1].Who && told.Add(here[0].Who + here[^1].Who)) Console.WriteLine($"reach: at {x:0},{y:0} {here[0].Who} {Say(here[0].Box)} takes the press from {string.Join(" and ", here.Skip(1).Select(h => h.Who + " " + Say(h.Box)).Distinct())}");
                }
            }
            Move(-100, -100); Console.WriteLine($"reach{(name == "" ? "" : " " + name)}: {all.Count} buttons, {tried} points, {told.Count} to look at");
        }
        static string Say(Rect r) => $"({r.x:0},{r.y:0} {r.width:0}x{r.height:0})";
        static void Move(float x, float y) { Gui.Mouse = new Vector2(x * Gpu.Width / 1920f, y * Gpu.Height / 1080f); Stage.Step(1); }

        /// <summary>The buttons that hear of a press now, in the order they are asked.</summary>
        static List<Spot> Listen()
        {
            var heard = new List<Spot>(); float fx = 1920f / Gpu.Width, fy = 1080f / Gpu.Height;
            Gui.Heard = (hint, r) =>
            {
                if (hint != Button || !Gui.Enabled || Event.current?.type != EventType.MouseMove) return;
                var b = Gui.Meet(Gui.Clips[^1].px, Gui.Box(r)); heard.Add(new Spot(new Rect(b.x * fx, b.y * fy, b.width * fx, b.height * fy), Who()));
            };
            try { Loop.Inputs.Enqueue(new Loop.Input { type = EventType.MouseMove }); Stage.Step(1); } finally { Gui.Heard = null; }
            return heard;
        }
        /// <summary>Whose button it is: the nearest two methods of the mod that are not the button itself.</summary>
        static string Who()
        {
            var names = new List<string>();
            foreach (var f in new StackTrace(false).GetFrames())
            {
                var m = f.GetMethod(); string space = m?.DeclaringType?.FullName ?? ""; if (!space.StartsWith("DarkestDungeon3.")) continue;
                string one = space.Split('.')[^1].Split('+')[0] + "." + m.Name; if (one is "Gui.Hotspot" or "Gui.DdButton" || names.Contains(one)) continue; names.Add(one); if (names.Count == 3) break;
            }
            return string.Join("<", names);
        }
    }
}
