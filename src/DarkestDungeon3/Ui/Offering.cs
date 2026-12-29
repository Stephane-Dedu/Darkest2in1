using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Code.Combat;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>"Come Unto Your Maker": the heart of the world asks for one of the party, and as in DD1 it is the player who says which one goes.
/// The fight stands still until somebody was named.</summary>
internal static class Offering
{
    private const float Wide = 188f, High = 380f, Appear = .5f;
    private static List<(uint Guid, string Name, CombatActorBhv Figure)> _party;
    private static Action<uint> _then;
    private static float _since;

    /// <summary>It has asked and nobody has been named.</summary>
    internal static bool Open => _then != null;

    /// <summary>Asks for one of these. False when none of them is there to be seen, and nobody can be asked.</summary>
    internal static bool Ask(IEnumerable<uint> heroes, Action<uint> then)
    {
        var party = heroes.Select(guid => (guid, Name: Dd1Stress.NameOf(guid), Figure: Dd2Figures.Fighting.FirstOrDefault(f => f != null && f.GetActorGuid() == guid))).Where(h => h.Figure != null).ToList();
        if (party.Count == 0) return false;
        (_party, _then, _since) = (party, then, Time.unscaledTime);
        return true;
    }

    internal static void Forget() => (_party, _then) = (null, null);

    internal static void Draw()
    {
        if (!Open) return;
        float seen = Mathf.Clamp01((Time.unscaledTime - _since) / Appear);
        var old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, old.a * seen);
        if (Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(0f, 0f, 1920f, 330f), Shade);
        Gui.Text(new Rect(360f, 62f, 1200f, 76f), "Come Unto Your Maker", 62f, new Color(.86f, .16f, .10f), TextAnchor.MiddleCenter, heading: true);
        Gui.Text(new Rect(360f, 140f, 1200f, 44f), "It will have one of them. Say who goes.", 28f, Gui.Dd1Text, TextAnchor.MiddleCenter);
        foreach (var (guid, name, figure) in _party)
        {
            if (figure == null || FightTalk.OnPage(figure.transform.position) is not { } feet) continue;
            float top = FightTalk.Head(guid) is { } head ? Mathf.Clamp(head.y - 74f, 200f, feet.y - 160f) : feet.y - High;
            var body = new Rect(feet.x - Wide / 2f, top, Wide, feet.y - top + 26f);
            bool over = !AskBox.Open && body.Contains(Event.current.mousePosition);
            if (Event.current.type == EventType.Repaint)
            {
                float beat = .5f + .5f * Mathf.Sin((Time.unscaledTime - _since) * 5.2f);
                if (Art.Overlay(over ? "target_h_1.png" : "target_1.png") is { } frame)
                    GUI.DrawTexture(new Rect(feet.x - frame.width / 2f, feet.y - frame.height * .62f, frame.width, frame.height), frame);
                Gui.Text(new Rect(feet.x - 160f, top - 34f, 320f, 40f), name, over ? 34f : 28f, over ? new Color(1f, .30f + .25f * beat, .22f) : Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
            }
            if (!Gui.Hotspot(body) || seen < 1f || AskBox.Open) continue;
            AskBox.Ask($"Give {name} to the Heart?", "So be it", "Not yet", () => Name(guid));
        }
        GUI.color = old;
    }

    private static Texture2D _shade;

    // Dark behind the words, and nothing any more where the heroes stand.
    private static Texture2D Shade
    {
        get
        {
            if (_shade) return _shade;
            _shade = new Texture2D(1, 64, TextureFormat.RGBA32, false) { name = "Offering shade", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
            {
                float up = (y + .5f) / 64f;
                _shade.SetPixel(0, y, new Color(.02f, .01f, .02f, .84f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(up * 1.35f))));
            }
            _shade.Apply(false, true);
            return _shade;
        }
    }

    private static void Name(uint guid)
    {
        var then = _then;
        Forget();
        then?.Invoke(guid);
    }
}

/// <summary>Whoever no blow can hurt has a few lives, which only certain deaths take from him: DD1's own lights for that, over his head.</summary>
internal static class LivesSign
{
    private const float Look = .1f;
    private static (uint Guid, int Left, int All)? _his;
    private static float _next, _lost = -9f;

    internal static void Draw()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (Time.unscaledTime >= _next)
        {
            _next = Time.unscaledTime + Look;
            var now = Dd1FoeFights.Lives;
            if (now is { } n && _his is { } before && n.Guid == before.Guid && n.Left < before.Left) _lost = Time.unscaledTime;
            _his = now;
        }
        if (_his is not { } his || DrawnFoes.Top(his.Guid) is not { } top || FightTalk.OnPage(top) is not { } at) return;
        if (Art.Overlay("health_pip_full.png") is not { } full || Art.Overlay("health_pip_empty.png") is not { } empty) return;
        float grown = 2.4f * (1f + .35f * Mathf.Exp(-(Time.unscaledTime - _lost) * 4f)), step = full.width * grown + 5f, x = at.x - step * his.All / 2f + 2.5f;
        for (int i = 0; i < his.All; i++)
        {
            var pip = i < his.Left ? full : empty;
            GUI.DrawTexture(new Rect(x + step * i, at.y - 30f - pip.height * grown, pip.width * grown, pip.height * grown), pip);
        }
    }
}
