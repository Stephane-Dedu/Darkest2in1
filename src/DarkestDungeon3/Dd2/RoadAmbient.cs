using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// The road's ambient light stays on everyone while a fight stands in front of the party's own scene. DD2's arenas bring
/// their own (green in the Tangle, none at all in the bare one), and the scenes it changes through on the way have
/// another: the shadows on the same hero changed twice at every fight.
/// </summary>
internal static class RoadAmbient
{
    private static SphericalHarmonicsL2 _road;
    private static AmbientMode _was;
    private static int _held;
    private static bool _known;

    internal static void Tick()
    {
        if (Dd2Combat.InFight)
        {
            if (Dd2Combat.InPlace && _known) Hold();
            return;
        }
        if (_held != 0 && _held == SceneManager.GetActiveScene().handle) RenderSettings.ambientMode = _was;
        _held = 0;
        if (Driver.Instance is { Phase: Phase.Crawling })
        {
            _road = RenderSettings.ambientProbe;
            _known = true;
        }
    }

    // DD2 sets the light of a scene once it is loaded, some of it frames later.
    private static void Hold()
    {
        var now = RenderSettings.ambientProbe;
        if (Mathf.Abs(now[0, 0] - _road[0, 0]) + Mathf.Abs(now[1, 0] - _road[1, 0]) + Mathf.Abs(now[2, 0] - _road[2, 0]) < 0.003f) return;
        int scene = SceneManager.GetActiveScene().handle;
        if (_held != scene) _was = RenderSettings.ambientMode;
        _held = scene;
        RenderSettings.ambientMode = AmbientMode.Custom;
        RenderSettings.ambientProbe = _road;
    }
}
