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
internal sealed class RoadScrolls
{
    private readonly IHands _hands;
    private string _curio;   // the curio whose page is open ("where:id")


    private readonly ScrollEntrance _entrance = new();
    private BattleSpoils _spoilsDismissed;
    private CurioReport _resultShown, _resultDismissed;
    private readonly LootGridUi _spoilsGrid = new(), _curioGrid = new();

    private static Session S => Session.Current;
    private static Driver D => Driver.Instance;

    public RoadScrolls(IHands hands) => _hands = hands;

    /// <summary>A curio's page is open: the keys belong to it.</summary>
    public static bool Reading { get; private set; }

    /// <summary>A curio's page is open, here or where the party came from.</summary>
    public bool CurioOpen => _curio != null;

    /// <summary>The curio before the party has its page open.</summary>
    public bool CurioOpenHere(Crawl crawl) => _curio != null && _curio == CrawlInventoryInput.CurioPanelKey(crawl);

    /// <summary>DD1's sign on an item in the pack while a curio's page is open: what it did to this curio before. Null: no sign.</summary>
    public string SignOn(string item, Crawl crawl)
    {
        if (!CurioOpenHere(crawl) || crawl.CurioHere is not { } curio || !S.Content.Curios.TakesItems(curio)
            || S.Content.Items.Get(item)?.Type is not ("supply" or "provision")) return null;
        return crawl.QuestItemNeededHere != null ? CurioLessons.Nothing : CurioLessons.Sign(S.Save.Estate, curio, item);
    }

    /// <summary>Which curio's page is open, as <see cref="CrawlInventoryInput.CurioPanelKey"/> names it; null: none.</summary>
    public string OpenCurio => _curio;

    private static string CurioWords(string id, string otherwise = null) => Dd1Text.Get("curios", id) ?? otherwise;
    internal static string CurioName(string curio) => curio == Altar.CurioId ? "Altar of the Past" :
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

    public void DrawPrompt(Crawl crawl, ExpeditionState exp)
    {
        Reading = false;
        if (exp.Camp != null) return;
        if (D.Tempted)   // somebody else decides
        {
            (_curio, HallThings.CurioClicked, HallThings.CurioDrop) = (null, false, null);
            return;
        }
        var tile = crawl.CurrentTile;
        string curio = crawl.CurioHere;
        bool obstacle = tile is { Content: HallContent.Obstacle, Resolved: false };
        bool trap = tile is { Content: HallContent.Trap, Resolved: false } && tile.Scouted;
        bool battleStuck = crawl.FightWaiting && !D.FightComing;
        string here = CrawlInventoryInput.CurioPanelKey(crawl);
        if (HallThings.CurioDrop != null && curio != null) { string item = HallThings.CurioDrop; HallThings.CurioDrop = null; _curio = here; UseOnCurio(crawl, curio, item); return; }
        bool clicked = HallThings.CurioClicked && curio != null;
        HallThings.CurioClicked = false;
        HallThings.CurioDrop = null;
        if (clicked && crawl.QuestItemNeededHere == null && S.Content.Curios.OpensAtOnce(curio)) { _hands.Investigate(D.SelectedHeroId, null); return; }
        if (clicked) _curio = here;
        if (_curio != here) curio = null;   // DD1: a curio waits until it is clicked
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
        var page = ScrollPage.Loot;
        page.Draw("Enemies!");
        page.Say("The way is held. There is no going on without a fight.", 170f);
        if (Gui.DdButton(page.At(-120f, 330f, 240f, 56f), "Fight")) D.Fight();
    }

    private void DrawCurioPrompt(Crawl crawl, string curio)
    {
        var page = ScrollPage.Sidebar;
        page.Draw(CurioName(curio));
        if (curio == FadedMemory.CurioId)
        {
            page.Say("A remnant of another age. Its horrors have not forgotten you. Enter the memory and face the horror within.");
            if (ScrollPage.Button(page.At(-152f, 240f, 124f, 69f), "byhand.png", "Confront the past.") || Pressed(lay: true)) { _curio = null; D.Investigate(D.SelectedHeroId, null); return; }
            if (ScrollPage.Button(page.At(75f, 240f, 124f, 69f), "pass.png", "Leave it") || Pressed(lay: false)) _curio = null;
            return;
        }
        if (curio == Altar.CurioId)
        {
            page.Say("The dial on its face has stopped. The sand in its glass falls and never runs out. Somebody waits on the other side. Lay a hand on the stone, and the past is here.");
            if (ScrollPage.Button(page.At(-152f, 240f, 124f, 69f), "byhand.png", "Touch it", tip: $"{SelectedName} will do it, and whoever the altar holds will stand before the party.\nNobody can camp here as long as it waits.") || Pressed(lay: true))
            {
                _curio = null;
                _hands.Investigate(D.SelectedHeroId, null);
                return;
            }
            if (ScrollPage.Button(page.At(75f, 240f, 124f, 69f), "pass.png", "Not yet") || Pressed(lay: false)) _curio = null;
            return;
        }
        bool quest = crawl.QuestItemNeededHere != null;
        string what = quest ? CurioWords($"str_curio_tooltip_investigate_{curio}_with_quest_item") ?? CurioWords("str_curio_content_" + curio)
            : CurioWords("str_curio_content_" + curio) ?? CurioWords("str_curio_content_" + S.Content.Curios.WordsOf(curio));
        page.Say(what ?? $"{SelectedName} will investigate.");
        string how = CurioWords("str_curio_tooltip_investigate_" + curio, "Investigate")
            + $"\n{SelectedName} will do it. Select another hero to send them instead.";
        if (ScrollPage.Button(page.At(-152f, 240f, 124f, 69f), "byhand.png", CurioWords("str_curio_tooltip_investigate_controller", "Investigate"), tip: how + "\nEnter does the same.") || Pressed(lay: true))
        {
            _curio = null;
            _hands.Investigate(D.SelectedHeroId, null);
            return;
        }
        if (ScrollPage.Button(page.At(75f, 240f, 124f, 69f), "pass.png", CurioWords("curio_tooltip_pass", "Ignore")) || Pressed(lay: false)) { _curio = null; return; }

        // DD1's item slot: drag any item from the inventory into it (or onto the curio). The right item does
        // something (a key on a locked chest); any other has no effect and stays in the pack.
        var slot = page.At(-34f, 230f, 80f, 160f);
        ScrollPage.ItemSlot(slot);
        if (Drag.Hovering<PackStack>(slot)) Gui.Fill(new Rect(slot.x, slot.yMax + 2f, slot.width, 4f), Gui.Gold);
        if (Drag.Drop<PackStack>(slot, out var put)) { UseOnCurio(crawl, curio, put.Key); return; }
        if (slot.Contains(Event.current.mousePosition))
            Gui.Tip(CurioWords(quest ? "curio_tooltip_quest_item_slot" : "curio_tooltip_item_slot", "Drag an item here to use it on this object."));
    }

    private void DrawObstaclePrompt(ExpeditionState exp, HallTile tile)
    {
        if (Talks(tile))
        {
            var beside = ScrollPage.Aside;
            beside.Draw(CurioWords($"str_obstacle_{tile.ContentId}_title", HamletUi.Pretty(tile.ContentId)));
            beside.Say(CurioWords($"str_obstacle_{tile.ContentId}_description", "Somebody stands in the way."));
            if (ScrollPage.Button(beside.At(-62f, 240f, 124f, 69f), "byhand.png", CurioWords("obstacle_tooltip_ancestor_talk", "Listen..."))) D.ClearObstacle(byHand: true);
            return;
        }
        var page = ScrollPage.Sidebar;
        var words = ScenePropIndex.BlockerWords(ExpeditionViewStage.Instance?.NameAt(tile.Index));
        page.Draw(words?.Title ?? ScrollPage.Words($"str_obstacle_{tile.ContentId}_title", HamletUi.Pretty(tile.ContentId)));
        page.Say(words?.Text ?? ScrollPage.Words($"str_obstacle_{tile.ContentId}_description", "The way is blocked."));
        if (ScrollPage.Button(page.At(-152f, 240f, 124f, 69f), "byhand.png", "Clear by hand",
            tip: ScrollPage.Words("obstacle_tooltip_clear_by_hand", "Clear the obstacle by hand. It will take considerable effort...")))
        {
            _hands.ClearTheWay(byHand: true);
            return;
        }
        bool shovel = exp.Pack.Count(Supply.Shovel) > 0;
        var slot = page.At(34f, 230f, 80f, 160f);
        ScrollPage.ItemSlot(slot);
        var icon = shovel ? Art.InventoryIcon(Supply.Shovel, 1, 1) : null;
        bool hover = slot.Contains(Event.current.mousePosition);
        if (icon != null) GUI.DrawTexture(new Rect(slot.x + 4f, slot.y + 8f, 72f, 144f), icon);
        if (icon != null && hover) Gui.Fill(new Rect(slot.x + 4f, slot.yMax - 6f, 72f, 3f), Gui.Gold);
        if (hover) Gui.Tip(shovel ? ScrollPage.Words("str_inventory_title_supplyshovel", "Shovel") + "\n" + ScrollPage.Words("str_inventory_description_supplyshovel", "Use to clear obstacles.")
            : ScrollPage.Words("str_user_information_no_shovel", "You don't have a shovel!"));
        if (shovel && Gui.Hotspot(slot)) _hands.ClearTheWay(byHand: false);
    }

    private void DrawTrapPrompt(Crawl crawl, HallTile tile)
    {
        var page = ScrollPage.Sidebar;
        page.Draw(HamletUi.Pretty(tile.ContentId));
        // DD1: the selected hero tries, on their class's trap skill plus the bonus for having spotted it.
        int chance = Mathf.RoundToInt(crawl.TrapDisarmChance(D.SelectedHeroId, scouted: true) * 100f);
        page.Say($"{SelectedName} has {chance}% to disarm it (select another hero to send them). Failing springs it on them.");
        if (ScrollPage.Button(page.At(-62f, 240f, 124f, 69f), "byhand.png", "Disarm") || HallThings.TrapClicked) { HallThings.TrapClicked = false; _hands.Disarm(); }
    }

    // ---------------- the hungry party ----------------

    public bool DrawHunger(Crawl crawl, ExpeditionState exp)
    {
        if (!exp.Hungry || exp.Camp != null) return false;
        var page = ScrollPage.Basic;
        using var _ = _entrance.Enter("hunger", "/ui/shared/window_popup");
        page.Draw(ScrollPage.Words("str_ui_hunger_title", "Hunger"));
        var food = ScrollPage.Picture("inset_hunger.png");
        if (food != null) GUI.DrawTexture(page.At(-food.width / 2f, 145f, food.width, food.height), food);
        page.Say(ScrollPage.Words("str_ui_hunger_content", "The exertions of adventuring have produced a growing hunger amongst the party."), 308f, 84f);
        string eat = Dd1Format.Fill(ScrollPage.Words("str_ui_hunger_choice_eat", "Eat %.0f food, regain %d%% health"), crawl.MealForAll, crawl.MealHeals * 100f);
        if (!crawl.CanEat) eat += "\n" + ScrollPage.Words("str_meal_not_enough_provisions", "(Not Enough Food)");
        string starve = Dd1Format.Fill(ScrollPage.Words("str_ui_hunger_choice_starve", "Eat nothing, take %d%% damage plus stress damage"), crawl.StarvingHurts * 100f);
        if (ScrollPage.Button(page.At(-150f, 384f, 124f, 69f), "eat.png", $"{ScrollPage.Words("str_ui_eat", "Eat")} ({crawl.MealForAll}/{exp.Pack.Count(Supply.Food)})", crawl.CanEat, eat)) D.AnswerHunger(eat: true);
        else if (ScrollPage.Button(page.At(26f, 384f, 124f, 69f), "starve.png", ScrollPage.Words("str_ui_starve", "Starve"), tip: starve)) D.AnswerHunger(eat: false);
        return true;
    }

    // ---------------- what was found ----------------

    public bool DrawSpoils(Crawl crawl)
    {
        var spoils = crawl.LastSpoils;
        if (spoils == null || spoils == _spoilsDismissed) return false;
        if (spoils.Taken.Count == 0 && spoils.LeftBehind.Count == 0) { _spoilsDismissed = spoils; D.DismissSpoils(spoils); return false; }

        var page = ScrollPage.Loot;
        using var _ = _entrance.Enter(spoils, spoils.Kind == "camp" ? "/ui/dungeon/loot_popup_camping" : "/ui/dungeon/loot_popup_battle");
        string kind = spoils.Kind == "camp" ? "chest" : "battle";
        page.Draw(ScrollPage.Words($"str_overlay_loot_{kind}_title", "Victory!"));
        page.Say(ScrollPage.Words($"str_overlay_loot_{kind}_description", "You have found:"));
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
    public bool DrawCurioResult(ExpeditionState exp)
    {
        var report = D.LastCurio;
        if (report == null || report == _resultDismissed) return false;
        if (report != _resultShown) _resultShown = report;

        var page = ScrollPage.Loot;
        using var _ = _entrance.Enter(report, report.Loot.Count > 0 ? "/ui/dungeon/loot_popup_chest" : null);
        page.Draw(CurioName(report.CurioId));
        string who = S.Save.Estate.Hero(report.HeroId)?.Name ?? "";
        var lines = new List<string> { report.Kept.Count == 0 ? $"{who}: {CurioTold(report)}" : $"{who} keeps what was in it: {string.Join(", ", report.Kept.Select(ItemArt.Told))}." };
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
    private static bool LootDone(ScrollPage page, List<LootDrop> left)
    {
        if (left.Count > 0) NoRoomHint(page);
        bool canLeave = Crawl.CanLeave(left);
        return Gui.DdButton(page.At(-110f, 398f, 220f, 50f), "Continue", canLeave, 24)
            || (canLeave && Event.current.type == EventType.KeyDown && Event.current.keyCode is KeyCode.Return or KeyCode.Space);
    }

    /// <summary>Under a loot scroll: how to make room for what the pack couldn't take.</summary>
    private static void NoRoomHint(ScrollPage page)
    {
        var area = page.At(-208f, page.Height + 4f, 416f, 50f);
        Gui.Fill(area, new Color(0f, 0f, 0f, 0.75f));
        Gui.Text(area, "No room: shift+click a pack item to drop it,\nthen click a greyed item to take it.", 18, Gui.Dd1Text, TextAnchor.MiddleCenter);
    }

    /// <summary>What on the road opens the pack by itself, as in DD1: loot, hunger, rubble, and a curio that takes an item. Null: nothing.</summary>
    public object NeedsPack(Crawl crawl, ExpeditionState exp)
    {
        if (crawl.LastSpoils is { } spoils && spoils != _spoilsDismissed && spoils.Taken.Count + spoils.LeftBehind.Count > 0) return spoils;
        if (D.LastCurio is { } found && found != _resultDismissed) return found.Loot.Count > 0 ? found : null;
        if (exp.Camp != null) return null;
        if (exp.Hungry) return "hunger";
        if (_curio != null) return CurioOpenHere(crawl) && S.Content.Curios.TakesItems(crawl.CurioHere) ? _curio : null;
        return crawl.CurrentTile is { Content: HallContent.Obstacle, Resolved: false } rubble && !Talks(rubble) ? rubble : null;
    }

    /// <summary>Somebody stands in the way who only wants to be heard.</summary>
    private static bool Talks(HallTile tile) => S.Content.Obstacles?.Get(tile.ContentId)?.AncestorTalk == true;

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

    /// <summary>An inventory item used on the party's curio: the right one does what DD1 says; any other does nothing.</summary>
    public void UseOnCurio(Crawl crawl, string curio, string item)
    {
        bool works = item == crawl.QuestItemNeededHere || S.Content.Curios.UsefulItems(curio).Contains(item);
        if (!works)
        {
            Gui.Announce(CurioWords("str_curio_item_had_no_effect", "That item had no effect."));
            if (CurioLessons.Learn(S.Save.Estate, curio, item, null)) S.Persist();
            Dd1Audio.Play("/ui/shared/button_invalid");
            return;
        }
        _curio = null;
        _hands.Investigate(D.SelectedHeroId, item);
    }

    /// <summary>While a curio's page is open: Enter or the space bar lays hands on it, S or the down arrow leaves it.</summary>
    private static bool Pressed(bool lay)
    {
        var e = Event.current;
        if (e.type != EventType.KeyDown || !(lay ? e.keyCode is KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Space
            : e.keyCode is KeyCode.S or KeyCode.DownArrow)) return false;
        e.Use();
        return true;
    }
}

/// <summary>Whoever shows a hero at what the player asked for on a scroll.</summary>
internal interface IHands
{
    /// <summary>The hero opens the curio, with this item or with bare hands.</summary>
    void Investigate(string hero, string item);
    /// <summary>The chosen hero clears the way, with their hands or with a shovel.</summary>
    void ClearTheWay(bool byHand);
    /// <summary>The chosen hero works at the trap.</summary>
    void Disarm();
}
