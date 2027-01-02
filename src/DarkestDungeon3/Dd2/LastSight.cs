using System;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>The last the party saw of a place, as sharp as the road showed it: the page that tells what came home lies over it. The scene itself is
/// gone by then.</summary>
internal sealed class LastSight
{
    private RenderTexture _kept;

    internal Texture Picture => _kept != null && _kept.IsCreated() ? _kept : null;

    /// <summary>Call it while the place still stands.</summary>
    internal void Keep(RenderTexture seen)
    {
        Release();
        if (seen == null) return;
        try
        {
            _kept = new RenderTexture(seen.width, seen.height, 0, seen.graphicsFormat) { name = "DD3 last sight of the place" };
            Graphics.Blit(seen, _kept);
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("[expedition3d] no last sight of the place: " + ex.Message);
            Release();
        }
    }

    internal void Release()
    {
        if (_kept == null) return;
        _kept.Release();
        UnityEngine.Object.Destroy(_kept);
        _kept = null;
    }
}
