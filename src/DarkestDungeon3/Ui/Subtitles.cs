using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// What the Ancestor is saying, in DD1's gold on a dark band that runs out to both sides, as DD2 has it. Every page keeps
/// a place for it where nothing the player needs is under it.
/// </summary>
internal static class Subtitles
{
    private const float InSeconds = .2f, OutSeconds = .5f;
    private static readonly Color Ink = new(200 / 255f, 180 / 255f, 110 / 255f);

    private static string _text;
    private static float _shown;   // 0 gone, 1 there
    private static Texture2D _band;

    /// <summary>Over the page, under its tooltips. <paramref name="choosing"/>: the quest map or the provisions;
    /// <paramref name="quiet"/>: a hero has the word.</summary>
    public static void Draw(Driver driver, bool choosing, bool quiet)
    {
        if (Event.current.type != EventType.Repaint) return;
        string text = quiet ? null : Ancestor.Subtitle;
        if (text != null) _text = text;
        _shown = Mathf.MoveTowards(_shown, text != null ? 1f : 0f, Mathf.Min(Time.unscaledDeltaTime, .1f) / (text != null ? InSeconds : OutSeconds));
        if (_shown <= 0f || _text == null) return;

        var (middle, width, size) = Place(driver, choosing);
        float height = Gui.TextHeight(_text, size, width, heading: true);
        var lines = new Rect(middle.x - width / 2f, middle.y - height / 2f, width, height);
        var old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, .8f * _shown);
        GUI.DrawTexture(new Rect(lines.x - 160f, lines.y - 6f, lines.width + 320f, lines.height + 12f), Band);
        GUI.color = old;
        ExpeditionSkin.OutlinedHeading(lines, _text, size, new Color(Ink.r, Ink.g, Ink.b, _shown), TextAnchor.MiddleCenter);
    }

    private static (Vector2 Middle, float Width, float Size) Place(Driver driver, bool choosing)
    {
        if (LoadingPage.Visible) return (new Vector2(960f, 1032f), 1200f, 28f);            // under the torch of the loading page
        return driver.Phase switch
        {
            Phase.Fighting => (new Vector2(960f, 92f), 1000f, 28f),                         // where DD2 writes its own
            Phase.Homecoming => (new Vector2(790f, 1029f), 1100f, 28f),                     // in the bar at the bottom
            Phase.Hamlet when choosing => (new Vector2(690f, 1044f), 700f, 24f),            // between the buttons under the quests
            Phase.Hamlet => (new Vector2(775f, 920f), 1000f, 28f),                          // between the town and the estate's bar
            Phase.Crawling when driver.Expedition?.Camp != null => (new Vector2(960f, 342f), 1000f, 28f),   // under the camp's plate
            _ => (new Vector2(960f, 36f), 1080f, 28f),                                      // above the torch
        };
    }

    private static Texture2D Band
    {
        get
        {
            if (_band != null) return _band;
            _band = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int x = 0; x < 128; x++)
                _band.SetPixel(x, 0, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Min(x, 127 - x) / 40f)));
            _band.Apply();
            return _band;
        }
    }
}
