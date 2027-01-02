using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

// What can be carried with Drag. Value equality: screens create a fresh payload each frame for the same thing.

/// <summary>An item on the Provisioner's shelf.</summary>
internal sealed class ShelfItem
{
    public readonly string Id;
    public ShelfItem(string id) => Id = id;
    public override bool Equals(object o) => o is ShelfItem s && s.Id == Id;
    public override int GetHashCode() => Id?.GetHashCode() ?? 0;
}

/// <summary>A stack in an arranged inventory (the pack being bought, or the expedition's pack).</summary>
internal sealed class PackStack
{
    public readonly Inventory Pack;
    public readonly int Slot;
    public readonly string Key;
    public PackStack(Inventory pack, int slot, string key) { Pack = pack; Slot = slot; Key = key; }
    public override bool Equals(object o) => o is PackStack p && ReferenceEquals(p.Pack, Pack) && p.Slot == Slot;
    public override int GetHashCode() => Slot;
}

/// <summary>A hero picked up from the roster (<see cref="FromSlot"/> &lt; 0) or from a slot (party rank, activity).</summary>
internal sealed class HeroDrag
{
    public readonly string HeroId;
    public readonly int FromSlot;
    public HeroDrag(string heroId, int fromSlot = -1) { HeroId = heroId; FromSlot = fromSlot; }
    public override bool Equals(object o) => o is HeroDrag h && h.HeroId == HeroId && h.FromSlot == FromSlot;
    public override int GetHashCode() => HeroId?.GetHashCode() ?? 0;
}

/// <summary>A trinket from the estate's stash (<see cref="FromHero"/> null) or worn by a hero.</summary>
internal sealed class TrinketDrag
{
    public readonly string TrinketId;
    public readonly string FromHero;
    public readonly int FromSlot;
    public TrinketDrag(string trinketId, string fromHero = null, int fromSlot = -1) { TrinketId = trinketId; FromHero = fromHero; FromSlot = fromSlot; }
    public override bool Equals(object o) => o is TrinketDrag t && t.TrinketId == TrinketId && t.FromHero == FromHero && t.FromSlot == FromSlot;
    public override int GetHashCode() => TrinketId?.GetHashCode() ?? 0;
}

internal static class ItemArt
{
    /// <summary>DD1's name of something in the pack.</summary>
    private static string Title(string key)
    {
        var words = Session.Current?.Lore;
        if (Core.Campaign.JournalPages.TryPage(key, out int page)) return words?.Text("journal_page_title_" + page) ?? "Journal Page";
        return words?.Text("str_inventory_title_" + InDd1(key, out _)) is { Length: > 0 } name ? name.Replace(" [QUEST]", "") : HamletUi.Pretty(key);
    }

    private static string InDd1(string key, out Core.Expedition.ItemDef item) =>
        (item = Session.Current?.Content.Items.Get(key)) == null ? "supply" + key : item.Type + item.Id;

    /// <summary>What somebody found, in words: "375 Gold", or the name of a trinket.</summary>
    public static string Told(Core.Expedition.LootDrop drop) =>
        drop.Type == "trinket" ? HeroSheet.TrinketName(drop.Id) : $"{Gui.Num(drop.Amount, "#,0")} {Title(drop.Key)}";

    /// <summary>What DD1 says about something in the pack: its name, its story, and its worth if only the merchants want it.</summary>
    public static string About(string key, string hint = null)
    {
        var words = Session.Current?.Lore;
        string text = Title(key);
        if (Core.Campaign.JournalPages.TryPage(key, out _))
            text += "\n" + (words?.Text("str_inventory_description_journal_page") ?? "A snippet from the journal of a doomed expedition.");
        else
        {
            string id = InDd1(key, out var item);
            if (words?.Text("str_inventory_description_" + id) is { Length: > 0 } story) text += "\n" + story;
            if (item is { Type: "gem", SellPrice: > 0 })
                text += "\n" + Core.Presentation.Dd1Format.Fill(words?.Text("str_inventory_gold_value_format") ?? "[Value: %s Gold Each]", Gui.Num(item.SellPrice, "#,0"));
        }
        return hint == null ? text : text + "\n" + hint;
    }

    /// <summary>A DD1 inventory stack: the item's art (fuller pictures for fuller stacks) and its count. Under the pointer it
    /// says what it is, and what a click does (<paramref name="hint"/>).</summary>
    public static void Stack(Rect r, string key, int count, int stackLimit, bool dim = false, string hint = null)
    {
        var old = GUI.color;
        bool asked = !Drag.Active && r.Contains(Event.current.mousePosition);
        if (dim) GUI.color = new Color(0.4f, 0.4f, 0.4f, old.a);
        // A trinket rides in the pack as itself (DD1): its picture, and its details on hover.
        if (key != null && key.StartsWith("trinket:", System.StringComparison.Ordinal))
        {
            string id = key.Substring(8);
            if (Core.Expedition.LootDrop.IsTrinketRarity(id))
            {
                if (Art.Dd1("panels", "icons_equip", "trinket", "inv_trinket+_unknown.png") is { } unknown) GUI.DrawTexture(r, unknown);
                else Gui.Text(r, HamletUi.Pretty(id), 16, Gui.Dd1Text, TextAnchor.MiddleCenter);
            }
            else
            {
                HeroSheet.TrinketSlot(r, id);
                if (asked) HeroSheet.TrinketTip(id, hint);
            }
            GUI.color = old;
            return;
        }
        var icon = Art.InventoryIcon(key, Mathf.Max(1, count), Mathf.Max(1, stackLimit));
        if (icon != null) GUI.DrawTexture(r, icon); else Gui.Text(r, HamletUi.Pretty(key), 16, Gui.Dd1Text, TextAnchor.MiddleCenter);
        GUI.color = old;
        if (asked) Gui.Tip(About(key, hint));
        if (stackLimit > 1 || count > 1)
            Gui.Text(new Rect(r.x, r.yMax - 28, r.width - 4, 26), count.ToString(), 21, Color.white, TextAnchor.LowerRight);
    }
}

/// <summary>A stagecoach recruit being dragged to the roster (DD1's way of hiring).</summary>
internal sealed class RecruitDrag
{
    public readonly string HeroId;
    public RecruitDrag(string heroId) { HeroId = heroId; }
    public override bool Equals(object o) => o is RecruitDrag r && r.HeroId == HeroId;
    public override int GetHashCode() => HeroId?.GetHashCode() ?? 0;
}
