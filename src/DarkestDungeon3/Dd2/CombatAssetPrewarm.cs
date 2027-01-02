using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Animation.Timeline;
using Assets.Code.Combat.BattleConfiguration;
using Assets.Code.Combat.Presentation.ScriptableObjects;
using Assets.Code.Library;
using Assets.Code.Resource;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityEngine.Timeline;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// Read the current quest's possible enemies while the host run loads and the party walks. Only assets are
/// prepared: no scenario, actor, arena scene or battle is instantiated, and no encounter or loot roll occurs.
/// Each hold is ours in DD2's counted reference manager, independent of the native scenario's preload lifetime.
/// </summary>
internal static class CombatAssetPrewarm
{
    private const int MaximumJobsPerFrame = 4;
    private const int HurriedJobsPerFrame = 48;
    private const int MaximumAssets = 1536;
    private const int MaximumJobs = 4096;
    private const double FrameBudgetMilliseconds = 2;
    private const double HurriedMilliseconds = 8.0;
    private static readonly Queue<Action> Work = new();
    private static readonly AssetPrewarmLeases Holds = new();
    private static readonly List<AsyncOperationHandle> Handles = new();
    private static readonly List<AsyncOperationHandle> Dependencies = new();
    private static readonly HashSet<string> SceneKeys = new(StringComparer.Ordinal);
    private static readonly HashSet<string> BattleKeys = new(StringComparer.Ordinal);
    private static readonly HashSet<string> ActorKeys = new(StringComparer.Ordinal);
    private static readonly HashSet<int> ActorArt = new();
    private static readonly HashSet<uint> PartyActors = new();

    private static readonly HashSet<string> SkillKeys = new(StringComparer.Ordinal);
    private static readonly List<AsyncOperationHandle<ResourceActor>> Actors = new();
    private static readonly Queue<(string Monster, bool AsItWas)> Foes = new();   // DD1's monsters that may wait in this quest, to be taught to DD2; whether an altar calls them
    private static List<string> _battles, _enemies, _classes;
    private static readonly List<AsyncOperationHandle> Heroes = new();
    private static AsyncOperationHandle<IList<CombatBeatGroup>> _beats;
    private static ThreadPriority? _priority;
    private static int _entries;
    private static ExpeditionState _expedition;
    private static bool _reported, _limited;
    private static int _jobs;
    private static float _started;
    private static double _maximumJobMs;
    private static bool _quitHooked, _quitting;
    private static bool _hurried;
    private static float _nextVisitors;

    internal static bool Ready => _expedition == null || _reported;

    internal static bool PartyReady
    {
        get
        {
            if (_expedition != null)
            {
                if (_classes == null) return Heroes.All(h => !h.IsValid() || h.IsDone);
                return false;
            }
            return true;
        }
    }

    internal static void Hurry() => _hurried = true;

    /// <summary>A fight that no quest announced (a boss called for a test): whoever comes is made ready at once, one of DD1's groups or, without one,
    /// the battle DD2 has for it.</summary>
    internal static void Expect(FightPlan plan, IReadOnlyList<string> monsters)
    {
        if (_expedition == null || plan == null) return;
        QueueArena(plan);
        if (monsters == null) QueueBattle(plan.Battle);
        foreach (string monster in monsters ?? new List<string>())
        {
            QueueFoe(monster, asItWas: false);
            Foes.Enqueue((monster, false));
        }
        (_reported, _hurried, _started) = (false, true, Time.unscaledTime);
    }

    internal static void Update(Driver driver)
    {
        if (!_quitHooked) { _quitHooked = true; Application.quitting += () => _quitting = true; }
        var expedition = driver?.Expedition;
        bool active = driver != null && driver.Phase is Phase.Embarking or Phase.Crawling or Phase.Fighting
            && expedition?.Quest != null && !expedition.Ended && Plugin.FightInPlace.Value;
        if (!active) { Clear(); return; }
        if (!ReferenceEquals(expedition, _expedition))
        {
            Clear();
            _expedition = expedition;
            _started = Time.unscaledTime;
            var quest = expedition.Quest;
            var zones = Session.Current?.Zones;
            var confession = Core.Campaign.Confessions.Of(quest);
            bool oldRoad = quest.MapName == Core.Dungeon.PlotMap.Opening && Core.Dungeon.ZoneBase.IsExtra(quest.Dungeon);
            var plans = zones?.PrewarmPlans(quest.Dungeon, quest.Difficulty, confession?.Id ?? quest.BossId).ToList() ?? new List<FightPlan>();
            var old = Altar.Boss(quest);
            QueueBeats();
            QueueScene("combat");
            _battles = new List<string>();
            _enemies = new List<string>();
            _classes = expedition.Party.Select(id => Session.Current?.Save?.Estate?.Hero(id)?.ClassId)
                .Where(id => id != null).Distinct().ToList();
            var saved = ExpeditionFight.Current(expedition);
            if (saved != null)
            {
                QueueArena(saved.Plan());
                _battles.Add("config:" + saved.BattleId);
                if (saved.Enemies != null) _enemies.AddRange(saved.Enemies);
            }
            foreach (var plan in plans)
            {
                QueueArena(plan);
                // Only the road's own bandits wait there.
                if (oldRoad) _enemies.AddRange(zones.OldRoadEnemies(plan.Kind) ?? new List<string>());
                else if (old != null && plan.Kind == FightKind.Boss) continue;      // whom the altar calls is one of DD1's groups
                else _battles.Add(plan.Battle);
            }
            if (!oldRoad && Core.Dungeon.ZoneBase.IsExtra(quest.Dungeon) && Session.Current?.Content?.Battles is { } groups)
            {
                foreach (string monster in groups.Everyone(quest.Dungeon, quest.Difficulty)) Foes.Enqueue((monster, false));
                if (old != null && expedition.Map is { } its)
                {
                    bool asItWas = DrawnFoes.AsItWas(old);
                    foreach (string monster in groups.OnMap(its, quest.Dungeon, quest.Difficulty, old.Monster)) Foes.Enqueue((monster, asItWas));
                }
            }
            else if (!Core.Campaign.CampaignRegions.IsRegion(quest.Dungeon) && expedition.Map is { } map && Session.Current?.Content?.Battles is { } set)
                foreach (string monster in set.OnMap(map, quest.Dungeon, quest.Difficulty, confession != null ? null : quest.BossId)) Foes.Enqueue((monster, false));
            Plugin.Log.LogInfo($"[combat warmup] preparing {quest.Dungeon} tier {quest.Difficulty}; no encounter rolled");
        }

        // DD1's wandering bosses are rare: theirs are read only once they may come (the torch burns out, the pack fills
        // up, an altar stands in this hall).
        if (_reported && driver.Phase == Phase.Crawling && Time.unscaledTime >= _nextVisitors)
        {
            _nextVisitors = Time.unscaledTime + 1f;
            var here = expedition.Quest;
            foreach (string visitor in driver.Crawl?.VisitorsNear() ?? new List<string>())
            {
                string battle = Session.Current?.Zones?.VisitorPlan(here.Dungeon, here.Difficulty, visitor, new Core.Rng(0))?.Battle;
                if (battle == null || BattleKeys.Contains(battle)) continue;
                QueueBattle(battle);
                _reported = false;
                _started = Time.unscaledTime;
                Plugin.Log.LogInfo($"[combat warmup] {visitor} may come: preparing {battle}");
            }
        }

        // Party actors are assigned after embark. Warm the actual skin/weapon kit as well as its base and
        // subclasses; trying a quest before the host is ready must not permanently miss its party assets.
        if (_battles != null)
        {
            try
            {
                if (LibrariesReady)
                {
                    foreach (var @class in _classes) BeginClass(@class);
                    _classes = null;
                    foreach (var enemy in _enemies) QueueActor(enemy);
                    foreach (var battle in _battles) QueueBattle(battle);
                    foreach (var (monster, asItWas) in Foes) QueueFoe(monster, asItWas);
                    _battles = (_enemies = null);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("[combat warmup] enemies load at the fight: " + ex.Message);
                _battles = (_enemies = (_classes = null));
            }
        }
        foreach (var guid in driver.Party?.Guids ?? Enumerable.Empty<uint>())
        {
            if (!PartyActors.Add(guid)) continue;
            Enqueue(delegate 
            {
                var actorInstance = Dd2Api.Actor(guid);
                if (actorInstance != null) QueueArt(ActorUtils.GetActorArtByActor(actorInstance));
            });
        }
        if (driver.Phase == Phase.Fighting)
        {
            SetPriority(null);
            return;
        }

        // Never add work to the already critical battle start, or compete with a mode switch after embark.
        if (driver.Phase == Phase.Crawling && Dd2Api.Modes?.IsChangingState() == true) return;
        if (driver.Phase == Phase.Embarking || driver.PartyStands) Wardrobe.Tick();      // some steps take a picture's time: none of them while it walks
        SetPriority(_reported || driver.Phase == Phase.Embarking ? ((ThreadPriority?)null)
            : new ThreadPriority? (_hurried ? ThreadPriority.Normal : ThreadPriority.Low));
        for (int i = Actors.Count - 1; i >= 0; i--)
        {
            var actor = Actors[i];
            if (!actor.IsValid() || actor.IsDone)
            {
                Actors.RemoveAt(i);
                if (actor.IsValid() && actor.Status == AsyncOperationStatus.Succeeded) QueueArt(actor.Result);
            }
        }
        var frame = Stopwatch.StartNew();
        for (int i = 0; i < (_hurried ? HurriedJobsPerFrame : MaximumJobsPerFrame) && Work.Count > 0; i++)
        {
            var watch = Stopwatch.StartNew();
            try { Work.Dequeue()(); }
            catch (Exception ex2) { Plugin.Log.LogWarning("[combat warmup] asset skipped: " + ex2.Message); }
            _maximumJobMs = Math.Max(_maximumJobMs, watch.Elapsed.TotalMilliseconds);
            if (frame.Elapsed.TotalMilliseconds >= (_hurried ? HurriedMilliseconds : FrameBudgetMilliseconds)) break;
        }
        if (!_reported && _battles == null && Work.Count == 0 && Actors.Count == 0
            && Handles.All(h => !h.IsValid() || h.IsDone))
        {
            // The bodies are here: now DD1's monsters step into them, one in a picture while the party walks.
            while (Foes.Count > 0)
            {
                var (monster, asItWas) = Foes.Dequeue();
                Teach(monster, asItWas);
                if (!_hurried || frame.Elapsed.TotalMilliseconds >= HurriedMilliseconds) return;
            }
            if (Work.Count > 0) return;
            _reported = true;
            _hurried = false;
            SetPriority(null);
            int failed = Handles.Count(h => h.IsValid() && h.Status == AsyncOperationStatus.Failed);
            Plugin.Log.LogInfo($"[combat warmup] ready after {(Time.unscaledTime - _started) * 1000f:0} ms; {ActorKeys.Count} actors, "
                + $"{Holds.Count} assets, {_entries} database entries, {SceneKeys.Count} scene dependency sets, {failed} failed, max dispatch {_maximumJobMs:0.00} ms");
        }
    }

    private static void SetPriority(ThreadPriority? wanted)
    {
        if (wanted == null && _priority == null) return;
        _priority ??= Application.backgroundLoadingPriority;
        var now = wanted ?? _priority.Value;
        if (Application.backgroundLoadingPriority != now) Application.backgroundLoadingPriority = now;
        if (wanted == null) _priority = null;
    }

    private static bool LibrariesReady
    {
        get
        {
            var tables = LibraryBattleConfigurationTables.LibraryBattleConfigurationTablesInstance;
            if (tables is not null && tables != null && tables.IsInitializationFinished()
                && SingletonMonoBehaviour<Library<string, BattleConfigurationDefinition>>.HasInstance()
                && SingletonMonoBehaviour<Library<string,
                BattleConfigurationDefinition>>.Instance.IsInitializationFinished()
                && Database<ResourceDatabaseActors, ResourceActor>.Open)
                return Database<ResourceDatabaseSkills, ResourceSkillBase>.Open;
            return false;
        }
    }

    private static class Database<TDatabase, TResource> where TDatabase : class, new() where TResource : UnityEngine.Object
    {
        private static readonly AccessTools.FieldRef<ResourceDatabaseAddressable<TDatabase, TResource>, Dictionary<string,
            IResourceLocation>> Field = AccessTools.FieldRefAccess<ResourceDatabaseAddressable<TDatabase, TResource>,
            Dictionary<string, IResourceLocation>>("m_ResourceLocationDictionary");

        private static Dictionary<string, IResourceLocation> Locations
        {
            get
            {
                if (!Singleton<TDatabase>.HasInstance()
                    || !(Singleton<TDatabase>.Instance is ResourceDatabaseAddressable<TDatabase, TResource> database))
                    return null;
                return Field(database);
            }
        }

        internal static bool Open => Locations != null;

        internal static bool Begin(string id, out AsyncOperationHandle<TResource> handle)
        {
            handle = default;
            if (!string.IsNullOrEmpty(id))
            {
                Dictionary<string, IResourceLocation> locations = Locations;
                if (locations != null && locations.TryGetValue(id, out var location))
                {
                    var manager = Singleton<AddressableReferencesManager>.Instance;
                    if (!manager.TryGetLoadingHandleByKey((object)location.InternalId, out handle))
                    {
                        handle = Addressables.LoadAssetAsync<TResource>(location);
                        manager.RegisterLoadingHandleByKey(location.InternalId, handle);
                    }
                    Handles.Add(handle);
                    _entries++;
                    return true;
                }
            }
            return false;
        }
    }

    private static void QueueBeats()
    {
        if (!_beats.IsValid())
        {
            Enqueue(delegate 
            {
                _beats = Addressables.LoadAssetsAsync<CombatBeatGroup>("CombatBeats", null);
                Handles.Add(_beats);
            });
        }
    }

    private static void Enqueue(Action job)
    {
        if (_jobs++ < MaximumJobs) { Work.Enqueue(job); _reported = false; }
        else Limited();
    }

    private static void Limited()
    {
        if (_limited) return;
        _limited = true;
        Plugin.Log.LogWarning("[combat warmup] asset limit reached; remaining assets load normally at the fight");
    }

    /// <summary>The arena this fight in place will take (see Dd2Combat.Start).</summary>
    private static void QueueArena(FightPlan plan) =>
        QueueScene(plan.ArenasToLoad(inPlace: true).FirstOrDefault(Dd2Combat.ArenaExists));

    private static void QueueScene(string key)
    {
        if (string.IsNullOrEmpty(key) || !SceneKeys.Add(key)) return;
        Enqueue(() =>
        {
            // Loading dependencies opens the local bundles, without scene activation/Awake or blocking Unity's
            // async queue with an unactivated scene. Hold the operation until this expedition ends.
            if (!NativeAssets.Knows(key)) return;
            var handle = Addressables.DownloadDependenciesAsync(key, autoReleaseHandle: false);
            Dependencies.Add(handle);
            Handles.Add(handle);
        });
    }

    private static void QueueBattle(string reference)
    {
        if (string.IsNullOrEmpty(reference) || !BattleKeys.Add(reference)) return;
        Enqueue(() =>
        {
            int colon = reference.IndexOf(':');
            string id = reference.Substring(colon + 1);
            if (reference.StartsWith("table:", StringComparison.Ordinal))
            {
                var alternatives = new HashSet<string>();
                LibraryBattleConfigurationTables.CollectAllPossibleConfigurations(id, isValidOnly: false, alternatives);
                foreach (string candidate in alternatives.OrderBy(x => x, StringComparer.Ordinal)) QueueBattle("config:" + candidate);
                return;
            }
            var library = SingletonMonoBehaviour<Library<string, BattleConfigurationDefinition>>.Instance;
            if (library == null || !library.GetHasLibraryKey(id)) return;
            var battle = library.GetLibraryElement(id);
            foreach (string actor in battle.m_EnemyActors.Concat(battle.m_PlayerActors)) QueueActor(actor);
            if (!string.IsNullOrEmpty(battle.m_BackgroundSceneOverride)) QueueScene(battle.m_BackgroundSceneOverride);
        });
    }

    private static void BeginClass(string id)
    {
        bool num = id == "sir_vilhelm";
        bool dd1 = RecruitClasses.IsDd1Only(id);
        string actor = num ? "crusader" : (dd1 ? "hellion" : id);
        if (ActorKeys.Add(actor) && Database<ResourceDatabaseActors, ResourceActor>.Begin(actor, out var handle))
        {
            Actors.Add(handle);
            Heroes.Add(handle);
        }
        foreach (var skill in num ? SoulsHeroClasses.BorrowedSkills
            : (dd1 ? Dd1HeroClasses.BorrowedSkills(id) : Enumerable.Empty<string>()))
        {
            if (SkillKeys.Add(skill) && Database<ResourceDatabaseSkills, ResourceSkillBase>.Begin(skill, out var borrowed))
                Heroes.Add(borrowed);
        }
    }

    private static void QueueActor(string id)
    {
        if (string.IsNullOrEmpty(id) || !ActorKeys.Add(id)) return;
        Enqueue(delegate 
        {
            if (Database<ResourceDatabaseActors, ResourceActor>.Begin(id, out var handle)) Actors.Add(handle);
        });
    }

    private static void QueueFoe(string monster, bool asItWas)
    {
        if (Dd1FoeClasses.Body(monster) is not { } body) return;
        QueueBody(monster);
        DrawnFoes.Expect(monster, body, asItWas);
    }

    /// <summary>The body one of DD1's monsters has in DD2, and the one its corpse has.</summary>
    private static void QueueBody(string monster)
    {
        if (Dd1FoeClasses.Body(monster) is not { } body) return;
        QueueActor(body.Of);
        QueueActor(body.Corpse);
    }

    private static void Teach(string monster, bool asItWas)
    {
        string id = Dd1FoeClasses.Body(monster) == null ? null : Dd1FoeClasses.ClassOf(monster);
        if (id == null || !Dd1FoeClasses.Ensure(id) || Dd1FoeClasses.Of(id) is not { } foe) return;
        foreach (string called in foe.Calls) QueueBody(called);
        DrawnFoes.Expect(foe, asItWas);
    }

    private static void QueueArt(IResourceActorArt art)
    {
        if (art == null || art is not UnityEngine.Object resource || !ActorArt.Add(resource.GetInstanceID())) return;
        Enqueue(() =>
        {
            Lease(art.PrefabReference);
            if (art is not IResourceActorAccessor accessor || accessor.BaseResourceActor == null) return;
            var actor = accessor.BaseResourceActor;
            // ActorBhv.AddResource loads these even for a hero already drawn in the corridor. Preparing only the
            // visible prefab leaves its death/subclass assets cold and still delays WaitForActorsToLoad.
            if (!ReferenceEquals(actor, art)) QueueArt(actor);
            QueueArt(actor.m_ParentClass);
            QueueArt(actor.m_DeathClassResource);
            foreach (var child in actor.m_SubClasses) QueueArt(child);
            foreach (var joined in actor.ConjoinedActors) QueueArt(joined);
            foreach (var skill in actor.m_StartingCombatSkills.Concat(actor.m_AdditionalCombatSkills)
                .Concat(actor.m_ActOutSkills).Concat(new[] { actor.m_RiposteSkill }).Where(s => s != null))
                Enqueue(() => QueueSkill(skill, accessor));
        });
    }

    private static void QueueSkill(ResourceSkillBase skill, IResourceActorAccessor actor)
    {
        string id = skill.GetSkillId();
        if (id != null && SkillKeys.Add(id)) Database<ResourceDatabaseSkills, ResourceSkillBase>.Begin(id, out var _);
        if (skill is not ResourceZoomInSkill { m_TimelineSequence: { } timeline }) return;
        foreach (var track in timeline.GetOutputTracks().OfType<AnimationTrack>())
            foreach (var clip in track.GetClips())
                if (clip.asset is AnimationOverridePlayableAsset animation)
                {
                    var reference = animation.GetAnimationClipReference(actor);
                    if (reference != null) Enqueue(() => Lease(reference));
                }
    }

    private static void Lease<T>(AssetReferenceT<T> reference) where T : UnityEngine.Object
    {
        if (reference == null || !reference.RuntimeKeyIsValid()) return;
        if (Holds.Count >= MaximumAssets) { Limited(); return; }
        var manager = Singleton<AddressableReferencesManager>.Instance;
        object key = reference.RuntimeKey;
        if (!Holds.Acquire(key, () => manager.AddPreload<T>(key), () => manager.RemovePreload(key))) return;
        if (manager.TryGetLoadingHandleByKey<T>(reference.RuntimeKey, out var handle) && handle.IsValid()) Handles.Add(handle);
    }

    internal static void NoteFightRequested()
    {
        int pending = Handles.Count(h => h.IsValid() && !h.IsDone);
        Plugin.Log.LogInfo($"[combat warmup] fight requested with {Holds.Count} held assets; {Work.Count} jobs/{pending} loads pending");
    }

    internal static void Clear()
    {
        if (!_quitting) Wardrobe.Clear();
        if (_expedition == null && Holds.Count == 0 && Handles.Count == 0) return;
        // At application exit DD2 has torn Addressables down before Driver.OnDestroy, so every release would only
        // throw (one warning per asset whose last hold this was). The process frees the memory: forget the holds.
        int count = _quitting ? Holds.Abandon() : Holds.Count;
        if (!_quitting)
        {
            Holds.Clear(e => Plugin.Log.LogWarning("[combat warmup] release: " + e.Message));
            // Prefab/clip handles belong to DD2's manager; only our own dependency-operation handles are released here.
            foreach (var handle in Dependencies)
                if (handle.IsValid())
                    try { Addressables.Release(handle); }
                    catch (Exception e) { Plugin.Log.LogWarning("[combat warmup] dependencies release: " + e.Message); }
        }
        Handles.Clear(); Dependencies.Clear(); Work.Clear(); SceneKeys.Clear(); BattleKeys.Clear(); ActorKeys.Clear();
        SkillKeys.Clear();
        ActorArt.Clear(); PartyActors.Clear();         Actors.Clear();
        Heroes.Clear();
        Foes.Clear();
        _battles = (_enemies = (_classes = null));
_expedition = null;         _reported = (_limited = (_hurried = false));
        _jobs = (_entries = 0);
_maximumJobMs = 0;
        if (!_quitting) SetPriority(null);
        Plugin.Log.LogInfo(_quitting ? $"[combat warmup] application exit: {count} asset holds left to the process"
            : $"[combat warmup] released {count} owned asset holds; 0 retained");
    }
}

[HarmonyPatch(typeof(Driver), "Update")]
internal static class PrepareCombatAssetsDuringExpedition
{
    private static void Postfix(Driver __instance) => CombatAssetPrewarm.Update(__instance);
}

[HarmonyPatch(typeof(Driver), "OnDestroy")]
internal static class ReleasePreparedCombatAssetsWithDriver
{
    private static void Prefix() => CombatAssetPrewarm.Clear();
}
