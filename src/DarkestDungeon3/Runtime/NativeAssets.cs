using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Assets.Code.DLC;
using Assets.Code.Platform;
using Assets.Code.Utils;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;

namespace DarkestDungeon3.Runtime;

/// <summary>
/// DD2's own assets, by the path they have in its project. Most have only a number for an address, so its whole catalogue has to be gone through:
/// 60,000 things under 280,000 entries, which takes longer than a picture may. It is done once, beside the game.
/// </summary>
internal static class NativeAssets
{
    // The game's catalogue, and any that one of its mods brings.
    private static readonly Dictionary<IResourceLocator, Task<Dictionary<Type, Dictionary<string, IResourceLocation>>>> Catalogues = new();

    private static class Search<T>
    {
        internal static Task<Dictionary<string, IResourceLocation>> Running;
    }

    /// <summary>DD2 has opened its catalogue.</summary>
    internal static bool Open => Addressables.ResourceLocators.Any();

    /// <summary>DD2 has something at this very address: a scene by its name, for one.</summary>
    internal static bool Knows(string address) =>
        Addressables.ResourceLocators.Any(catalogue => catalogue.Locate(address, null, out var here) && here.Count > 0);

    /// <summary>Begins to go through the catalogue, so that nobody has to wait for it later.</summary>
    internal static void Prepare()
    {
        foreach (var catalogue in Addressables.ResourceLocators)
            if (!Catalogues.ContainsKey(catalogue)) Catalogues.Add(catalogue, Task.Run(() => Read(catalogue)));
    }

    private static Dictionary<Type, Dictionary<string, IResourceLocation>> Read(IResourceLocator catalogue)
    {
        var all = new Dictionary<Type, Dictionary<string, IResourceLocation>>();
        var seen = new HashSet<IResourceLocation>();      // each thing stands there under its address, its number and its labels
        foreach (var key in catalogue.Keys)
        {
            if (!catalogue.Locate(key, null, out var here)) continue;
            foreach (var location in here)
            {
                if (!seen.Add(location) || location.ResourceType == null) continue;
                if (!all.TryGetValue(location.ResourceType, out var kind))
                    all.Add(location.ResourceType, kind = new Dictionary<string, IResourceLocation>(StringComparer.OrdinalIgnoreCase));
                kind[location.InternalId] = location;
            }
        }
        return all;
    }

    /// <summary>Where the thing of exactly this kind at this path lies, or null.</summary>
    internal static IResourceLocation Find<T>(string path) where T : UnityEngine.Object
    {
        foreach (var catalogue in Addressables.ResourceLocators)
            if (catalogue.Locate(path, typeof(T), out var direct) && direct.Count > 0) return direct[0];
        Prepare();
        IResourceLocation found = null;
        foreach (var catalogue in Addressables.ResourceLocators)
            if (Catalogues[catalogue].GetAwaiter().GetResult().TryGetValue(typeof(T), out var kind) && kind.TryGetValue(path, out var location))
                found = location;
        return found;
    }

    internal static AsyncOperationHandle<T> Load<T>(string path) where T : UnityEngine.Object =>
        Find<T>(path) is { } found ? Addressables.LoadAssetAsync<T>(found) : Addressables.LoadAssetAsync<T>(path);

    /// <summary>Everything of one kind in the game and in the DLC the player owns, by its name. Null while that is looked up, beside the game too.</summary>
    internal static Dictionary<string, IResourceLocation> Owned<T>() where T : UnityEngine.Object
    {
        if (Search<T>.Running is not { } search)
        {
            var dlc = DLCManager.Instance;
            var platform = PlatformMgr.Instance;
            if (dlc == null || platform == null) return null;
            var labels = dlc.GetAllOwnedDLCLabels(platform.IsForceLoadDLC());
            if (!labels.Any(Knows)) return null;
            var catalogues = Addressables.ResourceLocators.ToArray();
            Search<T>.Running = search = Task.Run(() => Named<T>(labels, catalogues));
        }
        if (!search.IsCompleted) return null;
        if (search.IsFaulted) Search<T>.Running = null;        // the next question tries again
        return search.GetAwaiter().GetResult();
    }

    private static Dictionary<string, IResourceLocation> Named<T>(List<string> labels, IResourceLocator[] catalogues)
    {
        var things = new Dictionary<string, IResourceLocation>();
        var seen = new HashSet<IResourceLocation>();
        foreach (string label in labels)
            foreach (var catalogue in catalogues)
                if (catalogue.Locate(label, typeof(T), out var here))
                    foreach (var location in here)
                        if (seen.Add(location) && location.TryGetAssetName(out string name)) things[name] = location;
        Plugin.Log.LogInfo($"[assets] {things.Count} of DD2's {typeof(T).Name} are there for the player");
        return things;
    }
}
