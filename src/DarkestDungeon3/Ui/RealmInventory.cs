using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// DD1's Trinket Inventory (campaign/town/realm_inventory, realm_inventory.layout and the DD1 Unity port's window):
/// its chest background, icon and title, the "Hold [SHIFT] to sell" line, the unequip-all and three sort buttons
/// with the current-sort marker, and the trinkets in a clipped 7-column grid (80 x 160) with DD1's grid lines and scroll
/// arrows. Opened from the estate bar; it stays open beside a hero's sheet, whose trinket slots take trinkets
/// dragged from it (and give them back when dropped on it). Shift-click sells, after DD1's question.
/// </summary>
internal static class RealmInventory
{
    public static readonly Vector2 O = new(881, 128);
    private const int Columns = 7, VisibleRows = 4;
    private static readonly Vector2 Grid = new(30, 195);       // inventory_grid_pos
    private static readonly Vector2 Cell = new(80, 160);       // grid offset
    private static Vector2 _scroll;
    private static string _sort;                               // "class", "rarity", "name"
    private static bool _descending;
    private static string _sellAsk;                            // the trinket DD1 asks about before selling
    private static bool _sellAlways;

    private static Session S => Session.Current;
    private static Estate E => S.Save.Estate;
    private static Texture2D Ri(string f) => Art.Dd1("campaign", "town", "realm_inventory", f);
    private static Rect At(float x, float y, float w, float h) => new(O.x + x, O.y + y, w, h);
    private static string Str(string id, string fallback) => S?.Lore?.Text(id) ?? fallback;

    public static Rect Panel => At(0, 0, 667, 780);

    /// <summary>Draw it. <paramref name="hero"/>: the hero whose sheet is open beside it (trinkets that don't fit
    /// them are dimmed), or null. <paramref name="close"/> closes it.</summary>
    public static void Draw(HeroRecord hero, Action close)
    {
        using var skin = CampaignPanelSkin.Scope();
        var panel = Panel;
        // Its clicks are its own: nothing underneath reacts (as with DD1's windows).
        CampaignPanelSkin.Frame(panel, Ri("realminv_bg.png"), .24f);
        ExpeditionSkin.Banner(At(136, 22, 300, 64), new Color(.50f, .43f, .30f));
        if (Ri("realm_inventory.icon.png") is { } icon) GUI.DrawTexture(At(23, 22, 113, 113), icon);
        Gui.Text(At(150, 24, 276, 62), Str("town_name_realm_inventory", "Trinket Inventory"), 34, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
        ExpeditionSkin.Rule(At(26, 142, 600, 6), CampaignPanelSkin.Brass);
        Gui.Text(At(30, 153, 560, 34), hero == null ? $"{E.Trinkets.Count} stored trinkets" : $"{E.Trinkets.Count} stored · drag to {hero.Name}'s trinket slots", 22, Gui.Dd1Text, TextAnchor.MiddleLeft);
        Gui.Fill(At(Grid.x - 6, Grid.y - 4, Columns * Cell.x + 12, 533), new Color(.018f, .023f, .022f, .96f));

        bool shift = Event.current.shift;
        string hovered = null;
        Rect? hoveredRect = null;

        // Unequip all, then the three sorts (sort_button_pos 567,22, 42 apart leftwards), then close (610,22).
        if (IconButton(At(441, 22, 32, 32), Ri("realm_inventory_unequip_trinkets.png"), "Unequip all trinkets"))
        {
            int n = S.Hamlet.UnequipAllTrinkets();
            if (n > 0) { Dd1Audio.Play("/ui/dungeon/trink_unequip"); S.Persist(); }
        }
        SortButton(At(483, 22, 32, 32), "class", Ri("realm_inventory_sort_class.png"), "Sort by class");
        SortButton(At(525, 22, 32, 32), "rarity", Ri("realm_inventory_sort_rarity.png"), "Sort by rarity");
        SortButton(At(567, 22, 32, 32), "name", Ri("realm_inventory_sort_alphabetical.png"), "Sort alphabetically");
        var closeRect = At(604, 16, 44, 44);
        if (Art.Dd1("shared", "progression", "progression_close.png") is { } x) GUI.DrawTexture(closeRect, x);
        if (Gui.Hotspot(closeRect) || (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape && hero == null))
        {
            Dd1Audio.Play("/ui/town/trinket_close");
            close();
            return;
        }

        // A worn trinket dropped anywhere on the window comes off (back to the stash).
        if (Drag.Hovering<TrinketDrag>(panel) && Drag.Payload is TrinketDrag worn && worn.FromHero != null)
            Gui.Fill(new Rect(panel.x + 20, panel.yMax - 14, panel.width - 40, 4), Gui.Gold);
        if (Drag.Drop<TrinketDrag>(panel, out var back) && back.FromHero != null && E.Hero(back.FromHero) is { } wearer &&
            wearer.TrinketAt(back.FromSlot) == back.TrinketId && Core.Campaign.Town.TrinketEquipment.Unequip(E, wearer, back.FromSlot))
        {
            Dd1Audio.Play("/ui/dungeon/trink_unequip");
            S.Persist();
            return;
        }

        // DD1's 525-pixel viewport clips the fourth 160-pixel row. Pixel scrolling lets the last row come fully
        // into view instead of limiting the grid to three complete rows.
        var trinkets = E.Trinkets;
        int rows = Mathf.Max(1, (trinkets.Count + Columns - 1) / Columns);
        const float viewHeight = 525;
        float maxScroll = Mathf.Max(0, rows * Cell.y - viewHeight);
        _scroll.y = Mathf.Clamp(_scroll.y, 0, maxScroll);
        var gridArea = At(Grid.x, Grid.y, Columns * Cell.x, viewHeight);
        bool insideGrid = gridArea.Contains(Event.current.mousePosition);
        _scroll = GUI.BeginScrollView(gridArea, _scroll, new Rect(0, 0, gridArea.width, Mathf.Max(viewHeight, rows * Cell.y)),
            false, false, GUIStyle.none, GUIStyle.none);
        int firstRow = Mathf.FloorToInt(_scroll.y / Cell.y);
        var vGrid = Ri("realminventory_v_grid.png");
        var hGrid = Ri("realminventory_h_grid.png");
        for (int row = firstRow; row < Mathf.Min(rows, firstRow + VisibleRows + 1); row++)
        {
            float y = row * Cell.y;
            if (vGrid != null) GUI.DrawTexture(new Rect(74, y - 10, vGrid.width, vGrid.height), vGrid);
            if (hGrid != null && row < rows - 1) GUI.DrawTexture(new Rect(280 - hGrid.width / 2f, y + 150, hGrid.width, hGrid.height), hGrid);
        }
        for (int index = firstRow * Columns; index < Mathf.Min(trinkets.Count, (firstRow + VisibleRows + 1) * Columns); index++)
        {
            string id = trinkets[index];
            var r = new Rect((index % Columns) * Cell.x, (index / Columns) * Cell.y, 72, 144);
            bool fits = hero == null || Enumerable.Range(0, 2).Any(slot => Core.Campaign.Town.TrinketEquipment.Refusal(E, S.Catalog, id, null, index, hero, slot) == null);
            ExpeditionSkin.Slot(r, selected: insideGrid && r.Contains(Event.current.mousePosition));
            if (!shift && insideGrid) Drag.Source(r, new TrinketDrag(id, null, index), rect => HeroSheet.TrinketIcon(rect, id));
            var old = GUI.color;
            if (!fits) GUI.color = Gui.Dimmed(0.45f);
            if (!(Drag.Payload is TrinketDrag d && d.FromHero == null && d.FromSlot == index && Drag.Active)) HeroSheet.TrinketIcon(r, id);
            GUI.color = old;
            if (!insideGrid || !r.Contains(Event.current.mousePosition) || Drag.Active) continue;
            hovered = id;
            hoveredRect = new Rect(gridArea.x + r.x, gridArea.y + r.y - _scroll.y, r.width, r.height);
            if (shift && Gui.Hotspot(r))
            {
                if (!Talismans.MaySell(id)) Gui.Announce(Str("on_drop_invalid_trinket_unlock_confirm", "This item is needed for a Darkest Dungeon quest."));
                else if (_sellAlways) Sell(id);
                else _sellAsk = id;
            }
        }
        GUI.EndScrollView();
        if (maxScroll > 0)
        {
            var up = At(594, Grid.y - 6, 50, 40);
            var down = At(594, Grid.y + viewHeight - 46, 50, 40);
            if (_scroll.y > 0 && Ri("realm_inventory_uparrow.png") is { } ua) GUI.DrawTexture(up, ua, ScaleMode.ScaleToFit);
            if (_scroll.y < maxScroll && Ri("realm_inventory_downarrow.png") is { } da) GUI.DrawTexture(down, da, ScaleMode.ScaleToFit);
            if (_scroll.y > 0 && Gui.Hotspot(up)) _scroll.y = Mathf.Max(0, _scroll.y - Cell.y);
            if (_scroll.y < maxScroll && Gui.Hotspot(down)) _scroll.y = Mathf.Min(maxScroll, _scroll.y + Cell.y);
        }
        if (trinkets.Count == 0)
            Gui.Text(At(40, Grid.y + 120, 580, 40), "No trinkets. The Nomad Wagon sells them; expeditions find them.", 19, Gui.Dd1Class, TextAnchor.MiddleCenter);

        // DD1's line under the title; holding shift over a trinket shows what it sells for.
        if (shift && hovered != null)
        {
            Gui.Text(At(150, 92, 220, 30), Str("realm_inventory_trinket_sell_description", "Sell trinket for:"), 19, Gui.Dd1Text, TextAnchor.MiddleLeft);
            if (Art.Dd1("shared", "estate", "currency.gold.icon.png") is { } gold) GUI.DrawTexture(At(372, 96, 24, 24), gold);
            Gui.Text(At(400, 92, 120, 30), Gui.Num(S.Hamlet.TrinketSellValue(hovered), "#,0"), 19, Gui.Gold, TextAnchor.MiddleLeft);
        }
        else Gui.Text(At(150, 92, 430, 32), Str("realm_inventory_trinket_sell_instruction", "Hold [SHIFT] to Sell Trinkets"), 19, Gui.Dd1Class, TextAnchor.MiddleLeft);

        if (hovered != null && _sellAsk == null) HeroSheet.TrinketTip(hovered, anchor: hoveredRect);
        if (_sellAsk != null) AskToSell();
    }

    private static void Sell(string id)
    {
        int value = S.Hamlet.TrinketSellValue(id);
        if (!S.Hamlet.SellTrinket(id)) return;
        Dd1Audio.Play("/ui/town/sell");
        Gui.Announce($"{HeroSheet.TrinketName(id)} sold for {Gui.Num(value, "#,0")} gold.");
        S.Persist();
    }

    /// <summary>DD1's question: "Really sell X for N gold?" Yes / No / Always.</summary>
    private static void AskToSell()
    {
        string id = _sellAsk;
        var box = At(84, 300, 500, 200);
        CampaignPanelSkin.Frame(box);
        string format = Str("realm_inventory_sell_trinket_confirm_question_format", "Really sell {?item_name}%s for {?amount}%d gold?");
        string question = format.Replace("{?item_name}%s", HeroSheet.TrinketName(id)).Replace("{?amount}%d", Gui.Num(S.Hamlet.TrinketSellValue(id), "#,0"))
                                .Replace("%s", HeroSheet.TrinketName(id)).Replace("%d", Gui.Num(S.Hamlet.TrinketSellValue(id), "#,0"));
        Gui.Text(new Rect(box.x + 24, box.y + 20, box.width - 48, 90), question, 22, Gui.Dd1Text, TextAnchor.MiddleCenter);
        float bx = box.x + 30;
        if (Gui.DdButton(new Rect(bx, box.y + 128, 136, 48), Str("realm_inventory_sell_trinket_confirm_yes", "Yes"), true, 22)) { _sellAsk = null; Sell(id); return; }
        if (Gui.DdButton(new Rect(bx + 152, box.y + 128, 136, 48), Str("realm_inventory_sell_trinket_confirm_no", "No"), true, 22)) { _sellAsk = null; return; }
        if (Gui.DdButton(new Rect(bx + 304, box.y + 128, 136, 48), Str("realm_inventory_sell_trinket_confirm_always", "Always"), true, 22)) { _sellAsk = null; _sellAlways = true; Sell(id); return; }
        if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape) { _sellAsk = null; Event.current.Use(); }
    }

    private static bool IconButton(Rect r, Texture2D icon, string tip)
    {
        var hit = new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8);
        bool hover = hit.Contains(Event.current.mousePosition);
        var old = GUI.color;
        if (!hover) GUI.color = Gui.Dimmed(0.85f);
        if (icon != null) GUI.DrawTexture(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), icon); else Gui.Fill(r, new Color(0.2f, 0.17f, 0.12f));
        GUI.color = old;
        if (hover) Gui.Tip(tip);
        return Gui.Hotspot(hit);
    }

    /// <summary>A sort button: sorts the stash; again, the other way. DD1's marker shows the current sort and its
    /// direction (sort_button_current_ascending/descending_overlay_offset).</summary>
    private static void SortButton(Rect r, string key, Texture2D icon, string tip)
    {
        if (_sort == key && Ri("realm_inventory_sort_current_overlay.png") is { } mark)
            GUI.DrawTexture(new Rect(r.x - 8, r.y + (_descending ? 24 : -8), mark.width, mark.height), mark);
        if (!IconButton(r, icon, tip)) return;
        _descending = _sort == key && !_descending;
        _sort = key;
        Sort();
        Dd1Audio.Play("/ui/town/sort_by");
        S.Persist();
    }

    private static readonly string[] RarityOrder = { "common", "rare", "epic", "ancestral", "cultist" };

    private static void Sort()
    {
        Func<string, IComparable> key = _sort switch
        {
            "class" => id => (Dd2.Dd2Catalog.Tables.Trinkets.TryGetValue(id, out var t) && t.HeroClass != null ? "0" + t.HeroClass : "1") + HeroSheet.TrinketName(id),
            "rarity" => id => (Dd2.Dd2Catalog.Tables.Trinkets.TryGetValue(id, out var t) ? Array.IndexOf(RarityOrder, t.Rarity) : -1) * 1000 + (HeroSheet.TrinketName(id).Length > 0 ? HeroSheet.TrinketName(id)[0] : 0),
            _ => id => HeroSheet.TrinketName(id),
        };
        var sorted = _descending ? E.Trinkets.OrderByDescending(key).ToList() : E.Trinkets.OrderBy(key).ToList();
        E.Trinkets.Clear();
        E.Trinkets.AddRange(sorted);
    }
}
