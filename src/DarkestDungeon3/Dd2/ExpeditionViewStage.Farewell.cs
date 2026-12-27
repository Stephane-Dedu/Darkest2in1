using System;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>The last the party saw of the place, as sharp as the road showed it: the page that tells what came home lies
/// over it. The scene itself is gone by then.</summary>
internal sealed partial class ExpeditionViewStage
{
    private RenderTexture _farewell;

    internal Texture Farewell => _farewell != null && _farewell.IsCreated() ? _farewell : null;

    /// <summary>Call it before the expedition ends, while the place still stands.</summary>
    internal void KeepFarewell(ExpeditionState exp)
    {
        ReleaseFarewell();
        if ((TextureFor(exp) ?? FightTexture) is not RenderTexture seen) return;
        try
        {
            _farewell = new RenderTexture(seen.width, seen.height, 0, seen.graphicsFormat) { name = "DD3 last sight of the place" };
            Graphics.Blit(seen, _farewell);
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("[expedition3d] no last sight of the place: " + ex.Message);
            ReleaseFarewell();
        }
    }

    private void TickFarewell(Phase? phase)
    {
        if (_farewell != null && phase is Phase.Hamlet or Phase.Embarking or Phase.Off) ReleaseFarewell();
    }

    private void ReleaseFarewell()
    {
        if (_farewell == null) return;
        _farewell.Release();
        Destroy(_farewell);
        _farewell = null;
    }
}
