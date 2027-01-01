using System.Collections.Generic;
using Assets.Code.Actor;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace DarkestDungeon3.Dd2;

/// <summary>The wax seal with its ribbon that DD2 gives every hero path, read from the owned hero resources outside a run.</summary>
internal static class HeroSeals
{
    private static readonly Dictionary<string, Sprite> Seals = new();

    /// <summary>The path's seal, or null while it loads and for the paths without one (every class's Wanderer).</summary>
    public static Sprite Get(string pathId)
    {
        if (string.IsNullOrEmpty(pathId)) return null;
        if (Seals.TryGetValue(pathId, out var seal)) return seal;
        if (NativeAssets.Owned<ResourceActorPath>() is not { } all) return null;
        Seals[pathId] = null;
        if (!all.TryGetValue(pathId, out var location)) return null;
        Addressables.LoadAssetAsync<ResourceActorPath>(location).Completed += op =>
        {
            if (op.Status == AsyncOperationStatus.Succeeded && op.Result != null) Seals[pathId] = op.Result.m_SealIcon;
            else Plugin.Log.LogWarning("[paths] no seal for " + pathId);
        };
        return null;
    }
}
