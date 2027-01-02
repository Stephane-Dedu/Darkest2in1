using System;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>What the party carries, in DD1's sixteen places, and what a click on it does.</summary>
internal sealed class PackPanel
{
    private static Session S => Session.Current;
    private static Driver D => Driver.Instance;

    private static Rect Cell(int i) => new(960 + 20 + (i % 8) * 80, 720 + 28 + (i / 8) * 160, 72, 144);
    private int _page;

    public void Draw(Crawl crawl, ExpeditionState exp, RoadScrolls scrolls)
    {
        var items = S.Content.Items;
        var stacks = exp.Pack.Arrange(items);
        int pages = Mathf.Max(1, (exp.Pack.Layout.Count + Inventory.Slots - 1) / Inventory.Slots);
        _page = Mathf.Clamp(_page, 0, pages - 1);
        if (pages > 1)
        {
            if (Gui.DdButton(new Rect(1660, 718, 90, 28), "‹", _page > 0, 20)) _page--;
            Gui.Text(new Rect(1750, 718, 65, 28), $"{_page + 1}/{pages}", 19, Gui.Dd1Text, TextAnchor.MiddleCenter);
            if (Gui.DdButton(new Rect(1815, 718, 90, 28), "›", _page + 1 < pages, 20)) _page++;
        }
        for (int i = 0; i < Inventory.Slots; i++)
        {
            var r = Cell(i);
            int slot = i + _page * Inventory.Slots;
            var stack = stacks.Find(st => st.Slot == slot);
            if (Drag.Hovering<PackStack>(r) || Drag.Hovering<TrinketDrag>(r)) Gui.Fill(new Rect(r.x, r.yMax + 2, r.width, 4), Gui.Gold);
            if (Drag.Drop<TrinketDrag>(r, out var off)) { PartyPanel.Tell(D.TakeOffTrinket(off.FromHero, off.FromSlot, slot)); continue; }
            if (Drag.Drop<PackStack>(r, out var moved) && moved.Pack == exp.Pack) { exp.Pack.Move(moved.Slot, slot); continue; }
            if (stack == null) continue;
            string key = stack.Key;
            int count = stack.Count, limit = items.StackLimit(key);
            Drag.Source(r, new PackStack(exp.Pack, slot, key), rect => ItemArt.Stack(rect, key, count, limit));
            bool carried = Drag.Payload is PackStack c && c.Pack == exp.Pack && c.Slot == slot;
            if (!carried) ItemArt.Stack(r, key, count, limit, hint: Hint(crawl, key, scrolls));
            if (!carried && scrolls.SignOn(key, crawl) is { } sign) Gui.At(Art.Panel($"icons_curio_tracker/{sign}.curio_tracker.png"), r.x + 24f, r.y + 118f);
            bool shift = Event.current.shift;
            if (Event.current.type == EventType.MouseDown && RightClicked(r, crawl, key, scrolls)) continue;
            if (Gui.Hotspot(r) && !Drag.JustDropped)
            {
                // DD1: shift+click throws the stack away to make room (quest items can't be).
                if (shift) { if (crawl.Discard(key, count)) { Dd1Audio.Play("/general/items/discard"); S.Persist(); } else Gui.Announce("That can't be left behind."); }
                else UseItem(key, crawl);
            }
        }
    }

    /// <summary>The right button: to the curio whose page is open, otherwise to the chosen hero.</summary>
    private static bool RightClicked(Rect cell, Crawl crawl, string item, RoadScrolls scrolls) =>
        CrawlInventoryInput.RightClick(cell, crawl, scrolls.OpenCurio, curio => scrolls.UseOnCurio(crawl, curio, item), () => UseItem(item, crawl));

    private static string DropIt => Dd1Text.Get("miscellaneous", "str_discard_item_instructions") ?? "[SHIFT-CLICK] on this item to discard it.";

    /// <summary>What a click on it does. Gold, gems and heirlooms are only carried home, as in DD1.</summary>
    private static string Hint(Crawl crawl, string key, RoadScrolls scrolls)
    {
        if (key.StartsWith("quest_item+", StringComparison.Ordinal)) return null;
        if (TrinketEquipment.Packed(key) is { } trinket && D.MayChangeTrinkets)
            return (Fits(trinket, S.Save.Estate.Hero(D.SelectedHeroId)) is { } name ? $"Click for {name} to wear it, or drag it onto another hero." : "Drag it onto a hero to wear it.") + "\n" + DropIt;
        bool supply = S.Content.Items.Get(key)?.Type is "supply" or "provision";
        if (supply && scrolls.CurioOpenHere(crawl))
            return "Right-click to use it here, or drag it into the slot.";
        string use = !supply || key is Supply.Shovel or Supply.Key ? null
            : key == Supply.Torch ? "Click to light it."
            : key == Supply.Firewood ? "Click to make camp in a quiet room."
            : $"Click to use on {S.Save.Estate.Hero(D.SelectedHeroId)?.Name ?? "a hero"}, or drag it onto another hero.";
        return use == null ? DropIt : use + "\n" + DropIt;
    }

    /// <summary>A supply or a trinket dropped on a hero: select them, and it is for them.</summary>
    public static void UseItemOn(string heroId, string key, Crawl crawl)
    {
        D.SelectedHeroId = heroId;
        UseItem(key, crawl);
    }

    /// <summary>A trinket one hero wore, dropped on another.</summary>
    public static void Give(TrinketDrag worn, string heroId)
    {
        D.SelectedHeroId = heroId;
        if (worn.FromHero != heroId && FreeSlot(heroId) is var slot && slot >= 0) PartyPanel.Tell(D.PassTrinket(worn.FromHero, worn.FromSlot, heroId, slot));
    }

    /// <summary>The hero's name, if a click puts the trinket on them.</summary>
    private static string Fits(string trinket, HeroRecord hero) =>
        hero != null && TrinketEquipment.FreeSlot(hero) is var slot && slot >= 0 && TrinketEquipment.PackRefusal(S.Catalog, D.Expedition.Pack, trinket, hero, slot) == null ? hero.Name : null;

    /// <summary>Where the hero has room for another trinket. Without any, says so.</summary>
    private static int FreeSlot(string heroId)
    {
        if (S.Save.Estate.Hero(heroId) is not { } hero) return -1;
        int slot = TrinketEquipment.FreeSlot(hero);
        if (slot < 0) Gui.Announce($"{hero.Name} wears two already. Drag it onto the one to change.");
        return slot;
    }

    private static void UseItem(string key, Crawl crawl)
    {
        if (TrinketEquipment.Packed(key) is { } trinket)
        {
            if (D.MayChangeTrinkets && FreeSlot(D.SelectedHeroId) is var slot && slot >= 0)
                PartyPanel.Tell(D.WearTrinket(D.SelectedHeroId, trinket, D.Expedition.Pack.Layout.IndexOf(key), slot));
            return;
        }
        string done = D.UseSupply(D.SelectedHeroId, key);
        if (done != null) { Gui.Announce(done); return; }
        if (key == Supply.Food && crawl.IsFull(D.SelectedHeroId)) { Gui.Announce("This hero is full."); return; }
        if (key == Supply.Torch) D.UseTorch();
        else if (key == Supply.Firewood && crawl.CanCamp) D.MakeCamp();
        else if (key is Supply.Bandage or Supply.Antivenom or Supply.Laudanum or Supply.Herbs)
            Gui.Announce("Nothing to treat now. Keep it for curios.");
    }
}
