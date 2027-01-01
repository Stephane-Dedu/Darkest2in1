using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// DD1's scrolls beside the party: a curio, an obstacle or a trap to deal with, a hungry party, and what was found. Their
/// places and words are DD1's own (screen.raid.darkest, overlay.loot.darkest, the string tables).
/// </summary>
internal sealed partial class CrawlUi
{
    /// <summary>One of DD1's scroll pictures, and where the plate for its title is.</summary>
    private readonly struct Page
    {
        public static readonly Page Sidebar = new("event_scroll_sidebar.png", 1348f, 200f, 400f, 69f);
        /// <summary>Further off, for somebody who is to be seen beside it.</summary>
        public static readonly Page Aside = new("event_scroll_sidebar.png", 1668f, 200f, 400f, 69f);
        public static readonly Page Basic = new("event_scroll_basic.png", 1342f, 140f, 518f, 78f);
        public static readonly Page Loot = new("event_scroll_loot.png", 1342f, 140f, 475f, 75f);

        private const float Width = 456f;
        private readonly string _picture;
        private readonly float _title;
        public readonly float Middle, Top, Height;

        private Page(string picture, float middle, float top, float height, float title) =>
            (_picture, Middle, Top, Height, _title) = (picture, middle, top, height, title);

        /// <summary>An area on the page, measured as DD1 does: sideways from its middle, down from its top.</summary>
        public Rect At(float x, float y, float width, float height) => new(Middle + x, Top + y, width, height);

        public void Draw(string title)
        {
            var paper = Scroll(_picture);
            if (paper != null) GUI.DrawTexture(At(-Width / 2f, 0f, Width, Height), paper);
            else Gui.Fill(At(-Width / 2f, 0f, Width, Height), new Color(0.05f, 0.04f, 0.03f, 0.93f));
            Gui.Text(At(-188f, _title - 26f, 376f, 52f), title, title.Length > 20 ? 28 : 33, Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
        }

        public void Say(string text, float y = 136f, float height = 104f) =>
            Gui.Text(At(-172f, y, 344f, height), text, 19, Gui.Dd1Text, TextAnchor.UpperCenter);
    }

    private readonly ScrollEntrance _entrance = new();
    private BattleSpoils _spoilsDismissed;
    private CurioReport _resultShown, _resultDismissed;
    private readonly LootGridUi _spoilsGrid = new(), _curioGrid = new();

    private static Texture2D Scroll(string file) => Art.Dd1("scrolls", file);
    private static string CurioWords(string id, string otherwise = null) => Dd1Text.Get("curios", id) ?? otherwise;
    private static string CurioName(string curio) => curio == Altar.CurioId ? "Altar of the Past" :
        (ExpeditionViewStage.HasProp(curio) ? null : NativeCurioArt.DisplayName(curio)) ?? CurioWords("str_curio_title_" + curio)
            ?? CurioWords("str_curio_title_" + Session.Current.Content.Curios.WordsOf(curio), HamletUi.Pretty(curio));

    /// <summary>What DD1 says came of it. Some paintings came with words of their own.</summary>
    internal static string CurioTold(CurioReport report)
    {
        string text = report.Text ?? HamletUi.Pretty(report.OutcomeType);
        if (!ExpeditionViewStage.HasProp(report.CurioId)) return NativeCurioArt.ResultText(report.CurioId, text);
        var words = CurioTelling.Keys(report, report.CurioId).Concat(CurioTelling.Keys(report, Session.Current.Content.Curios.WordsOf(report.CurioId)));
        return words.Select(id => CurioWords(id)).FirstOrDefault(found => found != null) ?? text;
    }

    // ---------------- something to deal with ----------------

    private void DrawPrompt(Crawl crawl, ExpeditionState exp)
    {
        Reading = false;
        if (exp.Camp != null) return;
        var tile = crawl.CurrentTile;
        string curio = crawl.CurioHere;
        bool obstacle = tile is { Content: HallContent.Obstacle, Resolved: false };
        bool trap = tile is { Content: HallContent.Trap, Resolved: false } && tile.Scouted;
        bool battleStuck = crawl.FightWaiting && !D.FightComing;
        string here = CrawlInventoryInput.CurioPanelKey(crawl);
        if (CurioDrop != null && curio != null) { string item = CurioDrop; CurioDrop = null; _curioPanel = here; UseOnCurio(crawl, curio, item); return; }
        if (CurioClicked && curio != null) _curioPanel = here;
        CurioClicked = false;
        CurioDrop = null;
        if (_curioPanel != here) curio = null;   // DD1: a curio waits until it is clicked
        Reading = curio != null;
        if (curio == null && !obstacle && !trap && !battleStuck) return;

        using var _ = _entrance.Enter((curio ?? tile?.ContentId ?? "fight") + here, "/ui/dungeon/prop_interaction");
        if (battleStuck) DrawHeldWay();
        else if (curio != null) DrawCurioPrompt(crawl, curio);
        else if (obstacle) DrawObstaclePrompt(exp, tile);
        else DrawTrapPrompt(crawl, tile);
    }

    private static string SelectedName => S.Save.Estate.Hero(D.SelectedHeroId)?.Name ?? "";

    private static void DrawHeldWay()
    {
        var page = Page.Loot;
        page.Draw("Enemies!");
        page.Say("The way is held. There is no going on without a fight.", 170f);
        if (Gui.DdButton(page.At(-120f, 330f, 240f, 56f), "Fight")) D.Fight();
    }

    private void DrawCurioPrompt(Crawl crawl, string curio)
    {
        var page = Page.Sidebar;
        page.Draw(CurioName(curio));
        if (curio == FadedMemory.CurioId)
        {
            page.Say("A remnant of another age. Its horrors have not forgotten you. Enter the memory and face the horror within.");
            if (ScrollButton(page.At(-152f, 240f, 124f, 69f), "byhand.png", "Confront the past.") || Pressed(lay: true)) { _curioPanel = null; D.Investigate(D.SelectedHeroId, null); return; }
            if (ScrollButton(page.At(75f, 240f, 124f, 69f), "pass.png", "Leave it") || Pressed(lay: false)) _curioPanel = null;
            return;
        }
        if (curio == Altar.CurioId)
        {
            page.Say("The dial on its face has stopped. The sand in its glass falls and never runs out. Somebody waits on the other side. Lay a hand on the stone, and the past is here.");
            if (ScrollButton(page.At(-152f, 240f, 124f, 69f), "byhand.png", "Touch it", tip: $"{SelectedName} will do it, and whoever the altar holds will stand before the party.\nNobody can camp here as long as it waits.") || Pressed(lay: true))
            {
                _curioPanel = null;
                Investigate(D.SelectedHeroId, null);
                return;
            }
            if (ScrollButton(page.At(75f, 240f, 124f, 69f), "pass.png", "Not yet") || Pressed(lay: false)) _curioPanel = null;
            return;
        }
        bool quest = crawl.QuestItemNeededHere != null;
        string what = quest ? CurioWords($"str_curio_tooltip_investigate_{curio}_with_quest_item") ?? CurioWords("str_curio_content_" + curio)
            : CurioWords("str_curio_content_" + curio) ?? CurioWords("str_curio_content_" + S.Content.Curios.WordsOf(curio));
        page.Say(what ?? $"{SelectedName} will investigate.");
        string how = CurioWords("str_curio_tooltip_investigate_" + curio, "Investigate")
            + $"\n{SelectedName} will do it. Select another hero to send them instead.";
        if (ScrollButton(page.At(-152f, 240f, 124f, 69f), "byhand.png", CurioWords("str_curio_tooltip_investigate_controller", "Investigate"), tip: how + "\nEnter does the same.") || Pressed(lay: true))
        {
            _curioPanel = null;
            Investigate(D.SelectedHeroId, null);
            return;
        }
        if (ScrollButton(page.At(75f, 240f, 124f, 69f), "pass.png", CurioWords("curio_tooltip_pass", "Ignore")) || Pressed(lay: false)) { _curioPanel = null; return; }

        // DD1's item slot: drag any item from the inventory into it (or onto the curio). The right item does
        // something (a key on a locked chest); any other has no effect and stays in the pack.
        var slot = page.At(-34f, 230f, 80f, 160f);
        ItemSlot(slot);
        if (Drag.Hovering<PackStack>(slot)) Gui.Fill(new Rect(slot.x, slot.yMax + 2f, slot.width, 4f), Gui.Gold);
        if (Drag.Drop<PackStack>(slot, out var put)) { UseOnCurio(crawl, curio, put.Key); return; }
        if (slot.Contains(Event.current.mousePosition))
            Gui.Tip(CurioWords(quest ? "curio_tooltip_quest_item_slot" : "curio_tooltip_item_slot", "Drag an item here to use it on this object."));
    }

    private void DrawObstaclePrompt(ExpeditionState exp, HallTile tile)
    {
        if (S.Content.Obstacles?.Get(tile.ContentId)?.AncestorTalk == true)
        {
            var beside = Page.Aside;
            beside.Draw(CurioWords($"str_obstacle_{tile.ContentId}_title", HamletUi.Pretty(tile.ContentId)));
            beside.Say(CurioWords($"str_obstacle_{tile.ContentId}_description", "Somebody stands in the way."));
            if (ScrollButton(beside.At(-62f, 240f, 124f, 69f), "byhand.png", CurioWords("obstacle_tooltip_ancestor_talk", "Listen..."))) D.ClearObstacle(byHand: true);
            return;
        }
        var page = Page.Sidebar;
        var words = ScenePropIndex.BlockerWords(ExpeditionViewStage.Instance?.NameAt(tile.Index));
        page.Draw(words?.Title ?? Words($"str_obstacle_{tile.ContentId}_title", HamletUi.Pretty(tile.ContentId)));
        page.Say(words?.Text ?? Words($"str_obstacle_{tile.ContentId}_description", "The way is blocked."));
        if (ScrollButton(page.At(-152f, 240f, 124f, 69f), "byhand.png", "Clear by hand",
            tip: Words("obstacle_tooltip_clear_by_hand", "Clear the obstacle by hand. It will take considerable effort...")))
        {
            ClearTheWay(byHand: true);
            return;
        }
        bool shovel = exp.Pack.Count(Supply.Shovel) > 0;
        var slot = page.At(34f, 230f, 80f, 160f);
        ItemSlot(slot);
        var icon = shovel ? Art.InventoryIcon(Supply.Shovel, 1, 1) : null;
        bool hover = slot.Contains(Event.current.mousePosition);
        if (icon != null) GUI.DrawTexture(new Rect(slot.x + 4f, slot.y + 8f, 72f, 144f), icon);
        if (icon != null && hover) Gui.Fill(new Rect(slot.x + 4f, slot.yMax - 6f, 72f, 3f), Gui.Gold);
        if (hover) Gui.Tip(shovel ? Words("str_inventory_title_supplyshovel", "Shovel") + "\n" + Words("str_inventory_description_supplyshovel", "Use to clear obstacles.")
            : Words("str_user_information_no_shovel", "You don't have a shovel!"));
        if (shovel && Gui.Hotspot(slot)) ClearTheWay(byHand: false);
    }

    private void DrawTrapPrompt(Crawl crawl, HallTile tile)
    {
        var page = Page.Sidebar;
        page.Draw(HamletUi.Pretty(tile.ContentId));
        // DD1: the selected hero tries, on their class's trap skill plus the bonus for having spotted it.
        int chance = Mathf.RoundToInt(crawl.TrapDisarmChance(D.SelectedHeroId, scouted: true) * 100f);
        page.Say($"{SelectedName} has {chance}% to disarm it (select another hero to send them). Failing springs it on them.");
        if (ScrollButton(page.At(-62f, 240f, 124f, 69f), "byhand.png", "Disarm") || TrapClicked) { TrapClicked = false; Disarm(); }
    }

    // ---------------- the hungry party ----------------

    private bool DrawHunger(Crawl crawl, ExpeditionState exp)
    {
        if (!exp.Hungry || exp.Camp != null) return false;
        var page = Page.Basic;
        using var _ = _entrance.Enter("hunger", "/ui/shared/window_popup");
        page.Draw(Words("str_ui_hunger_title", "Hunger"));
        var food = Scroll("inset_hunger.png");
        if (food != null) GUI.DrawTexture(page.At(-food.width / 2f, 145f, food.width, food.height), food);
        page.Say(Words("str_ui_hunger_content", "The exertions of adventuring have produced a growing hunger amongst the party."), 308f, 84f);
        string eat = Dd1Format.Fill(Words("str_ui_hunger_choice_eat", "Eat %.0f food, regain %d%% health"), crawl.MealForAll, crawl.MealHeals * 100f);
        if (!crawl.CanEat) eat += "\n" + Words("str_meal_not_enough_provisions", "(Not Enough Food)");
        string starve = Dd1Format.Fill(Words("str_ui_hunger_choice_starve", "Eat nothing, take %d%% damage plus stress damage"), crawl.StarvingHurts * 100f);
        if (ScrollButton(page.At(-150f, 384f, 124f, 69f), "eat.png", $"{Words("str_ui_eat", "Eat")} ({crawl.MealForAll}/{exp.Pack.Count(Supply.Food)})", crawl.CanEat, eat)) D.AnswerHunger(eat: true);
        else if (ScrollButton(page.At(26f, 384f, 124f, 69f), "starve.png", Words("str_ui_starve", "Starve"), tip: starve)) D.AnswerHunger(eat: false);
        return true;
    }

    // ---------------- what was found ----------------

    private bool DrawSpoils(Crawl crawl)
    {
        var spoils = crawl.LastSpoils;
        if (spoils == null || spoils == _spoilsDismissed) return false;
        if (spoils.Taken.Count == 0 && spoils.LeftBehind.Count == 0) { _spoilsDismissed = spoils; D.DismissSpoils(spoils); return false; }

        var page = Page.Loot;
        using var _ = _entrance.Enter(spoils, spoils.Kind == "camp" ? "/ui/dungeon/loot_popup_camping" : "/ui/dungeon/loot_popup_battle");
        string kind = spoils.Kind == "camp" ? "chest" : "battle";
        page.Draw(Words($"str_overlay_loot_{kind}_title", "Victory!"));
        page.Say(Words($"str_overlay_loot_{kind}_description", "You have found:"));
        int clicked = _spoilsGrid.DrawBattle(spoils, page.Middle, page.Top + 195f, S.Content.Items);
        if (clicked >= 0) TakeLeftBehind(crawl, spoils.LeftBehind, clicked, spoils.Taken);
        if (LootDone(page, spoils.LeftBehind))
        {
            _spoilsDismissed = spoils;
            if (spoils.Taken.Count > 0) Dd1Audio.Play("/ui/dungeon/loot_take_all");
            D.DismissSpoils(spoils);
        }
        return true;
    }

    /// <summary>What the last investigation turned up, until clicked away.</summary>
    private bool DrawCurioResult(ExpeditionState exp)
    {
        var report = D.LastCurio;
        if (report == null || report == _resultDismissed) return false;
        if (report != _resultShown) _resultShown = report;

        var page = Page.Loot;
        using var _ = _entrance.Enter(report, report.Loot.Count > 0 ? "/ui/dungeon/loot_popup_chest" : null);
        page.Draw(CurioName(report.CurioId));
        string who = S.Save.Estate.Hero(report.HeroId)?.Name ?? "";
        var lines = new List<string> { $"{who}: {CurioTold(report)}" };
        if (report.OutcomeType == "Quest") lines.Add(report.Text);
        if (report.ItemUsed != null) lines.Add($"Used {HamletUi.Pretty(report.ItemUsed)}.");
        lines.AddRange(report.Buffs.Select(id => Dd1TrinketEffect.Adapt(S.Content.Buffs?.Get(id))).Where(e => e is { Idle: false }).Select(e => e.Text + " (Quest)"));
        if (report.Light != 0f) lines.Add($"Light {report.Light:+0;-0}");
        lines.AddRange(report.Wounds);
        if (report.QuirkGained != null) lines.Add($"Gained the quirk {HamletUi.QuirkName(report.QuirkGained)}.");
        if (report.Purged != null) lines.Add($"Rid of {HamletUi.QuirkName(report.Purged)}.");
        if (report.Scouted) lines.Add("The way ahead is revealed.");
        float height = report.Loot.Count > 0 ? 92f : 230f;
        page.Say(string.Join("\n", lines), height: height);
        var told = page.At(-172f, 136f, 344f, height);
        if ((report.QuirkGained ?? report.Purged) is { } quirk && told.Contains(Event.current.mousePosition)) HamletUi.QuirkTip(quirk, anchor: told);

        int clicked = _curioGrid.DrawCurio(report, page.Middle, page.Top + 232f, S.Content.Items);
        if (clicked >= 0) TakeLeftBehind(D.Crawl, report.LeftBehind, clicked);
        if (LootDone(page, report.LeftBehind))
        {
            _resultDismissed = report;
            if (report.Loot.Count > report.LeftBehind.Count) Dd1Audio.Play("/ui/dungeon/loot_take_all");
            D.DismissCurio(report);
        }
        return true;
    }

    /// <summary>The button that closes a scroll of loot, once nothing the quest needs would stay behind.</summary>
    private static bool LootDone(Page page, List<LootDrop> left)
    {
        if (left.Count > 0) NoRoomHint(page);
        bool canLeave = Crawl.CanLeave(left);
        return Gui.DdButton(page.At(-110f, 398f, 220f, 50f), "Continue", canLeave, 24)
            || (canLeave && Event.current.type == EventType.KeyDown && Event.current.keyCode is KeyCode.Return or KeyCode.Space);
    }

    /// <summary>Under a loot scroll: how to make room for what the pack couldn't take.</summary>
    private static void NoRoomHint(Page page)
    {
        var area = page.At(-208f, page.Height + 4f, 416f, 50f);
        Gui.Fill(area, new Color(0f, 0f, 0f, 0.75f));
        Gui.Text(area, "No room: shift+click a pack item to drop it,\nthen click a greyed item to take it.", 18, Gui.Dd1Text, TextAnchor.MiddleCenter);
    }

    /// <summary>Loot the pack had no room for is waiting on a scroll (the pack stays in view to make room).</summary>
    private bool LootWaiting(Crawl crawl) =>
        (crawl.LastSpoils is { } sp && sp != _spoilsDismissed && sp.LeftBehind.Count > 0)
        || (D.LastCurio is { } cr && cr != _resultDismissed && cr.LeftBehind.Count > 0);

    private static void TakeLeftBehind(Crawl crawl, List<LootDrop> left, int index, List<LootDrop> taken = null)
    {
        if (crawl == null) return;
        var drop = index >= 0 && index < left.Count ? left[index] : null;
        bool complete = crawl.State.QuestComplete;
        if (crawl.TakeLeftBehind(left, index, taken))
        {
            if (!complete && crawl.State.QuestComplete)
            {
                Gui.Announce("Quest complete! You may return to the Hamlet.");
                Dd1Audio.Play("/general/party/quest_goal_complete");
            }
            Dd1Audio.Play("/ui/dungeon/loot_take_" + drop.Type);
            S.Persist();
        }
        else { Gui.Announce("No room in the pack."); Dd1Audio.Play("/ui/shared/button_invalid"); }
    }

    // ---------------- pieces ----------------

    private static void ItemSlot(Rect slot)
    {
        var frame = Scroll("use_inventory.png");
        if (frame != null) GUI.DrawTexture(new Rect(slot.x + 4f, slot.y + 8f, 72f, 144f), frame);
    }

    /// <summary>A DD1 scroll button (byhand.png, pass.png ...) with its label underneath.</summary>
    private static bool ScrollButton(Rect r, string icon, string label, bool enabled = true, string tip = null)
    {
        bool over = r.Contains(Event.current.mousePosition), hover = enabled && over;
        var tex = Scroll(icon);
        var old = GUI.color;
        if (!enabled) GUI.color = new Color(old.r * 0.4f, old.g * 0.4f, old.b * 0.4f, old.a);
        if (tex != null) GUI.DrawTexture(hover ? new Rect(r.x - 4f, r.y - 3f, r.width + 8f, r.height + 6f) : r, tex);
        else Gui.Fill(r, new Color(0.15f, 0.12f, 0.1f));
        GUI.color = old;
        Gui.Text(new Rect(r.x - 30f, r.yMax, r.width + 60f, 26f), label, 19, hover ? Color.white : enabled ? Gui.Dd1Name : Gui.Dim, TextAnchor.UpperCenter, heading: true);
        if (over && tip != null) Gui.Tip(tip);
        return enabled && Gui.Hotspot(r);
    }

    /// <summary>An inventory item used on the party's curio: the right one does what DD1 says; any other does nothing.</summary>
    private void UseOnCurio(Crawl crawl, string curio, string item)
    {
        bool works = item == crawl.QuestItemNeededHere || S.Content.Curios.UsefulItems(curio).Contains(item);
        if (!works)
        {
            Gui.Announce("Nothing happens.");
            Dd1Audio.Play("/ui/shared/button_invalid");
            return;
        }
        _curioPanel = null;
        Investigate(D.SelectedHeroId, item);
    }
}
