using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// DD1's windows grow out of the building the player clicked and shrink back into it (building.layout.darkest,
/// building_animation: 0.3 s from 0.4 of the size). While one moves it is only painted: it takes no clicks.
/// </summary>
internal sealed partial class HamletUi
{
    private const float WindowSeconds = .3f, SmallWindow = .4f;

    private (Panel Panel, string Building, string Hero) _shown, _leaving;
    private Vector2 _from = Window.center, _backTo = Window.center;
    private float _openedAt = -10f, _leftAt = -10f;

    /// <summary>See which window is up, and since when. The mouse is on whatever opened it.</summary>
    private void FollowWindow(bool eventOpen)
    {
        var now = (eventOpen ? Panel.Town : _panel, _building, _panel == Panel.Hero ? _heroId : null);
        if (now == _shown) return;
        Dd1Audio.House = now.Item1 is Panel.Town or Panel.Hero or Panel.Log ? null : _building;
        // Turning from one hero to the next on the open sheet is no new window.
        bool turned = now.Item1 == Panel.Hero && _shown.Panel == Panel.Hero;
        if (!turned)
        {
            if (_shown.Panel != Panel.Town) { _leaving = _shown; _leftAt = Time.unscaledTime; _backTo = _from; }
            if (now.Item1 != Panel.Town)
            {
                _openedAt = Time.unscaledTime;
                _from = _townKeyboardFocus != null && Dd2.HamletStage.Instance is { } stage ? stage.Anchor(_townKeyboardFocus) : Event.current.mousePosition;
            }
            else Dd1Audio.Play(_shown.Building != null ? "/ui/town/building_zoomout" : "/ui/town/page_close");
        }
        _shown = now;
    }

    private static float Progress(float since) => Mathf.Clamp01((Time.unscaledTime - since) / WindowSeconds);

    /// <summary>How far the window on its way in has come, 0 to 1.</summary>
    private float Opening => _panel == Panel.Town ? 0f : Progress(_openedAt);

    /// <summary>How much of the last window is left on its way out, 1 to 0.</summary>
    private float Closing => _panel == Panel.Town ? 1f - Progress(_leftAt) : 0f;

    /// <summary>The page's matrix with the window partly grown out of a point: 0 small and there, 1 in its place.</summary>
    private static Matrix4x4 Grown(Vector2 from, float amount)
    {
        float k = 1f - Mathf.Pow(1f - amount, 3f), size = Mathf.Lerp(SmallWindow, 1f, k);
        var middle = Vector2.Lerp(from, Window.center, k);
        return GUI.matrix * Matrix4x4.TRS(middle, Quaternion.identity, new Vector3(size, size, 1f)) * Matrix4x4.Translate(-Window.center);
    }

    /// <summary>The window that is closing, shrinking back to where it came from.</summary>
    private void DrawLeavingWindow(Core.Campaign.Town.Hamlet hamlet)
    {
        if (Event.current.type != EventType.Repaint || Closing <= 0f) return;
        var open = (_panel, _building, _heroId);
        var matrix = GUI.matrix;
        var small = Grown(_backTo, Closing);
        try
        {
            (_panel, _building, _heroId) = (_leaving.Panel, _leaving.Building, _leaving.Hero ?? _heroId);
            GUI.matrix = small;
            DrawOpenWindow(hamlet);
        }
        finally
        {
            GUI.matrix = matrix;
            (_panel, _building, _heroId) = open;
        }
    }

    /// <summary>The window that is open, or growing into its place.</summary>
    private void DrawGrowingWindow(Core.Campaign.Town.Hamlet hamlet)
    {
        if (Opening >= 1f) { DrawOpenWindow(hamlet); return; }
        if (Event.current.isMouse) Event.current.Use();
        if (Event.current.type != EventType.Repaint) return;
        var matrix = GUI.matrix;
        try
        {
            GUI.matrix = Grown(_from, Opening);
            DrawOpenWindow(hamlet);
        }
        finally { GUI.matrix = matrix; }
    }

    private void DrawOpenWindow(Core.Campaign.Town.Hamlet hamlet)
    {
        if (_panel != Panel.Hero) { DrawWindow(hamlet); return; }
        if (E.Hero(_heroId) is { } hero) HeroSheet.Draw(hero, id => _heroId = id, () => { _panel = Panel.Town; _heroId = null; });
    }
}
