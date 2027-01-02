using System; using System.Collections.Generic; using System.Linq; using DarkestDungeon3.Core.Campaign; using DarkestDungeon3.Core.Dungeon; using DarkestDungeon3.Core.Expedition; using DarkestDungeon3.Runtime; using DarkestDungeon3.Ui; using DarkestDungeon3.Dd2; using Sim; using UnityEngine;
namespace Run
{
    /// <summary>What to play and what to photograph.</summary>
    public static class Scenes
    {
        static Driver D => Driver.Instance; static Session S => Session.Current;
        static void Ready() { var end = DateTime.Now.AddSeconds(60); while (Session.IsLoading && DateTime.Now < end) System.Threading.Thread.Sleep(20); if (S == null) throw new Exception("no session: " + Session.LoadError); Stage.Step(3); }
        static void Estate(string name = "Sim") { var p = Session.SlotPath(2); foreach (var f in System.IO.Directory.GetFiles(System.IO.Path.GetDirectoryName(p), System.IO.Path.GetFileNameWithoutExtension(p) + "*")) System.IO.File.Delete(f); D.EnterHamlet(2, name); S.Save.Estate.OpeningRaidPending = false; S.Save.Estate.HelpCards = Environment.GetEnvironmentVariable("HELP") != null; Skip(); }
        static void Skip() { CinematicPlayer.Queue.Clear(); CinematicPlayer._playing = null; }
        /// <summary>The menu's own preparation, then a new estate.</summary>
        public static void Home(bool town = true, string name = "Sim") { var p = Session.SlotPath(2); foreach (var f in System.IO.Directory.GetFiles(System.IO.Path.GetDirectoryName(p), System.IO.Path.GetFileNameWithoutExtension(p) + "*")) System.IO.File.Delete(f); CampaignAssets.Begin(); Stage.Until(() => { if (town) HamletStage.Instance?.Request(); return CampaignAssets.Status.Ready && (!town || HamletStage.Instance?.Ready == true); }, 30, "the menu's preparation"); D.EnterHamlet(2, name); S.Save.Estate.OpeningRaidPending = false; S.Save.Estate.HelpCards = Environment.GetEnvironmentVariable("HELP") != null; Skip(); Stage.Step(3); }
        /// <summary>The estate that lies in the save folder, opened as the menu does it: in the Hamlet or in the middle of an expedition.</summary>
        public static void Resume() { CampaignAssets.Begin(); Stage.Until(() => CampaignAssets.Status.Ready, 30, "the menu's preparation"); D.EnterHamlet(2); Skip(); Stage.Step(3); Stage.Until(() => D.Phase is Phase.Hamlet or Phase.Fighting || D.Phase == Phase.Crawling && !D.Arriving, 40, "the estate"); Skip(); Console.WriteLine($"resumed: week {S.Save.Estate.Week}, {D.Phase}"); }
        /// <summary>How experienced the four are (resolve).</summary>
        public static int Resolve;
        /// <summary>A hero of this resolve with a newcomer's steel and training, as the tours have always had them.</summary>
        public static HeroRecord OfLevel(string cls, DarkestDungeon3.Core.Rng rng, int level)
        {
            var h = S.Hamlet.MakeHero(cls, rng, new DarkestDungeon3.Core.Campaign.Town.ExperiencedRecruit { Level = level, Positives = level / 2, Negatives = level / 3 });
            h.WeaponRank = h.ArmorRank = 0; h.SkillsToTell = null; return h;
        }
        public static List<HeroRecord> Four(params string[] cls) { var rng = new DarkestDungeon3.Core.Rng(11); var l = new List<HeroRecord>(); foreach (var c in cls) { var h = OfLevel(c, rng, Resolve); S.Save.Estate.Roster.Add(h); l.Add(h); } return l; }
        static readonly string[] Party = { "highwayman", "man_at_arms", "plague_doctor", "vestal" };
        static void Out(string zone, int length = 1, int seed = 7)
        {
            var e = S.Save.Estate; var q = e.Quests.FirstOrDefault(o => o.Dungeon == zone && !o.IsPlot && o.Length == length) ?? new QuestOffer { Id = "sim-" + zone, Dungeon = zone, Type = "explore", Length = length, Difficulty = 1, MapSeed = seed, GoalId = "explore_all_rooms" }; var bag = new Inventory(); bag.Add("provision", 8); bag.Add("torch", 6); bag.Add("shovel", 2); e.Add(Currency.Gold, 9000);
            var why = D.Embark(q, Four(Party), bag); if (why != null) throw new Exception("embark: " + why); Stage.Until(() => D.Phase != Phase.Embarking, 25, "the road"); Console.WriteLine($"phase {D.Phase} {D.RecoveryMessage}");
        }
        public static void Go(string[] a)
        {
            Ready(); string what = a.Length > 0 ? a[0] : "menu"; switch (what)
            {
                case "play": Play.Go(a.Skip(1)); break;
                case "menu": Stage.Step(20); Stage.Shot("menu"); break;
                case "hamlet": Home(); Stage.Step(150); { var ic = Art.HeroIcon("highwayman"); Console.WriteLine($"icon {ic?.name} tex {ic?.texture?.name} frames {SpriteArt.Frames.Count} retry {SpriteArt.Retry.Count} get {ActorResources.Get("highwayman")?.name} retries {string.Join(",", Art.PortraitRetry.Keys)}"); } Stage.Film(1); Stage.Shot("hamlet"); break;
                case "hall": Home(false); Out(a[1]); for (int i = 0; i < 6; i++) { Stage.Step(20); Stage.Film(1); Stage.Shot($"hall-{a[1]}-{i}"); } break;
                case "size": Home(false); Out(a.Length > 1 ? a[1] : "dd2_city"); Stage.Until(() => HeroStage.Instance?._heroes.Count > 0 && !HeroStage.Instance._heroes.Any(h => h.actor.IsLoading), 8, "models"); Stage.Step(5); foreach (var (id, slot, actor) in HeroStage.Instance._heroes) { Console.WriteLine($"== {actor.name} slot scale {slot.lossyScale} at {slot.position}"); foreach (var r in actor.GetComponentsInChildren<SkinnedMeshRenderer>()) { var q = Reg.Of<SRend>(r); var baked = Reg.Of<SMesh>(q.Bake()).bounds; Console.WriteLine($"   {r.name} root {r.rootBone?.name} rot {r.rootBone?.rotation.eulerAngles} pos {r.rootBone?.position} local {r.localBounds} world {r.bounds} | skin {baked}"); } } break;
                case "face": { Estate(); foreach (var c in new[] { "highwayman", "man_at_arms", "plague_doctor" }) { Stage.Until(() => ActorResources.Get(c) != null, 4, c); var r = ActorResources.Get(c); Console.WriteLine($"{c}: {r?.name} colour {r?.m_ColorPortrait?.name} bar {r?.m_CombatBarPortrait?.name} tex {r?.m_ColorPortrait?.texture?.name} {r?.m_ColorPortrait?.texture?.width} skill {r?.m_SkillIconBG?.name} story {r?.m_StoryPortraitReferenceSprite?.RuntimeKey}"); var sp = r.m_ColorPortrait; Console.WriteLine($"rect {sp.rect} packed {sp.packed} {sp.packingMode} {sp.packingRotation} verts {sp.vertices.Length} tris {sp.triangles.Length} uv0 {sp.uv[0]} region {sp.textureRect}"); var f = DarkestDungeon3.Runtime.SpriteArt.Bake(sp); Console.WriteLine($"baked {f.Size} {f.Image.width}x{f.Image.height}"); Stage.Shot("face-" + c, Reg.Need<STex>(f.Image)); } break; }
                default: Console.WriteLine("no scene " + what); break;
            }
        }
    }
}
