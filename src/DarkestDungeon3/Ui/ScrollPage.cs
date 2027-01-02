using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>One of DD1's scroll pictures, and where the plate for its title is.</summary>
internal readonly struct ScrollPage
{
    public static readonly ScrollPage Sidebar = new("event_scroll_sidebar.png", 1348f, 200f, 400f, 69f);
    /// <summary>Further off, for somebody who is to be seen beside it.</summary>
    public static readonly ScrollPage Aside = new("event_scroll_sidebar.png", 1668f, 200f, 400f, 69f);
    public static readonly ScrollPage Basic = new("event_scroll_basic.png", 1342f, 140f, 518f, 78f);
    public static readonly ScrollPage Loot = new("event_scroll_loot.png", 1342f, 140f, 475f, 75f);

    private const float Width = 456f;
    private readonly string _paper;
    private readonly float _title;
    public readonly float Middle, Top, Height;

    private ScrollPage(string picture, float middle, float top, float height, float title) =>
        (_paper, Middle, Top, Height, _title) = (picture, middle, top, height, title);

    /// <summary>An area on the page, measured as DD1 does: sideways from its middle, down from its top.</summary>
    public Rect At(float x, float y, float width, float height) => new(Middle + x, Top + y, width, height);

    public void Draw(string title)
    {
        var paper = Picture(_paper);
        if (paper != null) GUI.DrawTexture(At(-Width / 2f, 0f, Width, Height), paper);
        else Gui.Fill(At(-Width / 2f, 0f, Width, Height), new Color(0.05f, 0.04f, 0.03f, 0.93f));
        Gui.Text(At(-188f, _title - 26f, 376f, 52f), title, title.Length > 20 ? 28 : 33, Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
    }

    public void Say(string text, float y = 136f, float height = 104f) =>
        Gui.Text(At(-172f, y, 344f, height), text, 19, Gui.Dd1Text, TextAnchor.UpperCenter);

    public static Texture2D Picture(string file) => Art.Dd1("scrolls", file);

    /// <summary>DD1's own words for a page, or ours where it has none.</summary>
    public static string Words(string id, string otherwise) => Dd1Text.Get("miscellaneous", id) ?? otherwise;

    /// <summary>The place an item goes into.</summary>
    public static void ItemSlot(Rect slot)
    {
        var frame = Picture("use_inventory.png");
        if (frame != null) GUI.DrawTexture(new Rect(slot.x + 4f, slot.y + 8f, 72f, 144f), frame);
    }

    /// <summary>A DD1 scroll button (byhand.png, pass.png ...) with its label underneath.</summary>
    public static bool Button(Rect r, string icon, string label, bool enabled = true, string tip = null)
    {
        bool over = r.Contains(Event.current.mousePosition), hover = enabled && over;
        var tex = Picture(icon);
        var old = GUI.color;
        if (!enabled) GUI.color = new Color(old.r * 0.4f, old.g * 0.4f, old.b * 0.4f, old.a);
        if (tex != null) GUI.DrawTexture(hover ? new Rect(r.x - 4f, r.y - 3f, r.width + 8f, r.height + 6f) : r, tex);
        else Gui.Fill(r, new Color(0.15f, 0.12f, 0.1f));
        GUI.color = old;
        Gui.Text(new Rect(r.x - 30f, r.yMax, r.width + 60f, 26f), label, 19, hover ? Color.white : enabled ? Gui.Dd1Name : Gui.Dim, TextAnchor.UpperCenter, heading: true);
        if (over && tip != null) Gui.Tip(tip);
        return enabled && Gui.Hotspot(r);
    }
}
