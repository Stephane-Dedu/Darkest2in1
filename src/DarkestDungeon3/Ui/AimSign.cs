using System.Collections.Generic;
using Assets.Code.Combat;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>DD1's red light on the ranks something will come down on at the end of the round (the Prophet's stones). It stands
/// on the place, not on the hero: whoever changes places leaves it to somebody else.</summary>
internal static class AimSign
{
    private const float Wide = 175f, High = 688f;       // DD1's picture, drawn for a page like ours
    private static readonly List<Vector3> Places = new();
    private static float _since;
    private static bool _told;

    internal static void Over(CombatActorBhv hero)
    {
        if (Places.Count == 0) _since = Time.unscaledTime;
        if (hero != null) Places.Add(hero.transform.position);
        if (_told) return;
        _told = true;
        Gui.Announce("Stone will come down where the red light stands", 3.2f);
    }

    /// <summary>It has come down, or the fight is another one.</summary>
    internal static void Forget(bool anotherFight = false)
    {
        Places.Clear();
        if (anotherFight) _told = false;
    }

    internal static void Draw()
    {
        if (Event.current.type != EventType.Repaint || Places.Count == 0) return;
        if (Art.Overlay("rank_target_enemy.png") is not { } light) return;
        float age = Time.unscaledTime - _since;
        var old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, old.a * Mathf.Clamp01(age / .5f) * (.82f + .18f * Mathf.Sin(age * 2.6f)));
        foreach (var place in Places)
        {
            if (FightTalk.OnPage(place) is not { } feet) continue;
            var shaft = new Rect(feet.x - Wide / 2f, feet.y - High + 60f, Wide, High);
            GUI.DrawTexture(shaft, light);
            GUI.DrawTexture(shaft, light);                          // DD1's ruins are blue; where everything is red it has to be a stronger one
            var before = GUI.color;
            GUI.color = new Color(1f, .13f, .07f, before.a * .8f);
            GUI.DrawTexture(new Rect(feet.x - 118f, feet.y - 26f, 236f, 62f), Pool);
            GUI.color = before;
        }
        GUI.color = old;
    }

    private static Texture2D _pool;

    // Where the light meets the ground: bright in the middle and at its edge.
    private static Texture2D Pool
    {
        get
        {
            if (_pool != null) return _pool;
            const int size = 96;
            var dots = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float out1 = Mathf.Sqrt((x - 47.5f) * (x - 47.5f) + (y - 47.5f) * (y - 47.5f)) / 47.5f;
                    float inside = Mathf.Clamp01(1f - out1) * .75f, edge = Mathf.Clamp01(1f - Mathf.Abs(out1 - .86f) / .11f);
                    dots[y * size + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(inside + edge * .7f)));
                }
            _pool = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false) { name = "DD3 aimed at", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            _pool.SetPixels32(dots);
            _pool.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return _pool;
        }
    }
}
