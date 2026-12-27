using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>A building's upgrades over the left of its window, and the page of a building that is not open yet.</summary>
internal sealed partial class HamletUi
{
    /// <summary>The wash over the picture of a thing that is for sale and cannot be paid for.</summary>
    private static readonly Color CannotPay = new(.62f, .05f, .03f, .5f);
    private bool _upgradesOpen;

    private static Texture2D UpgradeArt(string file) => Art.Dd1("campaign", "town", "buildings", "upgrade", file);

    /// <summary>DD1's sign of the next level, with a red wash over it while the estate cannot pay for it.</summary>
    private static void NextLevel(Rect r, bool affordable)
    {
        if (UpgradeArt("requirement_purchasable_icon.png") is { } sign) GUI.DrawTexture(r, sign);
        if (affordable) return;
        Gui.Fill(r, CannotPay);
    }

    private void UpgradeToggle()
    {
        var r = W(36, 30, 70, 70);
        bool hover = r.Contains(Event.current.mousePosition);
        var icon = UpgradeArt(_upgradesOpen ? "requirement_purchased_icon.png" : "requirement_purchasable_icon.png");
        if (icon != null) GUI.DrawTexture(r, icon); else Gui.Fill(r, Gui.Gold);
        if (hover && UpgradeArt("requirement_highlight_overlay.png") is { } light) GUI.DrawTexture(r, light);
        Gui.Text(W(16, 102, 110, 24), _upgradesOpen ? "Close" : "Upgrades", 16, hover ? Gui.Dd1Name : Gui.Dd1Class, TextAnchor.MiddleCenter);
        if (!Gui.Hotspot(r)) return;
        _upgradesOpen = !_upgradesOpen;
        Dd1Audio.Play(_upgradesOpen ? "/ui/town/page_open" : "/ui/town/page_close");
    }

    /// <summary>
    /// DD1's building upgrades (campaign/town/buildings/building.layout + upgrade/upgrade.layout): blgupgradebg at
    /// upgrade_base_pos (172,259) + frame_offset (-18,-115); each tree 160 apart from (0,195) with its DD1 name above,
    /// the activity's icon, then one requirement per level 70 apart (purchased, purchasable or locked) joined by
    /// connectors, its whole price under it, and a divider below. The next level is washed in red, with the missing
    /// heirlooms in red, until the estate can pay for it; then a click buys it.
    /// </summary>
    private void DrawUpgrades(Hamlet hamlet, string building)
    {
        var basePos = new Vector2(172, 259);
        var panel = new Rect(basePos.x - 18, basePos.y - 115, 662, 764);
        if (Art.Dd1("campaign", "town", "buildings", "blgupgradebg.png") is { } frame) GUI.DrawTexture(panel, frame);
        else Gui.Fill(panel, new Color(0.04f, 0.035f, 0.03f, 0.97f));
        var lore = S.Lore;
        var trees = S.Buildings.Trees.Trees.Keys.Where(k => k.StartsWith(building + ".")).OrderBy(k => k).ToList();
        int total = trees.Sum(t => S.Buildings.Trees.Trees[t].Count);
        // The panel's plaque says how far the building is upgraded; what it is good for stands beside it.
        Gui.Text(new Rect(588, 298, 200, 30), "Upgraded", 21, Gui.Dd1Class, TextAnchor.MiddleCenter);
        Gui.Text(new Rect(588, 326, 200, 42), total == 0 ? "" : $"{S.Buildings.Trees.Percent(E, building)}%", 32, Gui.Dd1Text, TextAnchor.MiddleCenter, heading: true);
        Gui.Text(new Rect(basePos.x + 20, basePos.y + 30, 372, 110), lore?.Text("building_verbose_" + building) ?? "Spend heirlooms to improve the building.", 18, Gui.Dd1Class);

        float firstY = basePos.y + (trees.Count > 3 ? 45 : 195);
        string tip = null;
        for (int i = 0; i < trees.Count; i++)
        {
            string tree = trees[i];
            var levels = S.Buildings.Trees.Trees[tree];
            float y = firstY + i * 160;
            string name = TreeName(tree);
            Gui.Text(new Rect(basePos.x + 20, y - 35, 560, 32), name, 26, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
            var icon = Art.Dd1("campaign", "town", "buildings", building, tree + ".icon.png") ?? Art.BuildingIcon(building);
            if (icon != null) GUI.DrawTexture(new Rect(basePos.x + 30, y, 72, 72), icon, ScaleMode.ScaleToFit);
            for (int l = 0; l < levels.Count; l++) tip = DrawLevel(hamlet, building, name, levels, l, basePos.x + 110 + l * 70, y) ?? tip;
            if (i < trees.Count - 1 && UpgradeArt("tree_divider_medium.png") is { } divider) GUI.DrawTexture(new Rect(basePos.x, y + 118, 400, 6), divider);
        }
        if (tip != null) Gui.Tip(tip);
    }

    /// <summary>One level of an upgrade tree at (x, y); gives back what to say about it while the mouse is on it.</summary>
    private string DrawLevel(Hamlet hamlet, string building, string name, IReadOnlyList<UpgradeLevel> levels, int index, float x, float y)
    {
        var level = levels[index];
        bool has = E.Upgrades.Contains(level.Key);
        var missing = has ? null : S.Buildings.Trees.Missing(E, level);
        bool next = !has && missing.Count == 0, can = next && S.Buildings.Trees.CanBuy(E, level);
        var r = new Rect(x + 40, y + 10, 50, 50);
        if (has)
        {
            if (UpgradeArt("requirement_purchased_background.png") is { } glow) GUI.DrawTexture(new Rect(x + 30, y, 72, 72), glow);
            if (index > 0 && UpgradeArt("requirement_purchased_background_connector.png") is { } link) GUI.DrawTexture(new Rect(x, y + 24, 50, 20), link);
            if (UpgradeArt("requirement_purchased_icon.png") is { } bought) GUI.DrawTexture(r, bought);
        }
        else if (next) NextLevel(r, can);
        else if (UpgradeArt("requirement_locked_icon.png") is { } locked) GUI.DrawTexture(r, locked);

        for (int c = 0; !has && c < level.Cost.Count && c < 2; c++)
        {
            var price = level.Cost[c];
            var row = new Rect(x + 40, y + 64 + c * 24, 60, 22);
            if (Art.Dd1("shared", "estate", $"currency.{price.Type}.icon.png") is { } heirloom) GUI.DrawTexture(new Rect(row.x, row.y, 22, 22), heirloom);
            Gui.Text(new Rect(row.x + 24, row.y - 2, 40, 26), price.Amount.ToString(), 17,
                !next ? Gui.Dim : E.Get(price.Type) < price.Amount ? Gui.Dd1Health : Gui.Dd1Text, TextAnchor.MiddleLeft);
        }

        bool hover = r.Contains(Event.current.mousePosition);
        if (hover && UpgradeArt("requirement_highlight_overlay.png") is { } light) GUI.DrawTexture(r, light);
        if (can && Gui.Hotspot(r))
        {
            hamlet.BuyUpgrade(level.TreeId, level.Code);
            Dd1Audio.Play("/town/building_upgrade_" + building);
            Ancestor.On("upgrade_building", building);
            S.Persist();
        }
        if (!hover) return null;
        string what = S.Lore?.Text("upgrade_tree_tooltip_description_" + level.TreeId);
        return $"{name}, level {index + 1}" + (what != null ? $"\n{what}" : "") + "\n" + (has ? "Built." : string.Join("\n", level.Cost.Select(Price)) + "\n"
            + (can ? "Click to build." : next ? "Not enough heirlooms." : string.Join("\n", missing.Select(m => First(m, level.TreeId)))));
    }

    /// <summary>"Build level 2 first", or "Needs Blacksmith: Weaponsmithing, level 2" when another tree holds it back.</summary>
    private static string First(UpgradeLevel missing, string tree)
    {
        int number = S.Buildings.Trees.Trees[missing.TreeId].IndexOf(missing) + 1;
        return missing.TreeId == tree ? $"Build level {number} first." : $"Needs {Name(missing.TreeId.Split('.')[0])}: {TreeName(missing.TreeId)}, level {number}.";
    }

    private static string TreeName(string tree) => S.Lore?.Text("upgrade_tree_name_" + tree) ?? Pretty(tree.Substring(tree.IndexOf('.') + 1));

    /// <summary>"12 deeds (you have 5)".</summary>
    private string Price(Reward price)
    {
        string name = price.Type == Currency.Gold ? "gold" : Pretty(price.Type).ToLowerInvariant() + (price.Amount == 1 ? "" : "s");
        return $"{Gui.Num(price.Amount, "#,0")} {name} (you have {Gui.Num(E.Get(price.Type), "#,0")})";
    }

    /// <summary>What a building will be good for, on its page before it opens.</summary>
    private static string Promise(string building) => building switch
    {
        Buildings.Blacksmith => "The smith makes weapons sharper and armour stronger.",
        Buildings.Guild => "Instructors teach new combat skills, and master the ones a hero knows.",
        Buildings.Academy => "The Academic teaches heroes the paths of their class.",
        Buildings.Survivalist => "The Survivalist teaches what helps at a camp fire.",
        Buildings.Tavern => "Ale, cards and company take a hero's mind off the dark.",
        Buildings.Abbey => "Prayer and penance quiet a troubled hero.",
        Buildings.Sanitarium => "Quirks and diseases are treated here, and good habits made to last.",
        Buildings.NomadWagon => "The wagon brings trinkets for sale, new ones every week.",
        _ => "",
    };

    /// <summary>A building that is not open yet: a lock, how many quests it still takes, and what it will be good for.</summary>
    private void DrawClosed(string building)
    {
        int needed = S.Buildings.QuestsToOpen(building), done = Mathf.Min(E.QuestsCompleted, needed);
        const float middle = 1000;
        if (Art.Dd1("campaign", "town", "building_navigation", "bld_quick_nav_locked_icon.png") is { } padlock) GUI.DrawTexture(W(middle - 44, 196, 88, 88), padlock, ScaleMode.ScaleToFit);
        Gui.Text(W(middle - 330, 300, 660, 50), "Not yet restored", 38, Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
        Gui.Text(W(middle - 330, 358, 660, 34), OpensAfter(building) + ".", 23, Gui.Dd1Text, TextAnchor.MiddleCenter);
        for (int i = 0; i < needed; i++)
        {
            var pip = W(middle - (needed * 44 - 12) / 2f + i * 44, 412, 32, 32);
            Gui.Fill(pip, new Color(.42f, .36f, .24f));
            Gui.Fill(new Rect(pip.x + 2, pip.y + 2, 28, 28), new Color(.03f, .03f, .03f));
            if (i < done) Gui.Fill(new Rect(pip.x + 7, pip.y + 7, 18, 18), CampaignPanelSkin.Brass);
        }
        Gui.Text(W(middle - 330, 456, 660, 30), done == 0 ? "None finished so far" : $"{done} finished so far", 19, Gui.Dd1Class, TextAnchor.MiddleCenter);
        ExpeditionSkin.Rule(W(middle - 200, 508, 400, 5));
        Gui.Text(W(middle - 300, 530, 600, 90), Promise(building), 22, Gui.Dd1Class, TextAnchor.UpperCenter);
    }

    /// <summary>"The Guild opens after 3 finished quests".</summary>
    private static string OpensAfter(string building)
    {
        int needed = S.Buildings.QuestsToOpen(building);
        return $"The {Name(building)} opens after {(needed == 1 ? "one finished quest" : needed + " finished quests")}";
    }
}
