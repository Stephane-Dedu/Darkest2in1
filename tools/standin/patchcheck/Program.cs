// Puts the mod's patches on the real game libraries (nothing of the game runs) and says which don't fit.
using System; using System.IO; using System.Linq; using System.Reflection; using HarmonyLib;
static class P {
  static string[] dirs = { "/home/user/patchcheck/stub", "/home/user/refs/managed", "/home/user/patchcheck/more", "/mnt/user-data/uploads/game/Darkest Dungeon II_Data/Managed", "/home/user/refs/bepinex" };
  static int Main(string[] a) {
    AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { var n = new AssemblyName(e.Name).Name; foreach (var d in new[]{ Path.GetDirectoryName(a[0]) }.Concat(dirs)) { var f = Path.Combine(d, n + ".dll"); if (File.Exists(f)) return Assembly.LoadFrom(f); } if (!n.EndsWith(".resources")) Console.WriteLine("  missing library " + n); return null; };
    return Run(a);
  }
  static int Run(string[] a) {
    var plugin = Assembly.LoadFrom(a[0]); var log = plugin.GetType("DarkestDungeon3.Plugin");
    var f = log.GetFields(BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public).FirstOrDefault(x => x.FieldType.Name == "ManualLogSource");
    if (f != null) f.SetValue(null, new BepInEx.Logging.ManualLogSource("check")); else Console.WriteLine("no log field");
    var h = new Harmony("check"); int ok = 0, bad = 0; var only = a.Length > 1 ? a[1] : null;
    foreach (var t in AccessTools.GetTypesFromAssembly(plugin)) {
      if (only != null && !t.FullName.Contains(only)) continue;
      try { var r = h.CreateClassProcessor(t).Patch(); if (r != null && r.Count > 0) { ok++; if (only != null) Console.WriteLine("ok " + t.FullName + " " + r.Count); } }
      catch (Exception e) { bad++; var i = e; while (i.InnerException != null) i = i.InnerException; Console.WriteLine($"NOT {t.FullName}: {i.GetType().Name} {i.Message.Split((char)10)[0]}"); if (only != null && a.Length > 2) foreach (var m in h.GetPatchedMethods()) Probe.Run(m); }
    }
    Console.WriteLine($"{ok} patch classes applied, {bad} failed"); foreach (var m in h.GetPatchedMethods().Take(only==null?0:20)) Console.WriteLine("  " + m.DeclaringType.Name + "." + m.Name);
    return bad;
  }
}
