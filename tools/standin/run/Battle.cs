using System; using DarkestDungeon3.Core.Dungeon; using DarkestDungeon3.Core.Expedition; using System.Collections.Generic; using System.Linq; using Assets.Code.Actor; using Assets.Code.Combat; using Assets.Code.Game; using Assets.Code.Utils; using DarkestDungeon3; using DarkestDungeon3.Dd2; using DarkestDungeon3.Runtime; using Sim; using UnityEngine; using UnityEngine.Rendering.Universal;
namespace Run
{
    /// <summary>A pretended DD2 fight with the party's own heroes, as DD2's combat scene shows them: the heroes' side turned 90 degrees before a camera at (0, .74, -8.3), field of view 38.</summary>
    public static class Battle
    {
        static GameObject scene, menu; static readonly float[] Ranks = { -.635f, -1.65f, -2.71f, -3.77f }; public static float Load = .6f; static float entersAt = -1, runsAt = -1; static bool hooked; static (Vector3 p, float f, int m, float d) eye;
        static Driver D => Driver.Instance;
        public static void Begin(bool tell = false)
        {
            if (!hooked) { hooked = true; var before = Loop.Before; Loop.Before = () => { before?.Invoke(); Tick(); }; }
            Dd2Combat.InFight = true; Dd2Combat.InPlace = true; Dd2Combat.Retreated = false; Dd2Combat.CarriedOff = null; Dd2Combat._requestedAt = Time.unscaledTime; Dd2Combat._returnStart = -1f; Dd2Combat._returnPending = false; Dd2Combat._clock = 0f; Dd2Combat._readyClock = -1f; Dd2Combat._returnClock = -1f; Dd2Combat._clockFrame = Time.frameCount; Dd2Combat._revealedAt = -1f; Dd2Combat._revealStart = -1f; Dd2Combat._nativePresentation = true;
            Dd1Backdrop.Reset(true, true); Ring.Running = false; Ring.To = To; entersAt = Time.unscaledTime + Load; runsAt = entersAt + .45f; if (tell) D.Announce("Enemies ahead!"); D.Phase = Phase.Fighting;
        }
        static void To(GameModeType mode) { if (mode != GameModeType.DRIVING) return; Leave(); Dd2Combat.OnFightOver(false); }
        /// <summary>DD2's combat scene is there: its arena, its camera and the party.</summary>
        static void Enter()
        {
            Host.Fighting = true; SingletonMonoBehaviour<ArenaBhv>.s_instance = Pipe.Bare<ArenaBhv>("Arena"); SingletonMonoBehaviour<CombatBhv>.s_instance = Pipe.Bare<CombatBhv>("Combat");
            scene = new GameObject("Arena"); var wall = new GameObject("wall"); wall.AddComponent<MeshFilter>().sharedMesh = Dd1Backdrop.SharedQuad; wall.AddComponent<MeshRenderer>(); wall.layer = 7; wall.transform.SetParent(scene.transform, false); wall.transform.localPosition = new Vector3(0, 0, 6); wall.transform.localScale = Vector3.one * 30;
            menu = GameObject.Find("Main Camera"); var cam = menu.GetComponent<Camera>(); eye = (menu.transform.position, cam.fieldOfView, cam.cullingMask, cam.depth); menu.transform.position = new Vector3(0, .74f, -8.3f); menu.transform.rotation = Quaternion.identity; cam.fieldOfView = 38f; cam.nearClipPlane = .3f; cam.farClipPlane = 200f; cam.cullingMask = 1 << 7 | 1 << 10 | 1; cam.allowHDR = true;
            var team = new GameObject("Team 0").transform; team.SetParent(scene.transform, false); team.localRotation = Quaternion.Euler(0, 90, 0); int n = 0;
            if (Practice.On) { var foes = new GameObject("Team 1").transform; foes.SetParent(scene.transform, false); foes.localRotation = Quaternion.Euler(0, 90, 0); foes.localScale = new Vector3(1, 1, -1); Practice.Enter(team, foes); }
            else {
            foreach (var g in D.Party.Guids.Where(g => g != 0)) { var a = Figures.Make(g, team, 10, null); a.transform.localPosition = new Vector3(0, 0, Ranks[Math.Min(n++, 3)]); a.gameObject.AddComponent<CombatActorBhv>().m_ActorGuid = g; shown.Add(a); }
            Oppose(); }
            scene.AddComponent<Director>().film = cam; Director.Goal = null; CloseUp.Set(scene, cam);
            Dd2Combat._revealedAt = Time.unscaledTime; Plugin.Log.LogInfo("[sim] DD2 entered its fight");
        }
        /// <summary>Who stands against them (foes=…), front rank first: DD1's monsters on the bodies the mod gives them, or DD2's own by their ids.</summary>
        public static readonly List<string> Foes = new();
        static readonly List<(ActorBhv Figure, Dd1FoeLooks.Look Look)> looks = new();
        /// <summary>How many ranks one of DD2's own takes.</summary>
        static int SizeInDd2(string id) => System.IO.Directory.GetFiles(UnityEngine.Application.streamingAssetsPath + "/Excel", "*.csv", System.IO.SearchOption.AllDirectories)
            .SelectMany(DarkestDungeon3.Core.Dd2Data.Dd2Tables.BlockLines).Where(b => b.Item1 == id && b.Item2 == "ActorDataClass").SelectMany(b => b.Item4)
            .Where(l => l[0] == "m_Size").Select(l => int.Parse(l[1])).DefaultIfEmpty(1).First();
        static void Oppose()
        {
            // DD2 turns this side like the heroes' and mirrors it.
            var team = new GameObject("Team 1").transform; team.SetParent(scene.transform, false); team.localRotation = Quaternion.Euler(0, 90, 0); team.localScale = new Vector3(1, 1, -1); int rank = 0; uint guid = 900;
            foreach (string id in Foes)
            {
                string family = Dd1Bestiary.Split(id).Family; var body = Session.Current.FoeBodies.Of(family);
                int size = SizeOf(id);
                var a = Figures.Foe(body?.Of ?? id, ++guid, team, 10); if (a == null) { System.Console.WriteLine("no such foe: " + id); continue; }
                a.transform.localPosition = new Vector3(0, 0, (Ranks[Math.Min(rank, 3)] + Ranks[Math.Min(rank + size - 1, 3)]) / 2); rank += size; Sizes[a] = size; a.gameObject.AddComponent<CombatActorBhv>().m_ActorGuid = guid; shown.Add(a); against.Add(a); bodies[a] = body?.Of ?? id; Troupe.Foe(guid, body != null ? Dd1FoeClasses.ClassOf(id) : id);
                if (body is { AsItIs: false } && Dd1FoeClasses.Of(Dd1FoeClasses.ClassOf(id)) is { } made) looks.Add((a, new Dd1FoeLooks.Look(a, made)));
            }
        }
        static readonly List<ActorBhv> against = new(); static readonly Dictionary<ActorBhv, int> Sizes = new(); static readonly Dictionary<ActorBhv, string> bodies = new();
        public static bool Foe(ActorBhv a) => against.Contains(a);
        public static string BodyOf(ActorBhv a) => bodies.TryGetValue(a, out var its) ? its : null;
        public static int SizeOf(ActorBhv a) => Sizes.TryGetValue(a, out int its) ? its : 1;
        static int SizeOf(string id)
        {
            string info = Session.Current.Dd1.PathOf("monsters", Dd1Bestiary.Split(id).Family, id, id + ".info.darkest");
            return System.IO.File.Exists(info) ? DarkestDungeon3.Core.Dd1.DarkestFile.Load(info).First(r => r.Type == "display").Int("size", 0, 1) : SizeInDd2(id);
        }
        static CombatActorBhv Fighter(ActorBhv a) => a.GetComponent<CombatActorBhv>();
        /// <summary>foedo=index,DD1's skill[,hero]: DD2 tells of a foe's skill and whom it struck.</summary>
        static int One(int foe) => Math.Min(foe, against.Count - 1);   // where fewer stand than an order says: the last of them
        public static void Does(int foe, string skill, int hero)
        {
            var self = Fighter(against[One(foe)]); var known = Dd1FoeClasses.Of(self.ActorInstance.ActorDataId); if (known == null || known.Skills.Count == 0) { System.Console.WriteLine("nobody there who does anything"); return; } var id = (int.TryParse(skill, out int nth) ? known.Skills[nth % known.Skills.Count] : known.Skills.First(s => s.Dd1.Id == skill)).Ways[0].Id;
            if (CloseUp.On) CloseUp.Take(hero >= 0 ? "basic" : "buff", against[One(foe)], hero >= 0 ? new[] { shown[hero] } : new ActorBhv[0]);
            Assets.Code.Combat.Events.EventCombatSkillPresentation.Trigger(new Assets.Code.Combat.Presentation.SkillPresentationData(self, 0, id, null, default));
            if (hero >= 0) Assets.Code.Combat.Events.EventCombatPresentationSkillTarget.Trigger(self.GetActorGuid(), Fighter(shown[hero]), default);
        }
        /// <summary>foewinds=index,DD1's skill: it has chosen this one and winds up; foelets=index: DD2's camera leaves it.</summary>
        public static void Winds(int foe, string skill)
        {
            var self = Fighter(against[foe]); var id = Dd1FoeClasses.Of(self.ActorInstance.ActorDataId).Skills.First(s => s.Dd1.Id == skill).Ways[0].Id;
            Assets.Code.Actor.Events.EventSkillSelectionChanged.Trigger(true, self.GetActorGuid(), id, false, false);
        }
        public static void Lets(int foe) => DrawnFoes.LetsGo(Fighter(against[foe]));
        /// <summary>aim=hero,…: the ranks something will come down on; aim=none: it has.</summary>
        public static void Aim(int[] heroes) { DarkestDungeon3.Ui.AimSign.Forget(); foreach (int h in heroes) DarkestDungeon3.Ui.AimSign.Over(Fighter(shown[h])); }
        public static readonly List<string> Also = new(), Front = new();
        /// <summary>lives=foe,left,all: how many lives he has left whom no blow can hurt; lives=none.</summary>
        public static void Lives(int foe, int left, int all) => Sim.Flags.Lives = foe < 0 ? null : (Fighter(against[foe]).GetActorGuid(), left, all);
        /// <summary>asks: the heart wants one of the party, and the player is asked who.</summary>
        public static void Asks() => DarkestDungeon3.Ui.Offering.Ask(shown.Where(s => against.IndexOf(s) < 0).Select(s => Fighter(s).GetActorGuid()).ToList(), named => System.Console.WriteLine($"the heart takes {named}"));
        /// <summary>foeis=index,monster: DD2 has made it another one (a pot with somebody in it, a pot knocked over).</summary>
        public static void Is(int foe, string monster) { var it = Troupe.Get(Fighter(against[foe]).GetActorGuid()); it.cls = Dd1FoeClasses.ClassOf(monster); System.Console.WriteLine($"{it.cls} stands there now");
            // as in DD2 he takes the ranks his new size asks for
            int size = Sizes[against[foe]] = SizeOf(monster), before = against.Take(foe).Sum(f => Sizes[f]); against[foe].transform.localPosition = new Vector3(0, 0, (Ranks[Math.Min(before, 3)] + Ranks[Math.Min(before + size - 1, 3)]) / 2); }
        /// <summary>captive=hero,foe,life: who sits in it and how much of him is left; captive=none: he is back.</summary>
        public static void Captive(int hero, int foe, float life)
        {
            for (int i = 0; i < shown.Count; i++) if (against.IndexOf(shown[i]) < 0) shown[i].gameObject.SetActive(i != hero);
            if (hero < 0) { Sim.Flags.Captive = null; return; }
            var it = Dd2Api.Actor(Fighter(shown[hero]).GetActorGuid()); var pot = Fighter(against[foe]).ActorInstance; Sim.Flags.Captive = () => (it, life, true, pot);
        }
        /// <summary>holds=foe,hero: its anchor lies on him; holds=none,hero: he is free.</summary>
        public static void Holds(int foe, int hero)
        {
            uint his = Fighter(shown[hero]).GetActorGuid();
            if (foe < 0) DrawnFoes.LetsGo(his); else DrawnFoes.Holds(Fighter(against[foe]).GetActorGuid(), his);
        }
        /// <summary>foelies=index: DD2 has made a corpse of it: its class is another now.</summary>
        public static void Lies(int foe)
        {
            var it = Troupe.Get(Fighter(against[foe]).GetActorGuid()); string old = it.cls; it.cls = Dd1FoeClasses.Of(old).CorpseId;
            System.Console.WriteLine($"{old} is {it.cls} now");
        }
        /// <summary>foehurt=index: a hero strikes it. foedies=index: it falls.</summary>
        public static void Hurt(int foe) => Assets.Code.Combat.Events.EventCombatPresentationSkillTarget.Trigger(Fighter(shown[0]).GetActorGuid(), Fighter(against[One(foe)]), default);
        public static void Falls(int foe) { if (CloseUp.On) { CloseUp.Take("death", against[One(foe)]); CloseUp.Dies(against[One(foe)]); } Falls(Fighter(against[One(foe)])); }
        /// <summary>DD2 takes the dead off the field, or makes a corpse of them.</summary>
        public static void Gone(ActorBhv a)
        {
            var f = Fighter(a); if (Dd1FoeClasses.Of(f.ActorInstance.ActorDataId)?.CorpseId != null) { Lies(against.IndexOf(a)); return; }
            System.Console.WriteLine($"{f.ActorInstance.ActorDataId} is off the field"); UnityEngine.Object.Destroy(a.gameObject);
        }
        public static void Falls(CombatActorBhv f) => Assets.Code.Combat.Events.EventCombatActorDeath.Trigger(f, default, f.ActorInstance.ActorDataId);
        static readonly List<ActorBhv> shown = new(); static readonly HashSet<ActorBhv> awake = new();
        static void Leave() { Host.Fighting = false; Ring.Running = false; if (scene != null) UnityEngine.Object.Destroy(scene); scene = null; shown.Clear(); against.Clear(); awake.Clear(); looks.Clear(); bodies.Clear(); CloseUp.Forget(); var cam = menu.GetComponent<Camera>(); menu.transform.position = eye.p; cam.fieldOfView = eye.f; cam.cullingMask = eye.m; }
        static void Tick()
        {
            if (entersAt >= 0 && Time.unscaledTime >= entersAt) { entersAt = -1; Enter(); }
            foreach (var a in shown) if (a != null && a.IsInitialized && awake.Add(a)) a.Show();
            foreach (var (a, look) in looks) if (a != null) look.Keep(a);
            CloseUp.Tick();
            if (runsAt >= 0 && Time.unscaledTime >= runsAt && entersAt < 0) { runsAt = -1; Ring.Running = true; }
            if (scene != null && Dd2Combat.InFight) Talk.Holds(BattleState.AFTER_TURN);   // every step of DD2's has been shown: the heroes may speak
        }
        public static void End() { SingletonMonoBehaviour<CombatBhv>.s_instance = null; Dd2Combat.ReturnInPlace(); }
        /// <summary>The player quits in the middle of it.</summary>
        public static void Drop() { entersAt = runsAt = -1; if (scene != null) Leave(); }
        /// <summary>The whole party is dead: DD2 goes to its menu, not back to the road.</summary>
        public static void Lost() { Leave(); Dd2Combat.OnFightOver(true); }
    }
    /// <summary>DD2's own camera (Cinemachine, order 100): it glides to a pose, like its shots for a turn, a skill, a crisis. cam=x,y,z,turn,view[,seconds]</summary>
    [DefaultExecutionOrder(100)] public class Director : MonoBehaviour
    {
        public Camera film; public static float[] Goal; float[] now = { 0, .74f, -8.3f, 0, 38 };
        void LateUpdate()
        {
            var to = Goal ?? new[] { 0, .74f, -8.3f, 0, 38 }; float t = Mathf.Clamp01(Time.unscaledDeltaTime / (to.Length > 5 ? Math.Max(.01f, to[5]) : .3f) * 2f); for (int i = 0; i < 5; i++) now[i] += (to[i] - now[i]) * t;
            var eye = new Vector3(now[0], now[1], now[2]); var gaze = Quaternion.Euler(0, now[3], 0); float view = now[4]; CloseUp.Film(ref eye, ref gaze, ref view); film.transform.SetPositionAndRotation(eye, gaze); film.fieldOfView = view;
        }
    }
}
