using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// What is heard when the mouse comes onto a button and when it is pressed. Every click area of ours tells it
/// (<see cref="Gui.Hotspot"/>). A press whose doing has a sound of its own ("/ui/town/sell") is not clicked on top.
/// </summary>
internal static class ButtonSounds
{
    /// <summary>The Hamlet's houses, and the big buttons that lead out of it.</summary>
    public const string OverHouse = "/ui/town/button_mouse_over_town", OverEmbark = "/ui/town/button_mouse_over_embark";

    private const float WholePage = 1200f * 700f;   // "click anywhere" is no button

    private static readonly PointerTrail Trail = new();
    private static string _over;
    private static bool _pressed;
    private static int _playedBefore;

    private static bool InTown => Driver.Instance?.Phase == Phase.Hamlet;

    /// <summary>Before a page is drawn or told of an event.</summary>
    public static void Begin()
    {
        _pressed = false;
        _playedBefore = Dd1Audio.Played;
        if (Event.current.type == EventType.Repaint) _over = null;
    }

    public static void Note(Rect r, bool pressed, object what, string over)
    {
        if (pressed) _pressed = true;
        if (Event.current.type != EventType.Repaint || !GUI.enabled || Drag.Active || r.width * r.height > WholePage
            || !r.Contains(Event.current.mousePosition)) return;
        var corner = GUIUtility.GUIToScreenPoint(r.position);
        var size = GUIUtility.GUIToScreenPoint(r.position + r.size) - corner;
        Trail.Over(corner.x, corner.y, size.x, size.y, what);
        _over = over;
    }

    /// <summary>After it.</summary>
    public static void End()
    {
        if (_pressed && Dd1Audio.Played == _playedBefore) Dd1Audio.Play(InTown ? "/ui/town/button_click" : "/ui/shared/button_click");
        _pressed = false;
        if (Event.current.type != EventType.Repaint) return;
        var mouse = GUIUtility.GUIToScreenPoint(Event.current.mousePosition);
        if (Trail.CameOntoOne(mouse.x, mouse.y, Time.unscaledTime))
            Dd1Audio.Play(_over ?? (InTown ? "/ui/town/button_mouse_over" : "/ui/shared/button_mouse_over_alt"));
    }

    public static void PickedUp(object what) =>
        Dd1Audio.Play(what is HeroDrag or RecruitDrag ? "/ui/town/character_pickup" : "/ui/dungeon/button_pickup");
}
