using System; using System.Collections.Generic; using System.IO; using System.Linq; using DarkestDungeon3.Core.Campaign; using DarkestDungeon3.Core.Expedition; using DarkestDungeon3.Core.Dungeon; using DarkestDungeon3.Dd2; using DarkestDungeon3.Runtime; using DarkestDungeon3.Ui; using Sim; using UnityEngine;
namespace Run
{
    /// <summary>Several small pictures on one page.</summary>
    public class Page
    {
        readonly List<byte[]> pics = new(); public readonly int W, H, Cols; public Page(int cols, int w = 640, int h = 360) { Cols = cols; W = w; H = h; }
        public int Count => pics.Count;
        public void Add() { var b = Gpu.Read(Gpu.Screen); int sw = Gpu.Screen.w, sh = Gpu.Screen.h, k = sw / W; var o = new byte[W * H * 3]; System.Threading.Tasks.Parallel.For(0, H, y => { for (int x = 0; x < W; x++) { int r = 0, g = 0, l = 0; for (int j = 0; j < k; j++) for (int i = 0; i < k; i++) { int a = ((sh - 1 - (y * k + j)) * sw + x * k + i) * 4; r += b[a]; g += b[a + 1]; l += b[a + 2]; } int q = (y * W + x) * 3, n = k * k; o[q] = (byte)(r / n); o[q + 1] = (byte)(g / n); o[q + 2] = (byte)(l / n); } }); pics.Add(o); }
        public void Save(string name) { int rows = (pics.Count + Cols - 1) / Cols; var o = new byte[W * Cols * H * rows * 3]; for (int n = 0; n < pics.Count; n++) for (int y = 0; y < H; y++) Array.Copy(pics[n], y * W * 3, o, (((n / Cols) * H + y) * W * Cols + (n % Cols) * W) * 3, W * 3); using var f = File.Create(Path.Combine(Stage.Out, name + ".png")); new StbImageWriteSharp.ImageWriter().WritePng(o, W * Cols, H * rows, StbImageWriteSharp.ColorComponents.RedGreenBlue, f); Console.WriteLine($"{Stage.Watch.Elapsed.TotalSeconds,6:0.0} page {name}: {pics.Count} pictures"); }
    }
    /// <summary>Plays a short list of orders, such as: zone=dd2_coast light=60 go shot=room room=1 strip=gate,9,.2</summary>
    public static class Play
    {
        static readonly HashSet<string> waitedFor = new();
        static Driver D => Driver.Instance; static Session S => Session.Current;  static string zone = "dd2_city", type = "explore", goal = "explore_all_rooms"; static int length = 1, seed = 7; static string way; static float turned = float.NaN; static float[] yaws; static float light = -1; static string[] party = { "highwayman", "man_at_arms", "plague_doctor", "vestal" };
        static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture); static int I(string s) => int.Parse(s);
        static bool home;
        /// <summary>The orders one after another. "listen=file": from there on they are the lines of this file, taken as they are written, until one says "end". The clock stands
        /// in between, so whoever writes them can look at a picture first and then decide, as a player does. An order that fails is told and the play goes on.</summary>
        public static void Go(IEnumerable<string> orders)
        {
            foreach (var o in orders)
            {
                if (!o.StartsWith("listen=")) { One(o); continue; }
                var file = o.Substring(7); long at = 0; var rest = ""; bool on = true; Console.WriteLine("listening to " + file);
                while (on)
                {
                    if (!File.Exists(file) || new FileInfo(file).Length <= at) { System.Threading.Thread.Sleep(20); continue; }
                    using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) { f.Position = at; rest += new StreamReader(f).ReadToEnd(); at = f.Length; }
                    int end; while (on && (end = rest.IndexOf('\n')) >= 0) { var line = rest.Substring(0, end).Trim(); rest = rest.Substring(end + 1); if (line == "end") on = false; else if (line != "") try { One(line); } catch (Exception x) { Console.WriteLine($"order failed: {line}: {x.GetType().Name} {x.Message}"); } }
                    Console.Out.Flush();
                }
            }
        }
        static void One(string o)
        {
            {
                int e = o.IndexOf('='); string k = e < 0 ? o : o.Substring(0, e), v = e < 0 ? "" : o.Substring(e + 1); var a = v.Split(','); if (Environment.GetEnvironmentVariable("MARK") != null) Console.WriteLine($"{(DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalSeconds:0.00}s order {o}"); switch (k)
                {
                    case "zone": zone = a[0]; if (a.Length > 1) length = I(a[1]); if (a.Length > 2) seed = I(a[2]); break; case "quest": type = a[0]; goal = a[1]; break; case "boss": boss = a[0]; if (a.Length > 1) tier = I(a[1]); break; case "plot": plot = v; zone = S.Campaign.Goals.Plot.Single(p => p.Id == plot).Dungeon; Scenes.Resolve = 6; break; case "party": party = a; break; case "light": light = F(v); if (D.Expedition != null && D.Phase == Phase.Crawling) { D.Expedition.Light = light; Dd2Api.Torch = light; } break;
                    case "home": Scenes.Home(v == "town"); home = true; break;
                    case "go": if (!home) Scenes.Home(false); Embark(); break; case "away": if (!home) Scenes.Home(false); Embark(wait: false); break;
                    case "opening": if (!home) Scenes.Home(false); Session.Current.Save.Estate.OpeningRaidPending = true; Stage.Step(3); if (v == "away") break; if (!string.IsNullOrEmpty(v)) Stage.Shot(v); Stage.Until(() => D.Phase == Phase.Crawling && !D.Arriving, 30, "the Old Road"); Console.WriteLine($"old road in {D.Expedition?.Quest?.Dungeon}: " + string.Join(" ", D.Expedition?.Map.Corridors[0].Tiles.Select(t => t.Content + ":" + (t.MashName ?? t.ContentId)) ?? Array.Empty<string>())); break;
                    case "wait": Stage.Step((int)(F(v) * 30)); break; case "film": Stage.Film(Math.Max(1, (int)(F(v) * 30))); break; case "flat": Stage.Step(1); Stage.Shot(v); break; case "shot": Stage.Film(1); Stage.Shot(v); break;
                    case "strip": { var p = new Page(a.Length > 3 ? I(a[3]) : 3); int n = I(a[1]); int gap = Math.Max(1, (int)Math.Round(F(a[2]) * 30)); for (int i = 0; i < n; i++) { if (gap > 1) Stage.Step(gap - 1); Stage.Film(1); p.Add(); } p.Save(a[0]); break; }
                    case "ui": { var p = new Page(a.Length > 3 ? I(a[3]) : 3); int n = I(a[1]); int gap = I(a[2]); for (int i = 0; i < n; i++) { Stage.Step(gap); p.Add(); } p.Save(a[0]); break; }
                    case "done": D.Expedition.QuestComplete = true; break;   // the goal is met, as the last room or fight does it
                    case "room": D.SelectMapRoom(I(v)); break; case "door": Console.WriteLine("door " + D.EnterDoor(I(v))); break; case "travel": D.Travel(I(v)); break; case "to": D.WalkToRoom(I(v)); break; case "tile": D.WalkToTile(I(a[0]), I(a[1])); break; case "hold": Sim.Walker.Hold = I(v); break; case "press": foreach (var held in a) { Keys.Press(held); if (Enum.TryParse<KeyCode>(held, true, out var also)) Loop.Inputs.Enqueue(new Loop.Input { type = EventType.KeyDown, key = also }); } Stage.Step(2); foreach (var held in a) Keys.Release(held); break;   // the game reads its keyboard, the pages hear of it in the same frame
                    case "clear": foreach (var c in D.Expedition.Map.Corridors) foreach (var t in c.Tiles) { t.Content = DarkestDungeon3.Core.Dungeon.HallContent.Empty; t.Resolved = true; } foreach (var r in D.Expedition.Map.Rooms) { if (r.Content != DarkestDungeon3.Core.Dungeon.RoomContent.Entrance) r.Content = DarkestDungeon3.Core.Dungeon.RoomContent.Empty; r.CurioId = null; } break;
                    case "peace": foreach (var c in D.Expedition.Map.Corridors) foreach (var t in c.Tiles) if (t.Content != DarkestDungeon3.Core.Dungeon.HallContent.Curio) { t.Content = DarkestDungeon3.Core.Dungeon.HallContent.Empty; t.Resolved = true; } foreach (var r in D.Expedition.Map.Rooms) r.Content = r.Content.ToString() switch { "Battle" => DarkestDungeon3.Core.Dungeon.RoomContent.Empty, "GuardedCurio" => DarkestDungeon3.Core.Dungeon.RoomContent.Curio, "GuardedTreasure" => DarkestDungeon3.Core.Dungeon.RoomContent.Treasure, _ => r.Content }; Console.WriteLine("curios " + string.Join(" ", D.Expedition.Map.Corridors.SelectMany(c => c.Tiles.Where(t => t.Content == DarkestDungeon3.Core.Dungeon.HallContent.Curio).Select(t => $"{c.Id}/{t.Index}:{t.ContentId}"))) + " | rooms " + string.Join(" ", D.Expedition.Map.Rooms.Where(r => r.CurioId != null).Select(r => $"{r.Id}:{r.CurioId}"))); break;
                    case "put": { var c = D.Expedition.Map.Corridors[0]; var t = c.Tiles[Math.Min(1, c.Tiles.Count - 1)]; t.Content = Enum.Parse<DarkestDungeon3.Core.Dungeon.HallContent>(a[0]); t.ContentId = a.Length > 1 ? a[1] : null; t.Resolved = false; t.Scouted = a.Length > 2; break; }
                    case "hall": { var x = D.Expedition; var c = x.Map.Corridors[I(a[0])]; x.RoomId = -1; x.CorridorId = c.Id; x.TileIndex = Math.Min(I(a[1]), c.Tiles.Count - 1); x.HeadingRoomId = a.Length > 2 ? c.RoomA : c.RoomB; break; }   // hall=3,1[,back]: the party stands on that square
                    // furnish=[#hall,]crate,-,b:rubble,t:spikes*: what stands on the squares of a hall (b: blocks the way, t: a spotted trap, *: after use), then room:id for the room behind it
                    case "furnish": { var c = D.Expedition.Map.Corridors[a[0].StartsWith("#") ? I(a[0].Substring(1)) : 0]; int n = 0; foreach (var w in a) { if (w.StartsWith("#")) continue; bool used = w.EndsWith("*"); var id = w.TrimEnd('*'); if (id.StartsWith("room:")) { var r = D.Expedition.Map.Room(c.RoomB); r.Content = DarkestDungeon3.Core.Dungeon.RoomContent.Curio; r.CurioId = id.Substring(5); r.CurioTaken = used; continue; } if (n >= c.Tiles.Count) break; var t = c.Tiles[n++]; t.Content = id == "-" ? DarkestDungeon3.Core.Dungeon.HallContent.Empty : id.StartsWith("b:") ? DarkestDungeon3.Core.Dungeon.HallContent.Obstacle : id.StartsWith("t:") ? DarkestDungeon3.Core.Dungeon.HallContent.Trap : DarkestDungeon3.Core.Dungeon.HallContent.Curio; t.ContentId = id == "-" ? null : id.Substring(id[1] == ':' ? 2 : 0); t.Scouted = true; t.Resolved = used || id == "-"; t.Sprung = used; } Console.WriteLine($"hall {c.Id}: {c.Tiles.Count} squares, rooms {c.RoomA} {c.RoomB}, party in room {D.Expedition.RoomId}"); break; }
                    case "loot": { var sp = new BattleSpoils { Kind = a.Length > 1 ? a[1] : "battle" }; var goods = new[] { ("gold", null, 340), ("heirloom", "crest", 3), ("heirloom", "deed", 1), ("gem", "emerald", 2), ("supply", "torch", 1), ("gold", null, 90), ("heirloom", "bust", 2), ("gem", "ruby", 1), ("heirloom", "portrait", 1), ("supply", "bandage", 1), ("gem", "citrine", 3) }; for (int i = 0; i < I(a[0]); i++) sp.Taken.Add(new LootDrop { Type = goods[i % goods.Length].Item1, Id = goods[i % goods.Length].Item2, Amount = goods[i % goods.Length].Item3 }); if (a.Length > 2) for (int i = 0; i < I(a[2]); i++) { var d = sp.Taken[sp.Taken.Count - 1]; sp.Taken.RemoveAt(sp.Taken.Count - 1); sp.LeftBehind.Insert(0, d); } D.Expedition.PendingSpoils = sp; break; }
                    case "paths":
                        // How tall each path's words get on its card at the Academy.
                        foreach (var cls in Session.Current.Catalog.RecruitableClasses) foreach (var path in DarkestDungeon3.Dd2.HeroPathBridge.ForClass(cls))
                            Console.WriteLine($"path {cls} {path.Id} effects {DarkestDungeon3.Ui.Gui.TextHeight(DarkestDungeon3.Dd2.HeroPathBridge.Effects(cls, path.Id), 17, 197):0} flavour {DarkestDungeon3.Ui.Gui.TextHeight(DarkestDungeon3.Dd2.HeroPathBridge.Flavour(cls, path.Id), 16, 129):0} {DarkestDungeon3.Dd2.HeroPathBridge.Name(cls, path.Id)}: {DarkestDungeon3.Dd2.HeroPathBridge.Effects(cls, path.Id)?.Replace("\n", " / ")}"); break;
                    case "trace": Painter.Trace.Clear(); Painter.Tracing = true; Stage.Film(3); Painter.Tracing = false; System.IO.File.WriteAllLines($"/tmp/trace-{v}.txt", Painter.Trace); break; case "camp": D.MakeCamp(); break; case "meal": D.EatMeal((Meal)I(v)); break; case "break": D.BreakCamp(); break; case "say": Say(); break; case "leave": D.Leave(); break; case "key": Loop.Inputs.Enqueue(new Loop.Input { type = EventType.KeyDown, key = Enum.Parse<KeyCode>(v) }); break;
                    case "wheel": Mouse(F(a[0]), F(a[1])); Stage.Step(1); for (int i = 0; i < Math.Abs(I(a[2])); i++) { Loop.Inputs.Enqueue(new Loop.Input { type = EventType.ScrollWheel, delta = new Vector2(0, I(a[2]) > 0 ? 3 : -3) }); Stage.Step(1); } break;
                    case "click": Click(F(a[0]), F(a[1]), a.Contains("right") ? 1 : 0, (a.Contains("shift") ? EventModifiers.Shift : 0) | (a.Contains("ctrl") ? EventModifiers.Control : 0)); break; case "hover": Mouse(F(a[0]), F(a[1])); Stage.Step(2); break;
                    case "scout": { var x = D.Expedition; Console.WriteLine("scouted " + x.Map.ScoutFrom(x.InRoom ? x.RoomId : x.Map.Corridor(x.CorridorId).RoomA, I(a[0]), revealSecrets: true)); break; }
                    case "valley": Valley(a); break;
                    // coach=<class>,…: the coach brings these, the first a newcomer, the others DD1's experienced recruits of level 1, 2, 3
                    case "coach": { var h = Session.Current.Hamlet; var town = h.Estate; foreach (char c in "abc") town.Upgrades.Add("stage_coach.upgraded_recruits:" + c); var steps = h.Buildings.ExperiencedRecruits(town).ToList();
                        town.Recruits = v.Split(',').Select((c, i) => h.MakeHero(c, town.NextRng(), i == 0 ? null : steps[Math.Min(i, steps.Count) - 1])).ToList(); break; }
                    case "gold": { var purse = Session.Current.Save.Estate; purse.Add(DarkestDungeon3.Core.Campaign.Currency.Gold, I(v) - purse.Get(DarkestDungeon3.Core.Campaign.Currency.Gold)); break; }
                    case "calm": Session.Current.Save.Estate.TownEventId = null; break; case "drag": Mouse(F(a[0]), F(a[1])); Stage.Step(1); Loop.Inputs.Enqueue(new Loop.Input { type = EventType.MouseDown }); Stage.Step(1); Mouse(F(a[2]), F(a[3])); Loop.Inputs.Enqueue(new Loop.Input { type = EventType.MouseDrag }); Stage.Step(2); if (a.Length < 5) { Loop.Inputs.Enqueue(new Loop.Input { type = EventType.MouseUp }); Stage.Step(2); } break; case "rich": Rich(string.IsNullOrEmpty(v) ? 8 : I(a[0]), a.Length > 1 ? I(a[1]) : 8); break; case "raw": Stage.Film(1); foreach (var (n, t) in new[] { ("scene", ExpeditionViewStage.Instance.TextureFor(D.Expedition)), ("party", ExpeditionViewStage.Instance.PartyTextureFor(D.Expedition)) }) if (t != null) Stage.Shot(v + "-" + n, Reg.Need<STex>(t)); break;
                    case "results": Results(v); break;
                    case "stand": { var x = D.Expedition; x.CorridorId = -1; x.RoomId = a[0] == "boss" ? x.Map.BossRoomId : a[0] == "furnished" ? x.Map.Corridors[0].RoomB : I(a[0]); x.TileIndex = 0; var r = x.Map.Rooms.First(q => q.Id == x.RoomId); Console.WriteLine($"room {r.Id}: {r.Content} {r.CurioId}"); break; }
                    case "rooms": Console.WriteLine("rooms: " + string.Join(", ", D.Expedition.Map.Rooms.Select(r => $"{r.Id} {r.Content} {r.CurioId}"))); break;
                    case "narrator": Sim.Narrator.Subtitle = t => typeof(Ancestor).GetField("_dd2Text", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, t); Sim.Narrator.Make(); break;
                    case "scale": DarkestDungeon3.Plugin.HeroModelScale.Value = F(v); HeroStage.HeroScale = F(v); break;
                    case "light?": { int n = I(a[0]); for (int i = 0; i < n; i++) { Stage.Film(1); Console.WriteLine($"light {i,2}: cover {Dd2Combat.CoverAlpha:0.00} turn {Dd2Combat.TurnBlend:0.00} move {Dd2Combat.LayoutBlend:0.00} {HeroStage.LightState}"); } break; }
                    case "props": { int n = I(a[0]); int gap = I(a[1]); for (int i = 0; i < n; i++) { Stage.Film(gap); foreach (var act in UnityEngine.Object.FindObjectsOfType<Assets.Code.Actor.ActorBhv>().Where(z => z.GetActorGuid() == 100)) { var r = act.GetComponentsInChildren<SkinnedMeshRenderer>().OrderByDescending(z => z.localBounds.size.y).FirstOrDefault(); if (r is null) continue; var b = Reg.Need<SRend>(r).block; string V(string q) { if (b == null) return "-"; return b.props.TryGetValue(Ids.Of(q), out var o) ? (o is Vector4 w ? $"({w.x:0.00} {w.y:0.00} {w.z:0.00})" : o is Color c ? $"({c.r:0.00} {c.g:0.00} {c.b:0.00})" : $"{o:0.00}") : "none"; } Console.WriteLine($"props {i,2} {(act.GetComponent<Assets.Code.Combat.CombatActorBhv>() != null ? "fight" : "stage")} {r.name} bright {V("_Brightness")} tint {V("_ColorTintColor")} {V("_ColorTintIntensity")}/{V("_ColorTintOpacity")} sat {V("_Saturation")} shadow {V("_ShadowColour")} key {V("_KeyPointIntensity")} {V("_KeyPointColor")} back {V("_BackPointIntensity")} probe {RenderSettings.ambientProbe[0, 0]:0.000}/{RenderSettings.ambientProbe[2, 0]:0.000} fog {Shader.GetGlobalFloat("_FogEnabled")} all {string.Join(" ", b == null ? new string[0] : b.props.Select(z => Ids.Name(z.Key) + "=" + (z.Value is Vector4 w4 ? $"{w4.x:0.00},{w4.y:0.00},{w4.z:0.00}" : z.Value is Color c4 ? $"{c4.r:0.00},{c4.g:0.00},{c4.b:0.00}" : z.Value is float f4 ? f4.ToString("0.00") : z.Value?.GetType().Name)))} fake {V("_FakeLight0")} thr {V("_ShadowThreshold")} words {string.Join("+", r.sharedMaterial.shaderKeywords)}"); } } break; }
                    case "event": Session.Current.Save.Estate.TownEventId = v; break;   // the week's event in the Hamlet
                    case "happens": Session.Current.Save.Estate.TownEventId = v; Session.Current.Hamlet.StartTownEvent(new DarkestDungeon3.Core.Rng(1)); break;   // and what it brings: recruits, a quest, a theft
                    case "bot": if (a.Length > 2) Bot.Harm = F(a[2]); if (a.Length > 3) Bot.QuitOneIn = I(a[3]); Bot.Bosses = a.Length > 4; Bot.Go(a.Length > 0 && a[0] != "" ? I(a[0]) : 3, a.Length > 1 ? I(a[1]) : 1); break;   // a pretend player for some weeks
                    case "auto": Bot.On(v); break; case "harm": Bot.Harm = F(v); break; case "resume": Scenes.Resume(); home = true; break;   // auto=fight: the robot plays on until then
                    case "reach": Reach.Check(v); break;   // does every button get the clicks on it?
                    case "monkey": Bot.Monkey(I(a[0]), a.Length > 1 ? I(a[1]) : 1); break;   // presses anything anywhere
                    case "portraits": foreach (var t in Enum.GetValues(typeof(Assets.Code.Actor.ResourceActor.PortraitIconType))) { var sp = ActorResources.Get(v)?.GetPortraitIconByType((Assets.Code.Actor.ResourceActor.PortraitIconType)t); Console.WriteLine($"{v} {t}: {sp?.name} {sp?.rect.width}x{sp?.rect.height}"); } break;
                    case "gallery": Gallery.Take(a); break;   // DD2's creatures side by side
                    case "portrait": Portrait.Take(a); break; case "standing": Portrait.Standing(a); break;   // one hero alone on a see-through ground
                    case "act": Rehearsal.Take(a); break;   // Vilhelm in one of his skills: act=skill,seconds before (-) or after the blow[,skill's length[,distance of each foe...]]
                    case "bench": Bench.Go(a); break;   // fights by DD2's own rules, without pictures (bench.sh)
                    case "describe": foreach (var id in a) Rules.Describe(id); break;   // what the game writes about a skill, read by its own rules
                    case "speed": { var report = UnityEngine.Object.FindObjectOfType<SpeedReport>(); report.Save(); Console.WriteLine(File.ReadAllText(SpeedReport.File)); break; }   // the lasting speed report, as the mod writes it
                    case "meter": if (v == "") Meter.Reset(); else Meter.Tell(a[0], a.Length > 1 ? I(a[1]) : 25); break;   // what the mod itself used since the last one, method by method (meter.sh)
                    case "census": Census.Tell(v == "" ? 25 : I(v)); break;   // what the mod holds in the computer's memory, by who holds it
                    case "still": foreach (var c in UnityEngine.Object.FindObjectsOfType<Camera>()) c.enabled = false; break;   // pages only: the places keep their last picture
                    case "vilhelm": Sim.Flags.Vilhelm = true; if (NativeAssets.Owned<Assets.Code.Actor.ResourceActor>() is { } models) models["crusader"] = models["vestal"]; break;
                    // places=name[,cols]: where the party stands, every place of the region that could be there, both ways round
                    case "places": {
                        const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public;
                        var stage = ExpeditionViewStage.Instance; var pack = (ExpeditionViewPack)typeof(ExpeditionViewStage).GetField("_catalog", any).GetValue(stage); var x = D.Expedition; var deal = pack.Cast(x.Map, x.Seed);
                        var looks = (SceneCast.Look[])typeof(SceneCast).GetField(x.InRoom ? "_rooms" : "_halls", any).GetValue(deal); int at = x.InRoom ? x.RoomId : x.CorridorId; var kept = looks[at];
                        var all = (x.InRoom ? ((System.Collections.IDictionary)typeof(ExpeditionViewPack).GetField("_rooms", any).GetValue(pack)).Values.Cast<ExpeditionViewPack.Scene[]>().SelectMany(q => q) : pack.Halls).ToList(); var page = new Page(a.Length > 1 ? I(a[1]) : 4);
                        foreach (var place in all) foreach (bool turned in new[] { false, true }) { if (a.Length > 2 && !a[2].Split('+').Any(q => place.File.Contains(q))) continue; looks[at] = new SceneCast.Look(place, turned); { var f = typeof(ExpeditionViewStage).GetField("_aroundFor", any); f.SetValue(stage, Activator.CreateInstance(f.FieldType)); } Stage.Film(1); for (int n = 0; n < 400 && (n < 20 || stage.TextureFor(x) == null); n++) { Stage.Step(1); System.Threading.Thread.Sleep(10); } Stage.Film(2); page.Add(); Console.WriteLine($"  {page.Count,2} {System.IO.Path.GetFileNameWithoutExtension(place.File)}{(turned ? "*" : "")}"); }
                        looks[at] = kept; page.Save(a[0]); break; }
                    // trait=index,id[,stress]: a hero of the roster comes home broken ("depressed") or resolute ("powerful")
                    case "trait": { var h = D.Phase == Phase.Crawling ? Session.Current.Save.Estate.Hero(D.Expedition.Party[I(a[0])]) : Session.Current.Save.Estate.Roster[I(a[0])]; h.Resolve = new ResolveState { TraitId = a[1], Virtuous = a[1] is "focused" or "powerful" or "stalwart" or "vigorous" or "courageous" }; if (a.Length > 2) h.Stress = I(a[2]);
                        if (D.Phase == Phase.Crawling && Dd2Api.Actor(D.Party.Guid(h.Id)) is { } body) Dd1Stress.Bind(body, h, h.Resolve); break; }
                    // resolve=index,trait: the resolve of a hero of the party is tested, here or in the pretended fight, which stops for it as DD2's would
                    case "resolve": { var tested = Session.Current.Save.Estate.Hero(D.Expedition.Party[I(a[0])]); uint who = D.Party.Guid(tested.Id); var body = Dd2Api.Actor(who); bool held = a[1] is "focused" or "powerful" or "stalwart" or "vigorous" or "courageous";
                        tested.Resolve = new ResolveState { TraitId = a[1], Virtuous = held }; Dd1Stress.Bind(body, tested, tested.Resolve); ResolveMoments.Add(body, tested, a[1], held); Console.WriteLine($"{tested.Name} the {tested.ClassId}: {a[1]}; says \"{ResolveMoments.Of(who)?.Line}\"");
                        if (D.Phase == Phase.Fighting) { ResolveStage._shows = who; var before = Loop.Before; Loop.Before = () => { before?.Invoke(); if (ResolveStage._shows == who && ResolveMoments.Of(who) == null) ResolveStage._shows = 0; }; } break; }
                    // speak=index,occasion[,trait[,what they do]]: a hero has the word ("speak=1,critbyhero", "speak=0,ignore_command,trait,refuses to act")
                    case "speak": Console.WriteLine("speaks: " + Talk.Say(D.Expedition.Party[I(a[0])], a[1], byTrait: a.Length > 2 && a[2] != "", deed: a.Length > 3 ? a[3] : null, act: a.Length > 3, patience: 60f)); break;
                    case "rest": D.Rest(); break;   // the respite ends: the party talks at the fire, then the night falls
                    case "way": way = v; break;
                    // die=index: a hero of the party (0 = front) falls
                    case "die": { var fallen = Troupe.Get(D.Party.Guids.ElementAt(I(v))); fallen.hp = 0; fallen.dead = true; Console.WriteLine($"{fallen.name} the {fallen.cls} falls"); break; }
                    case "camefrom": { var x = D.Expedition; var hall = x.Map.Corridor(x.Map.Room(x.RoomId).CorridorIds[0]); (x.CameFromCorridorId, x.CameFromTileIndex) = (hall.Id, hall.RoomA == x.RoomId ? 0 : hall.Tiles.Count - 1); Console.WriteLine($"came from hall {hall.Id}"); break; }
                    case "lut": {   // what DD2's colour table makes of every colour: 64 squares of 64 by 64, red to the right, green down, blue from square to square
                        var sc = new SceneColours(); Stage.Until(() => sc.Ready(), 30, "the table"); var t = new Texture2D(512, 512, TextureFormat.RGBA32, false, false); var dots = new Color32[512 * 512];
                        for (int b = 0; b < 64; b++) for (int g = 0; g < 64; g++) for (int r = 0; r < 64; r++) dots[(511 - (b / 8 * 64 + g)) * 512 + b % 8 * 64 + r] = new Color32((byte)(r * 255 / 63), (byte)(g * 255 / 63), (byte)(b * 255 / 63), 255);
                        t.SetPixels32(dots); t.Apply(); var rt = new RenderTexture(512, 512, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create(); Graphics.Blit(t, rt); Stage.Shot(v + "-in", Reg.Need<STex>(rt)); sc.Finish(rt); Stage.Shot(v, Reg.Need<STex>(rt)); Console.WriteLine("table: " + (sc.MenuTable == null ? "none" : sc.MenuTable.name)); break; }
                    case "quiet": { var word = typeof(Ancestor).GetField("_now", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static); var before = Loop.Animate; Loop.Animate = dt => { before?.Invoke(dt); word.SetValue(null, null); }; break; }   // nothing the narrator says is written, for a film
                    case "flee": Dd2Combat.Retreated = true; Battle.End(); break; case "quit": Bot.QuitNow(v == "" ? "an order" : v); break;
                    case "use": Ring.Begin ??= _ => Battle.Begin(); D.Investigate(D.SelectedHeroId ?? D.Expedition.Party[0], v == "hand" ? null : v); Console.WriteLine($"used {v}: visitor {typeof(Crawl).GetProperty("Visitor")?.GetValue(D.Crawl)} fight waits {D.Crawl.FightWaiting} coming {D.FightComing} light {D.Expedition.Light}"); break;
                    case "visit": Ring.Begin ??= _ => Battle.Begin(); foreach (var c in D.Expedition.Map.Corridors) foreach (var t in c.Tiles) if (t.Content == HallContent.Battle) { typeof(HallTile).GetField("Visitor")?.SetValue(t, v); t.Resolved = false; } break;
                    case "states": Struck.States(v); break; case "clips": Struck.Clips(a[0], a.Length > 1 ? a[1] : ""); break; case "blow": Struck.Blow(a); break; case "frames": Struck.Frames(a); break; case "reel": Struck.Reel(a); break; case "cue": Struck.Cue(v); break; case "seed": UnityEngine.Random.InitState(I(v)); break; case "marks": Struck.Marks(); break; case "practice": Practice.On = v != "0"; break; case "play": (a[0] == "brute" ? Practice.Brute : Practice.Fighter).Play(a[1]); break; case "hit": Practice.Hit(a); break; case "scars": Struck.Scars(); break; case "wall": Struck.Wall(); break; case "skin": Struck.Skin(v); break; case "sizes": Struck.Sizes(); break; case "bones": Struck.Bones(v); break; case "stiff": Struck.Stiff(); break; case "supple": Struck.Supple(); break; case "whole": Struck.Rest(); break; case "joints": Struck.Trace(a); break;
                    case "move": { var who = a[0].Split(':'); Struck.Move(((List<Assets.Code.Actor.ActorBhv>)typeof(Battle).GetField(who[0] == "foe" ? "against" : "shown", (System.Reflection.BindingFlags)60).GetValue(null))[who.Length > 1 ? I(who[1]) : 0], a[1], a.Length > 2 ? F(a[2]) : 0); break; }
                    case "foes": Battle.Foes.Clear(); Battle.Foes.AddRange(a.Where(id => id != "")); break;   // who stands against the party in the next fight
                    // memory[=lines]: what the pictures would take on the graphics card
                    case "memory":
                    {
                        long Size(STex t) => t.rt ? (long)t.w * t.h * (4 + (t.depth > 0 ? 4 : 0)) : Enumerable.Range(0, Math.Max(1, t.mips)).Sum(m => (long)t.Size(m));
                        var all = Reg.Snapshot().OfType<STex>().Select(t => (Name: string.IsNullOrEmpty(t.name) ? "(no name)" : t.name, Tex: t, Bytes: Size(t))).ToList();
                        Console.WriteLine($"memory: {all.Count} pictures {all.Sum(t => t.Bytes) >> 20} MB, {all.Where(t => t.Tex.rt).Sum(t => t.Bytes) >> 20} MB of it drawn by the card");
                        foreach (var g in all.GroupBy(t => System.Text.RegularExpressions.Regex.Replace(t.Name, "[0-9]+", "#")).OrderByDescending(g => g.Sum(t => t.Bytes)).Take(v == "" ? 25 : I(v)))
                            Console.WriteLine($"  {g.Sum(t => t.Bytes) >> 20,5} MB  {g.Count(),4} x {g.Key}  {g.First().Tex.w}x{g.First().Tex.h} {(g.First().Tex.rt ? "drawn" : g.First().Tex.fmt.ToString())} {(g.First().Tex.readable && !g.First().Tex.rt ? "and as much in the computer's" : "")}");
                        break;
                    }
                    // spot: the pictures a page had to wait for since the last call, because nobody had read them ahead
                    case "spot":
                    {
                        var cache = (System.Collections.IDictionary)typeof(Art).GetField("Cache", (System.Reflection.BindingFlags)60).GetValue(null); var late = new List<string>();
                        foreach (System.Collections.DictionaryEntry kept in cache) if (kept.Value is Texture2D picture && picture != null && string.IsNullOrEmpty(picture.name) && waitedFor.Add((string)kept.Key)) late.Add(System.IO.Path.GetFileName((string)kept.Key) + $" {picture.width}x{picture.height}");
                        Console.WriteLine($"spot{(v == "" ? "" : " " + v)}: {late.Count} pictures read while a page waited{(late.Count > 0 ? ": " + string.Join(", ", late) : "")}"); break;
                    }
                    // battles: what the mod asks DD2 for is fought, by the very enemies it asks for
                    case "battles": Ring.Begin = plan => { if (plan.Enemies != null) { Battle.Foes.Clear(); Battle.Foes.AddRange(Battle.Front); Battle.Foes.AddRange(plan.Enemies.Select(c => Dd1FoeClasses.Of(c)?.Monster ?? c)); Battle.Foes.AddRange(Battle.Also); } Battle.Begin(); }; break;
                    case "also": Battle.Also.Clear(); Battle.Also.AddRange(a); break;   // who has been called to a boss already
                    case "front": Battle.Front.Clear(); Battle.Front.AddRange(a); break;   // and who stands before him
                    case "lives": if (v == "none") Battle.Lives(-1, 0, 0); else Battle.Lives(I(a[0]), I(a[1]), I(a[2])); break; case "asks": Battle.Asks(); break;
                    case "aim": Battle.Aim(v == "none" ? new int[0] : a.Select(I).ToArray()); break;
                    case "holds": Battle.Holds(a[0] == "none" ? -1 : I(a[0]), I(a[1])); break;
                    case "foeis": Battle.Is(I(a[0]), a[1]); break; case "captive": if (v == "none") Battle.Captive(-1, 0, 0); else Battle.Captive(I(a[0]), I(a[1]), F(a[2])); break;
                    case "foedo": Battle.Does(I(a[0]), a[1], a.Length > 2 ? I(a[2]) : -1); break; case "foehurt": Battle.Hurt(I(v)); break; case "foedies": Battle.Falls(I(v)); break; case "foelies": Battle.Lies(I(v)); break; case "foewinds": Battle.Winds(I(a[0]), a[1]); break; case "foelets": Battle.Lets(I(v)); break; case "asold": Dd1FoeLooks.FromTheDark(); DrawnFoes.AsTheyWere(); break;
                    case "fight": if (v != "") Battle.Load = F(v); Battle.Begin(true); break; case "fightend": Battle.End(); break; case "cam": Director.Goal = v == "" ? null : a.Select(F).ToArray(); break;
                    case "closeups": CloseUp.On = v != "off"; break; case "zoom": CloseUp.Take(a[0], Struck.Who(a[1]), a.Length > 2 ? a[2].Split('+').Select(Struck.Who).ToArray() : new Assets.Code.Actor.ActorBhv[0]); break;
                    case "turn": if (float.IsNaN(turned)) { var before = Loop.Animate; Loop.Animate = dt => { before?.Invoke(dt); if (!float.IsNaN(turned)) HeroStage.Instance?.SetBattleBlend(null, 0f, turned); }; } turned = F(v); break;
                    case "yaw": { var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; if (yaws == null) { var before = Loop.Animate; Loop.Animate = dt => { before?.Invoke(dt); if (yaws.Length == 0) return; int n = 0; foreach (var h in (System.Collections.IEnumerable)typeof(HeroStage).GetField("_heroes", bf).GetValue(HeroStage.Instance)) { var slot = (Transform)h.GetType().GetField("Item2").GetValue(h); if (slot != null) slot.localRotation = Quaternion.Euler(0f, yaws[Math.Min(n, yaws.Length - 1)], 0f); n++; } }; } yaws = v == "" ? new float[0] : a.Select(F).ToArray(); break; }
                    case "heads": { int n = I(a[0]); int gap = a.Length > 1 ? I(a[1]) : 1; var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; for (int i = 0; i < n; i++) { if (a.Length > 2) Stage.Film(gap); else Stage.Step(gap); var line = $"heads {i * gap,3}:"; foreach (var h in (System.Collections.IEnumerable)typeof(HeroStage).GetField("_heroes", bf).GetValue(HeroStage.Instance)) { var slot = (Transform)h.GetType().GetField("Item2").GetValue(h); var act = (Assets.Code.Actor.ActorBhv)h.GetType().GetField("Item3").GetValue(h); if (slot == null || act == null) continue; var t = act.GetComponentsInChildren<Transform>(); Transform B(string q) => t.FirstOrDefault(z => z.name.EndsWith(q, StringComparison.Ordinal)); var r = B("ROOTSHJnt"); var hd = B("Head_TopSHJnt"); var l = B("l_Leg_AnkleSHJnt"); var q2 = B("r_Leg_AnkleSHJnt"); float cm = 100f; line += $"  y{slot.localEulerAngles.y:0} pelvis {(r.position.y - slot.position.y) * cm:0} head {(hd.position.y - slot.position.y) * cm:0} feet {(l.position.y - slot.position.y) * cm:0}/{(q2.position.y - slot.position.y) * cm:0} at {(l.position.x - slot.position.x) * cm:0}/{(q2.position.x - slot.position.x) * cm:0}"; } Console.WriteLine(line); } break; }
                    // curtain=<name>: the page that hangs behind a fight, with what lies above it; above=<name>: the picture that comes from
                    case "above": case "curtain": { var t = k == "above" ? ExpeditionViewStage.Instance.AboveFight : (Texture)typeof(Dd1Backdrop).GetField("_texture", (System.Reflection.BindingFlags)60).GetValue(null); if (t == null) Console.WriteLine("no such picture: " + k); else Stage.Shot(v, Reg.Need<STex>(t)); break; }
                    case "tell": Ancestor.On(a[0], a.Skip(1).ToArray()); break;
                    case "ask": Console.WriteLine($"ancestor: speaking {Ancestor.Speaking} part {Dd1Audio.SpeechPart} says \"{Ancestor.Subtitle}\""); break;
                    // look=<part of a place's file name>[,*]: the room or hall the party stands in becomes that place (*: turned round)
                    case "look": {
                        const System.Reflection.BindingFlags any = (System.Reflection.BindingFlags)60;
                        var stage = ExpeditionViewStage.Instance; var pack = (ExpeditionViewPack)typeof(ExpeditionViewStage).GetField("_catalog", any).GetValue(stage); var x = D.Expedition; var deal = pack.Cast(x.Map, x.Seed);
                        var looks = (SceneCast.Look[])typeof(SceneCast).GetField(x.InRoom ? "_rooms" : "_halls", any).GetValue(deal); int at = x.InRoom ? x.RoomId : x.CorridorId;
                        var all = (x.InRoom ? ((System.Collections.IDictionary)typeof(ExpeditionViewPack).GetField("_rooms", any).GetValue(pack)).Values.Cast<ExpeditionViewPack.Scene[]>().SelectMany(q => q) : pack.Halls).ToList();
                        var place = all.FirstOrDefault(q => q.File.Contains(a[0])); if (place == null) { Console.WriteLine("no place like " + a[0] + " among " + string.Join(", ", all.Select(q => System.IO.Path.GetFileNameWithoutExtension(q.File)))); break; }
                        looks[at] = new SceneCast.Look(place, a.Length > 1); { var f = typeof(ExpeditionViewStage).GetField("_aroundFor", any); f.SetValue(stage, Activator.CreateInstance(f.FieldType)); }
                        Stage.Film(1); for (int n = 0; n < 400 && (n < 20 || stage.TextureFor(x) == null); n++) { Stage.Step(1); System.Threading.Thread.Sleep(10); } Stage.Film(12); break; }
                    // loading[=0]: the loading page over everything, as on the way to this quest
                    // nest=rare:5,very_rare:3: the Shrieker has carried off so many trinkets of these rarities, and a new week's board is out
                    // won=<plot quests…>: they are behind the campaign, every region is at its last level, and a new board is out
                    case "won": { var past = Session.Current.Save.Estate; past.CompletedPlotQuests.UnionWith(a.Where(id => id != "")); foreach (var z in new[] { "dd2_city", "dd2_farm", "dd2_forest", "dd2_coast" }) past.ZoneXp[z] = Session.Current.Campaign.ZoneLevelThresholds.Last(); past.QuestsCompleted = Math.Max(past.QuestsCompleted, 20); Session.Current.Hamlet.RefreshWeek(); Console.WriteLine("board: " + string.Join(", ", past.Quests.Where(q => q.IsPlot).Select(q => q.PlotId + " (" + q.Difficulty + ")"))); break; }
                    case "nest": { var lair = Session.Current.Save.Estate; var dice = new DarkestDungeon3.Core.Rng(5); foreach (var part in a) for (int i = 0; i < I(part.Split(':')[1]); i++) lair.Nest.Add(Session.Current.Catalog.RandomTrinket(part.Split(':')[0], dice)); Session.Current.Hamlet.RefreshWeek(); Console.WriteLine("perch: " + string.Join("; ", lair.Quests.Where(q => q.Stolen.Count > 0).Select(q => q.PlotId + " in " + q.Dungeon + ": " + string.Join(", ", q.Stolen))) + "; in the nest " + string.Join(", ", lair.Nest)); break; }
                    // store=dd3_dd1_sb_5,trinket_…: these trinkets lie in the estate's store
                    case "store": Session.Current.Save.Estate.Trinkets.AddRange(a); break;
                    // chronicle=<an estate's file>: what the caretaker wrote down there, and its week
                    case "chronicle": { var told = DarkestDungeon3.Core.Campaign.SaveFile.FromJson(System.IO.File.ReadAllText(v)).Estate; var here = Session.Current.Save.Estate; here.ActivityLog = told.ActivityLog; here.Week = told.Week; break; }
                    // page=<building>|hero[,<class or place in the roster>[,<skill>:<level>…]]: a page of the Hamlet with that hero on it, trained so far
                    case "page": {
                        var flags = (System.Reflection.BindingFlags)52; var estate = Session.Current.Save.Estate; var town = typeof(DarkestDungeon3.Ui.UiRoot).GetField("_hamlet", flags)!.GetValue(UnityEngine.Object.FindObjectsOfType<DarkestDungeon3.Ui.UiRoot>()[0])!;
                        var who = a.Length < 2 ? null : int.TryParse(a[1], out int at) ? estate.Roster[at] : estate.Roster.FirstOrDefault(h => h.ClassId == a[1]);
                        if (a.Length > 1 && who == null) { who = Scenes.OfLevel(a[1], new DarkestDungeon3.Core.Rng(5), 3); estate.Roster.Add(who); }
                        foreach (var part in a.Skip(2).Select(w => w.Split(':'))) { int to = I(part[1]); if (to > 0 && !who.LearnedSkills.Contains(part[0])) who.LearnedSkills.Add(part[0]); who.SkillRanks[part[0]] = to; if (to >= 3 && !who.MasteredSkills.Contains(part[0])) who.MasteredSkills.Add(part[0]); }
                        if (a[0] == "hero") town.GetType().GetField("_panel", flags)!.SetValue(town, Enum.Parse(town.GetType().GetNestedType("Panel", flags)!, "Hero"));
                        else town.GetType().GetMethod("Open", flags)!.Invoke(town, new object[] { a[0] });
                        if (who != null) town.GetType().GetField("_heroId", flags)!.SetValue(town, who.Id);
                        Stage.Film(2); break; }
                    // sheet=<place in the party>: a hero's page over the dungeon
                    case "sheet": { var flags = (System.Reflection.BindingFlags)52; var crawl = typeof(DarkestDungeon3.Ui.UiRoot).GetField("_crawl", flags)!.GetValue(UnityEngine.Object.FindObjectsOfType<DarkestDungeon3.Ui.UiRoot>()[0])!; crawl.GetType().GetField("_sheetHeroId", flags)!.SetValue(crawl, D.Expedition.Party[I(v)]); Stage.Film(2); break; }
                    // letter=<part of a quest's plot id, type or region>: the quest map with that quest's letter open
                    case "letter": { var flags = (System.Reflection.BindingFlags)52; var root = UnityEngine.Object.FindObjectsOfType<DarkestDungeon3.Ui.UiRoot>()[0]; typeof(DarkestDungeon3.Ui.UiRoot).GetField("_embarking", flags)!.SetValue(root, true); var map = typeof(DarkestDungeon3.Ui.UiRoot).GetField("_embark", flags)!.GetValue(root)!; Stage.Film(3); if (v.StartsWith("@")) { map.GetType().GetMethod("FocusArea", flags)!.Invoke(map, new object[] { v.Substring(1) }); Stage.Film(2); break; }   // a region without a letter
                        var asked = Session.Current.Save.Estate.Quests.FirstOrDefault(q => (q.PlotId ?? "").Contains(v)) ?? Session.Current.Save.Estate.Quests.FirstOrDefault(q => q.Type.Contains(v) || q.Dungeon.Contains(v)); if (asked == null) { Console.WriteLine("no quest " + v); break; } map.GetType().GetMethod("SelectQuest", flags)!.Invoke(map, new object[] { asked }); break; }
                    case "loading": { var was = UnityEngine.Object.FindObjectOfType<LoadingOver>(); if (v == "0") { if (was != null) UnityEngine.Object.Destroy(was.gameObject); } else if (was == null) new GameObject("loading over").AddComponent<LoadingOver>(); break; }
                    case "nogate": foreach (var name in new[] { "_gateMeshes", "_postMeshes", "_boardMeshes" }) ((System.Collections.IList)typeof(ExpeditionViewStage).GetField(name, (System.Reflection.BindingFlags)60).GetValue(ExpeditionViewStage.Instance)).Clear(); break;   // the places without their gates
                    // bag=holy_water:2,torch: what the party carries besides
                    case "bag": foreach (var w in a) { int at = w.LastIndexOf(':'); bool many = at > 0 && int.TryParse(w.Substring(at + 1), out _); D.Expedition.Pack.Add(many ? w.Substring(0, at) : w, many ? I(w.Substring(at + 1)) : 1); } break;
                    // hands=hand|<item>|clear|shovel|disarm: the page's own way of doing it, with the camera on the hero
                    case "hands":
                    {
                        var page = typeof(DarkestDungeon3.Ui.UiRoot).GetField("_crawl", (System.Reflection.BindingFlags)52)!.GetValue(UnityEngine.Object.FindObjectsOfType<DarkestDungeon3.Ui.UiRoot>()[0]); object Ask(string name, params object[] with) => page!.GetType().GetMethod(name, (System.Reflection.BindingFlags)52)!.Invoke(page, with);
                        Ring.Begin ??= _ => Battle.Begin(); if (v is "clear" or "shovel") Ask("ClearTheWay", v == "clear"); else if (v == "disarm") Ask("Disarm"); else Ask("Investigate", D.SelectedHeroId ?? D.Expedition.Party[0], v == "hand" ? null : v); break;
                    }
                    case "quirk":   // quirk=<place in the party, or in the town's roster>,<quirk>[,<quirk>…]: they have it from now on
                    {
                        bool away = D.Phase == Phase.Crawling;
                        var who = away ? Session.Current.Save.Estate.Hero(D.Expedition.Party[I(a[0])]) : Session.Current.Save.Estate.Roster[I(a[0])];
                        if (away) D.CapturePartyState();
                        var has = away ? D.Expedition.PartyStates[who.Id].Outcome.Quirks : who.Quirks;
                        foreach (string q in a.Skip(1))
                        {
                            has.Add(q);
                            if (away && !Session.Current.Campaign.Quirks.Has(q)) Troupe.Get(D.Party.Guid(who.Id)).quirks.Add(q);
                        }
                        Console.WriteLine($"{who.Name} has {string.Join(", ", has)}"); break;
                    }
                    case "weak": { var urges = D.Crawl.Urges; D.Crawl.Urges = h => urges(h).Select(u => { u.Chance = 1; return u; }); break; }   // whoever a curio draws gives in every time
                    case "why":   // what would keep the camera from going to a hero at work
                    {
                        var exp = D.Expedition; var view = ExpeditionViewStage.Instance;
                        Console.WriteLine($"close-up: preview {DarkestDungeon3.Ui.HallThings.PreviewCurio ?? "none"}, crossing {view.IsCrossing(exp)}, shade {view.Shade}, fade {D.FadeAlpha}, party's picture {view.PartyTextureFor(exp) != null}, models {string.Join(" ", exp.Party.Select(h => HeroStage.Instance.HasHeroModel(D.Party.Guid(h))))}"); break;
                    }
                    // readall=<file with lines pack/name.gltf>: the mod's own loader reads each of these places
                    case "readall":
                    {
                        var flags = (System.Reflection.BindingFlags)60; var read = typeof(DarkestDungeon3.Dd2.PaintedReader).GetMethod("Place", flags, null, new[] { typeof(string) }, null); var root = DarkestDungeon3.Dd2.PaintedPacks.Root;
                        foreach (var line in System.IO.File.ReadAllLines(v))   // pack/name.gltf
                            {
                                string pack = line.Split('/')[0], name = line.Split('/')[1];
                                var watch = System.Diagnostics.Stopwatch.StartNew(); string told; try { dynamic got = read.Invoke(null, new object[] { System.IO.Path.Combine(root, pack, name) }); var pictures = (System.Collections.IDictionary)got.GetType().GetField("Pictures").GetValue(got); long bytes = 0; foreach (var picture in pictures.Values) bytes += ((Array)picture.GetType().GetProperty("Blocks").GetValue(picture)).Length; told = $"{pictures.Count} pictures, {bytes >> 20} MB, {watch.ElapsedMilliseconds} ms"; } catch (Exception bad) { told = "FAILED " + (bad.InnerException ?? bad).Message; }
                                Console.WriteLine($"read {pack}/{name}: {told}");
                            }
                        break;
                    }
                    // lightall: every object of the pack is read and lit as in a place, with the time it takes
                    case "lightall":
                    {
                        var root = System.IO.Path.Combine(DarkestDungeon3.Dd2.PaintedPacks.Root, "props"); var names = Newtonsoft.Json.Linq.JObject.Parse(DarkestDungeon3.Core.Presentation.PackFiles.ReadAllText(System.IO.Path.Combine(root, "props.json")))["props"]!.Children<Newtonsoft.Json.Linq.JProperty>().Select(x => x.Name).ToList(); double all = 0, most = 0, read = 0; long bytes = 0, sum = 0, sums = 0;
                        for (int pass = 0; pass < 2; pass++) { all = most = read = 0; bytes = 0; foreach (var name in names) foreach (var state in new[] { ".new.prop", ".used.prop" }) { var w = System.Diagnostics.Stopwatch.StartNew(); var one = DarkestDungeon3.Core.Presentation.SceneProp.Read(DarkestDungeon3.Core.Presentation.PackFiles.ReadAllBytes(System.IO.Path.Combine(root, name + state))); read += w.Elapsed.TotalMilliseconds; w.Restart(); var to = new byte[one.PictureBytes]; one.Light(DarkestDungeon3.Core.Dungeon.HeroLight.Seen, 1, 1, to); double t = w.Elapsed.TotalMilliseconds; all += t; most = Math.Max(most, t); bytes += to.Length; for (int q = 0; q < to.Length; q += 97) sum = sum * 31 + to[q]; sums += to.Sum(v => (long)v); } }
                        Console.WriteLine($"{names.Count * 2} objects: read {read / names.Count / 2:0.0} ms, lit {all / names.Count / 2:0.0} ms, at most {most:0.0} ms, {bytes / names.Count / 2 / 1e6:0.0} MB each, all bytes together {sums}"); break;
                    }
                    case "gesture": foreach (var id in D.Standing) DarkestDungeon3.Dd2.HeroStage.Instance.Act(D.Party.Guid(id), v); break;   // everybody in the road's party does this
                    case "live": Stage.Live = v != "0"; break;   // clicks and keys see the cameras run, as in the game
                    case "nofilm": DarkestDungeon3.Runtime.Dd1Audio.Hush = false; break;
                    case "sound": { var au = typeof(DarkestDungeon3.Runtime.Dd1Audio); var bf2 = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public;
                        string V(object o) => o == null ? "-" : (o.GetType().GetField("Sample", bf2)?.GetValue(o) ?? ((dynamic)null) ?? "tune") + " " + o.GetType().GetField("Loudness", bf2)?.GetValue(o) + ">" + o.GetType().GetField("Target", bf2)?.GetValue(o);
                        Console.WriteLine($"gains: music {au.GetMethod("MusicGain", bf2).Invoke(null, null)} sounds {au.GetMethod("SfxGain", bf2).Invoke(null, null)} volume {DarkestDungeon3.Plugin.Dd1MusicVolume.Value} hush {au.GetField("Hush", bf2).GetValue(null)} "); Console.WriteLine("sound: music " + V(au.GetField("_music", bf2).GetValue(null)) + " | steady " + V(au.GetField("_steady", bf2).GetValue(null)) + " | dark " + V(au.GetField("_dark", bf2).GetValue(null)) + " | house " + V(au.GetField("_house", bf2).GetValue(null)) + " | in " + au.GetField("House", bf2).GetValue(null) + " | noises " + ((System.Collections.ICollection)au.GetField("Noises", bf2).GetValue(null)).Count); break; }
                    case "cast": { var st = typeof(ExpeditionViewStage); var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public;
                        var inst = st.GetProperty("Instance", bf)?.GetValue(null) ?? st.GetField("Instance", bf)?.GetValue(null); var pk = (ExpeditionViewPack)st.GetField("_catalog", bf).GetValue(inst); var c = pk.Cast(D.Expedition.Map, D.Expedition.Seed);
                        string N(SceneCast.Look l) => System.IO.Path.GetFileNameWithoutExtension(l.Place?.File ?? "-") + (l.Turned ? "*" : "");
                        foreach (var r in D.Expedition.Map.Rooms) Console.WriteLine($"cast room {r.Id} {r.Content}: {N(c.Room(r.Id))}  next to " + string.Join(", ", D.Expedition.Map.Neighbours(r.Id).Select(q => q + " " + N(c.Room(q)))));
                        foreach (var h in D.Expedition.Map.Corridors) Console.WriteLine($"cast hall {h.Id} {h.RoomA}-{h.RoomB}: {N(c.Hall(h.Id))}"); break; }
                    default: Console.WriteLine("no order " + o); break;
                }
            }
        }
        /// <summary>The expedition ends (complete, retreat or defeat) with a full pack, changed heroes and a reward.</summary>
        static void Results(string how)
        {
            var x = D.Expedition; var goods = x.Pack.Items; goods["gold"] = 4250; goods["ruby"] = 1; goods["emerald"] = 3; goods["citrine"] = 2; goods["bust"] = 4; goods["deed"] = 2; goods["crest"] = 9;
            foreach (var t in Dd2Catalog.Tables.Trinkets.Keys.Take(1)) goods["trinket:" + t] = 1;
            if (x.Quest.Stolen.Count == 0) { x.Quest.Rewards.Clear(); x.Quest.Rewards.Add(new Reward("gold", 3000)); x.Quest.Rewards.Add(new Reward("crest", 4)); x.Quest.Rewards.Add(new Reward("trinket", 1, "uncommon")); }
            x.QuestComplete = how == "complete"; x.Retreated = how == "retreat"; var o = ExpeditionParty.Outcomes(x, S.Save.Estate); var quirks = Dd2Catalog.Tables.Quirks.Keys.ToList();
            string good = "quirk_slayer_of_gentry_pos", bad = "quirk_thin_blooded_neg", worse = quirks.Last(q => !S.Catalog.IsPositive(q)); int n = 0;
            foreach (var h in o) { var hero = S.Save.Estate.Hero(h.HeroId); h.Quirks = hero.Quirks.ToList(); if (n == 0) h.Quirks.Add(good); if (n == 1) { h.Quirks.Add(bad); h.Quirks.Add(good); hero.ResolveXp = 7; hero.ResolveLevel = 1; } if (n == 2) hero.ResolveXp = 1; h.Stress = n * 3 + 1; if (how == "defeat" || how == "retreat" && n == 3) { h.Died = true; h.CauseOfDeath = n % 2 == 0 ? "slain by a Swine Skiver" : "bled out"; } n++; }
            typeof(Driver).GetMethod("CompleteHomecoming", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(D, new object[] { o });
        }
        /// <summary>An estate some weeks old: heroes of every class, upgrades, wounds, a grave, trinkets and coin.</summary>
        /// <summary>The valley of the quest map alone, seen from its overview, from one of its regions or from any eye.</summary>
        static void Valley(string[] a)
        {
            const System.Reflection.BindingFlags own = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var stage = EstateStage.Instance; Stage.Until(() => stage.Ready, 40, "the valley");
            object Own(object of, string field) => of.GetType().GetField(field, own).GetValue(of);
            var eye = (DarkestDungeon3.Core.Presentation.EstateCamera)Own(stage, "_eye");
            if (a.Length > 1) stage.Fly(a[1] == "-" ? null : a[1]);
            if (a.Length > 7) { var to = (float[])Own(eye, "_to"); for (int i = 0; i < 6; i++) to[i] = F(a[2 + i]); }
            eye.Settle(); if (a.Length > 8) ((Camera)Own(stage, "_camera")).fieldOfView = F(a[8]);
            for (int i = 0; i < 12; i++) { stage.Request(); Stage.Film(1); }      // it rests as long as no page asks for it
            Stage.Shot(a[0], Reg.Need<STex>((Texture)Own(stage, "_texture")));
        }

        static void Rich(int weeks, int regionXp)
        {
            var s = Session.Current; var e = s.Save.Estate; var rng = new DarkestDungeon3.Core.Rng(23); e.QuestsCompleted = 14; foreach (var u in new[] { "stage_coach.rostersize:a", "stage_coach.rostersize:b", "stage_coach.numrecruits:a", "blacksmith.weapon:a", "blacksmith.armour:a", "guild.skill_levels:a", "tavern.bar.slots:a" }) e.Upgrades.Add(u);
            int n = 0; foreach (var c in new[] { "grave_robber", "hellion", "jester", "leper", "occultist", "plague_doctor", "vestal", "runaway", "flagellant" }.Concat(Sim.Flags.Vilhelm ? new[] { "sir_vilhelm" } : new string[0])) { var h = Scenes.OfLevel(c, rng, n % 4); h.Stress = n * 3 % 14; h.WeaponRank = Math.Min(4, h.ResolveLevel); h.ArmorRank = Math.Min(4, h.ResolveLevel / 2); e.Roster.Add(h); n++; }
            foreach (var z in new[] { "dd2_city", "dd2_farm", "dd2_forest", "dd2_coast", "crypts", "warrens", "weald", "cove" }) e.ZoneXp[z] = regionXp; for (int w = 0; w < weeks; w++) { s.Hamlet.EndWeek(); s.Hamlet.RefreshWeek(); }
            var dead = Scenes.OfLevel("highwayman", rng, 2); dead.IsDead = true; dead.CauseOfDeath = "a swine skiver in the Foetor"; dead.WeekDied = 3; e.Graveyard.Add(dead); foreach (var t in e.WagonStock.Take(5).ToArray()) e.Trinkets.Add(t); e.Add(Currency.Gold, 24500); foreach (var c in Currency.Heirlooms) e.Add(c, 60); e.Quests = QuestBoard.Generate(e, s.Campaign, s.Hamlet.ToggledZones(), s.Hamlet.AnyTrinket);
            Console.WriteLine($"week {e.Week}, {e.Roster.Count} heroes, {e.Recruits.Count} recruits, {e.Quests.Count} quests: " + string.Join(", ", e.Quests.Select(q => q.Dungeon + " " + q.Type + " " + q.Length + (q.IsPlot ? " plot" : ""))) + "; event " + e.TownEventId);
        }
        static void Mouse(float x, float y) => Sim.Gui.Mouse = new Vector2(x * Gpu.Width / 1920f, y * Gpu.Height / 1080f);
        public static void Click(float x, float y, int button = 0, EventModifiers mods = 0) { Mouse(x, y); Stage.Step(2); Loop.Inputs.Enqueue(new Loop.Input { type = EventType.MouseDown, button = button, mods = mods }); Stage.Step(1); Loop.Inputs.Enqueue(new Loop.Input { type = EventType.MouseUp, button = button, mods = mods }); Stage.Step(2); }
        public static void Drag(float x, float y, float a, float b) { Mouse(x, y); Stage.Step(1); Loop.Inputs.Enqueue(new Loop.Input { type = EventType.MouseDown }); Stage.Step(1); Mouse((x + a) / 2, (y + b) / 2); Loop.Inputs.Enqueue(new Loop.Input { type = EventType.MouseDrag }); Stage.Step(2); Mouse(a, b); Loop.Inputs.Enqueue(new Loop.Input { type = EventType.MouseDrag }); Stage.Step(2); Loop.Inputs.Enqueue(new Loop.Input { type = EventType.MouseUp }); Stage.Step(2); }
        static void Say() { var x = D.Expedition; Console.WriteLine($"== phase {D.Phase} room {x?.RoomId} hall {x?.CorridorId}#{x?.TileIndex} to {x?.HeadingRoomId} light {x?.Light} rooms {x?.Map.Rooms.Count}: " + string.Join(" ", x?.Map.Corridors.Select(c => $"{c.Id}:{c.RoomA}-{c.RoomB}[{string.Join("", c.Tiles.Select(t => t.Content.ToString()[0]))}]") ?? Array.Empty<string>())); }
        // boss=<key>[,tier]: the quest that leads to this boss of the region, as the estate's board would have it.
        static string boss; static int tier = 1;
        // plot=<id>: one of DD1's own story quests (plot_darkest_dungeon_2), as the board would have it.
        static string plot;
        static QuestOffer Lair(Estate e)
        {
            var his = DarkestDungeon3.Core.Dungeon.ZoneBase.BossesOf(zone).Single(b => b.Key == boss); e.ZoneXp[zone] = S.Campaign.ZoneLevelThresholds.Last();
            int at = his.Second ? 4 : Math.Max(tier, his.Tiers[0]); for (int t = 1; t < at; t++) e.CompletedPlotQuests.Add($"region_{zone}_boss_{t}");   // the line up to it is won
            return QuestBoard.PlotOffers(e, S.Campaign, new[] { zone }).Single(q => q.BossId == boss);
        }
        static void Embark(bool wait = true)
        {
            var e = S.Save.Estate; var q = (type == "perch" ? e.Quests.FirstOrDefault(o => o.Stolen.Count > 0) : null) ?? (boss == null ? null : Lair(e)) ?? (plot == null ? null : QuestBoard.PlotOffer(e, S.Campaign, S.Campaign.Goals.Plot.Single(p => p.Id == plot))) ?? e.Quests.FirstOrDefault(o => o.Dungeon == zone && !o.IsPlot && o.Length == length && type == "explore") ?? new QuestOffer { Id = "sim-" + zone, Dungeon = zone, Type = type, Length = length, Difficulty = 1, MapSeed = seed, GoalId = goal }; q.MapSeed = seed; var bag = new Inventory(); bag.Add("food", 8); bag.Add("torch", 6); bag.Add("shovel", 2); bag.Add("firewood", 2); e.Add(Currency.Gold, 9000);
            var why = D.Embark(q, Scenes.Four(party), bag); if (why != null) throw new Exception("embark: " + why); if (!wait) return; if (way != null) { Stage.Step(40); Stage.Shot(way); way = null; } Stage.Until(() => D.Phase != Phase.Embarking, 25, "the road"); if (light >= 0) { D.Expedition.Light = light; Dd2Api.Torch = light; } Console.WriteLine($"phase {D.Phase} {D.RecoveryMessage}"); Stage.Until(() => !D.Arriving, 12, "first sight"); Stage.Step(18); Say();
        }
    }
}

/// <summary>Order "loading".</summary>
internal sealed class LoadingOver : MonoBehaviour
{
    private void OnGUI() { GUI.depth = -5000; DarkestDungeon3.Ui.Gui.Begin(); DarkestDungeon3.Ui.LoadingPage.SettingOut(DarkestDungeon3.Runtime.Driver.Instance.Expedition?.Quest); }
}
