using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Assets.Code.Actor;
using Assets.Code.Actor.Events;
using Assets.Code.Actor.ActorController;
using Assets.Code.Combat;
using Assets.Code.Combat.BattleConfiguration;
using Assets.Code.Combat.Events;
using Assets.Code.Events;
using Assets.Code.Game;
using Assets.Code.Library;
using Assets.Code.Resource;
using Assets.Code.Run;
using Assets.Code.Skill;
using Assets.Code.Utils;
using LoadingSequencer.Src;
using DarkestDungeon3.Core;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using HarmonyLib;
using Sim;
using UnityEngine;
using Core = DarkestDungeon3.Core.Expedition.ExpeditionCombatBalance;
using Dd2Battle = Assets.Code.Combat.Battle;
using Console = System.Console;

namespace Run
{
    /// <summary>
    /// Whole fights by DD2's own rules, without its pictures: its battle, its libraries of skills and effects, and the mod's
    /// patches on both. DD1's monsters take their turns as they do in the game; <see cref="Captain"/> plays the heroes.
    /// Needs the libraries bench.sh joins, in which the game's actors stay what they are.
    /// </summary>
    internal static class Bench
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        internal static void Go(string[] a)
        {
            var watch = Stopwatch.StartNew();
            Scenes.Home(false);
            Singleton<GameTypeMgr>.m_instance = new GameTypeMgr();
            Rules.Read(everything: true);
            Rules.GiveTexts();
            Rules.MakeRules();
            Say("rules", watch);
            Databases();
            Say("databases", watch);
            Managers();
            Patches();
            Say("patches", watch);
            // The mod knows that it is in a fight: what trinkets do to a hero's stress goes by that.
            if (DarkestDungeon3.Runtime.Driver.Instance is { } driver) typeof(DarkestDungeon3.Runtime.Driver).GetProperty("Phase").SetValue(driver, DarkestDungeon3.Runtime.Phase.Fighting);
            string what = a[0];
            if (what == "nothing") return;
            if (what == "teach") Teach(a.Skip(1).ToArray());
            else if (what == "traits") Traits(a.Length > 1 ? int.Parse(a[1]) : 2);
            else if (what == "levels") Levels(a.Skip(1).ToArray());
            else if (what == "kits") Kits(a.Skip(1).ToArray());
            else if (what == "comfort") Comforts(); else if (what == "dress") Dresses(); else if (what == "quirks") Crowd();
            else if (what == "mission") Missions(a[1], int.Parse(a[2]), int.Parse(a[3]), int.Parse(a[4]), a.Length > 5 ? int.Parse(a[5]) : 1, a.Length > 6 ? int.Parse(a[6]) : 0);
            else Fights(what, int.Parse(a[1]), a.Length > 2 ? int.Parse(a[2]) : 5, a.Length > 3 ? int.Parse(a[3]) : 1);
            Say("done", watch);
        }

        private static void Say(string what, Stopwatch watch) => Console.WriteLine($"bench: {what} at {watch.Elapsed.TotalSeconds:0.0} s");

        // ---- DD2 without its scenes ----

        /// <summary>The databases of actors, skills and what an actor can wear, filled by DD2's own code from its catalogue.</summary>
        private static void Databases()
        {
            N.Assets_Code_DLC_DLCManager.Labels = AllLabels();
            Singleton<AddressableReferencesManager>.m_instance ??= new AddressableReferencesManager();
            var host = new GameObject("databases").AddComponent<Runner>();
            var states = new List<(Type Type, OperationExecutionState State)>();
            foreach (var type in new[] { typeof(ResourceDatabaseActors), typeof(ResourceDatabaseSkills), typeof(ResourceDatabaseActorSkins), typeof(ResourceDatabaseActorWeaponKits), typeof(ResourceDatabaseActorPaths), typeof(ResourceDatabaseActorPalettes), typeof(Assets.Code.Token.ResourceDatabaseTokens) })
            {
                var database = Activator.CreateInstance(type, true);
                typeof(Singleton<>).MakeGenericType(type).GetField("m_instance", Any).SetValue(null, database);
                var state = new OperationExecutionState();
                states.Add((type, state));
                var fill = Method(type, "LoadAddressablesLocations");
                host.StartCoroutine((IEnumerator)fill.Invoke(database, new object[] { state }));
            }
            Stage.Until(() => states.All(s => Count(s.Type) > 0), 20, "DD2's databases");
            Console.WriteLine("bench: " + string.Join(", ", states.Select(s => $"{Count(s.Type)} {s.Type.Name.Replace("ResourceDatabase", "")}")));

            static int Count(Type type) => ((IDictionary)Field(type, "m_ResourceLocationDictionary").GetValue(typeof(Singleton<>).MakeGenericType(type).GetField("m_instance", Any).GetValue(null)))?.Count ?? 0;
        }

        private sealed class Runner : MonoBehaviour { }

        internal static List<string> AllLabels()
        {
            // The labels of the catalogue that name a part of the game, the base game and each add-on.
            var labels = new List<string>();
            foreach (var locator in Depot.Locators)
                foreach (var key in locator.Keys.OfType<string>())
                    if (key.Length < 24 && (key == "BaseGame" || key.StartsWith("DLC", StringComparison.OrdinalIgnoreCase)) && !labels.Contains(key)) labels.Add(key);
            return labels;
        }

        private static MethodInfo Method(Type type, string name)
        {
            for (var t = type; t != null; t = t.BaseType) if (t.GetMethod(name, Any | BindingFlags.DeclaredOnly) is { } found) return found;
            throw new MissingMethodException(type.Name, name);
        }

        private static FieldInfo Field(Type type, string name)
        {
            for (var t = type; t != null; t = t.BaseType) if (t.GetField(name, Any | BindingFlags.DeclaredOnly) is { } found) return found;
            throw new MissingFieldException(type.Name, name);
        }

        /// <summary>What DD2 has at hand during a run: its stress, its light, its list of actors.</summary>
        private static void Managers()
        {
            var actors = new GameObject("actors").AddComponent<LibraryActors>();
            SingletonMonoBehaviour<Library<uint, ActorInstance>>.s_instance = actors;
            actors.m_LibraryElements = new List<ActorInstance>();
            actors.m_LibraryDictionary = new Dictionary<uint, ActorInstance>();
            actors.m_IsInitializedStarted = actors.m_IsInitializedFinished = true;
            if (actors.m_NextActorGuid == 0) actors.m_NextActorGuid = 1;

            var profiles = Stands<Assets.Code.Profile.ProfileBhv>();
            Stands<Assets.Code.Serialization.SaveLoadMgr>();
            Stands<Assets.Code.Kingdom.KingdomBhv>();
            Stands<Assets.Code.Tutorial.TutorialMgr>();
            Stands<Assets.Code.Achievements.AchievementsMgr>();
            Stands<Assets.Code.Analytics.AnalyticsBhv>();
            Stands<Assets.Code.Presentation.GameSpeedMgr>();
            Stands<Assets.Code.Profile.PlayerCollectionMgr>();
            Stands<Assets.Code.Map.MapMgrBhv>();
            Stands<Assets.Code.Management.MonoBehaviourRunner>();
            Stands<Assets.Code.Bark.BarkSpawnerSingleton>().m_SpawnedBarks = new() { null };       // somebody is always talking: nobody else starts
            var profile = Profile();
            profiles.m_Profiles = new() { profile };
            profiles.m_ProfileGuidInfo = new() { m_CurrentGuid = profile.ProfileGuid };
            Singleton<GameModeMgr>.m_instance ??= new GameModeMgr();
            Singleton<GameModeMgr>.Instance.m_CurrentMode = GameModeType.COMBAT;
            var game = Singleton<GameTypeMgr>.Instance;
            game.AddEventListeners();
            var run = Stands<RunBhv>();
            run.CreateManagers();
            run.m_RunValues.m_RunDataManager = run.m_RunDataManager; run.m_RunValues.m_StageCoach = run.m_StageCoach;
            game.m_RunDataManager = run.m_RunDataManager; game.m_RunLogManager = run.m_RunLogManager; game.m_PlayerInventory = run.m_PlayerInventory;
            game.m_TorchManager = run.m_TorchManager; game.m_AffinityManager = run.m_AffinityManager; game.m_StressManager = run.m_StressManager;
            game.m_BarkManager = run.m_BarkManager; game.m_ActOutManager = run.m_ActOutManager; game.m_StageCoach = run.m_StageCoach;
            game.m_RosterManager = new Assets.Code.Roster.RosterManager();
            game.m_RosterManager.InitPreLoad();
            game.m_LootManager = run.m_LootManager; game.m_RunValues = run.m_RunValues; game.m_BiomeManager = run.m_BiomeManager; game.m_CombatManager = run.m_CombatManager;
        }

        /// <summary>One of DD2's lasting objects without its start: its lists are there and empty.</summary>
        private static T Stands<T>() where T : SingletonMonoBehaviour<T>
        {
            var one = Pipe.Bare<T>(typeof(T).Name);
            SingletonMonoBehaviour<T>.s_instance = one;
            foreach (var field in typeof(T).GetFields(Any).Where(f => !f.IsStatic && f.FieldType.IsGenericType && f.GetValue(one) == null))
            {
                var kind = field.FieldType.GetGenericTypeDefinition();
                if (kind == typeof(List<>) || kind == typeof(Dictionary<,>) || kind == typeof(HashSet<>)) field.SetValue(one, Activator.CreateInstance(field.FieldType));
            }
            return one;
        }

        /// <summary>A player who has just begun.</summary>
        private static Assets.Code.Profile.ProfileInstance Profile()
        {
            foreach (var make in typeof(Assets.Code.Profile.ProfileInstance).GetConstructors(Any).Where(c => !c.IsStatic))
            {
                var with = make.GetParameters().Select(p => p.ParameterType == typeof(uint) ? 1u : p.ParameterType == typeof(string) ? "bench" : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : (object)null).ToArray();
                try { return (Assets.Code.Profile.ProfileInstance)make.Invoke(with); }
                catch (Exception e) { Console.WriteLine($"bench: no player by ({string.Join(", ", make.GetParameters().Select(p => p.ParameterType.Name))}): {(e.InnerException ?? e).GetType().Name} {(e.InnerException ?? e).StackTrace?.Split('\n').FirstOrDefault()?.Trim()}"); }
            }
            throw new Exception("no player");
        }

        /// <summary>The mod puts its own patches on when it starts. Out of the way go DD2's pages, its saves and its loot.</summary>
        private static void Patches()
        {
            var harmony = new Harmony("bench");
            foreach (var (type, method) in PagesOnly)
                foreach (var one in type.GetMethods(Any | BindingFlags.DeclaredOnly).Where(m => m.Name == method && (m.ReturnType == typeof(void) || m.ReturnType == typeof(bool))))
                    harmony.Patch(one, prefix: new HarmonyMethod(typeof(Bench), nameof(Not)));
            harmony.Patch(typeof(SkillCalculation).GetMethod("FinalizeResults", Type.EmptyTypes), postfix: new HarmonyMethod(typeof(Bench), nameof(Settled)));
            harmony.Patch(AccessTools.Method(typeof(Assets.Code.Condition.ConditionCalculation), "GetConditionValue"), prefix: new HarmonyMethod(typeof(Bench), nameof(WhoseRoad)));
            Captain.TakesOver(harmony);
            if (Environment.GetEnvironmentVariable("PATCHES") != null)
                foreach (var one in Harmony.GetAllPatchedMethods())
                    Console.WriteLine($"bench: {one.DeclaringType?.Name}.{one.Name} <- " + string.Join(", ", Harmony.GetPatchInfo(one) is { } on ? on.Prefixes.Concat(on.Postfixes).Concat(on.Transpilers).Concat(on.Finalizers).Select(x => x.PatchMethod.DeclaringType?.Name + "." + x.PatchMethod.Name) : new string[0]));
        }

        /// <summary>What DD2 does in a fight only for its pages, its saves and its own loot.</summary>
        private static readonly (Type, string)[] PagesOnly = { (typeof(ActorInstance), "CheckForCharacterSheetNotifications"), (typeof(Assets.Code.Utils.Serialization.SaveUtils), "SaveCurrentGameMode"), (typeof(Assets.Code.Loot.LibraryLoot), "CollectLoot"), (typeof(Assets.Code.Run.RunScoreManager), "SetGameOver") };
        private static bool Not() => false;

        /// <summary>Two things DD2 knows once a run has begun. Whose road this is (ConfessionFights.Ready): without it the four locks have half as much life
        /// again. And who is in the party: without it the last boss's third form waits for ever for a failure to send.</summary>
        private static bool WhoseRoad(Assets.Code.Condition.IConditionDefinition conditionDefinition, ref float __result)
        {
            var (type, asked) = (conditionDefinition.ConditionType, conditionDefinition.ConditionString);
            if (type == Assets.Code.Condition.ConditionType.PARTY_CLASS)
                __result = Troupe.Party.Count(g => LibraryActors.LibraryActorsInstance.GetLibraryElement(g) is { IsLiving: true } hero && hero.ActorDataId == asked);
            else if (type == Assets.Code.Condition.ConditionType.BOSS)
                __result = Environment.GetEnvironmentVariable("NATIVE")?.StartsWith("mountain_boss_" + asked) == true ? 1f : 0f;
            else return true;
            return false;
        }


        // ---- Teaching ----

        private static readonly string[] Regions = { "dd2_city", "dd2_farm", "dd2_forest", "dd2_coast" };

        /// <summary>Every monster of the four regions' groups, taught to DD2 one after the other: how long each takes, and what goes wrong.</summary>
        private static void Teach(string[] only)
        {
            var battles = Session.Current.Content.Battles;
            var monsters = only.Length > 0 ? only.ToList()
                : Regions.SelectMany(r => new[] { 1, 3, 5 }.SelectMany(level => battles.Everyone(r, level))).Distinct().ToList();
            var times = new List<(long Ms, string Monster)>();
            int bad = 0;
            foreach (string monster in monsters)
            {
                var watch = Stopwatch.StartNew();
                string cls = Dd1FoeClasses.ClassOf(monster);
                bool known = cls != null && Dd1FoeClasses.Ensure(cls);
                times.Add((watch.ElapsedMilliseconds, monster));
                if (known) continue;
                bad++;
                Console.WriteLine($"bench: {monster} ({cls}) cannot be taught");
            }
            var slow = times.OrderByDescending(t => t.Ms).ToList();
            Console.WriteLine($"bench: {monsters.Count} monsters taught in {times.Sum(t => t.Ms)} ms, {bad} failed; the middle one {slow[slow.Count / 2].Ms} ms; the slowest {string.Join(", ", slow.Take(6).Select(t => $"{t.Monster} {t.Ms}"))}");
        }

        /// <summary>
        /// The Guild's levels on every skill of every class (or of those named): what the town reads in the tables is what the fight
        /// finds in the libraries, and DD2 reckons it in while that skill is used and for no other.
        /// </summary>
        private static void Levels(string[] only)
        {
            Troupe.Hosting = true;
            var skills = SingletonMonoBehaviour<Library<string, ActorDataSkill>>.Instance;
            var tables = DarkestDungeon3.Core.Dd2Data.TrinketDescriptions.Load("/home/user/dd2/Darkest Dungeon II_Data/StreamingAssets", includeHeroes: true);
            int seen = 0, bad = 0;
            foreach (string cls in only.Length > 0 ? only : Session.Current.Catalog.RecruitableClasses.ToArray())
            {
                var known = HeroSkills.ForClass(cls);
                if (known == null || LibraryActors.LibraryActorsInstance.GetLibraryElement(LibraryActors.LibraryActorsInstance.CreateActor(cls))?.ActorDataClass == null) { Console.WriteLine($"bench: {cls} cannot be made here ({known?.Count ?? 0} skills)"); continue; }
                foreach (var skill in known)
                    for (int level = 1; level <= 5; level++)
                    {
                        var actor = LibraryActors.LibraryActorsInstance.GetLibraryElement(LibraryActors.LibraryActorsInstance.CreateActor(cls));
                        var hero = Trained(actor, level, skill.Id);
                        string id = HeroPathBridge.SkillId(hero, skill.Id, level), other = known.First(k => k != skill).Id;
                        if (!skills.GetHasLibraryKey(id)) { Console.WriteLine($"bench: {id} is not in DD2's library"); bad++; continue; }
                        var words = SkillTraining.Words(skill.Id, id, level);
                        var told = tables.Facts(id) is { } facts ? string.Join(", ", SkillLevels.Gains(facts, SkillLevels.Steps(level, SkillTraining.HasMastery(skill.Id)), HeroPathBridge.TokenName).Words) : words;
                        string with = Reckoned(actor, skills.GetLibraryElement(id)), without = Reckoned(actor, skills.GetLibraryElement(other));
                        seen++;
                        if (words != told || with != Expected(words) || without != "") { bad++; Console.WriteLine($"bench: {id} level {level}: fight [{words}] town [{told}] DD2 [{with}] with {other} [{without}]"); }
                        else if (only.Length > 0) Console.WriteLine($"bench: {id} level {level}: {words} = {with}; in the fight's own words: " + SkillDescription.GetTopBarString(skills.GetLibraryElement(id), actor).Replace("\n", " / "));
                    }
            }
            Console.WriteLine($"bench: {seen} skills at a level, {bad} wrong");
        }

        /// <summary>What DD2 adds up for a hero while they use a skill, as far as levels touch it.</summary>
        private static string Reckoned(ActorInstance actor, ActorDataSkill skill)
        {
            actor.BuffContainer.RefreshActiveBuffs(new Assets.Code.Condition.ConditionCalculation.Input(actor, actor, skill));
            float Of(ActorStatType type, string sub = null) => (float)Math.Round(actor.GetStatValue(type, sub, null, 0f, false, false), 3);
            var parts = new List<string>();
            void Add(float value, string text) { if (Math.Abs(value) > .001f) parts.Add(text); }
            float damage = Of(ActorStatType.HEALTH_DAMAGE_DEALT_PERCENT) - 1, crit = Of(ActorStatType.CRIT_CHANCE), heal = Of(ActorStatType.HEALTH_HEAL_DEALT_PERCENT, "skill") - 1;
            Add(damage, $"+{damage * 100:0}% DMG");
            Add(crit, $"+{crit * 100:0}% CRIT");
            Add(heal, $"+{heal * 100:0}% Healing Given");
            foreach (string resist in new[] { "bleed", "blight", "burn", "debuff", "move", "stun" }) { float pierce = Of(ActorStatType.RESISTANCE_IGNORE, resist); Add(pierce, $"+{pierce * 100:0}% {resist} Piercing"); }
            foreach (string dot in new[] { "bleed", "blight", "burn", "hot" }) { float more = Of(ActorStatType.DOT_EFFECT_VALUE_DEALT_CHANGE, dot); Add(more, $"+{more:0} {(dot == "hot" ? "healing" : dot)} each turn"); }
            Add(Of(ActorStatType.DOT_EXTRA_DURATION_DEALT, "hot"), "one turn longer");
            foreach (var group in actor.ActorData.GetDataContainerSum<ActorDataEffects>(null, null)?.EffectGroups ?? new List<Assets.Code.Effect.EffectGroup<ActorDataEffectType>>())
                foreach (var effect in group.SourceEffects.Select(e => e.Definition).Where(e => e.m_Id.StartsWith("dd3_level_")))
                    parts.Add(effect.HasStressHeal ? $"-10 Stress ({effect.m_Chance * 100:0}% chance)" : $"+1 {HeroPathBridge.TokenName(effect.m_TokenAddId)} ({effect.m_Chance * 100:0}% chance)");
            actor.BuffContainer.RefreshActiveBuffs();
            return string.Join(", ", parts);
        }

        private static string Expected(string words)
        {
            var order = new[] { "DMG", "CRIT", "Healing Given", "bleed Piercing", "blight Piercing", "burn Piercing", "debuff Piercing", "move Piercing", "stun Piercing", "bleed each", "blight each", "burn each", "healing each", "one turn", "chance" }.ToList();
            return string.Join(", ", words.Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries).Select(w => new[] { "Bleed", "Blight", "Burn", "Debuff", "Move", "Stun" }.Aggregate(w, (t, r) => t.Replace(r + " ", r.ToLower() + " ")))
                .OrderBy(w => order.FindIndex(w.Contains)));
        }

        /// <summary>
        /// A player who clicks through a hero's skills, at the Guild and on the road: after each click DD2's own hero has what our page shows,
        /// at least one skill and no more than there is room for, in each of a changing hero's shapes.
        /// </summary>
        private static void Kits(string[] only)
        {
            Troupe.Hosting = true;
            int clicks = 0, bad = 0;
            var answers = new SortedDictionary<string, int>();
            foreach (string cls in only.Length > 0 ? only : Session.Current.Catalog.RecruitableClasses.ToArray())
                foreach (int level in new[] { 0, 1, 3, 5 })
                {
                    var actor = LibraryActors.LibraryActorsInstance.GetLibraryElement(LibraryActors.LibraryActorsInstance.CreateActor(cls));
                    if (actor?.ActorDataClass == null || HeroSkills.ForClass(cls) is not { Count: > 0 } skills) { if (level == 0) Console.WriteLine($"bench: {cls} cannot be made here"); continue; }
                    var hero = level == 0 ? Trained(actor, 1, skills.First(s => s.Starting).Id) : Trained(actor, level);
                    if (level == 0) hero.EquippedSkills.Clear();
                    var rng = new Rng(level + 7);
                    for (int i = 0; i < 40; i++)
                    {
                        var skill = skills[rng.Range(0, skills.Count - 1)];
                        var before = HeroSkills.Loadout(hero);
                        var said = HeroSkills.Click(hero, skill);
                        clicks++;
                        answers.TryGetValue(said.ToString(), out int n); answers[said.ToString()] = n + 1;
                        var kit = HeroSkills.Loadout(hero);
                        bool changed = said is SkillPick.Added or SkillPick.TakenOut;
                        HeroSkills.Equip(hero, actor);
                        var fights = actor.GetEquippedCombatSkillIds().Select(id => actor.GetCombatBaseSkillId(actor.GetCombatSkillInstance(id))).ToList();
                        var chosen = fights.Where(id => skills.Any(s => s.Id == id && !s.AlwaysEquipped)).ToList();
                        string wrong = kit.Count == 0 ? "no skill left" : changed == kit.SequenceEqual(before) ? $"{said} but {string.Join(" ", kit)}"
                            : changed && kit.Contains(skill.Id) != (said == SkillPick.Added) ? $"{said} {skill.Id} but {string.Join(" ", kit)}"
                            : !chosen.OrderBy(id => id).SequenceEqual(kit.OrderBy(id => id)) ? $"the page has {string.Join(" ", kit)}, DD2 has {string.Join(" ", chosen)}"
                            : skills.All(s => s.ModeId == null) && kit.Count > HeroSkills.EquipLimit ? kit.Count + " skills" : null;
                        if (wrong != null) { bad++; if (bad < 12) Console.WriteLine($"bench: {cls} level {level}, click {i} on {skill.Id}: {wrong}"); }
                    }
                }
            Console.WriteLine($"bench: {clicks} clicks, {bad} wrong; " + string.Join(", ", answers.Select(a => $"{a.Value} {a.Key}")));
        }

        /// <summary>A hero of ours for this actor, with one skill (or all of them) at a level of the Guild's.</summary>
        private static DarkestDungeon3.Core.Campaign.HeroRecord Trained(ActorInstance actor, int level, string only = null)
        {
            var hero = Session.Current.Hamlet.MakeHero(actor.ActorDataId, new Rng((int)actor.ActorGuid));
            hero.PathId = null;
            foreach (var skill in HeroSkills.ForClass(hero.ClassId).Where(s => only == null || s.Id == only))
            {
                if (!skill.Starting) hero.LearnedSkills.Add(skill.Id);
                hero.SkillRanks[skill.Id] = level;
                if (level >= SkillLevels.Mastered) hero.MasteredSkills.Add(skill.Id);
            }
            if (only != null) { hero.EquippedSkills.Clear(); hero.EquippedSkills.Add(only); }
            Dd1Stress.Bind(actor, hero, null);
            HeroSkills.Apply(hero, actor);
            return hero;
        }

        // ---- Fights ----

        // From the front. PARTY=abomination,crusader,duelist,vestal: these instead.
        private static readonly string[] Party = Environment.GetEnvironmentVariable("PARTY")?.Split(',') ?? new[] { "man_at_arms", "highwayman", "plague_doctor", "vestal" };
        private static readonly Dictionary<string, int> Deeds = new();
        private static bool _tell;

        private static void Fights(string region, int level, int count, int seed)
        {
            var rng = new Rng(seed);
            var battles = Session.Current.Content.Battles;
            _tell = count == 1 || Environment.GetEnvironmentVariable("TELL") != null;
            Troupe.Hosting = true;
            EventManager.AddListener<Assets.Code.Skill.Events.EventSkillFinalizeResults>(Note);
            var won = new List<(string Group, int Rounds, float Life, float Stress, int Dead, string End)>();
            for (int i = 0; i < count; i++)
            {
                string where = i % 3 == 2 ? "room" : "hall";
                List<string> monsters = Environment.GetEnvironmentVariable("GROUP")?.Split(' ').ToList();
                for (int t = 0; t < 30 && monsters == null; t++)
                    if (battles.RollEncounter(region, level, where, rng) is { Count: > 0 } group && Dd1FoeClasses.HaveBodies(group)) monsters = group;
                if (monsters == null) { Console.WriteLine($"bench: no DD1 group for {region} {level} {where}"); return; }
                Captain.Begin(seed * 1000 + i);
                if (Environment.GetEnvironmentVariable("NATIVES") != null) won.Add(Natives(region, level, where, rng));
                else won.Add(Fight(string.Join(" ", monsters), Dd1FoeClasses.Group(monsters), level));
            }
            foreach (var f in won) Console.WriteLine($"bench: {f.End} after {f.Rounds} rounds, life lost {f.Life:0} %, stress {f.Stress:0} each, {f.Dead} heroes dead: {f.Group}");
            Console.WriteLine($"bench: {won.Count} fights, {won.Average(w => w.Rounds):0.0} rounds, life lost {won.Average(w => w.Life):0} %, stress {won.Average(w => w.Stress):0} each, {won.Average(w => w.Dead):0.0} dead; " + string.Join(", ", won.GroupBy(w => w.End).Select(g => $"{g.Count()} {g.Key}")));
            foreach (var d in Deeds.OrderBy(d => d.Key)) Console.WriteLine($"bench: deed {d.Key} x{d.Value}");
        }

        // Who goes from one fight into the next, and how they came out of the last: their class, the part of their life they have, their stress.
        private static List<(string Class, float Life, float Stress)> _carry, _after;

        /// <summary>
        /// A mission: the same four go from fight to fight with what life and stress they have left, a third of the fights against the region's own as in the mod. In between they eat
        /// (a provision gives 5 %, four each at most; the halls' hunger another 5 % now and then), the road frays them a little, and in the camps they feast (25 %, 10 stress) and tend
        /// their wounds (20 %, 15 stress). Nobody retreats. Told is how far they come.
        /// </summary>
        private static void Missions(string region, int level, int fights, int count, int seed, int camps)
        {
            Troupe.Hosting = true;
            var battles = Session.Current.Content.Battles;
            var life = new float[fights]; var stress = new float[fights]; var met = new int[fights];
            int through = 0, whole = 0, lost = 0, deaths = 0; float foodEaten = 0;
            for (int m = 0; m < count; m++)
            {
                var rng = new Rng(seed * 7919 + m);
                var four = Party.Select(c => (Class: c, Life: 1f, Stress: 0f)).ToList();
                var eaten = Party.ToDictionary(c => c, _ => 0);
                var told = new List<string>();
                for (int k = 0; k < fights && four.Count > 0; k++)
                {
                    string where = k % 3 == 2 ? "room" : "hall";
                    List<string> monsters = null, bodies = null;
                    for (int t = 0; t < 30 && bodies == null; t++)      // a body may be missing here, though the game has it
                        if (battles.RollEncounter(region, level, where, rng) is { Count: > 0 } group && Dd1FoeClasses.HaveBodies(group)) bodies = Dd1FoeClasses.Group(monsters = group);
                    met[k]++; life[k] += four.Sum(h => h.Life) / 4f; stress[k] += four.Average(h => h.Stress);
                    Captain.Begin(seed * 1000 + m * 40 + k);
                    _carry = four;
                    if (rng.Next(3) == 0 || bodies == null) Natives(region, level, where, rng); else Fight(string.Join(" ", monsters), bodies, level);
                    _carry = null;
                    deaths += four.Count - _after.Count;
                    four = _after.ToList();
                    bool camp = camps > 0 && (k + 1) % Math.Max(1, (fights + camps) / (camps + 1)) == 0 && k + 1 < fights;
                    for (int i = 0; i < four.Count; i++)
                    {
                        var h = four[i];
                        while (h.Life < .8f && eaten[h.Class] < 4) { h.Life += .05f; eaten[h.Class]++; foodEaten++; }
                        if (k % 3 == 2) h.Life += .05f;
                        h.Life += Healed;
                        h.Stress += 3f;
                        if (camp) { h.Life += .45f; h.Stress -= 25f; }
                        four[i] = (h.Class, Math.Min(1f, h.Life), Math.Max(0f, h.Stress));
                    }
                    told.Add($"{four.Sum(h => h.Life) / 4f * 100:0}{(four.Count < 4 ? "/" + four.Count : "")}{(camp ? "c" : "")}");
                }
                if (four.Count == 4) whole++; if (four.Count > 0) through++; else lost++;
                Console.WriteLine($"bench: mission {m + 1}: {four.Count} come back, life after each fight {string.Join(" ", told)}");
            }
            Console.WriteLine($"bench: MISSION {region} {level}, {fights} fights, {camps} camps, {count} parties: all four back {100 * whole / count} %, some {100 * (through - whole) / count} %, nobody {100 * lost / count} %; {(float)deaths / count:0.0} dead each; life before fight 1.. " +
                string.Join(" ", life.Select((l, k) => met[k] == 0 ? "-" : $"{100 * l / met[k]:0}")) + "; stress " + string.Join(" ", stress.Select((l, k) => met[k] == 0 ? "-" : $"{l / met[k]:0}")) + $"; food {foodEaten / count:0}");
        }

        // HEAL=.08: so much of their life the heroes get back after every fight they win
        private static readonly float Healed = float.TryParse(Environment.GetEnvironmentVariable("HEAL"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float healed) ? healed : 0f;

        /// <summary>Fights of heroes who are all afflicted, or virtuous, in the same way.</summary>
        private static void Traits(int count)
        {
            Troupe.Hosting = true;
            var rng = new Rng(3);
            foreach (var trait in Session.Current.ResolveRules.Traits)
                for (int i = 0; i < count; i++)
                {
                    List<string> monsters = null;
                    while (monsters == null || !Dd1FoeClasses.HaveBodies(monsters)) monsters = Session.Current.Content.Battles.RollEncounter("dd2_city", 1, "hall", rng);
                    _trait = trait;
                    Captain.Begin(i);
                    var (_, rounds, life, stress, dead, end) = Fight(string.Join(" ", monsters), Dd1FoeClasses.Group(monsters), 1);
                    Console.WriteLine($"bench: all {trait.Id}: {end} after {rounds} rounds, life lost {life:0} %, stress {stress:0} each, {dead} dead");
                }
            _trait = null;
        }
        private static DarkestDungeon3.Core.Expedition.ResolveTrait _trait;

        /// <summary>A fight against DD2's own monsters of the region, as strong as the mod leaves them for heroes who have the
        /// region's level and no more.</summary>
        private static (string, int, float, float, int, string) Natives(string region, int level, string where, Rng rng)
        {
            var zones = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText("/home/user/sim/bench/data/zones.json"))["zones"];
            string one = Environment.GetEnvironmentVariable("NATIVE");           // one of DD2's own battles by its name, such as collector_region_1
            string table = rng.Pick(zones[region]["battles"][level.ToString()][where].Select(t => ((string)t).Substring("table:".Length)).ToList());
            var ids = new List<string>();
            foreach (string file in System.IO.Directory.GetFiles("/home/user/dd2/Darkest Dungeon II_Data/StreamingAssets/Excel", "*battle_configuration_table*.csv", System.IO.SearchOption.AllDirectories))
                foreach (var (id, type, _, lines) in DarkestDungeon3.Core.Dd2Data.Dd2Tables.BlockLines(file))
                    if (id == table) ids.AddRange(lines.Where(l => l[0] == "m_ids").SelectMany(l => l.Skip(1)).Where(i => i.Length > 0));
            var known = SingletonMonoBehaviour<Library<string, BattleConfigurationDefinition>>.Instance;
            var line = known.GetLibraryElement(one ?? rng.Pick(ids.Where(known.GetHasLibraryKey).ToList())).m_EnemyActors.ToList();
            float party = 1f - (level == 1 ? 2 : 1) * .125f;
            if (one != null) where = "hall";
            var kind = where == "hall" ? DarkestDungeon3.Core.Expedition.FightKind.Hall : DarkestDungeon3.Core.Expedition.FightKind.Room;
            ExpeditionCombatBalance._pending = new(party * Core.HealthMultiplier(region, level, kind), party * Core.DamageMultiplier(level, kind));
            // STRENGTH=health,damage: this much of a named battle's own, as a boss or visitor keeps it
            ExpeditionCombatBalance._whole = false;
            // STRENGTH=own,resolve: what zones.json gives it, for a party of that resolve
            if (Environment.GetEnvironmentVariable("STRENGTH")?.Split(',') is { Length: 2 } share)
            {
                float second = float.Parse(share[1], System.Globalization.CultureInfo.InvariantCulture);
                ExpeditionCombatBalance._whole = true;
                if (share[0] != "own") ExpeditionCombatBalance._pending = new(float.Parse(share[0], System.Globalization.CultureInfo.InvariantCulture), second);
                else
                {
                    var quest = new DarkestDungeon3.Core.Expedition.ExpeditionState { Started = true, Quest = new() { Dungeon = region, Difficulty = level } };
                    var plan = new DarkestDungeon3.Core.Expedition.FightPlan { Battle = "config:" + one, NativePresentation = true, Kind = DarkestDungeon3.Core.Expedition.FightKind.Boss };
                    int low = (int)second;
                    ExpeditionCombatBalance._pending = Core.Strength(quest, plan, second == low ? new[] { low } : new[] { low, low + 1 },
                        DarkestDungeon3.Core.Expedition.ZoneEncounters.Load("/home/user/sim/bench/data/zones.json").StrengthOf(plan, level));
                }
            }
            ExpeditionCombatBalance._budget = new(ExpeditionCombatBalance._pending, line, ExpeditionCombatBalance._whole);
            GangsGrowWithTheQuest.Otherwise = level;
            try { return Fight(string.Join(" ", line), line, level); }
            finally { ExpeditionCombatBalance.Clear(); }
        }

        private static (string, int, float, float, int, string) Fight(string group, List<string> classes, int level)
        {
            var game = Singleton<GameTypeMgr>.Instance;
            var library = LibraryActors.LibraryActorsInstance;
            var heroes = (_carry?.Select(h => h.Class) ?? Party).Select(library.CreateActor).ToList();
            var foes = classes.Select(library.CreateActor).ToList();
            Troupe.Party.Clear();
            Troupe.Party.AddRange(heroes);
            game.m_RosterManager.m_Entries.Clear();
            int worn = 0;
            foreach (uint g in heroes)
            {
                var hero = library.GetLibraryElement(g);
                hero.m_IsInParty = true;
                game.m_RosterManager.m_Entries.Add(new Assets.Code.Roster.RosterEntry(hero.ActorDataId, g) { m_RosterStatus = Assets.Code.Roster.RosterStatusType.PARTY });
                Dd1Stress.Bind(hero, Session.Current.Hamlet.MakeHero(hero.ActorDataId, new Rng((int)g)),
                    _trait == null ? null : new() { TraitId = _trait.Id, Virtuous = _trait.Virtuous });
                if (_trait != null) hero.m_Stress = _trait.Virtuous ? 4.5f : 12f;
                string only = Only.FirstOrDefault(id => HeroSkills.ForClass(hero.ActorDataId).Any(skill => skill.Id == id));
                if (Taught > 0 || only != null) Trained(hero, Math.Max(1, Taught), only);
                else if (Newcomers)
                {
                    HeroSkills.Apply(Session.Current.Hamlet.MakeHero(hero.ActorDataId, new Rng((int)g)), hero);
                    if (_tell) Console.WriteLine($"bench: {hero.ActorDataId} comes with {string.Join(" ", hero.GetEquippedCombatSkillIds())}");
                }
                Dd1Stress.CompleteRestore(hero);
                Grown(hero, level);
                if (_carry != null) { hero.m_Hp = Math.Max(1f, _carry[worn].Life * hero.GetHpMax(true, true)); hero.m_Stress = _carry[worn].Stress / 10f; }
                else if (Begin < 1f) hero.m_Hp = Math.Max(1f, Begin * hero.GetHpMax(true, true));
                if (worn < Wearers) Wear(hero);
                worn++;
            }
            var configuration = new BattleConfigurationDefinition("dd3_bench", "m_Chance,1,\nm_EnemyActors," + string.Join(",", classes) + ",\n");
            configuration.Init();
            configuration.PostInit();
            SingletonMonoBehaviour<Library<string, BattleConfigurationDefinition>>.Instance.AddLibraryElement(configuration, true);
            game.m_CurrentCombatScenarioData = new CombatScenarioData("dd3_bench", null, CombatSource.DUNGEON, heroes) { m_IsLoadStarted = true };
            var teams = new BattleTeams.Parameters();
            foreach (var side in new[] { heroes, foes })
                teams.m_TeamParameters.Add(new BattleTeams.Parameters.TeamParameters { m_TeamSize = 4, m_ActorControllertype = ActorControllerType.RANDOM });
            teams.m_TeamParameters[0].m_Guids.AddRange(heroes);
            teams.m_TeamParameters[1].m_Guids.AddRange(foes);

            var combat = Pipe.Bare<CombatBhv>("combat");
            SingletonMonoBehaviour<CombatBhv>.s_instance = combat;
            EventManager.AddListener<EventCreateActor>(Create, false, 1000);
            EventManager.AddListener<EventActorCapture>(Taken);
            EventManager.AddListener<EventActorDeath>(Dies, false, 0);
            Gone.Clear();
            Dd2Combat.InFight = true;
            Host.Fighting = true;           // else DD2 leaves out what its fighters do at the start and end of turns and rounds
            Dd1FoeFights.Begin();
            MonsterMarks.Set();
            // HUNTS=unholy: every hero strikes that kind of monster ten times as hard, which shows whether DD2 knows it for one
            if (Environment.GetEnvironmentVariable("HUNTS") is { } hunted)
                FightBuffs.Apply(heroes.Select(g => (g, new DarkestDungeon3.Core.Dd1.Dd1Buff { Id = "hunts_" + hunted, Stat = "combat_stat_multiply", Sub = "damage_low", Amount = 9f, Rule = "monsterType", RuleString = hunted })));
            // CAMPED=dd3_embers,sb_camping_prevent_mark:1: what a camping skill leaves on a hero (DD1's buffs, with their strength), on all four
            if (Environment.GetEnvironmentVariable("CAMPED") is { Length: > 0 } named && named.Split(',') is var camped)
                FightBuffs.Apply(heroes.SelectMany(g => camped.Select(id => (g, Session.Current.Content.Buffs.Get(id)))));
            string end = "no end";
            int rounds = 0;
            try
            {
                var battle = combat.m_Battle = new Dd2Battle(new BattleParameters(teams, new BattleTurnOrder.Parameters(), null));
                int round = -1;
                for (int step = 0; step < 6000 && battle.GetIsActive(); step++)
                {
                    battle.Update(0);
                    foreach (uint gone in Gone.ToList()) EventActorRemove.Trigger(gone, true);
                    Gone.Clear();
                    if (!battle.GetIsActive()) break;
                    if (battle.CurrentRound != round)
                    {
                        round = battle.CurrentRound;
                        rounds++;
                        Dd1FoeFights.RoundStarts();
                        if (_tell) Console.WriteLine($"bench: -- round {round}: " + Line(battle));
                        if (_tell && round == 1 && Environment.GetEnvironmentVariable("BUFFS") != null)
                            foreach (var actor in battle.m_BattleTeams.m_Teams.SelectMany(t => t.Actors))
                                Console.WriteLine($"bench: {Name(actor.ActorGuid)} stands under {string.Join(" ", actor.BuffContainer.GetInstances().Select(b => b.Definition.Id))}; quirks {string.Join(" ", actor.QuirkContainer?.GetInstances().Select(q => q.Definition.Id) ?? new string[0])}; data {string.Join(" ", actor.ActorData.m_DataContainers.Select(c => c.GetType().Name + ":" + (c as Assets.Code.Data.DataContainer)?.m_Id))}");
                    }
                }
                // DD2 calls a corpse living.
                if (battle.GetIsActive())
                    Console.WriteLine($"bench: it goes on for ever in round {battle.CurrentRound}: {battle.CurrentBattleState} before {battle.NextBattleState}, turn of {Name(battle.CurrentActorGuid)}, free action {battle.IsInFreeAction}; {Line(battle)}");
                end = heroes.Select(library.GetLibraryElement).All(h => h == null || !h.IsLiving || h.ActorDataClass.ContainsTag("corpse")) ? "lost" : battle.GetIsActive() ? "no end" : "won";
            }
            catch (Exception e)
            {
                Console.WriteLine($"bench: the fight against {group} broke: {e}");
                Console.WriteLine($"bench: act outs {Singleton<GameTypeMgr>.Instance.ActOutManager != null}, " + string.Join("; ", heroes.Concat(foes).Select(library.GetLibraryElement).Select(a => $"{a?.ActorDataId} {a?.m_ActorController?.GetType().Name} {a?.m_CurrentBattleTurnType}")));
                end = "broken";
            }
            Dd2Combat.InFight = Host.Fighting = false;
            EventManager.RemoveListener<EventCreateActor>(Create);
            EventManager.RemoveListener<EventActorCapture>(Taken);
            EventManager.RemoveListener<EventActorDeath>(Dies);
            var party = heroes.Select(library.GetLibraryElement).ToList();
            // A dead hero is his corpse now, and has lost everything.
            var dead = party.Where(h => h == null || !h.IsLiving || h.ActorDataClass.ContainsTag("corpse")).ToList();
            float all = party.Except(dead).Sum(h => h.GetHpMax(true, true)) + dead.Count * party.Except(dead).Select(h => h.GetHpMax(true, true)).DefaultIfEmpty(1f).Average();
            float left = party.Except(dead).Sum(h => h.HpRaw);
            _after = party.Where(h => !dead.Contains(h)).Select(h => (h.ActorDataId, h.HpRaw / Math.Max(1f, h.GetHpMax(true, true)), h.Stress * 10f)).ToList();
            return (group, rounds, 100f * (1f - left / all), party.Except(dead).Sum(h => h.Stress * 10) / 4f, dead.Count, end);
        }

        // SKILLS=<level>: the heroes' skills as the Guild teaches them (DD2's own first version without it). SKILLS=new: what they know when they are hired.
        // ONLY=pd_blinding_gas: whoever knows this skill uses nothing else
        private static readonly string[] Only = Environment.GetEnvironmentVariable("ONLY")?.Split(',') ?? Array.Empty<string>();
        private static readonly bool Newcomers = Environment.GetEnvironmentVariable("SKILLS") == "new";
        private static readonly int Taught = int.TryParse(Environment.GetEnvironmentVariable("SKILLS"), out int taught) ? taught : 0;

        /// <summary>LIFE=.75: with so much of their life the heroes come to the fight (the second part of one that has two).</summary>
        private static readonly float Begin = float.TryParse(Environment.GetEnvironmentVariable("LIFE"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float begin) ? begin : 1f;

        // WEAR=dd3_dd1_dd_trinket [WEARERS=3]: DD1's or DD2's trinkets for all heroes, or for the first ones.
        private static readonly string[] Worn = Environment.GetEnvironmentVariable("WEAR")?.Split(',');
        private static readonly int Wearers = Worn == null ? 0 : int.TryParse(Environment.GetEnvironmentVariable("WEARERS"), out int wearers) ? wearers : 4;

        private static void Wear(ActorInstance hero)
        {
            foreach (string id in Worn)
            {
                if (Dd1TrinketData.Get(id) != null) Dd1TrinketData.Register(id);
                if (SingletonMonoBehaviour<Library<string, Assets.Code.Item.ItemDefinition>>.Instance.TryGetLibraryElement(id, out var item)) hero.GetTrinketInventory().AddItems(item, 1, false);
                else Console.WriteLine("bench: there is no trinket " + id);
            }
            if (_tell) Console.WriteLine($"bench: {hero.ActorDataId} wears {string.Join(" ", hero.GetTrinketInventory().GetItemIds())}: {string.Join(" ", hero.BuffContainer.GetInstances().Select(b => b.Definition.Id).Where(b => b.StartsWith("dd3")))}");
        }

        /// <summary>What DD2 reckons of a comfort of ten of DD1's points when its giver and the one who takes it wear DD1's trinkets for it.</summary>
        private static void Comforts()
        {
            Troupe.Hosting = true;
            ActorInstance Hero(string cls, string trinket)
            {
                var hero = LibraryActors.LibraryActorsInstance.GetLibraryElement(LibraryActors.LibraryActorsInstance.CreateActor(cls));
                hero.m_Hp = hero.GetHpMax(true, true); Dd1Stress.Bind(hero, new DarkestDungeon3.Core.Campaign.HeroRecord { Id = cls, ClassId = cls }, null);
                if (trinket == null) return hero;
                Dd1TrinketData.Register("dd3_dd1_" + trinket);
                hero.GetTrinketInventory().AddItems(SingletonMonoBehaviour<Library<string, Assets.Code.Item.ItemDefinition>>.Instance.GetLibraryElement("dd3_dd1_" + trinket), 1, false);
                return hero;
            }
            var calm = SingletonMonoBehaviour<Library<string, Assets.Code.Effect.EffectDefinition>>.Instance.GetLibraryElements().First(e => e.m_StressHeal == 1f && e.m_Chance == 1f);
            foreach (var (gives, takes) in new (string, string)[] { (null, null), ("ancestors_scroll", null), ("bright_tambourine", null), (null, "commanders_orders"), (null, "drifters_buckle"), (null, "campers_helmet"), ("ancestors_scroll", "commanders_orders") })
            {
                var giver = Hero("jester", gives); var taker = Hero("leper", takes);
                float sum = Assets.Code.Effect.EffectCalculation.GetStressHeal(giver, taker, new Assets.Code.Effect.EffectInstance(calm, Assets.Code.Source.SourceType.COMBAT, calm.m_Id, giver, taker, 0f, 1f, false, false, false, false, false));
                Console.WriteLine($"bench: the giver wears {gives ?? "nothing"}, who takes it {takes ?? "nothing"}: {sum * 10:0.#} stress less");
            }
        }

        /// <summary>A hurt hero changes trinkets on the road (Dd2Heroes.Dress): what DD2 reckons of them then.</summary>
        private static void Dresses()
        {
            Troupe.Hosting = true;
            var hero = LibraryActors.LibraryActorsInstance.GetLibraryElement(LibraryActors.LibraryActorsInstance.CreateActor("man_at_arms"));
            var record = new DarkestDungeon3.Core.Campaign.HeroRecord { Id = "m", Name = "Barristan", ClassId = "man_at_arms" };
            Dd1Stress.Bind(hero, record, null); hero.m_Hp = hero.GetHpMax(true, true) * .5f;
            // DRESS=dd3_dd1_sb_set_1;dd3_dd1_sb_set_1,dd3_dd1_sb_set_2: these instead, one pair after the other. STRESS=90: with so much stress, in DD1's points.
            var pairs = Environment.GetEnvironmentVariable("DRESS") is { Length: > 0 } asked ? asked.Split(';').Select(pair => pair.Split(',')).ToArray()
                : new[] { new string[0], new[] { "trinket_tiered_hale_draught_minor" }, new[] { "trinket_tiered_hale_draught_minor", "dd3_dd1_speed_stone" }, new[] { null, "dd3_dd1_speed_stone" }, new string[0] };
            if (float.TryParse(Environment.GetEnvironmentVariable("STRESS"), out float stress)) Dd1Stress.Raw(hero, DarkestDungeon3.Core.Expedition.ResolveStress.Units(stress));
            foreach (var worn in pairs)
            {
                record.Trinkets = worn.ToList(); Dd2Heroes.Dress(record, hero);
                float Now(Assets.Code.Actor.ActorStatType stat) => hero.GetClampedStatValue(stat);
                Console.WriteLine($"bench: wears {string.Join(" and ", hero.GetTrinketInventory().GetItemIds().DefaultIfEmpty("nothing"))}: life {hero.HpRaw:0.##} of {hero.CurrentHpMax:0.##}, speed {Now(Assets.Code.Actor.ActorStatType.SPEED):0.##}, crit {Now(Assets.Code.Actor.ActorStatType.CRIT_CHANCE) * 100:0.#} %, damage dealt {Now(Assets.Code.Actor.ActorStatType.HEALTH_DAMAGE_DEALT_PERCENT) * 100:0.#} %, damage taken {Now(Assets.Code.Actor.ActorStatType.HEALTH_DAMAGE_RECEIVED_PERCENT) * 100:0.#} %");
            }
        }

        /// <summary>Five good quirks, five bad ones and three diseases for one hero: what DD2 leaves of them on the mod's expeditions (Dd2/QuirkRoom) and in its own runs.</summary>
        private static void Crowd()
        {
            var all = SingletonMonoBehaviour<Library<string, Assets.Code.Quirk.QuirkDefinition>>.Instance.GetLibraryElements().OrderBy(q => q.Id, StringComparer.Ordinal).ToList();
            foreach (bool ours in new[] { true, false })
            {
                Troupe.Hosting = ours;
                var hero = LibraryActors.LibraryActorsInstance.GetLibraryElement(LibraryActors.LibraryActorsInstance.CreateActor("man_at_arms"));
                hero.QuirkContainer.RemoveAllInstances(_ => true, Assets.Code.Source.SourceType.ROSTER, "dd3", 0u, sendEvent: false);
                foreach (var (kind, many) in new[] { ("positive", 5), ("negative", 5), ("disease", 3) })
                    foreach (var quirk in all.Where(q => q.Tags.Contains(kind) && (kind == "disease" || !q.Tags.Contains("disease"))).Take(many)) hero.QuirkContainer.Add(quirk, Assets.Code.Source.SourceType.ROSTER, "dd3", 0u);
                Console.WriteLine($"bench: {(ours ? "the mod's expedition" : "DD2's own run")} leaves " + string.Join(", ", new[] { "positive", "negative", "disease" }.Select(kind => $"{hero.QuirkContainer.GetNumberOfInstancesWithTag(kind)} {kind}")));
            }
        }

        /// <summary>The weapon and the armour of a hero who goes to a region of this level.</summary>
        private static void Grown(ActorInstance hero, int level)
        {
            var (damage, life) = level >= 5 ? (.30f, .30f) : level >= 3 ? (.15f, .20f) : (0f, 0f);
            if (damage == 0) return;
            var stats = new ActorDataStats("dd3_bench_level", FormattableString.Invariant($"multiply_stat,health_max,{life},\nkey_map,health_damage_dealt_percent,\nadd_stats,{damage},\n"));
            stats.Init("dd3_bench_level");
            stats.SetSource(Assets.Code.Source.SourceType.COMBAT, "dd3_bench_level");
            hero.ActorData.AddChild(stats);
            hero.RefreshStats();
            hero.m_Hp = hero.GetHpMax(true, true);
        }

        // CombatBhv makes the actor, and only then the teams take it in.
        private static void Create(EventCreateActor e) =>
            e.m_CreatedActorGuid = e.ReuseExistingActor ? e.m_ExistingActorGuid : LibraryActors.LibraryActorsInstance.CreateActor(e.m_NewActorClassId);

        // The figure of whoever is seized leaves the fight at once, but is not lost.
        private static void Taken(EventActorCapture e) => EventActorRemove.Trigger(e.m_CapturedActorGuid, false);

        // Who leaves no corpse goes when DD2 has shown the death.
        private static void Dies(EventActorDeath e)
        {
            if (!e.m_IsDeathClassValid) Gone.Add(e.m_DyingActorGuid);
            if (Shown.TryGetValue(e.m_DyingActorGuid, out bool corpse) && corpse != e.m_IsDeathClassValid)
                Console.WriteLine($"bench: {Name(e.m_DyingActorGuid)} is shown {(corpse ? "leaving a corpse and leaves none" : "leaving nothing and leaves a corpse")}");
            Shown.Remove(e.m_DyingActorGuid);
        }
        private static readonly List<uint> Gone = new();

        /// <summary>DD2 shows a deadly blow once it is settled and only then lets it kill: by what holds now, the figure falls into a corpse or not.</summary>
        private static void Settled(SkillCalculation __instance)
        {
            foreach (var blow in __instance.FinalResult.ActorResults.Where(r => r.IsKill))
                if (LibraryActors.LibraryActorsInstance.GetLibraryElement(blow.m_TargetActorGuid) is { } falls) Shown[falls.ActorGuid] = falls.GetIsDeathClassValid(DeathType.SKILL);
        }
        private static readonly Dictionary<uint, bool> Shown = new();

        private static string Name(uint guid) => LibraryActors.LibraryActorsInstance.GetLibraryElement(guid)?.ActorDataId.Replace("dd3_foe_", "") ?? guid.ToString();

        private static string Line(Dd2Battle battle)
        {
            var words = new List<string>();
            foreach (var team in battle.m_BattleTeams.m_Teams)
                words.Add(string.Join(" ", team.Actors.Select(a => $"{Name(a.ActorGuid)} {a.HpRaw:0}/{a.GetHpMax(true, true):0}{(a.Stress > 0 ? $" s{a.Stress * 10:0}" : "")}[{string.Join(",", a.TokenContainer.GetInstances().Select(t => t.Definition.Id).Concat(a.DotContainer.GetInstances().Select(d => d.Definition.Id)).GroupBy(t => t).Select(g => g.Key + (g.Count() > 1 ? "x" + g.Count() : "")))}]")));
            return string.Join("  |  ", words);
        }

        private static void Note(Assets.Code.Skill.Events.EventSkillFinalizeResults e)
        {
            var by = LibraryActors.LibraryActorsInstance.GetLibraryElement(e.PerformerGuid);
            if (by == null) return;
            if (by.TeamIndex == 1) Deeds[e.SkillId] = Deeds.TryGetValue(e.SkillId, out int n) ? n + 1 : 1;
            if (!_tell) return;
            Console.WriteLine($"bench:   {Name(e.PerformerGuid)} {e.SkillId} on " + string.Join(", ", e.ActorResults.Where(r => r.m_TargetActorGuid != 0).Select(r =>
                $"{Name(r.m_TargetActorGuid)} {(r.IsHit ? r.IsCrit ? "crit" : "hit" : "miss")}{(r.HealthDamage > 0 ? $" -{r.HealthDamage:0.#}" : "")}{(r.StressDamage > 0 ? $" stress {r.StressDamage * 10:0.#}" : "")}{(r.HealthHeal > 0 ? $" +{r.HealthHeal:0.#}" : "")}")));
        }
    }
}
