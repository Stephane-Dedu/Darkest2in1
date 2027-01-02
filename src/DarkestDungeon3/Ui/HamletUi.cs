using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// The perspective Hamlet with DD1 service placement, estate roster, quick navigation and heirlooms.
/// The town remains behind its service windows; cold entry uses the torch gate until scenery is ready.
/// </summary>
internal sealed partial class HamletUi
{
    private enum Panel { Town, StageCoach, Abbey, Tavern, Sanitarium, Wagon, Graveyard, Memorial, Closed, Hero, Log, Guild, Academy, Blacksmith, Survivalist }

    private Panel _panel = Panel.Town;
    internal bool InTown => _panel == Panel.Town;
    private string _building;          // the building whose window is open
    private string _heroId;
    private Vector2 _panelScroll, _logScroll;
    private readonly ActivityLogUi _activityLog = new();

    public bool WantsEmbark;
    /// <summary>The house whose page is open, or null in the street.</summary>
    internal string OpenHouse => _panel == Panel.Town ? null : _building ?? "";
    internal bool OptionsOpen => _regionsOpen;

    private static Session S => Session.Current;
    private static Estate E => S.Save.Estate;

    // ---- DD1 layout (campaign/town/*.layout.darkest) ----
    private const float RosterX = RosterColumn.X;
    private static readonly Rect Window = new(144, 132, 1395, 776);
    private const float NavX = 70, NavY = 230, NavSpacing = 68;
    private const float BarY = 958;

    private static readonly string[] NavOrder =
        { Buildings.StageCoach, Buildings.Blacksmith, Buildings.Guild, Buildings.Academy, Buildings.Survivalist, Buildings.Tavern, Buildings.Abbey, Buildings.Sanitarium, Buildings.NomadWagon, Buildings.Graveyard };

    private string _hovered;

    public void Draw()
    {
        var stage = Dd2.HamletStage.Instance;
        stage?.Request();
        if (stage?.Ready != true)
        {
            Dd1Audio.StopNarration();
            DrawTownLoading(stage);
            return;
        }
        Ancestor.Greet();
        S.Hamlet.WriteDownTraining(Dd2.HeroSkills.Taught);
        if (_panel != Panel.Memorial || _memorialEstate != E) Dd1Audio.StopNarration();
        var recruit = _panel == Panel.StageCoach && _recruitSheet ? E.Recruits.FirstOrDefault(r => r.Id == _heroId) : null;
        bool enabled = GUI.enabled;
        try
        {
            if (recruit != null || _regionsOpen) GUI.enabled = false;
            DrawPage();
        }
        finally { GUI.enabled = enabled; }
        if (_regionsOpen)
        {
            Gui.Fill(new Rect(0, 0, Gui.W, Gui.H), new Color(0, 0, 0, 0.55f));
            DrawRegions();
            return;
        }
        recruit = _panel == Panel.StageCoach && _recruitSheet ? E.Recruits.FirstOrDefault(r => r.Id == _heroId) : null;
        if (recruit == null) { _recruitSheet = false; return; }
        Gui.Fill(new Rect(0, 0, Gui.W, Gui.H), new Color(0, 0, 0, 0.55f));
        HeroSheet.Draw(recruit, id => _heroId = id, () => _recruitSheet = false, readOnly: true,
                       cycle: E.Recruits.Select(r => r.Id).ToList());
    }

    private void DrawPage()
    {
        var hamlet = S.Hamlet;

        // DD1's town crier announces the week's event once per visit.
        bool eventOpen = E.TownEventId != null && _eventSeenWeek != E.Week;
        FollowWindow(eventOpen);
        bool windowOpen = _panel != Panel.Town || eventOpen;
        DrawTown(interactive: !windowOpen && !(HeroSheet.RealmOpen && RealmInventory.Panel.Contains(Event.current.mousePosition)));
        DrawEstateTitle();
        DrawNav();
        DrawRoster();
        DrawEstateBar();
        if (!windowOpen && !HeroSheet.RealmOpen && !_exchangeOpen && !_regionsOpen) DrawTownControls();

        if (eventOpen)
        {
            Gui.Fill(new Rect(0, 0, 1550, 958), new Color(0, 0, 0, 0.55f));
            DrawTownEvent(hamlet);
        }
        else
        {
            // DD1's Trinket Inventory lies over the right of a hero sheet or building window: over it, only it
            // takes the mouse (the window under it is still drawn).
            bool realm = HeroSheet.RealmOpen;
            bool overRealm = realm && Event.current.type != EventType.Repaint && RealmInventory.Panel.Contains(Event.current.mousePosition);
            var sheetHero = _panel == Panel.Hero ? E.Hero(_heroId) : null;
            float shade = Mathf.Max(windowOpen ? .55f * Opening : .55f * Closing, realm ? .4f : 0f);
            if (shade > 0f) Gui.Fill(new Rect(0, 0, 1550, 958), new Color(0, 0, 0, shade));
            DrawLeavingWindow(hamlet);
            if (!overRealm && windowOpen) DrawGrowingWindow(hamlet);
            if (realm) RealmInventory.Draw(sheetHero, () => HeroSheet.RealmOpen = false);
        }
        DrawNavName();
        DrawTalk(eventOpen);
    }

    private bool _exchangeOpen;

    private void DrawHeirloomExchange()
    {
        var rates = S.Campaign.HeirloomRates;
        var r = new Rect(400, BarY - 40 - rates.Count / 3 * 64 - 70, 720, 70 + (rates.Count + 2) / 3 * 64);
        Gui.Fill(r, new Color(0.03f, 0.025f, 0.02f, 0.95f));
        Gui.Fill(new Rect(r.x, r.y, r.width, 2), new Color(0.45f, 0.38f, 0.24f));
        Gui.Text(new Rect(r.x, r.y + 8, r.width, 40), "Heirloom exchange", 30, Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
        Texture2D Icon(string type) => Art.Dd1("shared", "estate", $"currency.{type}.icon.png");
        for (int i = 0; i < rates.Count; i++)
        {
            var (from, fromAmount, to, toAmount) = rates[i];
            var cell = new Rect(r.x + 12 + (i % 3) * 236, r.y + 56 + (i / 3) * 64, 228, 58);
            bool can = E.Get(from) >= fromAmount;
            bool hover = can && cell.Contains(Event.current.mousePosition);
            Gui.Fill(cell, hover ? new Color(0.2f, 0.16f, 0.1f, 0.95f) : new Color(0.08f, 0.07f, 0.06f, 0.9f));
            var old = GUI.color;
            if (!can) GUI.color = Gui.Dimmed(0.45f);
            Gui.Text(new Rect(cell.x + 6, cell.y + 12, 30, 34), fromAmount.ToString(), 24, Gui.Dd1Text, TextAnchor.MiddleRight, heading: true);
            if (Icon(from) is { } fi) GUI.DrawTexture(new Rect(cell.x + 40, cell.y + 9, 40, 40), fi);
            Gui.Text(new Rect(cell.x + 84, cell.y + 12, 40, 34), "→", 24, Gui.Dd1Class, TextAnchor.MiddleCenter);
            Gui.Text(new Rect(cell.x + 124, cell.y + 12, 30, 34), toAmount.ToString(), 24, Gui.Dd1Text, TextAnchor.MiddleRight, heading: true);
            if (Icon(to) is { } ti) GUI.DrawTexture(new Rect(cell.x + 158, cell.y + 9, 40, 40), ti);
            GUI.color = old;
            if (can && Gui.Hotspot(cell) && S.Hamlet.Exchange(from, to))
            {
                Dd1Audio.Play("/ui/town/heirloom_exchange_confirm");
                S.Persist();
            }
        }
    }

    private int _eventSeenWeek = -1;
    private bool _eventHeard;
    private static readonly System.Text.RegularExpressions.Regex Markup = new("\\{[^}]*\\}");

    private static Texture2D EventArt(string file) => Art.Dd1("campaign", "town", "town_event", file);

    private void DrawTownEvent(Hamlet hamlet)
    {
        var ev = hamlet.CurrentEvent;
        if (ev == null) { _eventSeenWeek = E.Week; return; }
        if (!_eventHeard)
        {
            _eventHeard = true;
            Dd1Audio.Play("/town/town_event_display_" + (ev.Id == "plot_quest_town_invasion_0" ? "bandit_incursion" : ev.Tone));
        }
        var bg = EventArt("town_event.background.png");
        if (bg != null) GUI.DrawTexture(Window, bg); else Gui.Fill(Window, new Color(0.04f, 0.035f, 0.03f, 0.96f));
        var crier = EventArt("town_event.character.png");
        if (crier != null)
        {
            float k = Mathf.Min(1f, (Window.height - 4) / crier.height);
            GUI.DrawTexture(new Rect(Window.x - 5, Window.yMax - crier.height * k - 2, crier.width * k, crier.height * k), crier);
        }
        // The plate for the page's name is painted into DD1's background.
        ExpeditionSkin.OutlinedHeading(new Rect(Window.x + 112, Window.y + 39, 300, 74), Dd1Text.Get("miscellaneous", "town_name_town_Event") ?? "Hear Ye, Hear Ye!", 34, CampaignPanelSkin.Brass);
        float cx = Window.x + 1030;
        var frame = EventArt($"town_event.tone_frame_{ev.Tone}.png");
        if (frame != null) GUI.DrawTexture(new Rect(cx - frame.width / 2f, Window.y + 115 - 20, frame.width, frame.height), frame);
        Gui.Text(new Rect(cx - 300, Window.y + 128, 600, 48), EventTitle(ev), 40, Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
        var image = EventArt($"town_event.image_{ev.Id}.png");
        if (image != null) GUI.DrawTexture(new Rect(cx - 250, Window.y + 216, 500, 240), image);
        string text = Dd1Text.Get("miscellaneous", "town_event_description_" + ev.Id) ?? "";
        text = Markup.Replace(text, "");
        var ink = new Color(21 / 255f, 14 / 255f, 5 / 255f);   // the description sits on parchment
        Gui.Text(new Rect(cx - 242, Window.y + 476, 485, 130), text, 21, ink, TextAnchor.UpperCenter);
        // What it does for the week, in the dark band DD1 keeps for it (result_pos).
        var lines = EventLines(ev);
        for (int i = 0; i < lines.Count; i++)
            Gui.Text(new Rect(cx - 256, Window.y + 652 - lines.Count * 11 + i * 22, 512, 22), lines[i], 18, Gui.Dd1Name, TextAnchor.MiddleCenter);
        if (Gui.DdButton(new Rect(cx - 110, Window.y + 688, 220, 50), "Continue", true, 26)
            || (Event.current.type == EventType.KeyDown && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.Escape)))
        {
            _eventSeenWeek = E.Week;
            _eventHeard = false;
        }
    }

    internal static string EventTitle(TownEvent ev) => Dd1Text.Get("miscellaneous", "town_event_title_" + ev.Id) ?? Pretty(ev.Id);

    /// <summary>What a town event does for the week, line by line.</summary>
    internal static List<string> EventLines(TownEvent ev) => TownEventLines.Of(ev, S.Hamlet.Dd1.Buffs, id => Dd1Text.Get("miscellaneous", id),
        c => S.Hamlet.CanJoin(c) ? Pretty(c) : null, RegionsOf, q => Dd1Text.Get("miscellaneous", "town_quest_name_" + q) ?? Pretty(q));

    /// <summary>The campaign's open regions that stand for one of DD1's dungeons ("The Sprawl" for its Ruins).</summary>
    private static string RegionsOf(string dungeon)
    {
        var open = CampaignRegions.AtLocation(E, dungeon);
        return open.Count > 0 ? string.Join(" and ", open.Select(S.Zones.ZoneName)) : S.Zones.ZoneName(dungeon);
    }

    private bool IsOpen(string building) =>
        building == Buildings.Memorial || building == Buildings.Graveyard || S.Buildings.IsOpen(building, E);

    private void DrawTown(bool interactive) => DrawThreeDimensionalTown(interactive);

    private static string Name(string building) => building switch
    {
        Buildings.StageCoach => "Stage Coach",
        Buildings.NomadWagon => "Nomad Wagon",
        Buildings.Survivalist => "Survivalist",
        Buildings.Memorial => "Memorial",
        _ => Pretty(building),
    };

    /// <summary>The survivalist and the nomad wagon are the two DD1 gave no door.</summary>
    private static string EnterSound(string building) => building switch
    {
        Buildings.StageCoach => "/town/enter_coach",
        Buildings.Survivalist or Buildings.NomadWagon or Buildings.Academy => "/ui/town/page_open",
        _ => "/town/enter_" + building,
    };

    private void Open(string building)
    {
        Dd1Audio.Play(EnterSound(building));
        Ancestor.On("enter_building", building);
        _building = building;
        _panelScroll = Vector2.zero;
        _panel = building switch
        {
            Buildings.StageCoach => Panel.StageCoach,
            Buildings.Abbey => Panel.Abbey,
            Buildings.Tavern => Panel.Tavern,
            Buildings.Sanitarium => Panel.Sanitarium,
            Buildings.NomadWagon => Panel.Wagon,
            Buildings.Graveyard => Panel.Graveyard,
            Buildings.Memorial => Panel.Memorial,
            Buildings.Guild => Panel.Guild,
            Buildings.Academy => Panel.Academy,
            Buildings.Blacksmith => Panel.Blacksmith,
            Buildings.Survivalist => Panel.Survivalist,
            _ => Panel.Log,
        };
        if (!IsOpen(building)) _panel = Panel.Closed;
    }

    private static bool TakesHeroes(string building) => building is Buildings.Blacksmith or Buildings.Guild or Buildings.Academy or Buildings.Survivalist
        or Buildings.Tavern or Buildings.Abbey or Buildings.Sanitarium;

    /// <summary>A hero carried to a building: its window opens with them in it. A closed one turns them away.</summary>
    private void Visit(string building, string heroId)
    {
        if (!TakesHeroes(building) || !IsOpen(building))
        {
            Gui.Announce(IsOpen(building) ? $"The {Name(building)} has no place for a hero." : OpensAfter(building) + ".");
            Dd1Audio.Play("/ui/town/character_show_restriction");
            return;
        }
        Open(building);
        if (_panel is Panel.Tavern or Panel.Abbey or Panel.Sanitarium) return;   // there the slots choose what they do
        _heroId = heroId;
        Dd1Audio.Play("/ui/town/character_add");
    }

    /// <summary>"Opens after 3 quests, 1 finished".</summary>
    private static string StillClosed(string building) => $"Opens after {S.Buildings.QuestsToOpen(building)} quests, {E.QuestsCompleted} finished";

    // ---------------------------------------------------------------- chrome

    private void DrawEstateTitle()
    {
        ExpeditionSkin.Banner(EstateTitleBounds, ExpeditionSkin.Ivory);
        ExpeditionSkin.OutlinedHeading(new Rect(146, 38, 445, 45), E.Name, 34, ExpeditionSkin.Ivory);
        ExpeditionSkin.Text(new Rect(148, 81, 435, 28), $"Week {E.Week + 1}", 20, ExpeditionSkin.Brass);
    }

    private void DrawNav()
    {
        for (int i = 0; i < NavOrder.Length; i++)
        {
            string b = NavOrder[i];
            var r = new Rect(NavX - 28, NavY + i * NavSpacing, 56, 56);
            bool open = IsOpen(b);
            bool selected = _building == b && _panel != Panel.Town;
            if (Drag.Drop<HeroDrag>(r, out var brought)) { Visit(b, brought.HeroId); return; }
            if (selected || r.Contains(Event.current.mousePosition)) r.y -= 5;   // DD1's "selected hop"
            var old = GUI.color;
            if (!open) GUI.color = Gui.Dimmed(0.45f);
            var icon = Art.BuildingSign(b);
            if (icon != null) GUI.DrawTexture(r, icon); else Gui.Fill(r, new Color(0.2f, 0.2f, 0.2f));
            GUI.color = old;
            if (!open)
            {
                var lockIcon = Art.Dd1("campaign", "town", "building_navigation", "bld_quick_nav_locked_icon.png");
                if (lockIcon != null) GUI.DrawTexture(new Rect(r.x + 14, r.y + 14, 28, 28), lockIcon, ScaleMode.ScaleToFit);
            }
            if (Gui.Hotspot(r, over: ButtonSounds.OverHouse)) Open(b);
        }
    }

    /// <summary>The name of the house whose sign the mouse is on, over whatever window is open beside it. The open house itself
    /// has its name as the window's heading.</summary>
    private void DrawNavName()
    {
        if (Event.current.type != EventType.Repaint) return;
        for (int i = 0; i < NavOrder.Length; i++)
        {
            string b = NavOrder[i];
            var r = new Rect(NavX - 28, NavY + i * NavSpacing, 56, 56);
            if (!r.Contains(Event.current.mousePosition) || _building == b && _panel != Panel.Town) continue;
            bool open = IsOpen(b);
            r.y -= 5;
            float wide = Mathf.Max(ExpeditionSkin.Width(Name(b), 24, heading: true), open ? 0f : ExpeditionSkin.Width(StillClosed(b), 18));
            Gui.Fill(new Rect(r.xMax + 4, r.y + (open ? 8 : 0), wide + 20, open ? 40 : 58), new Color(.02f, .018f, .017f, .98f));
            Gui.Text(new Rect(r.xMax + 14, r.y + (open ? 8 : 0), 300, open ? 40 : 34), Name(b), 24, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
            if (!open) Gui.Text(new Rect(r.xMax + 14, r.y + 31, 400, 24), StillClosed(b), 18, Drag.Carrying<HeroDrag>() ? CampaignPanelSkin.Red : Gui.Dd1Class, TextAnchor.MiddleLeft);
        }
    }

    private void DrawRoster()
    {
        // Resolve a recruit's release before the roster's click handlers can change the open page.
        if (_panel == Panel.StageCoach && Drag.Drop<RecruitDrag>(RosterColumn.Area, out var hired))
        {
            if (S.Hamlet.Recruit(hired.HeroId))
            {
                Dd1Audio.Play("/ui/town/character_add");
                Dd1Audio.Play("/town/stage_coach_purchase");
                Ancestor.Welcome(E.Hero(hired.HeroId)?.ClassId);
                S.Persist();
            }
            else
            {
                Gui.Announce($"The roster is full ({E.Roster.Count}/{S.Buildings.RosterSize(E)}).");
                Dd1Audio.Play("/ui/town/character_add_full");
            }
        }
        // A hero can be carried from here to a slot, or to any building: in the town itself or on its sign at the left.
        bool service = _panel is Panel.Blacksmith or Panel.Guild or Panel.Academy or Panel.Survivalist;
        var clicked = RosterColumn.Draw(E, S.Buildings.RosterSize(E), h => new RosterColumn.Look(highlight: (_panel == Panel.Hero || service) && _heroId == h.Id), draggable: true);
        if (Drag.Drop<HeroDrag>(RosterColumn.Area, out var back) && back.FromSlot >= SlotBase)
        {
            S.Hamlet.CancelActivity(back.HeroId);
            Dd1Audio.Play("/ui/town/character_remove");
            S.Persist();
        }
        // DD1: a right-click opens the hero's page from anywhere; a click hands them to the house that is open, if it takes one.
        var asked = RosterColumn.RightClickedHero;
        if ((asked ?? clicked) is { } hero)
        {
            _heroId = hero.Id;
            if (asked != null || !service)
            {
                _panel = Panel.Hero;
                _building = null;
            }
        }
    }

    /// <summary>
    /// DD1's estate summary (campaign/town/estate_summary + shared/estate layouts): the gold pile and amount at
    /// currency_pos (200,42) of the bar at (0,958), the heirlooms 200 further then 74 apart with their counts beside
    /// them, the heirloom exchange at (700,51), and the navigation buttons from (1800,45) leftwards 110 apart: realm
    /// inventory, activity log, town event. The embark plate sits at DD1's embark_party_pos (754,871).
    /// </summary>
    private void DrawEstateBar()
    {
        Gui.Fill(new Rect(0, BarY, Gui.W, Gui.H - BarY), new Color(0, 0, 0, 0.8f));
        Gui.Fill(new Rect(0, BarY, Gui.W, 2), new Color(0.35f, 0.29f, 0.18f));
        var anchor = new Vector2(200, BarY + 42);

        // estate_large_currency_layout: icon at (0,-50), number at (90,-16).
        var gold = Art.Dd1("shared", "estate", "currency.gold.large_icon.png");
        if (gold != null) GUI.DrawTexture(new Rect(anchor.x - 30, anchor.y - 50, 88, 88), gold);
        Gui.Text(new Rect(anchor.x + 60, anchor.y - 36, 150, 40), Gui.Num(E.Get(Currency.Gold), "#,0"), 32, Gui.Gold, TextAnchor.MiddleLeft, heading: true);

        // estate_currency_heirloom_layout: icon at (0,-10), number at (38,-4); currency_spacing 74.
        var heirlooms = new[] { (Currency.Bust, "bust"), (Currency.Portrait, "portrait"), (Currency.Deed, "deed"), (Currency.Crest, "crest") };
        for (int i = 0; i < heirlooms.Length; i++)
        {
            var (cur, icon) = heirlooms[i];
            float x = anchor.x + 200 + i * 74;
            var tex = Art.Dd1("shared", "estate", $"currency.{icon}.icon.png");
            if (tex != null) GUI.DrawTexture(new Rect(x - 4, anchor.y - 30, 40, 40), tex);
            Gui.Text(new Rect(x + 34, anchor.y - 28, 44, 32), E.Get(cur).ToString(), 22, Gui.Dd1Text, TextAnchor.MiddleLeft, heading: true);
            if (new Rect(x - 4, anchor.y - 30, 74, 40).Contains(Event.current.mousePosition))
                Gui.Text(new Rect(x - 60, anchor.y - 64, 170, 26), HamletUi.Pretty(icon) + "s", 18, Gui.Dd1Text, TextAnchor.MiddleCenter);
        }

        var he = Art.Dd1("campaign", "town", "heirloom_exchange", _exchangeOpen ? "he_icon_selected.png" : "he_icon_idle.png");
        var heRect = new Rect(700, BarY + 22, 58, 59);
        if (he != null) GUI.DrawTexture(heRect, he, ScaleMode.ScaleToFit); else Gui.Fill(heRect, new Color(0.2f, 0.17f, 0.12f));
        if (heRect.Contains(Event.current.mousePosition)) Gui.Text(new Rect(heRect.x - 80, heRect.y - 30, 220, 28), "Heirloom exchange", 18, Gui.Dd1Text, TextAnchor.MiddleCenter);
        if (Gui.Hotspot(heRect))
        {
            _exchangeOpen = !_exchangeOpen;
            Dd1Audio.Play(_exchangeOpen ? "/ui/town/heirloom_exchange_open" : "/ui/town/heirloom_exchange_close");
        }
        if (_exchangeOpen) DrawHeirloomExchange();

        EstateButtons.Trinkets(E);
        EstateButtons.Draw(1, Art.Dd1("campaign", "town", "activity_log", "activity_log.icon.png"), "Activity log", _panel == Panel.Log,
                  () =>
                  {
                      if (_panel != Panel.Log) Dd1Audio.Play("/ui/town/page_open");
                      _panel = _panel == Panel.Log ? Panel.Town : Panel.Log;
                  });
        if (E.TownEventId != null)
            EstateButtons.Draw(2, EventArt("town_event.icon.png"), "The week's event", false, () => _eventSeenWeek = -1);

        if (ExpeditionSkin.Button(new Rect(810, 978, 360, 76), "Embark", size: 38, over: ButtonSounds.OverEmbark))
        {
            Dd1Audio.Play("/ui/town/embark_button");
            WantsEmbark = true;
        }

        // Ours, not DD1's: the options and the way back to DD2's menu, small at the bar's left end.
        var regionsButton = new Rect(14, BarY + 22, 110, 34);
        Gui.Text(regionsButton, "Options", 20, regionsButton.Contains(Event.current.mousePosition) || _regionsOpen ? Color.white : Gui.Dd1Class, TextAnchor.MiddleLeft);
        if (Gui.Hotspot(regionsButton)) _regionsOpen = !_regionsOpen;
        var leave = new Rect(14, BarY + 62, 110, 34);
        Gui.Text(leave, "Leave", 20, leave.Contains(Event.current.mousePosition) ? Color.white : Gui.Dd1Class, TextAnchor.MiddleLeft);
        if (Gui.Hotspot(leave)) UiRoot.Turn(Driver.Instance.LeaveHamlet);
    }

    private bool _regionsOpen;

    /// <summary>
    /// Estate region choices. Closed destinations keep their progress; enabling one adds its available contracts.
    /// </summary>
    private void DrawRegions()
    {
        var zones = CampaignRegions.Options.ToList();
        int rows = zones.Count + 2;
        var panel = new Rect(300, BarY - 120 - rows * OptionStep, 860, 110 + rows * OptionStep);
        Gui.Fill(panel, new Color(0.03f, 0.025f, 0.02f, 0.96f));
        Gui.Fill(new Rect(panel.x, panel.y, panel.width, 2), new Color(0.45f, 0.38f, 0.24f));
        Gui.Text(new Rect(panel.x + 24, panel.y + 12, 600, 44), "Options", 32, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
        Gui.Text(new Rect(panel.x + 24, panel.y + 54, panel.width - 48, 30), "The regions open to this estate. Each keeps its own quests and progress.", 18, Gui.Dd1Class);
        if (Gui.DdButton(new Rect(panel.xMax - 108, panel.y + 14, 84, 38), "Close", size: 18)) _regionsOpen = false;
        if (OptionRow(panel, zones.Count, Dd2.HamletStage.MotionEnabled, "A living town", "", "The camera comes closer when a house opens, and the chimneys smoke. Wheel and middle button move the view."))
            Dd2.HamletStage.SetMotion(!Dd2.HamletStage.MotionEnabled);
        if (OptionRow(panel, zones.Count + 1, E.HelpCards, "Help", E.HelpCards && E.HelpRead.Count > 0 ? $"{E.HelpRead.Count} of {HelpCards.All.Count} read" : "",
            "Darkest Dungeon's help cards come when something is new. H shows those of the page you are on."))
        {
            E.HelpCards = !E.HelpCards;
            if (E.HelpCards) E.HelpRead.Clear();
            S.Persist();
        }
        for (int i = 0; i < zones.Count; i++)
        {
            string z = zones[i];
            bool on = CampaignRegions.Enabled(E, z);
            E.ZoneXp.TryGetValue(z, out int xp);
            string state = !on ? "Off" : CampaignRegions.Unlocked(E, S.Campaign, z)
                ? $"Level {S.Campaign.ZoneLevel(xp)}" : $"Opens after {CampaignRegions.UnlockAfter(S.Campaign, z)} quests";
            if (OptionRow(panel, i, on, S.Zones.ZoneName(z), state, S.Zones.Blurb(z)))
            {
                S.Hamlet.SetZoneToggle(z, !on);
                S.Persist();
                Gui.Announce(!on ? $"{S.Zones.ZoneName(z)} is enabled." : $"{S.Zones.ZoneName(z)} is closed.");
            }
        }
        if (GUI.enabled && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
        {
            _regionsOpen = false;
            Event.current.Use();
        }
    }

    /// <summary>One line of the options: a box to tick, what it is, how it stands and what it does.</summary>
    private const float OptionStep = 68f;

    private static bool OptionRow(Rect panel, int index, bool on, string name, string state, string about)
    {
        var row = new Rect(panel.x + 24, panel.y + 92 + index * OptionStep, panel.width - 48, 64);
        if (row.Contains(Event.current.mousePosition)) Gui.Fill(row, new Color(1, 1, 1, 0.04f));
        var box = new Rect(row.x + 4, row.y + 16, 32, 32);
        Gui.Fill(box, new Color(0.12f, 0.1f, 0.07f));
        Gui.Fill(new Rect(box.x, box.y, box.width, 2), new Color(0.45f, 0.38f, 0.24f));
        if (on) Gui.Fill(new Rect(box.x + 7, box.y + 7, 18, 18), Gui.Gold);
        Gui.Text(new Rect(row.x + 52, row.y + 2, 400, 34), name, 26, on ? Gui.Dd1Name : Gui.Dd1Class, TextAnchor.MiddleLeft, heading: true);
        Gui.Text(new Rect(row.x + 460, row.y + 2, 300, 34), state, 18, Gui.Dd1Class, TextAnchor.MiddleRight);
        Gui.Text(new Rect(row.x + 52, row.y + 34, row.width - 60, 28), about, 17, Gui.Dd1Text, TextAnchor.MiddleLeft);
        return Gui.Hotspot(row);
    }

    // ---------------------------------------------------------------- building windows

    private Rect Body => new(Window.x + 596, Window.y + 70, Window.width - 596 - 40, Window.height - 100);

    private void DrawWindow(Hamlet hamlet)
    {
        using var skin = CampaignPanelSkin.Scope();
        string building = _panel == Panel.Hero || _panel == Panel.Log ? null : _building;
        var bg = building != null ? Art.BuildingBackground(building)
            : _panel == Panel.Log ? Art.Dd1("campaign", "town", "activity_log", "activitylog_bg.png") : null;
        CampaignPanelSkin.ServiceWindow(Window, bg);

        // Left: the building's keeper (or the hero), as DD1 frames it.
        if (building != null)
        {
            DrawKeeper(building, _panel == Panel.Closed);
            Nameplate(Name(building));
        }
        else if (_panel == Panel.Hero && E.Hero(_heroId) is { } hero)
        {
            var figure = Art.HeroFigure(hero.ClassId);
            if (figure != null) Art.DrawSprite(new Rect(Window.x + 20, Window.y + 90, 540, Window.height - 110), figure);
        }

        // DD1: the building's upgrades open in a panel over the left of the window; its page stays on the right.
        bool hasTrees = building != null && S.Buildings.Trees.Trees.Keys.Any(k => k.StartsWith(building + "."));

        var close = new Rect(Window.xMax - 58, Window.y + 12, 46, 46);
        var closeIcon = Art.Dd1("shared", "progression", "progression_close.png");
        if (closeIcon != null) GUI.DrawTexture(close, closeIcon); else Gui.Text(close, "X", 30, Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
        if (GUI.enabled && (Gui.Hotspot(close) || (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)))
        {
            _panel = Panel.Town;
            _building = null;
            return;
        }

        var area = Body;
        switch (_panel)
        {
            case Panel.Log: _activityLog.Draw(Window, E, ref _logScroll); break;
            case Panel.StageCoach: DrawStageCoach(area, hamlet); break;
            case Panel.Abbey: DrawActivities(area, hamlet, Buildings.Abbey); break;
            case Panel.Tavern: DrawActivities(area, hamlet, Buildings.Tavern); break;
            case Panel.Sanitarium: DrawSanitarium(area, hamlet); break;
            case Panel.Wagon: DrawWagon(hamlet); break;
            case Panel.Graveyard: DrawGraveyard(area); break;
            case Panel.Memorial: DrawMemorial(); break;
            case Panel.Closed: DrawClosed(building); break;
            case Panel.Hero: DrawHero(area); break;
            case Panel.Blacksmith: DrawBlacksmith(area, hamlet); break;
            case Panel.Survivalist: DrawSurvivalist(hamlet); break;
            case Panel.Guild: DrawGuild(hamlet); break;
            case Panel.Academy: DrawAcademy(hamlet); break;
        }
        if (_building != building || !hasTrees || !IsOpen(building)) return;   // the page may have led on to another one
        if (_upgradesOpen) DrawUpgrades(hamlet, building);
        // DD1's upgrade button at the window's top left (building layout 26,22), over the panel it opens.
        UpgradeToggle();
    }

    /// <summary>Who runs the building; DD2's Hoarder has the wagon and DD2's Academic the Academy. In the dark while it is closed.</summary>
    private static void DrawKeeper(string building, bool closed)
    {
        var colour = GUI.color;
        if (closed) GUI.color = Gui.Dimmed(.28f);
        if (building is Buildings.NomadWagon or Buildings.Academy)
            ExpeditionSkin.Sprite(W(18, 112, 400, 650), building == Buildings.Academy ? "npc_academic" : "npc_hoarder", GUI.color, fit: true);
        else if (Art.Dd1("campaign", "town", "buildings", building, building + ".character.png") is { } keeper)
        {
            float k = Mathf.Min(1f, (Window.height - 4) / keeper.height);
            GUI.DrawTexture(new Rect(Window.x + 2, Window.yMax - keeper.height * k - 2, keeper.width * k, keeper.height * k), keeper);
        }
        GUI.color = colour;
    }

    /// <summary>The window's name on DD1's plate, the two lines at the top left of every building's background
    /// (105..407, 30..120). It starts beside the upgrades and is outlined: the keeper's head reaches over the plate.</summary>
    private static void Nameplate(string name) => ExpeditionSkin.OutlinedHeading(new Rect(Window.x + 134, Window.y + 28, 290, 92), name, 40, CampaignPanelSkin.Brass);

    private static void Frame(Rect area) => Gui.Fill(area, new Color(0, 0, 0, 0.55f));

    /// <summary>One line at the foot of a building's page on what to do there, clear of the Ancestor's subtitles.</summary>
    private static void Help(string text) => Gui.Text(W(636, 714, 740, 30), text, 18, Gui.Dd1Class, TextAnchor.MiddleLeft);

    /// <summary>A point of the building window (DD1's building layouts are relative to its top-left).</summary>
    private static Rect W(float x, float y, float w, float h) => new(Window.x + x, Window.y + y, w, h);

    /// <summary>DD1 text with its colour markup ({colour_start|...}...{colour_end}) taken out.</summary>
    internal static string Plain(string dd1) => dd1 == null ? null : System.Text.RegularExpressions.Regex.Replace(dd1, @"\{colour_(start\|[^}]*|end)\}", "");

    /// <summary>
    /// DD1's hero slot at the top right of the Blacksmith and Guild (hero_slot.background, 85 x 85): the hero
    /// dropped from the roster, their name beside it, or DD1's "[DRAG] a hero..." line. Click it to clear.
    /// Returns the hero, or null.
    /// </summary>
    private HeroRecord HeroSlot(string helpId, string help, bool withPath = false)
    {
        var slot = W(698, 34, 85, 85);
        if (Art.Dd1("campaign", "town", "hero_slot", "hero_slot.background.png") is { } bg) GUI.DrawTexture(slot, bg);
        bool hovering = Drag.Hovering<HeroDrag>(W(560, 20, 820, 110));
        if (hovering && Art.Dd1("campaign", "town", "hero_slot", "hero_slot.backgroundhightlight.png") is { } hl) GUI.DrawTexture(slot, hl);
        if (Drag.Drop<HeroDrag>(W(560, 20, 820, 110), out var dropped))
        {
            _heroId = dropped.HeroId;
            Dd1Audio.Play("/ui/town/character_add");
        }
        var hero = E.Hero(_heroId);
        if (hero == null)
        {
            Gui.Text(W(794, 40, 560, 80), Plain(S.Lore?.Text(helpId)) ?? help, 20, Gui.Dd1Text, TextAnchor.MiddleLeft);
            return null;
        }
        if (Art.HeroIcon(hero.ClassId) is { } icon) Art.DrawSprite(new Rect(slot.x + 4, slot.y + 4, 77, 77), icon);
        Gui.Text(W(794, 40, 500, 56), hero.Name, 36, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
        string path = withPath && Dd2.HeroPathBridge.ForClass(hero.ClassId).Count > 1 ? " · " + Dd2.HeroPathBridge.Name(hero.ClassId, hero.PathId) : "";
        Gui.Text(W(794, 92, 500, 26), $"Resolve level {hero.ResolveLevel}{path}", 17, Gui.Dd1Class, TextAnchor.MiddleLeft);
        if (slot.Contains(Event.current.mousePosition)) Gui.Tip($"{hero.Name}\nClick to take them out of the {Name(_building)}.");
        if (Gui.Hotspot(slot))
        {
            _heroId = null;
            Dd1Audio.Play("/ui/town/character_remove");
            return null;
        }
        return hero;
    }

    /// <summary>DD1's description column (hero_action verbose_frame at 669,120): the class, then DD1's own words
    /// for this building and class (action_verbose_body_&lt;building&gt;_&lt;class&gt;).</summary>
    private void HeroVerbose(HeroRecord hero, string building)
    {
        if (Art.Dd1("campaign", "town", "buildings", "hero_action", "verbose_frame.png") is { } frame) GUI.DrawTexture(W(669, 120, 236, 478), frame);
        string dd1Class = S.Campaign.HeroUpgrades.Dd1Class(hero.ClassId);
        Gui.Text(W(698, 136, 200, 34), Pretty(hero.ClassId), 24, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
        string body = Plain(S.Lore?.Text($"action_verbose_body_{building}_{dd1Class}"));
        if (body != null) Gui.Text(W(698, 176, 197, 400), body, 17, Gui.Dd1Class);
    }

    /// <summary>
    /// DD1's Blacksmith (blacksmith.layout and the DD1 Unity port's window): the hero slot and description column,
    /// then blacksmith.frame (905,130) with a row for the weapon and one for the armour (177 apart): the equipment
    /// the hero has (72 x 144), DD1's connector under the levels bought (75 per level), and the four next levels
    /// 77 apart: bought, purchasable (DD1's cost frame with the gold, red if short) or locked. Hover for the
    /// equipment's DD1 name, what it does and what it needs; click a purchasable one to buy it.
    /// </summary>
    private void DrawBlacksmith(Rect area, Hamlet hamlet)
    {
        var hero = HeroSlot("str_help_town_blacksmith_1", "[DRAG] a hero from your roster into the Blacksmith to see their weapon and armor upgrade options.");
        if (hero == null) return;
        HeroVerbose(hero, Buildings.Blacksmith);

        if (Art.Dd1("campaign", "town", "buildings", "blacksmith", "blacksmith.frame.png") is { } frame) GUI.DrawTexture(W(905, 130, 467, 360), frame);
        string dd1Class = S.Campaign.HeroUpgrades.Dd1Class(hero.ClassId);
        var bought = UpgradeArt("requirement_purchased_icon.png");
        var locked = UpgradeArt("requirement_locked_icon.png");
        var boughtBg = UpgradeArt("requirement_purchased_background.png");
        var connector = UpgradeArt("requirement_purchased_background_connector.png");
        var highlight = UpgradeArt("requirement_highlight_overlay.png");
        var costFrame = Art.Dd1("campaign", "town", "buildings", "blg_townupgrade_costframe.png");
        var goldIcon = Art.Dd1("shared", "estate", "currency.gold.icon.png");
        for (int s = 0; s < 2; s++)
        {
            string slot = s == 0 ? Hamlet.Weapon : Hamlet.Armour;
            float dy = s * 177;
            int rank = hamlet.Rank(hero, slot);
            var next = hamlet.NextEquipment(hero, slot);
            string why = next == null ? null : hamlet.WhyCantUpgradeEquipment(hero, slot);
            bool shortOfGold = why == "Not enough gold";

            // The equipment they have.
            var have = W(926, 149 + dy, 72, 144);
            if (Art.Dd1("heroes", dd1Class, "icons_equip", $"eqp_{slot}_{Mathf.Clamp(rank, 0, 4)}.png") is { } pic) GUI.DrawTexture(have, pic);
            if (have.Contains(Event.current.mousePosition)) Gui.Tip(EquipmentTip(dd1Class, slot, rank) + "\nEquipped.");

            // DD1's connector behind the levels bought.
            if (rank > 0 && connector != null) GUI.DrawTexture(W(962, 211 + dy, 75 * Mathf.Min(rank, 4), 20), connector);
            for (int k = 0; k < 4; k++)
            {
                int level = k + 1;   // the rank this slot gives
                var r = W(1011 + k * 77, 185 + dy, 72, 72);
                bool has = rank >= level;
                bool canTry = !has && level == rank + 1 && next != null && (why == null || shortOfGold);
                if (has && boughtBg != null) GUI.DrawTexture(r, boughtBg);
                var icon = has ? bought : locked;
                var inner = new Rect(r.x + 11, r.y + 11, 50, 50);
                if (!canTry && icon != null) GUI.DrawTexture(inner, icon);
                if (canTry)
                {
                    if (costFrame != null) GUI.DrawTexture(new Rect(r.x - 15, r.y - 14, 103, 139), costFrame);
                    if (goldIcon != null) GUI.DrawTexture(new Rect(r.x + 9, r.y + 72, 30, 30), goldIcon);
                    Gui.Text(new Rect(r.x + 40, r.y + 66, 70, 40), Gui.Num(hamlet.EquipmentCost(hero, next), "#,0"), 22,
                             shortOfGold ? Gui.Dd1Health : Color.white, TextAnchor.MiddleLeft);
                    NextLevel(inner, !shortOfGold);
                }
                if (!r.Contains(Event.current.mousePosition)) continue;
                if (highlight != null) GUI.DrawTexture(inner, highlight);
                string needs = has ? "Purchased."
                    : canTry ? (shortOfGold ? $"Costs {Gui.Num(hamlet.EquipmentCost(hero, next), "#,0")} gold: not enough." : $"Costs {Gui.Num(hamlet.EquipmentCost(hero, next), "#,0")} gold. Click to buy.")
                    : level > rank + 1 ? "Buy the level before it first."
                    : why ?? "Unavailable.";
                Gui.Tip(EquipmentTip(dd1Class, slot, level) + "\n" + needs);
                if (canTry && !shortOfGold && Gui.Hotspot(r))
                {
                    hamlet.UpgradeEquipment(hero.Id, slot);
                    Dd1Audio.Play(slot == Hamlet.Weapon ? "/town/blacksmith_purchase_weapon" : "/town/blacksmith_purchase_armor");
                    S.Persist();
                }
            }
        }
    }

    /// <summary>DD1's name for a hero's weapon or armour at a rank ("crusader_weapon_1": Longsword) and what it does here.</summary>
    private string EquipmentTip(string dd1Class, string slot, int rank)
    {
        string name = S.Lore?.Text($"{dd1Class}_{slot}_{Mathf.Clamp(rank, 0, 4)}")?.Trim('"') ?? $"{(slot == Hamlet.Weapon ? "Weapon" : "Armor")} level {rank + 1}";
        return $"{name}\n{(slot == Hamlet.Weapon ? "Weapon" : "Armor")} level {rank + 1}: {Dd2.Dd2Heroes.EquipmentText(slot, rank)}";
    }

    /// <summary>
    /// DD1's stagecoach (stage_coach.layout): the recruits from body + (450,80), 100 apart, each on its dark band
    /// (hero_background at -100,-8) with the resolve level to the left of the portrait, the name at (100,12) and the
    /// class at (100,42). Drag a recruit onto the roster to hire them; click one to read their sheet.
    /// </summary>
    private void DrawStageCoach(Rect area, Hamlet hamlet)
    {
        var band = Art.Dd1("campaign", "town", "buildings", "stage_coach", "stage_coach.hero_background.png");
        var origin = new Vector2(596 + 450, 102 + 80);
        // Up to seven recruits fill the page to its foot: what to do with them stands above the list.
        Gui.Text(new Rect(origin.x - 100, origin.y - 40, 520, 28), hamlet.CanRecruit ? "Drag a recruit onto the roster to hire. Click one to read about them."
            : $"The roster is full ({E.Roster.Count}/{S.Buildings.RosterSize(E)}).", 17, Gui.Dd1Class, TextAnchor.MiddleLeft);
        if (E.Recruits.Count == 0)
            Gui.Text(new Rect(origin.x - 100, origin.y + 200, 600, 40), "No one has come this week.", 22, Gui.Dd1Class, TextAnchor.MiddleCenter);
        for (int i = 0; i < E.Recruits.Count && i < 7; i++)
        {
            var h = E.Recruits[i];
            float x = origin.x, y = origin.y + i * 100;
            var row = new Rect(x - 100, y - 8, 600, 101);
            if (band != null) GUI.DrawTexture(row, band); else Gui.Fill(row, new Color(0.06f, 0.05f, 0.05f, 0.95f));
            bool hover = row.Contains(Event.current.mousePosition);
            if (hover) Gui.Fill(new Rect(row.x + 6, row.y + 8, row.width - 12, row.height - 16), new Color(1f, 0.9f, 0.6f, 0.06f));
            Gui.Text(new Rect(x - 70, y + 12, 60, 60), h.ResolveLevel.ToString(), 34, Gui.Dd1Text, TextAnchor.MiddleCenter, heading: true);
            var portrait = new Rect(x, y, 86, 86);
            string cls = h.ClassId;
            if (hamlet.CanRecruit)
                Drag.Source(row, new RecruitDrag(h.Id), r => { if (Art.HeroIcon(cls) is { } ic) Art.DrawSprite(new Rect(r.x + 100, r.y + 8, 86, 86), ic); });
            if (!(Drag.Payload is RecruitDrag carried && carried.HeroId == h.Id) && Art.HeroIcon(h.ClassId) is { } icon) Art.DrawSprite(portrait, icon);
            Gui.Text(new Rect(x + 100, y + 4, 380, 36), h.Name, 28, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
            // DD1 "From Beyond": a fallen hero offered back; hiring one sends the others back to the grave.
            Gui.Text(new Rect(x + 100, y + 38, 380, 28), h.FromGraveyard ? $"{Pretty(h.ClassId)} — {Dd1Text.Get("miscellaneous", "town_event_title_dead_recruit") ?? "From Beyond"}" : Pretty(h.ClassId),
                20, h.FromGraveyard ? Gui.Blood : Gui.Dd1Class, TextAnchor.MiddleLeft);
            Gui.Text(new Rect(x + 100, y + 62, 390, 24), string.Join(", ", h.Quirks.Select(QuirkName)), 15, Gui.Dim, TextAnchor.MiddleLeft);
            if (Gui.Hotspot(row) && !Drag.JustDropped) { _heroId = h.Id; _recruitSheet = true; Drag.Cancel(); }
        }
        if (Dd2.SoulsHeroClasses.Available && Dd2.ActorResources.Has(ExperimentalHeroes.VilhelmDonor) == true && ExperimentalHeroes.CanInviteVilhelm(E))
            DrawInvitation(new Rect(origin.x - 100, origin.y + E.Recruits.Count * 100 - 8, 600, 101), band, hamlet);
        // Hiring: a recruit dropped on the roster.
        if (Drag.Hovering<RecruitDrag>(RosterColumn.Area)) Gui.Fill(new Rect(RosterColumn.Area.x, RosterColumn.Area.yMax, RosterColumn.Area.width, 4), Gui.Gold);
    }

    /// <summary>Sir Vilhelm waits for a word: he stands behind the week's recruits, in the shade until he is sent for.</summary>
    private static void DrawInvitation(Rect row, Texture2D band, Hamlet hamlet)
    {
        bool hover = row.Contains(Event.current.mousePosition);
        var colour = GUI.color;
        GUI.color = Gui.Dimmed(hover ? 1f : 0.6f);
        if (band != null) GUI.DrawTexture(row, band); else Gui.Fill(row, new Color(0.06f, 0.05f, 0.05f, 0.95f));
        if (Art.HeroIcon(ExperimentalHeroes.Vilhelm) is { } icon) Art.DrawSprite(new Rect(row.x + 100, row.y + 8, 86, 86), icon);
        Gui.Text(new Rect(row.x + 30, row.y + 20, 60, 60), "+", 40, Gui.Gold, TextAnchor.MiddleCenter, heading: true);
        Gui.Text(new Rect(row.x + 200, row.y + 12, 380, 36), "Invite " + ExperimentalHeroes.VilhelmName, 28, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
        Gui.Text(new Rect(row.x + 200, row.y + 46, 380, 28), "A knight in black steel, waiting for a word from you", 18, Gui.Dd1Class, TextAnchor.MiddleLeft);
        GUI.color = colour;
        if (Gui.Hotspot(row) && !Drag.JustDropped && ExperimentalHeroes.InviteVilhelm(hamlet, new Core.Rng(E.Seed ^ E.Week)) != null) S.Persist();
    }

    private bool _recruitSheet;

    // ---- DD1 activity slots (building.layout.darkest): rows 230 apart, slots 135 apart, in the painted arches ----

    private const int SlotBase = 1000;          // HeroDrag.FromSlot for heroes picked up from an activity slot
    private static readonly Vector2 ActivityBase = new(596 + 70, 102 + 50);   // body_base_pos + activity list base_pos
    private string _treatHero, _treatKind;      // Sanitarium: the hero waiting for a quirk choice

    private sealed class ActivityRow
    {
        public string Key, Name, Icon, Description, Building, Price;
        public int Slots;
        public bool ShortOfGold;
        public System.Func<HeroRecord, string> WhyNot;   // null = can take this hero
        public System.Action<HeroRecord> Start;
    }

    private static Texture2D BuildingArt(string building, string file) => Art.Dd1("campaign", "town", "buildings", building, file);

    private void DrawSlotRows(Hamlet hamlet, string building, List<ActivityRow> rows)
    {
        var slotBg = Art.Dd1("campaign", "town", "hero_slot", "hero_slot.background.png");
        var locked = BuildingArt(building, building + ".locked_hero_slot_overlay.png");
        for (int ai = 0; ai < rows.Count && ai < 3; ai++)
        {
            var row = rows[ai];
            var basePos = new Vector2(ActivityBase.x, ActivityBase.y + ai * 230);
            var icon = BuildingArt(building, row.Icon);
            if (icon != null) GUI.DrawTexture(new Rect(basePos.x + 70, basePos.y + 36, 72, 72), icon);
            Gui.Text(new Rect(basePos.x + 170, basePos.y + 22, 270, 36), row.Name, 26, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
            var says = new Rect(basePos.x + 170, basePos.y + 72, 260, 0);
            says.height = Mathf.Min(Gui.TextHeight(row.Description, 17, says.width), 108);
            Gui.Text(says, row.Description, 17, Gui.Dd1Text);
            if (row.Price != null)
            {
                if (Art.Dd1("shared", "estate", "currency.gold.icon.png") is { } coin) GUI.DrawTexture(new Rect(says.x, says.yMax + 6, 24, 24), coin);
                Gui.Text(new Rect(says.x + 28, says.yMax + 4, 230, 28), row.Price, 20, row.ShortOfGold ? Gui.Dd1Health : Gui.Gold, TextAnchor.MiddleLeft);
            }
            var inside = E.Roster.Where(h => h.Activity == row.Key).OrderBy(h => h.Name).ToList();
            for (int j = 0; j < 3; j++)
            {
                var r = new Rect(basePos.x + 440 + j * 135, basePos.y + 119, 85, 85);
                if (j >= row.Slots)
                {
                    if (locked != null) GUI.DrawTexture(new Rect(r.x - 42, r.y - 70, 171, 179), locked);
                    else Gui.Fill(r, new Color(0, 0, 0, 0.7f));
                    continue;
                }
                if (slotBg != null) GUI.DrawTexture(r, slotBg);
                if (j < inside.Count)
                {
                    var h = inside[j];
                    string cls = h.ClassId;
                    int from = SlotBase + ai * 10 + j;
                    Drag.Source(r, new HeroDrag(h.Id, from), rect => { var ic = Art.HeroIcon(cls); if (ic != null) Art.DrawSprite(new Rect(rect.x + 4, rect.y + 4, 77, 77), ic); });
                    bool carried = Drag.Payload is HeroDrag hd && hd.FromSlot == from;
                    var sprite = Art.HeroIcon(h.ClassId);
                    if (sprite != null && !carried) Art.DrawSprite(new Rect(r.x + 4, r.y + 4, 77, 77), sprite);
                    if (r.Contains(Event.current.mousePosition) && !Drag.Active)
                        Gui.Text(new Rect(r.x - 60, r.yMax + 2, r.width + 120, 24), h.Activity == row.Key && h.ActivityTarget != null ? $"{h.Name}: {QuirkName(h.ActivityTarget)}" : $"{h.Name} — drag out to cancel", 16, Gui.Dd1Text, TextAnchor.MiddleCenter);
                    if (Gui.Hotspot(r) && !Drag.JustDropped && !h.ActivityLocked)
                    {
                        hamlet.CancelActivity(h.Id);
                        Dd1Audio.Play("/ui/town/character_remove");
                        S.Persist();
                    }
                    continue;
                }
                // An empty slot: drop a hero to send them.
                bool hover = Drag.Hovering<HeroDrag>(r);
                string why = null;
                if (hover && Drag.Payload is HeroDrag over && E.Hero(over.HeroId) is { } candidate) why = row.WhyNot(candidate);
                if (hover) Gui.Fill(new Rect(r.x, r.yMax + 2, r.width, 4), why == null ? Gui.Gold : Gui.Blood);
                if (hover && why != null) Gui.Text(new Rect(r.x - 80, r.yMax + 8, r.width + 160, 24), why, 16, Gui.Blood, TextAnchor.MiddleCenter);
                if (Drag.Drop<HeroDrag>(r, out var dropped) && E.Hero(dropped.HeroId) is { } hero)
                {
                    if (dropped.FromSlot >= SlotBase) hamlet.CancelActivity(hero.Id);   // moved between slots
                    if (row.WhyNot(hero) == null)
                    {
                        row.Start(hero);
                        Dd1Audio.Play("/ui/town/character_add");
                        if (hero.Activity == row.Key) Dd1Audio.Play("/town/" + row.Key.Replace('.', '_'));
                    }
                    else Dd1Audio.Play("/ui/town/character_show_restriction");
                    S.Persist();
                }
            }
        }
    }

    /// <summary>"45", or "30-60" when the amount varies.</summary>
    private static string Span(float low, float high) => Gui.Num(low, "0") == Gui.Num(high, "0") ? Gui.Num(low, "0") : $"{Gui.Num(low, "0")}-{Gui.Num(high, "0")}";

    /// <summary>What DD1 calls a service ("Cloister" for meditation), and its line about it.</summary>
    private static string ServiceName(string id) => Dd1Text.Get("miscellaneous", "town_activity_name_" + id) ?? Pretty(id);
    private static string ServiceLine(string id) => Dd1Text.Get("miscellaneous", "town_activity_description_" + id) is { } line ? line + "\n" : "";

    private void DrawActivities(Rect area, Hamlet hamlet, string building)
    {
        var rows = new List<ActivityRow>();
        foreach (var a in S.Buildings.Activities.Where(a => a.Building == building))
        {
            var cost = hamlet.ActivityCost(a);
            var (lo, hi) = hamlet.StressRelief(a);
            var act = a;
            bool shut = hamlet.Locked(a);   // the week's event closes it: every place is barred
            rows.Add(new ActivityRow
            {
                Key = a.Key, Building = building, Name = ServiceName(a.Id), Icon = $"{building}.{a.Id}.icon.png", Slots = shut ? 0 : a.Slots(E),
                Description = $"{ServiceLine(a.Id)}Relieves {Span(lo, hi)} stress",
                Price = shut ? "Closed this week" : cost == null || cost.Amount == 0 ? "Free this week" : Gui.Num(cost.Amount, "#,0"),
                ShortOfGold = shut || cost != null && E.Get(cost.Type) < cost.Amount,
                WhyNot = h => hamlet.WhyCantDo(h, act) is not { } why ? null
                    : why == Hamlet.QuirkForbids && h.Quirks.FirstOrDefault(q => hamlet.Refused(q).Contains(act)) is { } quirk ? $"Refuses: {QuirkName(quirk)}." : why,
                Start = h => hamlet.StartActivity(h.Id, act.Key),
            });
        }
        DrawSlotRows(hamlet, building, rows);
        Help("Drag a hero from the roster into a slot. They stay for the week.");
    }

    private void DrawSanitarium(Rect area, Hamlet hamlet)
    {
        string Why(HeroRecord h, bool disease)
        {
            if (!h.IsAvailable) return h.MissingWeeks > 0 ? "Missing." : "Busy.";
            bool any = disease ? h.Quirks.Any(S.Catalog.IsDisease) : h.Quirks.Any(q => !S.Catalog.IsDisease(q));
            return any ? null : disease ? "No disease to treat." : "No quirk to treat or lock.";
        }
        var rows = new List<ActivityRow>
        {
            new()
            {
                Key = "sanitarium.treatment", Building = Buildings.Sanitarium, Name = ServiceName("treatment"), Icon = "sanitarium.slots.icon.png",
                Slots = S.Buildings.SanitariumSlots(E, "treatment"),
                Description = "Treat a negative quirk, or lock in a positive one. Takes the week.",
                WhyNot = h => Why(h, false), Start = h => { _treatHero = h.Id; _treatKind = "treatment"; },
            },
            new()
            {
                Key = "sanitarium.disease_treatment", Building = Buildings.Sanitarium, Name = ServiceName("disease_treatment"), Icon = "sanitarium.disease_quirk_cost.icon.png",
                Slots = S.Buildings.SanitariumSlots(E, "disease_treatment"),
                Description = "Cure a disease. Takes the week.",
                WhyNot = h => Why(h, true), Start = h => { _treatHero = h.Id; _treatKind = "disease_treatment"; },
            },
        };
        DrawSlotRows(hamlet, Buildings.Sanitarium, rows);
        if (_treatHero != null) DrawTreatmentChoice(hamlet);
        else Help("Drag a hero into a slot, then choose what to treat.");
    }

    /// <summary>DD1's quirk choice: positive quirks to lock on the left, negative ones to treat on the right (diseases alone for a cure).</summary>
    private void DrawTreatmentChoice(Hamlet hamlet)
    {
        var hero = E.Hero(_treatHero);
        if (hero == null) { _treatHero = null; return; }
        bool disease = _treatKind == "disease_treatment";
        var backdrop = BuildingArt(Buildings.Sanitarium, disease ? "disease_treatment_backdrop.png" : "quirk_treatment_backdrop.png");
        var header = BuildingArt(Buildings.Sanitarium, disease ? "diseaseheader.png" : "quirkheader.png");
        const float middle = 1106;   // of the services' half of the window: the keeper stays in sight
        var r = new Rect(middle - 420, 330, 840, 500);
        if (backdrop != null) GUI.DrawTexture(r, backdrop); else Gui.Fill(r, new Color(0.03f, 0.025f, 0.02f, 0.96f));
        if (header != null) GUI.DrawTexture(new Rect(middle - 225, r.y - 30, 450, 51), header);
        Gui.Text(new Rect(r.x, r.y - 28, r.width, 46), $"{hero.Name}: {(disease ? "cure a disease" : "treat or lock a quirk")}", 26, Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
        var lists = disease
            ? new[] { (hero.Quirks.Where(S.Catalog.IsDisease).ToList(), r.x + 210, "disease_highlight.png", "Cure") }
            : new[]
            {
                (hero.Quirks.Where(q => S.Catalog.IsPositive(q) && !S.Catalog.IsDisease(q)).ToList(), r.x + 40, "posquirk_highlight.png", "Lock"),
                (hero.Quirks.Where(q => !S.Catalog.IsPositive(q) && !S.Catalog.IsDisease(q)).ToList(), r.x + 440, "negquirk_highlight.png", "Treat"),
            };
        foreach (var (quirks, x, highlight, verb) in lists)
            for (int i = 0; i < quirks.Count; i++)
            {
                string q = quirks[i];
                var row = new Rect(x, r.y + 60 + i * 38, 360, 32);
                var cost = hamlet.TreatmentCost(hero, q);
                bool lockedAlready = hero.LockedQuirks.Contains(q) && S.Catalog.IsPositive(q);
                string noLock = lockedAlready ? null : hamlet.WhyCantLock(hero, q);   // DD1: at most 3 locked
                bool shortOfGold = cost != null && E.Get(cost.Type) < cost.Amount;
                bool can = cost != null && !shortOfGold && !lockedAlready && noLock == null;
                if (row.Contains(Event.current.mousePosition)) QuirkTip(q, hero, new Rect(row.x - 10, row.y, 380, 32), noLock);
                bool hover = can && row.Contains(Event.current.mousePosition);
                var hl = BuildingArt(Buildings.Sanitarium, highlight);
                if (hover && hl != null) GUI.DrawTexture(new Rect(row.x - 10, row.y, 380, 32), hl);
                Gui.Text(new Rect(row.x, row.y, 230, 32), QuirkName(q) + (hero.LockedQuirks.Contains(q) ? " (locked)" : ""), 21, S.Catalog.IsPositive(q) ? Gui.Gold : Gui.Dd1Health, TextAnchor.MiddleLeft);
                if (cost != null) Gui.Text(new Rect(row.x + 230, row.y, 130, 32), lockedAlready ? "" : $"{verb} {Gui.Num(cost.Amount, "#,0")}", 19, can ? Gui.Dd1Text : shortOfGold ? Gui.Dd1Health : Gui.Dim, TextAnchor.MiddleRight);
                if (can && Gui.Hotspot(row))
                {
                    hamlet.StartTreatment(hero.Id, q);
                    Dd1Audio.Play("/town/sanitarium_" + _treatKind);
                    S.Persist();
                    _treatHero = null;
                    return;
                }
            }
        if (Gui.DdButton(new Rect(middle - 90, r.yMax - 60, 180, 46), "Cancel", true, 22)) _treatHero = null;
    }

    private Memorial _memorial;
    private Vector2 _memorialScroll;
    private bool _epiloguePrepared;
    private Estate _memorialEstate;
    private int _memorialJournalCount = -1;
    private Font _memorialJournalFont;
    private MemorialJournalLayout _memorialJournals;
    private MemorialNarrationLayout _memorialNarrations;
    private int _memorialPlotCount = -1, _memorialRegions;
    private Dd1Campaign _memorialCampaign;

    private void DrawMemorial()
    {
        _memorial ??= Memorial.Load(S.Dd1);
        int regions = 17;
        foreach (string region in CampaignRegions.Options) regions = unchecked(regions * 31 + (CampaignRegions.Enabled(E, region) ? 1 : 0));
        if (_memorialEstate != E || _memorialCampaign != S.Campaign || _memorialRegions != regions || _memorialPlotCount != E.CompletedPlotQuests.Count
            || _memorialJournalCount != E.CollectedJournalPages.Count || _memorialJournalFont != ExpeditionSkin.NativeFont(false))
        {
            if (_memorialEstate != E) _memorialScroll = Vector2.zero;
            _memorialEstate = E; _memorialJournalCount = E.CollectedJournalPages.Count; _memorialJournalFont = ExpeditionSkin.NativeFont(false);
            _memorialCampaign = S.Campaign; _memorialRegions = regions; _memorialPlotCount = E.CompletedPlotQuests.Count;
            _memorialJournals = MemorialJournalLayout.Build(Memorial.Journals(E, S.Lore),
                title => Gui.TextHeight(title, 23, 560), text => Gui.TextHeight(text, 20, 560));
            _memorialNarrations = MemorialNarrationLayout.Build(_memorial.Narrations(E, S.Campaign), S.Lore,
                text => Gui.TextHeight(text, 20, 340));
        }
        Gui.Text(W(704, 74, 650, 64), Plain(S.Lore?.Text("str_statue_ancestor_quote")), 23, Gui.Dd1Class, TextAnchor.MiddleCenter);
        var entries = _memorial.Categories.Where(c => c.Name == "backerjournal" || _memorial.Videos.Any(v => v.Category == c.Name && v.Visible())
            || _memorialNarrations.Rows.Any(r => r.Narration.Category == c.Name)).ToList();
        int rows = _memorial.Videos.Count(v => v.Visible());
        var view = W(704, 170, 648, 580);
        var journals = _memorial.Categories.FirstOrDefault(c => c.Name == "backerjournal");
        float height = entries.Count * 50 + rows * 130 + _memorialNarrations.Height + (journals != null ? Mathf.Max(80, _memorialJournals.Height) : 0);
        _memorialScroll.y = Mathf.Clamp(_memorialScroll.y, 0, Mathf.Max(0, height - view.height));
        _memorialScroll = GUI.BeginScrollView(view, _memorialScroll, new Rect(0, 0, 620, Mathf.Max(view.height, height)));
        float y = 0;
        string play = null;
        string narration = null;
        foreach (var category in entries)
        {
            if (Art.Dd1(category.LabelBackdrop) is { } titleBar) GUI.DrawTexture(new Rect(0, y, 600, 40), titleBar);
            Gui.Text(new Rect(20, y, 560, 40), S.Lore?.Text(category.Label) ?? Pretty(category.Name), 25, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
            y += 50;
            foreach (var video in _memorial.Videos.Where(v => v.Category == category.Name && v.Visible()))
            {
                var row = new Rect(0, y, 600, 120);
                if (Art.Dd1(category.EntryBackdrop) is { } bg) GUI.DrawTexture(row, bg);
                if (BuildingArt(Buildings.Memorial, video.Name + ".png") is { } image) GUI.DrawTexture(new Rect(10, y + 10, 150, 100), image, ScaleMode.ScaleToFit);
                bool allowed = video.CanPlay(E.CompletedPlotQuests);
                Gui.Text(new Rect(176, y + 12, 340, 36), S.Lore?.Text("str_media_" + video.Name) ?? Pretty(video.Name), 27, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
                if (!allowed) Gui.Text(new Rect(176, y + 54, 340, 56), S.Lore?.Text("str_media_" + video.Name + "_locked") ?? "Locked", 18, Gui.Dd1Class);
                var button = new Rect(530, y + 36, 54, 54);
                if (BuildingArt(Buildings.Memorial, allowed ? "playmedia.png" : "lockedmedia.png") is { } marker) GUI.DrawTexture(button, marker, ScaleMode.ScaleToFit);
                if (allowed && Gui.Hotspot(button)) play = video.VideoName;
                if (allowed && video.Name == "epilog" && !_epiloguePrepared) { _epiloguePrepared = true; CinematicCache.Prepare(S.Dd1, new[] { video.VideoName }); }
                y += 130;
            }
            foreach (var row in _memorialNarrations.Rows.Where(r => r.Narration.Category == category.Name))
            {
                var entry = row.Narration;
                if (y + row.Height > _memorialScroll.y && y < _memorialScroll.y + view.height)
                {
                    if (Art.Dd1(category.EntryBackdrop) is { } bg) GUI.DrawTexture(new Rect(0, y, 600, row.Height), bg);
                    if (BuildingArt(Buildings.Memorial, entry.Portrait) is { } portrait) GUI.DrawTexture(new Rect(10, y + 10, 150, 100), portrait, ScaleMode.ScaleToFit);
                    Gui.Text(new Rect(176, y + 12, 340, row.TextHeight), row.Caption, 20, entry.Complete ? Gui.Dd1Text : Gui.Dd1Class);
                    bool allowed = entry.Complete && Dd1Audio.HasNarration(entry.Sample);
                    var button = new Rect(530, y + 36, 54, 54);
                    var oldColor = GUI.color;
                    if (Dd1Audio.NarrationSample == entry.Sample) GUI.color = Gui.Gold;
                    if (BuildingArt(Buildings.Memorial, allowed ? "playmedia.png" : "lockedmedia.png") is { } marker) GUI.DrawTexture(button, marker, ScaleMode.ScaleToFit);
                    GUI.color = oldColor;
                    if (allowed && Gui.Hotspot(button)) narration = entry.Sample;
                    if (button.Contains(Event.current.mousePosition)) Gui.Tip(!entry.Complete ? "Complete this quest to unlock its narration."
                        : !allowed ? "DD1 narration audio is unavailable." : Dd1Audio.NarrationSample == entry.Sample ? "Stop narration" : "Play narration");
                }
                y += row.Height + 10;
            }
            if (category != journals) continue;
            if (_memorialJournals.Rows.Count == 0)
                Gui.Text(new Rect(20, y + 10, 560, 60), "No journal pages have been recovered.", 20, Gui.Dd1Class);
            foreach (var row in _memorialJournals.Rows)
            {
                float top = y + row.Y;
                if (top + row.Height <= _memorialScroll.y || top >= _memorialScroll.y + view.height) continue;
                if (Art.Dd1(journals.EntryBackdrop) is { } bg) GUI.DrawTexture(new Rect(0, top, 600, row.Height), bg);
                Gui.Text(new Rect(20, top + 12, 560, row.TitleHeight), row.Journal.Title, 23, Gui.Dd1Name, heading: true);
                Gui.Text(new Rect(20, top + 20 + row.TitleHeight, 560, row.BodyHeight), row.Journal.Text, 20, Gui.Dd1Text);
            }
            y += Mathf.Max(80, _memorialJournals.Height);
        }
        GUI.EndScrollView();
        if (narration != null) Dd1Audio.PlayNarration(narration);
        if (play != null) { Dd1Audio.StopNarration(); CinematicPlayer.Play(play); }
    }

    private Vector2 _graveyardScroll;

    private void DrawGraveyard(Rect area)
    {
        // DD1's list uses its 600x118 record backdrop and 20 px between records.
        var view = W(704, 148, 648, 600);
        var backdrop = BuildingArt(Buildings.Graveyard, "dead_hero_backdrop.png");
        _graveyardScroll = GUI.BeginScrollView(view, _graveyardScroll, new Rect(0, 0, 620, Mathf.Max(view.height, E.Graveyard.Count * 138)));
        for (int i = 0; i < E.Graveyard.Count; i++)
        {
            var h = E.Graveyard[i];
            float y = i * 138;
            var row = new Rect(0, y, 600, 118);
            if (backdrop != null) GUI.DrawTexture(row, backdrop);
            else Gui.Fill(row, new Color(0.08f, 0.07f, 0.06f, 0.95f));
            int resolve = Mathf.Clamp(h.ResolveLevel, 0, 6);
            if (BuildingArt(Buildings.Graveyard, resolve <= 1 ? "0_1.png" : resolve + ".png") is { } tombstone)
                GUI.DrawTexture(new Rect(0, y, 118, 118), tombstone);
            if (Art.HeroIcon(h.ClassId) is { } portrait) Art.DrawSprite(new Rect(28, y + 18, 62, 62), portrait);
            Gui.Text(new Rect(130, y + 8, 456, 30), h.Name, 26, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
            string rank = S.Lore?.Text("str_resolve_" + resolve) ?? $"Resolve {resolve}";
            Gui.Text(new Rect(130, y + 40, 456, 24), $"{rank} · {Pretty(h.ClassId)}", 18, Gui.Dd1Class, TextAnchor.MiddleLeft);
            string cause = h.CauseOfDeath ?? S.Lore?.Text("str_death_unknown_unknown") ?? "An unknown peril";
            Gui.Text(new Rect(130, y + 67, 456, 43), $"Week {h.WeekDied + 1}: {cause}", 17, Gui.Dd1Text);
        }
        if (E.Graveyard.Count == 0) Gui.Text(new Rect(20, 20, 580, 40), "No one rests here.", 24, Gui.Dd1Class);
        GUI.EndScrollView();
    }

    private void DrawHero(Rect area)
    {
        var h = E.Hero(_heroId);
        if (h == null) { _panel = Panel.Town; return; }
        Frame(area);
        Gui.Text(new Rect(Window.x + 40, Window.y + 20, 900, 60), $"{h.Name}", 46, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
        Gui.Text(new Rect(Window.x + 40, Window.y + 72, 900, 30), $"{Pretty(h.ClassId)}, resolve level {h.ResolveLevel}", 24, Gui.Dd1Class, TextAnchor.MiddleLeft);
        Gui.Text(new Rect(area.x + 20, area.y + 10, area.width - 40, 300),
            $"Stress {Core.Expedition.ResolveStress.Dd1(h.Stress):0.#}/200   ({h.ResolveXp} resolve xp)\n" +
            (h.Resolve?.TraitId is { } trait ? Dd2.Dd1Stress.Name(trait)+"\n" : "")+"\n" +
            $"Quirks: {string.Join(", ", h.Quirks.Select(QuirkName))}\n\n" +
            $"Camp skills: {string.Join(", ", h.CampingSkills.Select(Pretty))}\n\n" +
            $"Trinkets: {(!h.WornTrinkets.Any() ? "none" : string.Join(", ", h.WornTrinkets.Select(Pretty)))}" +
            (h.Activity != null ? $"\n\nThis week: {Pretty(h.Activity)}" : ""), 19, Gui.Dd1Text);

        float y = area.y + 330;
        foreach (var t in h.WornTrinkets.ToList())
        {
            if (Gui.DdButton(new Rect(area.x + 20, y, 330, 42), "Unequip " + Pretty(t), true, 18))
            {
                if (!Core.Campaign.Town.TrinketEquipment.Unequip(E, h, h.Trinkets.IndexOf(t))) return;
                S.Persist();
            }
            y += 48;
        }
        if (h.WornTrinkets.Count() < 2)
        {
            int x = 0;
            foreach (var t in E.Trinkets.Distinct().Where(t => S.Catalog.TrinketFits(t, h.ClassId)).Take(8).ToList())
            {
                if (Gui.DdButton(new Rect(area.x + 20 + (x % 2) * 350, y + (x / 2) * 48, 340, 42), "Equip " + Pretty(t), true, 18))
                {
                    int slot = h.TrinketAt(0) == null ? 0 : 1;
                    if (!Core.Campaign.Town.TrinketEquipment.Transfer(E, S.Catalog, t, null, -1, h, slot)) return;
                    S.Persist();
                }
                x++;
            }
        }
        // Fallback page (the DD1 hero sheet normally replaces it); same rule as the sheet: no busy, missing or last hero.
        if (Gui.DdButton(new Rect(area.xMax - 230, area.yMax - 56, 220, 46), "Dismiss hero", S.Hamlet.WhyCantDismiss(h) == null, 20)
            && S.Hamlet.Dismiss(h.Id))
        {
            Ancestor.On("dismiss_hero");
            Dd1Audio.Play("/ui/town/let_go");
            S.Persist();
            _panel = Panel.Town;
        }
    }

    /// <summary>A quirk for display: DD2-style ids ("quirk_braggart_neg") lose their prefix and polarity tag.</summary>
    public static string QuirkName(string id)
    {
        if (string.IsNullOrEmpty(id)) return "";
        if (S?.Campaign?.Quirks.Name(id) is { } dd1s) return dd1s;
        var localized = Assets.Code.Utils.Singleton<Assets.Code.Locale.Localization>.Instance?.TryGetString(id);
        if (!string.IsNullOrEmpty(localized)) return Core.Dd2Data.TrinketDescriptions.Plain(localized);
        string s = id.StartsWith("quirk_") ? id.Substring(6) : id;
        foreach (var tag in new[] { "_negative", "_positive", "_neg", "_pos" })
            if (s.EndsWith(tag)) { s = s.Substring(0, s.Length - tag.Length); break; }
        return Pretty(s);
    }

    /// <summary>The box beside a quirk's name: what it does, what the hero will not do in town because of it, and who the enemies
    /// are that it speaks of.</summary>
    public static void QuirkTip(string id, HeroRecord hero = null, Rect? anchor = null, string first = null)
    {
        if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(id)) return;
        bool disease = S.Catalog.IsDisease(id), good = S.Catalog.IsPositive(id);
        var words = S.Campaign.Quirks.Words(id) ?? Dd2.QuirkText.Of(id);
        var does = new List<string>();
        if (words?.Effects != null) does.Add(words.Effects);
        does.AddRange(S.Campaign.Quirks.Compelled(id));
        if (S.Hamlet?.Picky(id) is { } picky) does.Add((picky.Only ? "Will only go to: " : "Will not go to: ") + string.Join(", ", picky.Services.Select(a => ServiceName(a.Id))));
        string effects = words == null ? "Reading DD2's files…" : does.Count == 0 ? "No effect in this campaign" : string.Join("\n", does);
        string kind = disease ? "Disease" : good ? "Positive quirk" : "Negative quirk";
        if (hero?.LockedQuirks.Contains(id) == true) kind += good ? ", locked in" : ", set in: dearer to cure";
        Gui.QuirkTip(QuirkName(id), kind, disease || !good ? Gui.Blood : Gui.Gold, effects,
            string.Join("\n", new[] { first, words?.Note }.Where(s => !string.IsNullOrEmpty(s))), words?.Story, anchor);
    }

    private static readonly Dictionary<string, string> PrettyNames = new();

    public static string Pretty(string id)
    {
        if (string.IsNullOrEmpty(id)) return "";
        if (!PrettyNames.TryGetValue(id, out string name))
            PrettyNames[id] = name = System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(
                (id.StartsWith("quest_item+", System.StringComparison.Ordinal) ? id.Substring(11) : id).Replace('_', ' ').Replace('.', ' '));
        return name;
    }
}
