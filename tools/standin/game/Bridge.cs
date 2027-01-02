using System; using System.Collections; using System.Collections.Generic; using System.IO; using System.Linq; using System.Runtime.CompilerServices; using Assets.Code.Actor; using Assets.Code.Game; using Assets.Code.Roster; using Assets.Code.Utils; using DarkestDungeon3; using DarkestDungeon3.Core.Campaign; using DarkestDungeon3.Core.Expedition; using DarkestDungeon3.Dd2; using UnityEngine; using UObj = UnityEngine.Object;
namespace Sim
{
    /// <summary>A hero of the pretended run: what the mod reads from the game's own actor.</summary>
    public class Hero { public uint guid; public string cls, name; public float hp, hpMax = 30, stress, stressMax = 20; public bool dead; public ActorInstance actor; public string mode; public List<string> skills = new(), quirks = new(), trinkets = new(); }
    public static class Troupe
    {
        public static readonly Dictionary<uint, Hero> All = new(); public static readonly List<uint> Party = new(); static readonly ConditionalWeakTable<ActorInstance, Hero> of = new(); static uint next = 100; public static float Torch = 100; public static bool Driving, Hosting; public static readonly Dictionary<string, int> Health = new() { ["highwayman"] = 32, ["man_at_arms"] = 44, ["plague_doctor"] = 28, ["vestal"] = 31, ["hellion"] = 38, ["leper"] = 48, ["grave_robber"] = 28, ["occultist"] = 27, ["jester"] = 28, ["runaway"] = 30, ["flagellant"] = 34, ["bounty_hunter"] = 38, ["crusader"] = 42, ["duelist"] = 30, ["abomination"] = 33, ["shieldbreaker"] = 32 };
        public static Hero Of(ActorInstance a) => a != null && of.TryGetValue(a, out var h) ? h : null; public static Hero Get(uint g) => All.TryGetValue(g, out var h) ? h : null;
        static readonly System.Reflection.FieldInfo Team = typeof(ActorInstance).GetField("m_Team", (System.Reflection.BindingFlags)60); static readonly object[] Sides = new object[2];
        // DD2's own word for who stands on which side: 0 is the party.
        static ActorInstance Actor(int side)
        {
            if (Sides[side] == null) { Sides[side] = RuntimeHelpers.GetUninitializedObject(Team.FieldType); Team.FieldType.GetField("m_TeamIndex", (System.Reflection.BindingFlags)60).SetValue(Sides[side], side); }
            var a = (ActorInstance)RuntimeHelpers.GetUninitializedObject(typeof(ActorInstance)); Team.SetValue(a, Sides[side]); return a;
        }
        public static Hero Make(string cls, string name) { var a = Actor(0); var h = new Hero { guid = next++, cls = cls, name = name, actor = a, hpMax = Health.TryGetValue(cls, out var n) ? n : 32 }; h.hp = h.hpMax; All[h.guid] = h; of.Add(a, h); return h; }
        /// <summary>One of those who stand against the party: what the mod asks of it is its class.</summary>
        public static Hero Foe(uint guid, string cls) { All.Remove(guid); var a = Actor(1); var h = new Hero { guid = guid, cls = cls, name = cls, actor = a }; h.hp = h.hpMax; All[guid] = h; of.Add(a, h); return h; }
    }
    /// <summary>A hero's model: the game's own art, shown once the mod asks for it.</summary>
    public class Figure { public uint guid; public string cls; public GameObject art; public readonly List<(string id, GameObject root, Animator anim, int idle)> modes = new(); public int mode; public bool shown; public float readyAt; public bool Loading => Time.unscaledTime < readyAt; public Animator Now => modes.Count == 0 ? null : modes[mode].anim; }
    public static class Figures
    {
        static readonly ConditionalWeakTable<ActorBhv, Figure> of = new(); public static Figure Of(ActorBhv a) => of.TryGetValue(a, out var f) ? f : null; public static float LoadSeconds = .35f;
        public static string Bundle(string cls) => cls is "crusader" or "sir_vilhelm" ? "dlc_dul_cru/dlc_dul_cru_hero_crusader_assets_all.bundle" : $"hero_{cls}_assets_basegame.bundle"; public static ActorBhv Make(uint guid, Transform parent, int layer, string pose)
        {
            var h = Troupe.Get(guid); if (h == null) return null; var go = new GameObject("actor_" + h.cls); go.transform.SetParent(parent, false); var a = go.AddComponent<ActorBhv>(); a.m_ActorGuid = guid; var f = new Figure { guid = guid, cls = h.cls, readyAt = Time.unscaledTime + LoadSeconds }; of.Add(a, f); string cls = h.cls; var path = cls is "crusader" or "sir_vilhelm" ? "Assets/DLC_dul_cru/Data/Characters/Heroes/crusader/crusader_art_prefab.prefab" : $"Assets/Data/Characters/Heroes/{cls}/{cls}_art_prefab.prefab"; var prefab = Store.Load(Bundle(cls), path, typeof(GameObject)) as GameObject; if (prefab == null) { var alt = Store.Names(Bundle(cls)).FirstOrDefault(n => n.EndsWith("_art_prefab.prefab")); if (alt != null) prefab = Store.Load(Bundle(cls), alt, typeof(GameObject)) as GameObject; } if (prefab == null) { Missing.Hit("no model for " + cls); return a; }
            Dress(a, f, prefab, layer); if (pose != null) { Show(f); f.Now?.Play(pose); } return a;
        }
        static void Dress(ActorBhv a, Figure f, GameObject prefab, int layer)
        {
            f.art = UObj.Instantiate(prefab, a.transform, false); f.art.name = f.cls; f.art.SetActive(false); PackedBones.Open(f.art); foreach (var t in f.art.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer; var modes = f.art.GetComponentInChildren<ActorModesBhv>(true); if (modes != null && modes.m_bindings != null) foreach (var m in modes.m_bindings) f.modes.Add((m.modeId, m.root, m.root.GetComponentInChildren<Animator>(true), 0)); else f.modes.Add(("", f.art, f.art.GetComponentInChildren<Animator>(true), 0));
            for (int i = 0; i < f.modes.Count; i++) { var m = f.modes[i]; if (m.anim == null) continue; var p = Player.Of(m.anim); f.modes[i] = (m.id, m.root, m.anim, p.g != null && p.now >= 0 ? (int)p.g.states[p.now].name : 0); } var own = f.art.GetComponent<MaterialPropertyBhv>(); a.m_MaterialPropertyBlocks = own != null ? new() { own } : f.art.GetComponentsInChildren<MaterialPropertyBhv>(true).Where(m => m.transform.parent.GetComponentInParent<MaterialPropertyBhv>(true) == null).ToList();
        }
        static Dictionary<string, (string Bundle, string Path)> arts;
        /// <summary>Where the art prefab of one of DD2's creatures is, in whichever faction's bundle.</summary>
        public static (string Bundle, string Path)? Art(string id)
        {
            if (arts == null)
            {
                arts = new(StringComparer.OrdinalIgnoreCase);
                foreach (var file in Directory.GetFiles(Store.Root + "/", "*.bundle", SearchOption.AllDirectories).Where(f => Path.GetFileName(f).Contains("faction_") || Path.GetFileName(f).StartsWith("boss_")))
                {
                    string bundle = Path.GetRelativePath(Store.Root + "/", file);
                    foreach (var n in Store.Names(bundle)) if (n.EndsWith("_art_prefab.prefab", StringComparison.OrdinalIgnoreCase)) arts[Path.GetFileName(n).Replace("_art_prefab.prefab", "")] = (bundle, n);
                }
                // Some creatures share a figure or are called otherwise than it: DD2's catalogue has them in the figure's folder.
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(UnityEngine.Application.streamingAssetsPath + "/aa/catalog.json"), "Enemies/([^/\"]+)/data/([^/\"]+)\\.asset"))
                    if (!arts.ContainsKey(m.Groups[2].Value) && arts.TryGetValue(m.Groups[1].Value, out var figure)) arts[m.Groups[2].Value] = figure;
            }
            return arts.TryGetValue(id, out var x) || arts.TryGetValue(id.Replace("cave_", ""), out x) ? x : null;   // the caves' swine are named without their caves
        }
        /// <summary>One of DD2's creatures as a figure of its own, for a pretended fight.</summary>
        public static ActorBhv Foe(string id, uint guid, Transform parent, int layer)
        {
            if (Art(id) is not { } at || Store.Load(at.Bundle, at.Path, typeof(GameObject)) is not GameObject prefab) { Missing.Hit("no model for " + id); return null; }
            var go = new GameObject("actor_" + id); go.transform.SetParent(parent, false); var a = go.AddComponent<ActorBhv>(); a.m_ActorGuid = guid;
            var f = new Figure { guid = guid, cls = id, readyAt = Time.unscaledTime }; of.Add(a, f); Dress(a, f, prefab, layer); a.m_CharacterRoot = f.art.transform; return a;
        }
        public static void Show(Figure f) { if (f.art == null) return; f.shown = true; f.art.SetActive(true); for (int i = 0; i < f.modes.Count; i++) if (f.modes.Count > 1) f.modes[i].root.SetActive(i == f.mode); if (f.Now != null) Player.Of(f.Now).Play(f.modes[f.mode].idle, 0); }
        public static void Animate(float dt) { foreach (var a in Reg.Snapshot().OfType<SAnim>()) if (a.enabled && a.go.Live && a.controller != null && (a.cull == AnimatorCullingMode.AlwaysAnimate || Seen(a))) Player.Of(a).Tick(a.mode == AnimatorUpdateMode.UnscaledTime ? Clock.UnscaledDelta : dt); } static bool Seen(SAnim a) => true;
    }
    /// <summary>The pretended run: the road opens after a short wait, like the game's own loading.</summary>
    public static class Host { public static float Wait = 1f; public static Action Ready, Failed; public static float At = -1; public static GameModeMgr Modes = (GameModeMgr)RuntimeHelpers.GetUninitializedObject(typeof(GameModeMgr)); public static bool Fighting; }
}
namespace N
{
    using Sim;
    public static class DarkestDungeon3_Dd2_Dd2Api
    {
        public static GameTypeMgr get_GameType() => null; public static GameModeMgr get_Modes() => Host.Modes; public static RosterManager get_Roster() => null; public static ActorInstance Actor(uint g) => Troupe.Get(g)?.actor; public static IReadOnlyList<uint> get_Party() => Troupe.Party; public static bool IsDead(uint g) => Troupe.Get(g) is not { dead: false }; public static float get_Torch() => Troupe.Torch; public static void set_Torch(float v) => Troupe.Torch = Mathf.Clamp(v, 0, 100);
    }
    public static class DarkestDungeon3_Dd2_Dd2Run
    {
        public static bool get_Hosting() => Troupe.Hosting; public static bool Start(Action ready, Action failed, string boss) { Plugin.Log.LogInfo("[sim] the road is loading"); Troupe.Hosting = true; Host.Ready = ready; Host.Failed = failed; Host.At = Time.unscaledTime + Host.Wait; return true; } public static void Update() { if (Host.Ready == null || Time.unscaledTime < Host.At) return; var r = Host.Ready; Host.Ready = null; Troupe.Driving = true; r(); } public static void Abandoned() { Troupe.Hosting = Troupe.Driving = false; Host.Ready = null; } public static void End() { Troupe.Hosting = Troupe.Driving = false; Host.Ready = null; Troupe.Party.Clear(); }
    }
    public static class Assets_Code_Game_GameModeMgr { public static GameModeType get_CurrentMode() => Host.Fighting ? GameModeType.COMBAT : Troupe.Driving ? GameModeType.DRIVING : GameModeType.MAIN_MENU; public static bool IsChangingState(GameModeMgr m) => false; public static void SetMode(GameModeMgr m, GameModeType mode, bool isLoad, Assets.Code.UI.Transitions.SceneTransition t, bool? throbber, bool unload, bool over) { Plugin.Log.LogInfo("[sim] DD2 changes to " + mode.GetName()); Ring.To?.Invoke(mode); } }
    public static class DarkestDungeon3_Dd2_Dd2Heroes
    {
        public static Dictionary<string, uint> BuildParty(IReadOnlyList<HeroRecord> heroes, IReadOnlyDictionary<string, ExpeditionHeroState> states)
        {
            var map = new Dictionary<string, uint>(); Troupe.Party.Clear(); foreach (var h in heroes) { ExpeditionHeroState c = null; states?.TryGetValue(h.Id, out c); if (c?.Outcome?.Died == true) continue; var a = Troupe.Make(h.ClassId, h.Name); a.stress = h.Stress; a.quirks.AddRange(h.Quirks); a.skills.AddRange(DarkestDungeon3.Dd2.HeroSkills.Loadout(h)); a.trinkets.AddRange(h.WornTrinkets); if (c != null) { a.hpMax = c.HpMax > 0 ? c.HpMax : a.hpMax; a.hp = c.Hp; a.stress = c.Stress; } try { Dd1Stress.Bind(a.actor, h, c?.Resolve ?? h.Resolve); } catch (Exception e) { Missing.Hit("resolve state: " + e.Message); } Troupe.Party.Add(a.guid); map[h.Id] = a.guid; Plugin.Log.LogInfo($"[party] {h.Name} ({h.ClassId}) → actor {a.guid}, hp {a.hp}/{a.hpMax}, stress {a.stress}/{a.stressMax}"); } return map;
        }
        public static void Dress(HeroRecord h, ActorInstance a) { var t = Troupe.Of(a); t.trinkets.Clear(); t.trinkets.AddRange(h.WornTrinkets); Plugin.Log.LogInfo($"[party] {h.Name} wears {string.Join(" and ", h.WornTrinkets.DefaultIfEmpty("no trinket"))}"); }
        static HeroOutcome End(HeroRecord h, Hero a) => new() { HeroId = h.Id, Died = a == null || a.dead, CauseOfDeath = a is { dead: false } ? null : "fell in the dungeon", Stress = a?.stress ?? h.Stress, Quirks = a?.quirks.ToList(), Trinkets = a?.trinkets.ToList(), Resolve = a == null ? null : Dd1Stress.Capture(a.actor) };
        public static HeroOutcome ReadBack(HeroRecord h, uint g) => End(h, Troupe.Get(g)); public static bool TryCapture(HeroRecord h, uint g, ExpeditionHeroState before, out ExpeditionHeroState s) { var a = Troupe.Get(g); s = null; if (a == null) return false; s = new ExpeditionHeroState { Hp = a.dead ? 0 : a.hp, HpMax = a.hpMax, Stress = a.stress, Resolve = Dd1Stress.Capture(a.actor), Outcome = End(h, a) }; return true; }
    }
    public static class Assets_Code_Actor_ActorInstance
    {
        // the library of states (death's door and so on) is not loaded here: a hero only has health and stress
        public static void ApplyHealthHeal(ActorInstance a, float heal, bool crit, Assets.Code.Source.SourceType s, bool shown) { var h = H(a); h.hp = Math.Min(h.hpMax, h.hp + heal); }
        public static void ApplyHealthDamage(ActorInstance a, float damage, bool crit, bool riposte, ActorInstance by, Assets.Code.Actor.DeathType d, Assets.Code.Source.SourceType s, string id, bool shown) { var h = H(a); if (h.hp <= 0 && damage > 0) h.dead = true; h.hp = Math.Max(0, h.hp - damage); }
        // What the mod puts around these two in the real game: what a hero's affliction and the quest's level make of a strain, and the test of their resolve.
        public static void ApplyStressDamage(ActorInstance a, float damage, bool resist, Assets.Code.Source.SourceType s, string id, uint by) { var h = H(a); if (Dd1Stress.Owns(a)) damage = (float)Math.Round(damage * DarkestDungeon3_Dd2_Dd1Stress.StressModifier(a) * 10, MidpointRounding.AwayFromZero) / 10; h.stress = Math.Min(h.stressMax, h.stress + damage); Felt(a); }
        public static void ApplyStressHeal(ActorInstance a, float heal, Assets.Code.Source.SourceType s) { var h = H(a); h.stress = Math.Max(0, h.stress - heal); Felt(a); }
        static void Felt(ActorInstance a) { try { Dd1Stress.Changed(a); } catch (Exception e) { Missing.Hit("the test of a hero's resolve: " + e.GetType().Name + " " + e.Message); } }
        public static void Kill(ActorInstance a, Assets.Code.Actor.DeathType d, Assets.Code.Source.SourceType s, string id, float at, uint by) { var h = H(a); h.hp = 0; h.dead = true; }
        static Hero H(ActorInstance a) => Troupe.Of(a) ?? throw new Exception("an actor of the game itself"); public static uint get_ActorGuid(ActorInstance a) => H(a).guid; public static float get_HpRaw(ActorInstance a) => H(a).hp; public static float get_HpRounded(ActorInstance a) => Mathf.CeilToInt(H(a).hp); public static float get_CurrentHpMax(ActorInstance a) => H(a).hpMax; public static float get_Stress(ActorInstance a) => H(a).stress; public static float get_StressMax(ActorInstance a) => H(a).stressMax; public static bool get_IsLiving(ActorInstance a) => !H(a).dead; public static string get_ActorDataId(ActorInstance a) => H(a).cls; public static string get_ActorName(ActorInstance a) => H(a).name; static readonly Dictionary<string, Assets.Code.Skill.SkillInstance> skillOf = new(); public static Assets.Code.Skill.SkillInstance GetCombatSkillInstance(ActorInstance a, string id) => skillOf.TryGetValue(id, out var s) ? s : skillOf[id] = (Assets.Code.Skill.SkillInstance)RuntimeHelpers.GetUninitializedObject(typeof(Assets.Code.Skill.SkillInstance)); public static string GetCombatBaseSkillId(ActorInstance a, Assets.Code.Skill.SkillInstance s) => skillOf.First(x => ReferenceEquals(x.Value, s)).Key; public static IReadOnlyList<string> GetEquippedCombatSkillIds(ActorInstance a) => H(a).skills; public static IReadOnlyList<string> GetEquippedCombatSkillIds(ActorInstance a, Predicate<Assets.Code.Skill.SkillInstance> ok, bool a1, bool a2, bool a3, bool a4, bool a5, bool a6) => H(a).skills;
        static float Stat(ActorInstance a, Assets.Code.Actor.ActorStatType t, string sub) => t == Assets.Code.Actor.ActorStatType.CRIT_CHANCE ? .05f : t == Assets.Code.Actor.ActorStatType.SPEED ? 3 : t == Assets.Code.Actor.ActorStatType.RESISTANCE ? sub == "death" ? .75f : .2f : t == Assets.Code.Actor.ActorStatType.HEALTH_DAMAGE_DEALT_PERCENT || t == Assets.Code.Actor.ActorStatType.HEALTH_DAMAGE_RECEIVED_PERCENT ? 1 : 0; public static float GetClampedStatValue(ActorInstance a, Assets.Code.Actor.ActorStatType t) => Stat(a, t, null); public static float GetClampedStatValue(ActorInstance a, Assets.Code.Actor.ActorStatType t, string sub) => Stat(a, t, sub); public static float GetUnclampedStatValue(ActorInstance a, Assets.Code.Actor.ActorStatType t, string sub) => Stat(a, t, sub); public static bool GetIsStatusActive(ActorInstance a, Assets.Code.Actor.ActorStatusType t) => false;
    }
    /// <summary>A hero of the walking stand-in has neither buffs nor tokens: what an affliction does to their numbers is left out. Their stress, its test and the moment that follows are the mod's.</summary>
    public static class DarkestDungeon3_Dd2_Dd1Stress
    {
        public static void Raw(ActorInstance a, float units) { if (Troupe.Of(a) is { } h) h.stress = Mathf.Clamp(units, 0, h.stressMax); }
        public static void RestoreEffects(ActorInstance a) { }
        public static float StressModifier(ActorInstance a)
        {
            var session = DarkestDungeon3.Runtime.Session.Current; var x = DarkestDungeon3.Runtime.Driver.Instance?.Expedition; var h = Troupe.Of(a);
            var hero = h == null ? null : session?.Save.Estate.Roster.FirstOrDefault(r => x?.Party.Contains(r.Id) == true && Dd2Api.Actor(DarkestDungeon3.Runtime.Driver.Instance.Party?.Guid(r.Id) ?? 0) == a);
            float burden = hero == null || x?.Quest == null ? 0 : session.ResolveRules.Burden(session.Campaign.LevelOf(hero), x.Quest.Difficulty);
            return Math.Max(0, 1 + Dd1Stress.TraitBuffs(a).Where(b => b.Stat == "stress_dmg_received_percent").Sum(b => b.Amount)) * (1 + burden);
        }
    }
    public static class DarkestDungeon3_Dd2_Dd2Party
    {
        public static float Resistance(Dd2Party p, string hero, string kind) => kind == "death" ? .75f : .3f;
        public static string AddDd1Quirk(Dd2Party p, string hero, string id) { var h = Troupe.Get(p.Guid(hero)); var all = Dd2Catalog.Tables.Quirks.Keys.Where(k => !h.quirks.Contains(k)).ToList(); if (h == null || all.Count == 0) return null; int at = 0; foreach (char c in id) at = at * 31 + c & 0xffffff; var q = all[at % all.Count]; h.quirks.Add(q); return q; }
        public static string PurgeNegative(Dd2Party p, string hero) => Lose(p, hero); public static string CureDisease(Dd2Party p, string hero) => Lose(p, hero);
        static string Lose(Dd2Party p, string hero) { var h = Troupe.Get(p.Guid(hero)); if (h == null || h.quirks.Count == 0) return null; var q = h.quirks[h.quirks.Count - 1]; h.quirks.RemoveAt(h.quirks.Count - 1); return q; }
    }
    public static class DarkestDungeon3_Dd2_Dd1FoeFights { public static (ActorInstance Hero, float Life, bool LetsGo, ActorInstance Pot)? get_Captive() => Sim.Flags.Captive?.Invoke(); public static (uint Guid, int Left, int All)? get_Lives() => Sim.Flags.Lives; }
    public static class DarkestDungeon3_Dd2_SoulsHeroClasses { public static bool get_Available() => Sim.Flags.Vilhelm; }
    public static class DarkestDungeon3_Dd2_HeroSkills { public static (float Low, float High) DamageRange(ActorInstance a) => (4, 8); public static void Equip(DarkestDungeon3.Core.Campaign.HeroRecord hero, ActorInstance a) { var h = Troupe.Of(a); if (h == null) return; h.skills.Clear(); h.skills.AddRange(DarkestDungeon3.Dd2.HeroSkills.Loadout(hero)); } }
    public static class Assets_Code_Actor_ActorCreateGameObjectBhv { public static ActorBhv CreateActorGameObject(ActorCreateGameObjectBhv c, uint guid, Transform parent, int layer, string pose, bool sub) => Figures.Make(guid, parent, layer, pose); public static void Initialize(ActorCreateGameObjectBhv c) { } }
    public static class Assets_Code_Actor_ActorBhv
    {
        static Figure F(ActorBhv a) => Figures.Of(a); public static IReadOnlyList<MaterialPropertyBhv> get_MaterialPropertyBlocks(ActorBhv a) => a.m_MaterialPropertyBlocks; public static void Awake(ActorBhv a) { } public static void OnEnable(ActorBhv a) { } public static void OnDisable(ActorBhv a) { } public static void OnDestroy(ActorBhv a) { } public static void Update(ActorBhv a) { } public static uint GetActorGuid(ActorBhv a) => a.m_ActorGuid; public static bool get_IsLoading(ActorBhv a) => F(a) is not { Loading: false }; public static bool get_IsInitialized(ActorBhv a) => F(a) is { Loading: false }; public static bool get_IsTimelinePlaying(ActorBhv a) => false; public static void Show(ActorBhv a) => Figures.Show(F(a)); public static int GetNumModes(ActorBhv a) => F(a).modes.Count; public static string GetIdForMode(ActorBhv a, int i) => F(a).modes[i].id; public static bool SetMode(ActorBhv a, string id) { var f = F(a); int i = f.modes.FindIndex(m => m.id == id); if (i < 0) return false; f.mode = i; a.m_ActorArtModeIndex = i; Figures.Show(f); return true; }
        public static bool HasAnimatorState(ActorBhv a, string s) => F(a).Now is { } n && n.HasState(0, Animator.StringToHash(s)); public static bool HasAnimatorState(ActorBhv a, int s) => F(a).Now is { } n && n.HasState(0, s); public static bool SetAnimatorState(ActorBhv a, string s, float t) => SetAnimatorState(a, Animator.StringToHash(s), t); public static bool SetAnimatorState(ActorBhv a, int s, float t) { var n = F(a).Now; if (n == null || !n.HasState(0, s)) return false; n.Play(s, -1, t); return true; } public static void SetIdleAnimatorState(ActorBhv a, float fade) { var f = F(a); if (f.Now == null) return; int s = f.modes[f.mode].idle; if (fade <= 0) f.Now.Play(s); else f.Now.CrossFadeInFixedTime(s, fade); } public static Animator GetCurrentAnimator(ActorBhv a, bool force) => F(a).Now; public static bool HasAnimator(ActorBhv a) => F(a).Now != null;
    }
}
namespace N { public static class DarkestDungeon3_Dd2_ExpeditionViewStage { static readonly float Draft = float.Parse(System.Environment.GetEnvironmentVariable("DRAFT") ?? "1", System.Globalization.CultureInfo.InvariantCulture); public static float get_Detail(DarkestDungeon3.Dd2.ExpeditionViewStage s) => s._painted ? Draft : 0f; } }

namespace Sim { public static class Flags { public static bool Vilhelm; public static (uint Guid, int Left, int All)? Lives; public static System.Func<(Assets.Code.Actor.ActorInstance Hero, float Life, bool LetsGo, Assets.Code.Actor.ActorInstance Pot)?> Captive; } }
