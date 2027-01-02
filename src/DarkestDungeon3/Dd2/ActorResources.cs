using System.Collections.Generic;
using Assets.Code.Actor;
using Assets.Code.Utils;
using DarkestDungeon3.Runtime;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// DD2's hero resources (portraits, story art) by class id. During a run DD2's own ResourceDatabaseActors has
/// them; at the main menu (where our Hamlet lives) that database doesn't exist, so we find the same addressable
/// locations it would (ResourceActor assets under the owned DLC labels) and load the few we need ourselves.
/// </summary>
internal static class ActorResources
{
    private static readonly Dictionary<string, ResourceActor> Loaded = new();
    private static readonly HashSet<string> Loading = new();
    private static readonly HashSet<string> Finished = new();

    public static bool IsFinished(string classId)
    {
        if (classId == Core.Campaign.Town.ExperimentalHeroes.Vilhelm) classId=Core.Campaign.Town.ExperimentalHeroes.VilhelmDonor;
        return Loaded.ContainsKey(classId) || Finished.Contains(classId);
    }

    public static void RetryFailures()
    {
        foreach (string id in Finished) if (!Loaded.ContainsKey(id)) Loading.Remove(id);
        Finished.Clear();
    }

    /// <summary>The class's ResourceActor, or null while it loads.</summary>
    public static ResourceActor Get(string classId)
    {
        if (classId == Core.Campaign.Town.ExperimentalHeroes.Vilhelm) classId = Core.Campaign.Town.ExperimentalHeroes.VilhelmDonor;
        if (string.IsNullOrEmpty(classId)) return null;
        if (Singleton<ResourceDatabaseActors>.HasInstance())
        {
            try
            {
                var res = Singleton<ResourceDatabaseActors>.Instance.GetResource(classId, isErrorValid: false);
                // Keep addressable-owned menu resources separate from DD2's run-owned database lifetime.
                if (res != null) return res;
            }
            catch (System.Exception e) { Plugin.Log.LogWarning($"[actors] {classId}: {e.Message}"); }
        }
        if (Core.Campaign.Town.RecruitClasses.IsDd1Only(classId)) return null;      // DD2 has none of theirs outside a run
        if (Loaded.TryGetValue(classId, out var actor) && actor != null) return actor;
        if (NativeAssets.Owned<ResourceActor>() is not { } all) return null;
        if (Loading.Add(classId))
        {
            if (!all.TryGetValue(classId, out var location))
            {
                Plugin.Log.LogWarning($"[actors] no ResourceActor named {classId}");
                Finished.Add(classId);
                return null;
            }
            var handle = Addressables.LoadAssetAsync<ResourceActor>(location);
            handle.Completed += op =>
            {
                if (op.Status == AsyncOperationStatus.Succeeded && op.Result != null) Loaded[classId] = op.Result;
                else
                {
                    Plugin.Log.LogWarning($"[actors] {classId} failed to load: {op.OperationException?.Message}");
                    Addressables.Release(op);
                }
                Finished.Add(classId);
            };
        }
        return null;
    }

    /// <summary>Whether DD2's owned resources include this class (a DLC hero); null until they are known.</summary>
    public static bool? Has(string classId)
    {
        if (classId == Core.Campaign.Town.ExperimentalHeroes.Vilhelm)
        {
            if (!System.IO.File.Exists(SoulsHeroClasses.ModelPath)) return false;
            classId = Core.Campaign.Town.ExperimentalHeroes.VilhelmDonor;
        }
        if (NativeAssets.Owned<ResourceActor>() is not { } all) return null;
        return classId != null && all.ContainsKey(classId);
    }
}
