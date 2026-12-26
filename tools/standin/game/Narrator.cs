// DD2's narrator, silent: he "speaks" for as long as a recording would, and writes down what he says.
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection; using System.Text.RegularExpressions; using Assets.Code.Audio.Narration; using Assets.Code.Library; using Assets.Code.Utils;
namespace Sim
{
    public static class Narrator
    {
        public static double Until; public static string Says; static Dictionary<string, string> texts; public static Action<string> Subtitle = _ => { };
        const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;
        static object Blank(Type t) => System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(t);
        public static void Make()
        {
            string data = Settings.StreamingAssets; texts = File.ReadLines(Path.Combine(data, "Localization/Sources/subtitles.txt")).Where(l => l.Contains('=')).GroupBy(l => l.Substring(0, l.IndexOf('='))).ToDictionary(g => g.Key, g => g.First().Substring(g.Key.Length + 1).Trim());
            var m = (NarrationMgr)new UnityEngine.GameObject("DD2 narrator").AddComponent(typeof(NarrationMgr)); typeof(NarrationMgr).GetField("m_queue", F).SetValue(m, new List<NarrationQueueElement>()); typeof(SingletonMonoBehaviour<NarrationMgr>).GetField("s_instance", F).SetValue(null, m);
            var lt = typeof(Library<string, NarrationEntryDefinition>); var lib = new UnityEngine.GameObject("DD2 narration").AddComponent(typeof(LibraryNarrationEntry)); var all = new Dictionary<string, NarrationEntryDefinition>();
            foreach (var f in Directory.GetFiles(Path.Combine(data, "Excel"), "narration_entry_*.csv")) { string id = null, ev = null; foreach (var l in File.ReadLines(f)) { var p = l.Split(','); if (p[0].Trim() == "element_start") { id = p[1].Trim(); ev = null; } else if (p[0].Trim() == "m_audioEventId") ev = p[1].Trim(); else if (p[0].Trim() == "element_end" && id != null) { var e = (NarrationEntryDefinition)Blank(typeof(NarrationEntryDefinition)); typeof(NarrationEntryDefinition).GetField("m_id", F).SetValue(e, id); typeof(NarrationEntryDefinition).GetField("m_audioEventId", F).SetValue(e, ev); all[id] = e; id = null; } } }
            lt.GetField("m_LibraryDictionary", F).SetValue(lib, all); typeof(SingletonMonoBehaviour<Library<string, NarrationEntryDefinition>>).GetField("s_instance", F).SetValue(null, lib); System.Console.WriteLine($"DD2's narrator: {all.Count} entries, {texts.Count} texts");
        }
        public static void Say(NarrationEntryDefinition e) { string ev = (string)typeof(NarrationEntryDefinition).GetField("m_audioEventId", F).GetValue(e), k = Regex.Replace(ev.Replace("event:/", "").ToLower(), "[^a-z0-9]+", "_").Trim('_') + "_0"; texts.TryGetValue(k, out var t); Until = Clock.Unscaled + 5; Says = t; Subtitle(t); Snd.Log($"dd2\t{e.m_id}\t{t}"); }
        public static bool On { get { bool on = Clock.Unscaled < Until; if (!on && Says != null) { Says = null; Subtitle(null); } return on; } }
    }
}
namespace N
{
    public static class Assets_Code_Audio_Narration_NarrationMgr
    {
        public static bool get_IsPlaying(NarrationMgr m) => Sim.Narrator.On; public static void QueueEntryImmediate(NarrationMgr m, NarrationEntryDefinition def) => Sim.Narrator.Say(def);
    }
}
