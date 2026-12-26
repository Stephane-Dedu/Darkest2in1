using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Dd2;

/// <summary>A warmup owns one counted hold per asset key. Native combat may independently hold the same key;
/// ending this warmup releases only the matching acquisitions, including when a request is still loading.</summary>
internal sealed class AssetPrewarmLeases
{
    private readonly Dictionary<object, Action> _release = new();
    public int Count => _release.Count;

    public bool Acquire(object key, Action acquire, Action release)
    {
        if (key == null || _release.ContainsKey(key)) return false;
        acquire();
        _release.Add(key, release);
        return true;
    }

    /// <summary>Forget every hold without releasing it. Only for application exit: DD2 has already torn down
    /// Addressables by then, so a release can only throw, and the process frees the memory anyway.</summary>
    public int Abandon()
    {
        int count = _release.Count;
        _release.Clear();
        return count;
    }

    public void Clear(Action<Exception> onError)
    {
        var releases = _release.Values.ToArray();
        _release.Clear();
        foreach (var release in releases)
            try { release(); }
            catch (Exception e) { onError?.Invoke(e); }
    }
}
