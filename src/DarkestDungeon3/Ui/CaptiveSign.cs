using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>Who sits in the Hag's pot, over its rim, and how much of their life is left: DD2 takes a captive's own bars away.</summary>
internal static class CaptiveSign
{
    private const float Look = .1f;                     // seconds between two looks at DD2's fight
    private static (string Class, string Name, float Life, uint Pot)? _inside;
    private static float _next, _life, _seen;

    /// <summary>Somebody has just been thrown in.</summary>
    internal static void IntoIt(string name)
    {
        if (name != null) Gui.Announce(name + " goes into the pot", 2.6f);
        _next = 0f;
    }

    internal static void Draw()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (Time.unscaledTime >= _next)
        {
            _next = Time.unscaledTime + Look;
            var now = Dd1FoeFights.Captive;
            string name = now is { } held ? Dd1Stress.NameOf(held.Hero.ActorGuid) : null;
            if (now == null && _inside is { Name: { } free } && Dd2Combat.InFight) Gui.Announce(free + " is out of the pot", 2.2f);
            if (now is { } first && _inside?.Name != name) _life = Dd2Api.HpFraction(first.Hero);
            _inside = now is { } one ? (one.Hero.ActorDataId, name, one.Life, one.Pot.ActorGuid) : null;
        }
        _seen = Mathf.MoveTowards(_seen, _inside == null ? 0f : 1f, Time.unscaledDeltaTime * 4f);
        if (_inside is not { } it || DrawnFoes.Top(it.Pot) is not { } top || FightTalk.OnPage(top) is not { } at) return;
        _life = Mathf.MoveTowards(_life, it.Life, Time.unscaledDeltaTime * .4f);
        var old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, old.a * _seen);
        var frame = new Rect(at.x - 39f, at.y - 82f, 78f, 78f);
        Gui.Fill(new Rect(frame.x + 2f, frame.y + 2f, frame.width - 4f, frame.height - 4f), new Color(0f, 0f, 0f, .8f));
        ExpeditionSkin.Slot(frame, false);
        if (Art.HeroIcon(it.Class) is { } picture) Art.DrawSprite(new Rect(frame.x + 4f, frame.y + 4f, 70f, 70f), picture);
        Gui.Bar(new Rect(frame.x + 1f, frame.yMax + 2f, frame.width - 2f, 10f), _life, Gui.Dd1Health);
        GUI.color = old;
    }
}
