using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// What was found, laid out as DD1 does (overlay.loot.darkest): one row of up to nine tiles on a dark band, which grows
/// with them past the edges of the scroll. Returns the waiting-list index selected by the player.
/// </summary>
internal sealed class LootGridUi
{
    public const int MostTiles = 9;
    private const int FewestTiles = 4;
    private const float Pitch = 74f, TileWidth = 72f, TileHeight = 144f;
    private const float BandAbove = 10f, BandHeight = 163f, BandEdge = 16f;

    private object _owner;
    private int _page;
    private readonly struct Card
    {
        public readonly LootDrop Drop;
        public readonly int Waiting;
        public Card(LootDrop drop, int waiting) { Drop = drop; Waiting = waiting; }
    }

    public int DrawBattle(BattleSpoils spoils, float middle, float top, ItemCatalog items) => Draw(spoils,
        spoils.Taken.Select(d => new Card(d, -1)).Concat(spoils.LeftBehind.Select((d, i) => new Card(d, i))).ToList(), middle, top, items);

    public int DrawCurio(CurioReport report, float middle, float top, ItemCatalog items) => Draw(report,
        report.Loot.Select(d => new Card(d, report.LeftBehind.IndexOf(d))).ToList(), middle, top, items);

    /// <summary>Where a tile lies while this many are shown.</summary>
    public static Rect Tile(float middle, float top, int index, int shown) =>
        new(middle + (index - shown / 2f) * Pitch + (Pitch - TileWidth) / 2f, top, TileWidth, TileHeight);

    /// <summary>The page arrows, beside a full band.</summary>
    public static Rect Arrow(float middle, float top, bool previous)
    {
        var band = Band(middle, top, MostTiles);
        return new Rect(previous ? band.x - 32f : band.xMax + 4f, band.center.y - 18f, 28f, 36f);
    }

    private static Rect Band(float middle, float top, int shown)
    {
        float width = Math.Max(FewestTiles, shown) * Pitch + 2f * BandEdge;
        return new Rect(middle - width / 2f, top - BandAbove, width, BandHeight);
    }

    private int Draw(object owner, List<Card> cards, float middle, float top, ItemCatalog items)
    {
        if (!ReferenceEquals(owner, _owner)) { _owner = owner; _page = 0; }
        int pages = Math.Max(1, (cards.Count + MostTiles - 1) / MostTiles);
        _page = Math.Max(0, Math.Min(_page, pages - 1));
        if (pages > 1)
        {
            if (Turn(Arrow(middle, top, previous: true), previous: true, _page > 0, pages)) _page--;
            if (Turn(Arrow(middle, top, previous: false), previous: false, _page + 1 < pages, pages)) _page++;
        }
        int start = _page * MostTiles, count = Math.Min(MostTiles, cards.Count - start);
        if (count > 0) DrawBand(Band(middle, top, pages > 1 ? MostTiles : count));
        int clicked = -1;
        for (int i = 0; i < count; i++)
        {
            var card = cards[start + i];
            var r = Tile(middle, top, i, count);
            ItemArt.Stack(r, card.Drop.Key, card.Drop.Amount, Math.Max(1, items.StackLimit(card.Drop.Key)), dim: card.Waiting >= 0);
            if (card.Waiting >= 0 && Gui.Hotspot(r)) clicked = card.Waiting;
        }
        return clicked;
    }

    private static void DrawBand(Rect band)
    {
        var left = Art.Dd1("scrolls", "event_scroll_loot_left_edge.png");
        var middle = Art.Dd1("scrolls", "event_scroll_loot_mid_section.png");
        var right = Art.Dd1("scrolls", "event_scroll_loot_right_edge.png");
        if (left == null || middle == null || right == null) return;
        GUI.DrawTexture(new Rect(band.x, band.y, BandEdge, band.height), left);
        for (float x = band.x + BandEdge; x < band.xMax - BandEdge - 1f; x += Pitch)
            GUI.DrawTexture(new Rect(x, band.y, Pitch, band.height), middle);
        GUI.DrawTexture(new Rect(band.xMax - BandEdge, band.y, BandEdge, band.height), right);
    }

    private bool Turn(Rect rect, bool previous, bool enabled, int pages)
    {
        var texture = Art.Dd1("shared", "menu", previous ? "menu.left_arrow.png" : "menu.right_arrow.png");
        var old = GUI.color;
        if (!enabled) GUI.color = new Color(old.r * 0.4f, old.g * 0.4f, old.b * 0.4f, old.a);
        if (texture != null) GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit);
        else Gui.Text(rect, previous ? "<" : ">", 22, enabled ? Gui.Dd1Name : Gui.Dim, TextAnchor.MiddleCenter);
        GUI.color = old;
        if (GUI.enabled && rect.Contains(Event.current.mousePosition))
            Gui.Tip((previous ? "Previous loot page" : "Next loot page") + $"\nPage {_page + 1} of {pages}");
        if (!GUI.enabled || !enabled || !Gui.Hotspot(rect)) return false;
        Event.current.Use(); // the page change must not also pick up a card on the same release
        return true;
    }
}
