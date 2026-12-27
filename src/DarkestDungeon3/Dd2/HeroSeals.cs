using System.Collections;
using System.Collections.Generic;
using Assets.Code.Actor;
using Assets.Code.DLC;
using Assets.Code.Platform;
using Assets.Code.Utils;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;

namespace DarkestDungeon3.Dd2;

/// <summary>The wax seal with its ribbon that DD2 gives every hero path, read from the owned hero resources outside a run.</summary>
internal static class HeroSeals
{
    private static Dictionary<string, IResourceLocation> _locations;
    private static bool _locating;
    private static readonly Dictionary<string, Sprite> Seals = new();

    /// <summary>The path's seal, or null while it loads and for the paths without one (every class's Wanderer).</summary>
    public static Sprite Get(string pathId)
    {
        if (string.IsNullOrEmpty(pathId)) return null;
        if (Seals.TryGetValue(pathId, out var seal)) return seal;
        if (_locations == null) { FindLocations(); return null; }
        Seals[pathId] = null;
        if (!_locations.TryGetValue(pathId, out var location)) return null;
        Addressables.LoadAssetAsync<ResourceActorPath>(location).Completed += op =>
        {
            if (op.Status == AsyncOperationStatus.Succeeded && op.Result != null) Seals[pathId] = op.Result.m_SealIcon;
            else Plugin.Log.LogWarning("[paths] no seal for " + pathId);
        };
        return null;
    }

    private static void FindLocations()
    {
        var dlc = DLCManager.Instance;
        var platform = PlatformMgr.Instance;
        if (_locating || dlc == null || platform == null) return;
        _locating = true;
        Addressables.LoadResourceLocationsAsync((IEnumerable)dlc.GetAllOwnedDLCLabels(platform.IsForceLoadDLC()), Addressables.MergeMode.Union,
            typeof(ResourceActorPath)).Completed += op =>
        {
            _locations = new Dictionary<string, IResourceLocation>();
            if (op.Status == AsyncOperationStatus.Succeeded)
                foreach (var location in op.Result)
                    if (location.TryGetAssetName(out var name)) _locations[name] = location;
            Addressables.Release(op);
        };
    }
}
