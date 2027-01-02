using System; using System.Collections.Generic; using System.IO; using System.Linq; using Assets.Code.Actor; using Assets.Code.Combat; using DarkestDungeon3.Core.Dungeon; using DarkestDungeon3.Core.Presentation; using DarkestDungeon3.Dd2; using Sim; using UnityEngine;
namespace Run
{
    /// <summary>
    /// The mod's blows (Dd2/Blows.cs) on DD2's own bodies, without DD2's timelines. who = hero:0 (the first rank) or foe:0.
    /// states=who (what a figure can do), clips=who[,word] (all its movements), move=who,clip[,from second] (plays one and holds its end),
    /// blow=skill,who strikes,who is struck,hit|crit|kill|miss|block[+burn][+blight][,share[,the striker's clip[,the struck one's clip]]],
    /// frames=name,count,frames a second[,columns[,left,top,right,bottom of the picture in shares]]
    /// </summary>
    public static class Struck
    {
        static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
        static readonly System.Reflection.BindingFlags Any = (System.Reflection.BindingFlags)60;
        public static ActorBhv Who(string s) { var p = s.Split(':'); var all = (List<ActorBhv>)typeof(Battle).GetField(p[0] == "foe" ? "against" : "shown", Any).GetValue(null); return all[Math.Min(p.Length > 1 ? int.Parse(p[1]) : 0, all.Count - 1)]; }
        static Player Of(ActorBhv a) => Player.Of(Figures.Of(a).Now);
        static string Bundle(ActorBhv a) { var f = Figures.Of(a); return Figures.Art(f.cls) is { } at ? at.Bundle : Figures.Bundle(f.cls); }
        public static void States(string who) { var p = Of(Who(who)); foreach (var s in p.g.states) Console.WriteLine($"   {s.label}: {s.clip?.name} {s.clip?.length:0.00}s"); }
        public static void Clips(string who, string word) { string cls = Figures.Of(Who(who)).cls; foreach (var n in Store.Names(Bundle(Who(who))).Where(n => n.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) && n.Contains(word, StringComparison.OrdinalIgnoreCase))) Console.WriteLine("   " + n); }
        /// <summary>Plays a state of the figure's own controller, or any movement in its bundle: file.fbx or file.fbx#clip.</summary>
        public static void Move(ActorBhv a, string what, float from = 0)
        {
            var p = Of(a); int known = (int)Sim.Clips.Hash(what);
            if (p.g.Find(known) < 0)
            {
                var part = what.Split('#'); string bundle = Bundle(a), path = Store.Names(bundle).FirstOrDefault(n => n.EndsWith(part[0] + ".fbx", StringComparison.OrdinalIgnoreCase));
                if (path == null || Store.Load(bundle, path, typeof(AnimationClip), part.Length > 1 ? part[1] : null) is not AnimationClip clip) { Console.WriteLine("no such movement: " + what); return; }
                p.g.states.Add(new Graph.State { name = (uint)known, path = (uint)known, full = (uint)known, label = what, clip = Reg.Of(clip) as SClip, managed = clip });
            }
            p.Play(known, from / Math.Max(.001f, p.Length(p.g.Find(known))));
        }
        public static void Blow(string[] a)
        {
            var by = Who(a[1]); var on = Who(a[2]); var how = a[3].Split('+'); float share = a.Length > 4 && a[4] != "" ? F(a[4]) : .25f; bool hit = !how.Contains("miss");
            Blows.Braces(on.GetComponent<CombatActorBhv>());
            if (CloseUp.On) { CloseUp.Take(how.Contains("kill") ? "death" : how.Contains("crit") ? "crit" : hit ? "basic" : "dodge", by, on); if (how.Contains("kill")) { CloseUp.Dies(on); Battle.Falls(on.GetComponent<CombatActorBhv>()); } }   // DD2 tells of the death first
            Blows.Strike(by.GetComponent<CombatActorBhv>(), on.GetComponent<CombatActorBhv>(), a[0], hit, how.Contains("crit"), how.Contains("kill"), how.Contains("block"), share, how.Contains("burn"), how.Contains("blight"));
            DrawnFoes.Strike(on.GetComponent<CombatActorBhv>(), a[0], hit, how.Contains("crit"), how.Contains("kill"), how.Contains("block"), share);   // DD2 tells both of them
            if (a.Length > 6 && a[6] != "") Move(on, a[6]); else { var p = Of(on); foreach (var name in hit ? new[] { "hit_reaction", "hit", "impact" } : new[] { "miss", "dodge" }) { int i = p.g.states.FindIndex(s => s.label != null && s.label.Contains(name)); if (i >= 0) { p.Play((int)p.g.states[i].name, 0); break; } } }
            Of(on).Tick(.1f); if (a.Length > 5 && a[5] != "") Move(by, a[5]);
            // DD2 lets go of the hurt when the action of its timeline is over, about a second after its first frame.
            var lets = on.GetComponent<LetsGo>() ?? on.gameObject.AddComponent<LetsGo>(); lets.At = how.Contains("kill") ? float.MaxValue : Time.time + 1.02f; lets.Who = Of(on);
        }
        sealed class LetsGo : MonoBehaviour { public float At; public Player Who; void Update() { if (Time.time < At) return; At = float.MaxValue; Who.Set((int)Sim.Clips.Hash("hit_recovery"), 1); var stands = (System.Collections.IDictionary)typeof(Blows).GetField("Stands", Any).GetValue(null); if (stands[GetComponent<CombatActorBhv>()] is Stand stand) stand.LetGo = Time.time; DrawnFoes.LetsGo(GetComponent<CombatActorBhv>()); } }
        /// <summary>whole: everybody stands as before the first blow.</summary>
        public static void Rest() { foreach (var side in new[] { "shown", "against" }) foreach (var a in (List<ActorBhv>)typeof(Battle).GetField(side, Any).GetValue(null)) if (Figures.Of(a) is { Now: not null } f) { if (a.GetComponent<LetsGo>() is { } lets) lets.At = float.MaxValue; Player.Of(f.Now).Play(f.modes[f.mode].idle, 0); } }
        /// <summary>scars: where missed shots have hit the wall, on the page.</summary>
        public static void Scars()
        {
            var stage = ExpeditionViewStage.Instance; object G(string n) => typeof(ExpeditionViewStage).GetField(n, Any).GetValue(stage); var eye = (Camera)G("_camera"); var place = ((GameObject)G("_geometry")).transform; int n = 0;
            foreach (var c in (System.Collections.IEnumerable)typeof(WallScars).GetField("_all", Any).GetValue(G("_scars"))) { var stands = (Matrix4x4)c.GetType().GetField("Item1").GetValue(c); var light = (Color)c.GetType().GetField("Item3").GetValue(c); var at = eye.WorldToViewportPoint((Vector3)stands.GetColumn(3) + new Vector3(30000f, 30000f, 0)); Console.WriteLine($"   scar {n++} at {stands.GetColumn(3)} size {stands.lossyScale.x:0.00}, on the page {at.x * 1920:0} {(1 - at.y) * 720:0}, away {at.z:0.0}, light {light}"); }
        }
        /// <summary>wall: what the mod takes for wall behind the page, as a map of 48 by 14 letters (its distance for the party's: 1 = a, half as far again = f).</summary>
        public static void Wall()
        {
            var stage = ExpeditionViewStage.Instance; Console.WriteLine($"   solids {typeof(ExpeditionViewStage).GetField("_solids", Any).GetValue(stage) != null}, party's scene {Dd1Backdrop.ShowsPartyScene}, chest of the first foe before {FightCamera.PageBehind(Camera.main, (Practice.Brute?.Actor ?? Who("foe:0")).transform.position + Vector3.up)}");
            var solids = (SceneSolids)typeof(ExpeditionViewStage).GetField("_solids", Any).GetValue(stage); var parts = (Array)typeof(SceneSolids).GetField("_parts", Any).GetValue(solids); int all = 0; foreach (var part in parts) all += ((int[])part.GetType().GetField("Triangles", Any).GetValue(part)).Length / 3; var watch = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 1000; i++) stage.WallAt(new Vector2((i * .137f) % 1f, 1 - (i * .0731f) % .66f)); Console.WriteLine($"   {all} triangles, a look {watch.Elapsed.TotalMilliseconds:0} us");
            for (int y = 0; y < 14; y++) { var line = ""; for (int x = 0; x < 48; x++) line += stage.WallAt(new Vector2((x + .5f) / 48, 1 - (y + .5f) / 14 * 2 / 3)) is { } w ? (char)('a' + Math.Min(25, (int)((w.Away - 1) * 10))) : '.'; Console.WriteLine("   " + line); }
        }
        /// <summary>skin=who: what the mod's double of a body knows of its points.</summary>
        public static void Skin(string who)
        {
            foreach (var body in SeenBody.BodiesOf(Who(who).GetComponent<CombatActorBhv>()))
            {
                var skin = BodySkin.Of(body); Console.WriteLine($"   {body.sharedMesh.name}: {body.sharedMesh.vertexCount} points, {body.sharedMesh.bindposes.Length} binds, {body.bones.Length} bones, known {skin != null}"); if (skin == null) continue;
                var true_ = Reg.Of(body.sharedMesh) as SMesh; float off = 0; for (int i = 0; i < skin.Rest.Length; i++) off = Math.Max(off, (skin.Rest[i] - true_.pos[i]).magnitude);
                var some = Enumerable.Range(0, 400).Select(i => i * (skin.Rest.Length / 400)).Where(i => (skin.Rest[i] - skin.Rest[skin.Rest.Length / 2]).magnitude < body.sharedMesh.bounds.size.y * .16f).ToList(); var w = System.Diagnostics.Stopwatch.StartNew(); var pulls = skin.PullsOn(some); double ms = w.Elapsed.TotalMilliseconds; float bad = 0;
                if (pulls != null) for (int k = 0; k < some.Count; k++) { var b = true_.bones[some[k]]; float Real(int bone) => (b.boneIndex0 == bone ? b.weight0 : 0) + (b.boneIndex1 == bone ? b.weight1 : 0) + (b.boneIndex2 == bone ? b.weight2 : 0) + (b.boneIndex3 == bone ? b.weight3 : 0); foreach (var (bone, much) in pulls[k]) bad = Math.Max(bad, Math.Abs(much - Real(bone))); }
                Console.WriteLine($"      at rest off by {off:0.00000}; {some.Count} points asked in {ms:0.0} ms: {(pulls == null ? "no answer" : $"weights off by at most {bad:0.000}")}");
            }
        }
        /// <summary>bones=who: the skeleton a blow has to move, joint by joint: how deep in the tree, its name, how high above the feet and how far to the side it is.</summary>
        public static void Bones(string who)
        {
            var actor = Who(who); foreach (var part in actor.GetComponentsInChildren<Renderer>(true)) Console.WriteLine($"   part {part.GetType().Name} {part.name}, mesh {(part is SkinnedMeshRenderer skin && skin.sharedMesh != null ? skin.sharedMesh.name + " of " + skin.sharedMesh.vertexCount : "-")}, seen {part.enabled && part.gameObject.activeInHierarchy && !part.forceRenderingOff}");
            var body = SeenBody.BodiesOf(actor.GetComponent<CombatActorBhv>()).OrderByDescending(b => b.sharedMesh.vertexCount).FirstOrDefault(); if (body == null) { Console.WriteLine("   no body"); return; } var used = new HashSet<Transform>(body.bones.Where(b => b != null)); var top = body.bones.First(b => b != null); while (top.parent != null && top.parent != actor.transform && top.parent.GetComponent<Animator>() == null) top = top.parent;
            void Tell(Transform t, int deep) { var p = t.position - actor.transform.position; Console.WriteLine($"   {new string(' ', deep)}{t.name}{(used.Contains(t) ? "" : " (no skin)")}  high {p.y:0.00} side {p.x:0.00} deep {p.z:0.00}"); foreach (Transform c in t) if (c.name.IndexOf("inger", StringComparison.Ordinal) < 0 && c.GetComponent<ParticleSystem>() == null) Tell(c, deep + 1); }
            Console.WriteLine($"   {body.sharedMesh.name}: {body.bones.Length} bones, tall {body.bounds.size.y:0.00}, wide {body.bounds.size.x:0.00}"); Tell(top, 0);
        }
        /// <summary>sizes: how much room each fighter takes as it stands: by Unity's boxes, by the points of its skin with and without what it carries, and where its head is.</summary>
        public static void Sizes()
        {
            foreach (var fighter in UnityEngine.Object.FindObjectsOfType<CombatActorBhv>().Where(f => f.ActorInstance != null).OrderBy(f => f.transform.position.x))
            {
                var feet = fighter.transform.position; string line = $"   {fighter.name}:";
                foreach (bool all in new[] { false, true })
                {
                    var parts = all ? fighter.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.enabled && !r.forceRenderingOff && r.sharedMesh != null && r.sharedMesh.name.IndexOf("vfx", StringComparison.OrdinalIgnoreCase) < 0).ToList() : SeenBody.BodiesOf(fighter).ToList();
                    if (parts.Count == 0) continue;
                    float top = -9, left = 9, right = -9, boxTop = -9, boxLeft = 9, boxRight = -9; var mesh = new Mesh(); var points = new List<Vector3>(); var xs = new List<float>(); var ys = new List<float>();
                    foreach (var part in parts)
                    {
                        var b = part.bounds; boxTop = Math.Max(boxTop, b.max.y - feet.y); boxLeft = Math.Min(boxLeft, b.min.x - feet.x); boxRight = Math.Max(boxRight, b.max.x - feet.x);
                        part.BakeMesh(mesh, true); mesh.GetVertices(points); var m = part.transform.localToWorldMatrix; foreach (var q in points) { var w = m.MultiplyPoint3x4(q) - feet; xs.Add(w.x); ys.Add(w.y); }
                    }
                    xs.Sort(); ys.Sort(); float Q(List<float> v, double q) => v[(int)((v.Count - 1) * q)];
                    line += $" {(all ? "| with what it carries" : "body")} points {Q(xs, 0):0.00}..{Q(xs, 1):0.00} high {Q(ys, 1):0.00} (99.5 % {Q(xs, .0025):0.00}..{Q(xs, .9975):0.00} high {Q(ys, .995):0.00}) box {boxLeft:0.00}..{boxRight:0.00} high {boxTop:0.00}";
                    UnityEngine.Object.DestroyImmediate(mesh);
                }
                var body = SeenBody.BodiesOf(fighter).OrderByDescending(b => b.sharedMesh.vertexCount).FirstOrDefault();
                if (body != null) { string prefix = Reeling.PrefixOf(body.bones.Where(b => b != null).Select(b => b.name)); foreach (var bone in body.bones.Where(b => b != null && Reeling.JointOf(b.name, prefix).Kind == JointKind.Head).Take(1)) line += $" | head joint {bone.position.y - feet.y:0.00} at {bone.position.x - feet.x:0.00}"; }
                Console.WriteLine(line);
            }
        }
        /// <summary>stiff (right after blow=): whoever is struck is pushed as one piece, as everybody was before December 31st: to compare.</summary>
        public static void Stiff() { foreach (Stand stand in ((System.Collections.IDictionary)typeof(Blows).GetField("Stands", Any).GetValue(null)).Values) typeof(Stand).GetField("_root", Any).SetValue(stand, null); }
        /// <summary>supple: and all of them bend again.</summary>
        public static void Supple() { foreach (Stand stand in ((System.Collections.IDictionary)typeof(Blows).GetField("Stands", Any).GetValue(null)).Values) { stand.Restore(); typeof(Stand).GetField("_body", Any).SetValue(stand, null); } }
        /// <summary>joints=name,who,seconds,fps: where the main joints of a figure are, picture by picture, as a table (name.csv); nothing is drawn. Cues work as in a reel.</summary>
        public static void Trace(string[] a)
        {
            var body = SeenBody.BodiesOf(Who(a[1]).GetComponent<CombatActorBhv>()).OrderByDescending(b => b.sharedMesh.vertexCount).First(); var root = body.bones.First(b => b != null); while (root.parent != null && root.parent.GetComponent<CombatActorBhv>() == null) root = root.parent;
            var prefix = Reeling.PrefixOf(root.GetComponentsInChildren<Transform>().Select(t => t.name)); var main = root.GetComponentsInChildren<Transform>().Select(t => (t, j: Reeling.JointOf(t.name, prefix))).Where(x => x.j.Kind is JointKind.Root or JointKind.Spine or JointKind.Head or JointKind.Leg || x.j.Kind == JointKind.Arm && x.j.Along >= 2 || x.j.Kind == JointKind.Loose).Select(x => x.t).ToArray();
            float fps = F(a[3]); int n = (int)Math.Round(F(a[2]) * fps); using var w = new StreamWriter(Path.Combine(Stage.Out, a[0] + ".csv")); w.WriteLine("t," + string.Join(",", main.Select(t => t.name.Replace("SHJnt", "") + " x," + t.name.Replace("SHJnt", "") + " y," + t.name.Replace("SHJnt", "") + " z")));
            for (int i = 0; i < n; i++)
            {
                foreach (var cue in cues.Where(c => c.At <= i / fps).ToList()) { cues.Remove(cue); Play.Go(new[] { cue.Order }); }
                Stage.Step(1, 1 / fps); w.WriteLine((i / fps).ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) + "," + string.Join(",", main.SelectMany(t => new[] { t.position.x, t.position.y, t.position.z }).Select(v => v.ToString("0.00000", System.Globalization.CultureInfo.InvariantCulture))));
            }
            Console.WriteLine($"{Stage.Watch.Elapsed.TotalSeconds,6:0.0} joints {a[0]}: {n} steps of {main.Length} joints");
        }
        /// <summary>marks: what blows have left so far.</summary>
        public static void Marks()
        {
            foreach (var m in (System.Collections.IEnumerable)typeof(BodyMarks).GetField("Marks", Any).GetValue(null))
            {
                object G(string n) => m.GetType().GetField(n, Any).GetValue(m); var body = (SkinnedMeshRenderer)G("Body"); var sheet = (Mesh)G("Sheet"); var pulls = (Array)G("Pulls");
                Console.WriteLine($"   {G("Kind")} on {body?.name}: {sheet.vertexCount} points, {sheet.triangles.Length / 3} faces, at {sheet.bounds.center:0.00} size {sheet.bounds.size:0.00}, picture {((Material)G("Paint")).mainTexture?.width}, ember {G("Ember")}");
            }
        }
        /// <summary>cue=seconds:order: what the next reel does at that time.</summary>
        public static void Cue(string v) { int c = v.IndexOf(':'); cues.Add((F(v.Substring(0, c)), v.Substring(c + 1))); } static readonly List<(float At, string Order)> cues = new();
        /// <summary>reel=name,seconds,fps[,every[,left,top,right,bottom[,w,h]]]: a film of what is on the page; of the steps every so many is a picture.</summary>
        public static void Reel(string[] a)
        {
            float fps = F(a[2]); int n = (int)Math.Round(F(a[1]) * fps), every = a.Length > 3 ? int.Parse(a[3]) : 1, sw = Gpu.Screen.w, sh = Gpu.Screen.h; var box = a.Length > 7 ? a.Skip(4).Take(4).Select(F).ToArray() : new[] { 0f, 0, 1, 1 }; int x0 = (int)(box[0] * sw), y0 = (int)(box[1] * sh), w = ((int)(box[2] * sw) - x0) & ~1, h = ((int)(box[3] * sh) - y0) & ~1; string size = a.Length > 9 ? a[8] + ":" + a[9] : "1920:1080"; string to = Path.Combine(Stage.Out, a[0] + ".mp4");
            var run = new System.Diagnostics.Process { StartInfo = new("ffmpeg", $"-y -loglevel error -f rawvideo -pix_fmt rgb24 -s {w}x{h} -r 60 -i - -vf scale={size}:flags=lanczos,format=yuv420p -c:v libx264 -preset fast -crf 12 -r 60 {to}") { RedirectStandardInput = true, UseShellExecute = false } }; run.Start(); var pipe = run.StandardInput.BaseStream; var row = new byte[w * h * 3]; int drawn = 0;
            for (int i = 0; i < n; i++)
            {
                foreach (var cue in cues.Where(c => c.At <= i / fps).ToList()) { cues.Remove(cue); Play.Go(new[] { cue.Order }); }
                if ((i + 1) % every != 0) { Stage.Step(1, 1 / fps); continue; }
                Stage.Film(1, 1 / fps); var b = Gpu.Shot(Gpu.Screen); for (int y = 0; y < h; y++) Array.Copy(b, ((y0 + y) * sw + x0) * 3, row, y * w * 3, w * 3); pipe.Write(row, 0, row.Length); drawn++;
            }
            pipe.Close(); run.WaitForExit(); Console.WriteLine($"{Stage.Watch.Elapsed.TotalSeconds,6:0.0} reel {a[0]}: {drawn} pictures of {w}x{h}, ffmpeg {run.ExitCode}");
        }
        public static void Frames(string[] a)
        {
            int n = int.Parse(a[1]); float fps = F(a[2]); var p = new Page(a.Length > 3 ? int.Parse(a[3]) : 4); var box = a.Length > 7 ? a.Skip(4).Take(4).Select(F).ToArray() : null; var cut = new List<byte[]>(); int w = 0, h = 0;
            for (int i = 0; i < n; i++)
            {
                Stage.Film(1, 1 / fps); if (box == null) { p.Add(); continue; }
                var b = Gpu.Shot(Gpu.Screen); int sw = Gpu.Screen.w, x0 = (int)(box[0] * sw), y0 = (int)(box[1] * Gpu.Screen.h); w = (int)(box[2] * sw) - x0; h = (int)(box[3] * Gpu.Screen.h) - y0; var o = new byte[w * h * 3]; for (int y = 0; y < h; y++) Array.Copy(b, ((y0 + y) * sw + x0) * 3, o, y * w * 3, w * 3); cut.Add(o);
            }
            if (box == null) { p.Save(a[0]); return; }
            int cols = int.Parse(a[3]), rows = (n + cols - 1) / cols; var all = new byte[w * cols * h * rows * 3]; for (int k = 0; k < n; k++) for (int y = 0; y < h; y++) Array.Copy(cut[k], y * w * 3, all, ((k / cols * h + y) * w * cols + k % cols * w) * 3, w * 3);
            using var f = File.Create(Path.Combine(Stage.Out, a[0] + ".png")); new StbImageWriteSharp.ImageWriter().WritePng(all, w * cols, h * rows, StbImageWriteSharp.ColorComponents.RedGreenBlue, f); Console.WriteLine($"{Stage.Watch.Elapsed.TotalSeconds,6:0.0} frames {a[0]}: {n} of {w}x{h}");
        }
    }
}
