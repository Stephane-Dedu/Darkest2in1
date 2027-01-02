using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>What a hero says, in DD1's balloon (scrolls/bark_balloon*.png): its lines are jagged and red for an afflicted
/// hero, golden for a virtuous one.</summary>
internal static class Balloon
{
    internal enum Mood { Plain, Afflicted, Heroic }

    private const float Largest = 26f, Smallest = 17f;
    private static readonly Rect Words = new(40f, 22f, 280f, 102f);   // the picture's own room for them
    private static readonly Vector2 Size = new(359f, 180f), Tail = new(62f, 180f);
    private static readonly Rect SideWords = new(24f, 18f, 312f, 106f);
    private static readonly Vector2 SideTail = new(395f, 110f);

    /// <summary>The room it takes on the page.</summary>
    internal static Rect Around(Vector2 mouth, float scale) => new(mouth - Tail * scale, Size * scale);

    /// <summary>The same without its tail.</summary>
    internal static Rect Body(Vector2 mouth, float scale) => new(mouth - Tail * scale, new Vector2(Size.x, 142f) * scale);

    /// <summary>The colour of its letters. DD1's own dark red is hard to read on the balloon's dark ground.</summary>
    internal static Color Ink(Mood mood) => mood switch
    {
        Mood.Afflicted => Color.Lerp(Dd1Palette.Get("harmful", new Color(.69f, .1f, 0f)), new Color(1f, .82f, .68f), .5f),
        Mood.Heroic => Dd1Palette.Get("notable", Gui.Gold),
        _ => Dd1Palette.Get("neutral", Gui.Dd1Text),
    };

    /// <param name="mouth">Where the balloon's tail ends.</param>
    /// <param name="letters">How many of the line's letters stand already.</param>
    /// <param name="shown">How much of the balloon there is, 0 to 1.</param>
    internal static void Draw(Vector2 mouth, string line, int letters, Mood mood, float scale, float shown)
    {
        if (Event.current.type != EventType.Repaint || shown <= 0f || string.IsNullOrEmpty(line)) return;
        var picture = Art.Dd1("scrolls", mood switch
        {
            Mood.Afflicted => "bark_balloon_afflicted.png", Mood.Heroic => "bark_balloon_heroic.png", _ => "bark_balloon.png",
        });
        if (picture != null) Draw(picture, mouth - Tail * scale, Words, line, letters, mood, scale, shown);
    }

    /// <summary>The balloon whose tail points to the right, at somebody of a list (bark_balloon_side.png).</summary>
    internal static void DrawBeside(Vector2 mouth, string line, int letters, Mood mood, float scale, float shown)
    {
        if (Event.current.type != EventType.Repaint || shown <= 0f || string.IsNullOrEmpty(line)) return;
        if (Art.Dd1("scrolls", "bark_balloon_side.png") is { } picture)
            Draw(picture, mouth - SideTail * scale, SideWords, line, letters, mood, scale, shown);
    }

    private static void Draw(Texture2D picture, Vector2 corner, Rect words, string line, int letters, Mood mood, float scale, float shown)
    {
        var old = GUI.color;
        GUI.color = new Color(old.r, old.g, old.b, old.a * shown);
        GUI.DrawTexture(new Rect(corner, new Vector2(picture.width, picture.height) * scale), picture);
        var room = new Rect(corner + words.position * scale, words.size * scale);
        float size = Largest * scale;
        while (size > Smallest * scale && Style(size).CalcHeight(new GUIContent(line), room.width) > room.height) size -= 1f;
        var style = Style(size);
        style.normal.textColor = Ink(mood);
        // The letters to come take their place already, so that no word jumps to the next line while it is being said.
        letters = Mathf.Clamp(letters, 0, line.Length);
        string said = letters == line.Length ? line : line.Substring(0, letters) + "<color=#00000000>" + line.Substring(letters) + "</color>";
        GUI.Label(room, said, style);
        GUI.color = old;
    }

    private static GUIStyle Style(float size) => ExpeditionSkin.PanelTextStyle(size, TextAnchor.MiddleCenter, heading: false);
}
