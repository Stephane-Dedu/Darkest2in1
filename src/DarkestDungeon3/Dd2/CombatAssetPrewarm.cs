using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Animation.Timeline;
using Assets.Code.Combat.BattleConfiguration;
using Assets.Code.Game;
using Assets.Code.Library;
using Assets.Code.Resource;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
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
    private const int MaximumAssets = 1536;
    private const int MaximumJobs = 4096;
    private const double FrameBudgetMilliseconds = 2;
    private static readonly Queue<Action> Work = new();
    private static readonly AssetPrewarmLeases Holds = new();
    private static readonly List<AsyncOperationHandle> Handles = new();
    private static readonly List<AsyncOperationHandle> Dependencies = new();
    private static readonly HashSet<string> SceneKeys = new(StringComparer.Ordinal);
    private static readonly HashSet<string> BattleKeys = new(StringComparer.Ordinal);
    private static readonly HashSet<string> ActorKeys = new(StringComparer.Ordinal);
    private static readonly HashSet<int> ActorArt = new();
    private static readonly HashSet<uint> PartyActors = new();
    private static ExpeditionState _expedition;
    private static bool _reported, _limited;
    private static int _jobs;
    private static float _started;
    private static double _maximumJobMs;
    private static bool _quitHooked, _quitting;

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
            var plans = Session.Current?.Zones?.PrewarmPlans(quest.Dungeon, quest.Difficulty, quest.BossId).ToList();
            if (plans != null)
            {
                QueueScene("combat");
                foreach (var plan in plans)
                {
                    foreach (string arena in plan.Arenas) QueueScene(arena);
                    QueueBattle(plan.Battle);
                }
            }
            Plugin.Log.LogInfo($"[combat warmup] preparing {quest.Dungeon} tier {quest.Difficulty}; no encounter rolled");
        }

        // Party actors are assigned after embark. Warm the actual skin/weapon kit as well as its base and
        // subclasses; trying a quest before the host is ready must not permanently miss its party assets.
        foreach (uint guid in driver.Party?.Guids ?? Enumerable.Empty<uint>())
        {
            if (!PartyActors.Add(guid)) continue;
            Enqueue(() =>
            {
                var actor = Dd2Api.Actor(guid);
                if (actor != null) QueueArt(ActorUtils.GetActorArtByActor(actor));
            });
        }

        // Never add work to the already critical battle start, or compete with a mode switch after embark.
        if (driver.Phase == Phase.Fighting || driver.Phase == Phase.Crawling && Dd2Api.Modes?.IsChangingState() == true) return;
        var frame = Stopwatch.StartNew();
        for (int i = 0; i < MaximumJobsPerFrame && Work.Count > 0; i++)
        {
            var watch = Stopwatch.StartNew();
            try { Work.Dequeue()(); }
            catch (Exception e) { Plugin.Log.LogWarning("[combat warmup] asset skipped: " + e.Message); }
            _maximumJobMs = Math.Max(_maximumJobMs, watch.Elapsed.TotalMilliseconds);
            if (frame.Elapsed.TotalMilliseconds >= FrameBudgetMilliseconds) break;
        }
        if (!_reported && Work.Count == 0 && Handles.All(h => !h.IsValid() || h.IsDone))
        {
            _reported = true;
            int failed = Handles.Count(h => h.IsValid() && h.Status == AsyncOperationStatus.Failed);
            Plugin.Log.LogInfo($"[combat warmup] ready after {(Time.unscaledTime - _started) * 1000f:0} ms; " +
                $"{Holds.Count} assets, {SceneKeys.Count} scene dependency sets, {failed} failed, max dispatch {_maximumJobMs:0.00} ms");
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

    private static void QueueScene(string key)
    {
        if (string.IsNullOrEmpty(key) || !SceneKeys.Add(key)) return;
        Enqueue(() =>
        {
            // Loading dependencies opens the local bundles, without scene activation/Awake or blocking Unity's
            // async queue with an unactivated scene. Hold the operation until this expedition ends.
            if (!Addressables.ResourceLocators.Any(locator => locator.Locate(key, null, out var locations) && locations.Count > 0)) return;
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

    private static void QueueActor(string id)
    {
        if (string.IsNullOrEmpty(id) || !ActorKeys.Add(id)) return;
        Enqueue(() => QueueArt(ActorUtils.GetActorArtById(id)));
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
        ActorArt.Clear(); PartyActors.Clear(); _expedition = null; _reported = _limited = false; _jobs = 0; _maximumJobMs = 0;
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
