// Puts the mod's patches on the real game libraries (nothing of the game runs) and says which don't fit.
using System; using System.IO; using System.Linq; using System.Reflection; using HarmonyLib;
static class P {
  static string[] dirs = { "/home/user/patchcheck/stub", "/home/user/refs/managed", "/home/user/patchcheck/more", "/mnt/user-data/uploads/game/Darkest Dungeon II_Data/Managed", "/home/user/refs/bepinex" };
  static int Main(string[] a) {
    AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { var n = new AssemblyName(e.Name).Name; foreach (var d in new[]{ Path.GetDirectoryName(a[0]) }.Concat(dirs)) { var f = Path.Combine(d, n + ".dll"); if (File.Exists(f)) return Assembly.LoadFrom(f); } if (!n.EndsWith(".resources")) Console.WriteLine("  missing library " + n); return null; };
    return Run(a);
  }
  // Our cameras' own pictures take the place of DD2's and give it back (Dd2/CameraSets.cs), on the real pipeline's own lists.
  static int Cameras(Assembly plugin) {
    const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    var sets = plugin.GetType("DarkestDungeon3.Dd2.CameraSets"); var places = (FieldInfo[])sets.GetMethod("Places", any).Invoke(null, null);
    foreach (var place in places) { Console.WriteLine("  " + place.DeclaringType.GetGenericArguments()[0].Name + "." + place.Name); if (place.DeclaringType != places[2].DeclaringType) place.SetValue(null, Array.CreateInstance(place.FieldType.GetElementType(), 6)); }
    object[] Now() => places.Select(place => place.GetValue(null)).ToArray();
    var lend = sets.GetMethods(any).First(m => m.Name == "Lend" && m.GetParameters().Length == 4); var back = sets.GetMethod("GiveBack", any); var theirs = Now(); int bad = 0;
    void Is(string what, bool so) { Console.WriteLine((so ? "  yes: " : "  NO: ") + what); if (!so) bad++; }
    lend.Invoke(null, new object[] { 3200, 1200, 8, 0f }); var large = Now(); back.Invoke(null, null);
    Is("a larger camera has its own", large[0] != theirs[0] && large[1] != theirs[1] && large[0] != large[1]); Is("DD2's come back", Now().SequenceEqual(theirs)); Is("what DD2 never drew with stays away", theirs[2] == null && large[2] == null);
    lend.Invoke(null, new object[] { 1920, 720, 8, 1f }); var heroes = Now(); back.Invoke(null, null); Is("a second size has others", heroes[0] != large[0] && heroes[0] != theirs[0]);
    lend.Invoke(null, new object[] { 3200, 1200, 8, 2f }); Is("the same size finds its own again", Now().SequenceEqual(large)); back.Invoke(null, null); back.Invoke(null, null); Is("giving back twice does nothing", Now().SequenceEqual(theirs));
    return bad;
  }
  static int Run(string[] a) {
    var plugin = Assembly.LoadFrom(a[0]); var log = plugin.GetType("DarkestDungeon3.Plugin");
    var f = log.GetFields(BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public).FirstOrDefault(x => x.FieldType.Name == "ManualLogSource");
    if (f != null) f.SetValue(null, new BepInEx.Logging.ManualLogSource("check")); else Console.WriteLine("no log field");
    if (a.Length > 1 && a[1] == "cameras") return Cameras(plugin);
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
