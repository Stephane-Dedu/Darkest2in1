using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// Embarking, DD1 style, in DD1's two steps. Quest select: the estate map (campaign/town/quest_select) with each
/// dungeon's quests at its spot, the quest scroll on the left, the party slots at the bottom and the roster on the
/// right. Provisions: the provisioner's window, the store and the party's pack, then off to the dungeon.
/// </summary>
internal sealed partial class EmbarkUi
{
    private readonly Dictionary<string, string> _mapAreas = new();
    private readonly Dictionary<string, int> _questRows = new();
    private string _focusedZone;

    public bool WantsBack;
    internal bool Provisioning => _provisioning;

    private static Session S => Session.Current;
    private static Estate E => S.Save.Estate;

    private static Texture2D Qs(string file) => Art.Dd1("campaign", "town", "quest_select", file);
    private static Texture2D Prov(string file) => Art.Dd1("campaign", "town", "provision", file);

    public void Draw()
    {
        Dd2.HamletStage.Instance?.KeepWarm();
        EstateStage.Instance?.KeepWarm();
        _party.RemoveAll(id => E.Hero(id) == null);
        // While a hero sheet is open, the screen under it is only painted: clicks belong to the sheet.
        if (_sheetHeroId == null || Event.current.type == EventType.Repaint)
        {
            if (_provisioning) DrawProvisioner(); else DrawQuestSelect();
        }
        DrawSheet();
        if (_error != null) ExpeditionSkin.Text(new Rect(560, 1040, 900, 36), _error, 23, ExpeditionSkin.Red, TextAnchor.MiddleCenter);
        ExpeditionSkin.DrawTip();
    }

    // ================================================================ quest select

    private static Dictionary<string, Vector2> _mapSpots;

    /// <summary>DD1's estate-map positions, nudged left to clear the roster and with twenty extra pixels above
    /// Tangle/Weald so the preceding area's quest buttons clear its header.</summary>
    private static Dictionary<string, Vector2> MapSpots()
    {
        if (_mapSpots != null) return _mapSpots;
        _mapSpots = new Dictionary<string, Vector2>();
        try
        {
            foreach (var r in DarkestFile.Load(S.Dd1.PathOf("campaign", "town", "quest_select", "quest_select.layout.darkest")))
            {
                const string prefix = "quest_select_dungeon_layout_";
                if (!r.Type.StartsWith(prefix) || !r.Has("quest_map_pos")) continue;
                string location = r.Type.Substring(prefix.Length);
                _mapSpots[location] = new Vector2(r.Float("quest_map_pos", 0) - 120, r.Float("quest_map_pos", 1) + (location == "weald" ? 20 : 0));
            }
        }
        catch (System.Exception e) { Plugin.Log.LogWarning("[embark] quest map layout: " + e.Message); }
        return _mapSpots;
    }

    private string _sheetHeroId;   // DD1: right-click a hero for their sheet (trinkets can be changed here)

    /// <summary>The hero sheet over the quest select, if open. True while it is.</summary>
    private bool DrawSheet()
    {
        if (_sheetHeroId == null || E.Hero(_sheetHeroId) is not { } h) { _sheetHeroId = null; return false; }
        Gui.Fill(new Rect(0, 0, Gui.W, Gui.H), new Color(0, 0, 0, 0.55f));
        HeroSheet.Draw(h, id => _sheetHeroId = id, () => _sheetHeroId = null);
        return true;
    }

    private void DrawQuestSelect()
    {
        if (_quest != null && !E.Quests.Contains(_quest)) _quest = null;
        if (_focusedZone == null || (_focusedZone != QuestBoard.DarkestDungeon && !CampaignRegions.Enabled(E, _focusedZone)))
            FocusArea(_quest?.Dungeon ?? E.Quests.FirstOrDefault()?.Dungeon);
        _expeditionStyle = true;
        ExpeditionSkin.Prepare();
        foreach (var location in CampaignRegions.Legacy)
        {
            var areas = CampaignRegions.AtLocation(E, location);
            if (areas.Count > 0 && (!_mapAreas.TryGetValue(location, out var selected) || !areas.Contains(selected)))
                _mapAreas[location] = areas[0];
        }
        bool num = DrawValley();
        bool map3d = !num && DrawMap3DBackground();
        var paintedMap = num || map3d ? null : ExpeditionMapArt.Background;
        if (!num && !map3d)
        {
            if (paintedMap != null) DrawPaintedMap(paintedMap);
            else
            {
                var bg = Qs("quest_select.background.png");
                if (bg is not null) GUI.DrawTexture(new Rect(0f, 0f, 1920f, 1080f), bg);
                else Gui.Fill(new Rect(0f, 0f, 1920f, 1080f), new Color(0.05f, 0.04f, 0.05f));
            }
        }
        ExpeditionSkin.OutlinedHeading(new Rect(104f, 64f, 440f, 56f), "Choose a quest", 44f, ExpeditionSkin.Ivory,
            TextAnchor.MiddleCenter);
        if (num) DrawValleyRegions();
        else if (map3d) DrawMap3DRegions();
        else
        {
            var spots = paintedMap != null ? PaintedMapSpots : MapSpots();
            foreach (var location2 in CampaignRegions.Legacy)
            {
                var areas2 = CampaignRegions.AtLocation(E, location2);
                if (areas2.Count != 0 && spots.TryGetValue(location2, out var pos))
                {
                    if (!_mapAreas.TryGetValue(location2, out var zone) || !areas2.Contains(zone))
                        zone = (_mapAreas[location2] = areas2[0]);
                    DrawDungeon(zone, pos, areas2);
                }
            }
            if ((_expeditionStyle || E.Quests.Any(q => q.Dungeon == "darkestdungeon"))
                && spots.TryGetValue("darkestdungeon", out var darkestPos))
                DrawDungeon("darkestdungeon", darkestPos, new[] { "darkestdungeon" });
        }

        if (_quest != null) DrawQuestScroll(_quest); else DrawEmptyQuestPanel();

        DrawPartySlots(PartyPlate);

        var clicked = RosterColumn.Draw(E, S.Buildings.RosterSize(E), h =>
        {
            bool inParty = _party.Contains(h.Id);
            string note = inParty ? "In the party"
                : h.MissingWeeks > 0 ? "Missing"
                : !h.IsAvailable ? "Busy this week"
                : _quest != null && !Homecoming.WillEmbark(h, _quest, S.Hamlet.AnyResolveCanEmbark) ? "Refuses this quest"
                : null;
            return new RosterColumn.Look(dim: inParty || note != null, note: inParty ? null : note, highlight: inParty);
        }, draggable: true, expeditionStyle: _expeditionStyle, readOnly: Preview);
        if (clicked != null) Toggle(clicked);
        if (RosterColumn.RightClickedHero != null) _sheetHeroId = RosterColumn.RightClickedHero.Id;
        // A hero dragged out of the party back onto the roster leaves it.
        if (Drag.Drop<HeroDrag>(RosterColumn.Area, out var back) && back.FromSlot >= 0) Leave(back.HeroId);

        var backRect = new Rect(30, 1000, 300, 60);
        if (_expeditionStyle ? ExpeditionButton(backRect, "Back to Hamlet", size: 24)
            : Gui.DdButton(backRect, "Back to the Hamlet", size: 24)) WantsBack = true;
        var heroes = Heroes();
        string why = Embark.WhyCantEmbark(E, _quest, heroes, S.Hamlet.AnyResolveCanEmbark);
        if (why == null && !Embark.PackFits(S.Campaign, _quest, heroes, _cart, S.Provisioner, S.Content.Items))
            why = "Make room for the quest items and starting supplies.";
        var provisionRect = new Rect(1190, 905, 330, 90);
        ExpeditionSkin.Text(new Rect(1190, 1006, 330, 40), why ?? "The party is ready to provision.", 22,
            why == null ? ExpeditionSkin.Ivory : ExpeditionSkin.Muted, TextAnchor.MiddleCenter);
        if (_expeditionStyle ? ExpeditionButton(provisionRect, "Provision", why == null, 38)
            : Gui.DdButton(provisionRect, why ?? "Provision", why == null, why == null ? 40 : 18))
        {
            Dd1Audio.Play("/ui/town/provision_button");
            TurnPage(() => { _provisioning = true; _error = null; Ancestor.On("enter_provision_select"); });
        }
    }

    /// <summary>A hero dropped on a rank: from the roster it joins (whoever held the rank goes back), from another
    /// rank the two swap. They stay where they were put; the party closes ranks when it sets out.</summary>
    private void DropHero(HeroDrag drag, int rank)
    {
        var h = E.Hero(drag.HeroId);
        if (h == null) return;
        if (_party.Contains(h.Id))
        {
            // The same selected hero can be picked up from either its portrait or the roster.
            _party.Drop(h.Id, rank);
            _error = null;
            Dd1Audio.Play("/ui/town/character_add");
            return;
        }
        if (drag.FromSlot >= 0 || Refuses(h)) return;
        _party.Drop(h.Id, rank);
        _error = null;
        Dd1Audio.Play("/ui/town/character_add");
    }

    /// <summary>A hero who can't come says why, and is heard to refuse.</summary>
    private bool Refuses(HeroRecord h)
    {
        bool free = h.IsAvailable && h.MissingWeeks <= 0;
        if (free && (_quest == null || Homecoming.WillEmbark(h, _quest, S.Hamlet.AnyResolveCanEmbark))) return false;
        _error = free ? $"{h.Name} refuses this quest." : h.MissingWeeks > 0 ? $"{h.Name} is missing." : $"{h.Name} is busy this week.";
        Dd1Audio.Play("/ui/town/character_show_restriction");
        return true;
    }

    private bool Leave(string heroId)
    {
        if (!_party.Remove(heroId)) return false;
        Dd1Audio.Play("/ui/town/character_remove");
        return true;
    }

    private void Toggle(HeroRecord h)
    {
        if (Leave(h.Id) || Refuses(h)) return;
        if (_party.Count >= ExpeditionFormation.Places) { Dd1Audio.Play("/ui/town/character_add_full"); return; }
        _party.Add(h.Id);
        _error = null;
        Dd1Audio.Play("/ui/town/character_add");
    }

    private List<HeroRecord> Heroes() => _party.Heroes.Select(E.Hero).Where(h => h != null).ToList();

    private void FocusArea(string zone)
    {
        _focusedZone = zone;
        if (zone != null) _mapAreas[ZoneBase.Of(zone)] = zone;
        if (_quest?.Dungeon != zone || !E.Quests.Contains(_quest))
            SelectQuest(E.Quests.FirstOrDefault(q => q.Dungeon == zone));
    }

    private void SelectQuest(QuestOffer quest)
    {
        if (quest != null && quest != _quest && Event.current?.isMouse == true) Dd1Audio.Play("/ui/town/dungeon_select");
        _quest = quest;
        if (quest != null)
        {
            _focusedZone = quest.Dungeon;
            _mapAreas[ZoneBase.Of(quest.Dungeon)] = quest.Dungeon;
            int index = E.Quests.Where(q => q.Dungeon == quest.Dungeon).ToList().IndexOf(quest);
            _questRows[quest.Dungeon] = Mathf.Max(0, index / 4);
            _party.RemoveAll(id => !Homecoming.WillEmbark(E.Hero(id), quest, S.Hamlet.AnyResolveCanEmbark));
        }
        _error = null;
    }

    private void DrawDungeon(string zone, Vector2 pos, IReadOnlyList<string> areas)
    {
        var plate = Qs("dungeon_progressionbar.png");
        if (plate != null) GUI.DrawTexture(new Rect(pos.x - 5, pos.y - 10, 282, 84), plate);
        else Gui.Fill(new Rect(pos.x - 5, pos.y - 10, 282, 84), new Color(0, 0, 0, 0.8f));
        string name = AreaName(zone);
        bool canSwitch = areas.Count > 1;
        ExpeditionSkin.OutlinedHeading(new Rect(pos.x + 10, pos.y - 5, canSwitch ? 186 : 220, 34), name, 29, ExpeditionSkin.Ivory);

        E.ZoneXp.TryGetValue(zone, out int xp);
        int level = S.Campaign.ZoneLevel(xp);
        var thresholds = S.Campaign.ZoneLevelThresholds;
        bool mountain = _expeditionStyle && zone == QuestBoard.DarkestDungeon;
        if (!mountain) ExpeditionSkin.Text(new Rect(pos.x + 244, pos.y - 4, 40, 34), level.ToString(), 26, ExpeditionSkin.Brass, TextAnchor.MiddleCenter, heading: true);
        if (!mountain && thresholds.Count > level + 1)
        {
            float from = thresholds[level], to = thresholds[level + 1];
            ExpeditionSkin.Rule(new Rect(pos.x + 14, pos.y + 32, 220, 3));
            ExpeditionSkin.Rule(new Rect(pos.x + 14, pos.y + 32, 220 * Mathf.Clamp01((xp - from) / Mathf.Max(1, to - from)), 3), ExpeditionSkin.Brass);
        }
        if (!mountain) ExpeditionSkin.Tip(new Rect(pos.x + 244, pos.y - 4, 40, 34), $"Region level {level}\n{xp} experience");
        bool unlocked = zone == QuestBoard.DarkestDungeon || CampaignRegions.Unlocked(E, S.Campaign, zone);
        if (canSwitch)
        {
            int at = areas.ToList().IndexOf(zone);
            string nextZone = areas[(at + 1) % areas.Count];
            float nameWidth = ExpeditionSkin.Width(name, 29, heading: true);
            var next = new Rect(pos.x + 10 + Mathf.Min(nameWidth + 10, 195), pos.y - 3, 24, 30);
            ExpeditionSkin.Sprite(next, "ui_arrow", next.Contains(Event.current.mousePosition) ? ExpeditionSkin.Brass : ExpeditionSkin.Ivory, fit: true, flip: true);
            ExpeditionSkin.Tip(next, "Switch to " + AreaName(nextZone));
            if (Gui.Hotspot(next)) FocusArea(nextZone);
        }

        // The header stops above the quest buttons and is registered after the arrow so it cannot steal its clicks.
        if (Gui.Hotspot(new Rect(pos.x - 5, pos.y - 10, 282, 56))) FocusArea(zone);
        if (!unlocked)
        {
            ExpeditionSkin.Sprite(new Rect(pos.x - 5, pos.y + 52, 300, 48), "ui_labelbg");
            ExpeditionSkin.Text(new Rect(pos.x + 8, pos.y + 55, 270, 38), $"Opens after {CampaignRegions.UnlockAfter(S.Campaign, zone)} quests", 21, ExpeditionSkin.Muted);
            return;
        }
        var quests = E.Quests.Where(q => q.Dungeon == zone).ToList();
        int rows = Mathf.Max(1, (quests.Count + 3) / 4);
        _questRows.TryGetValue(zone, out int row);
        row = Mathf.Clamp(row, 0, rows - 1);
        var questArea = _expeditionStyle ? new Rect(pos.x - 4, pos.y + 54, 300, 100) : new Rect(pos.x + 68, pos.y + 52, 356, 80);
        if (rows > 1 && questArea.Contains(Event.current.mousePosition) && Event.current.type == EventType.ScrollWheel)
        {
            row = Mathf.Clamp(row + (Event.current.delta.y > 0 ? 1 : Event.current.delta.y < 0 ? -1 : 0), 0, rows - 1);
            Event.current.Use();
        }
        for (int i = row * 4; i < Mathf.Min(quests.Count, (row + 1) * 4); i++)
        {
            var q = quests[i];
            // Keep DD1's first-row positions. Extra rows scroll here instead of covering the next area.
            var c = new Vector2(pos.x + (_expeditionStyle ? 34 : 160) + (i % 4) * 76, pos.y + (_expeditionStyle ? 100 : 92));
            var r = new Rect(c.x - 36, c.y - 36, 72, 72);
            bool hover = r.Contains(Event.current.mousePosition);
            if (_expeditionStyle)
            {
                DrawQuestMarker(r, q, hover);
                if (Gui.Hotspot(r)) SelectQuest(q);
                continue;
            }
            if (q == _quest)
            {
                var selected = Qs("quest_select_selected.png");
                float radius = _expeditionStyle ? 56 : 72;
                if (selected != null) GUI.DrawTexture(new Rect(c.x - radius, c.y - radius, radius * 2, radius * 2), selected);
            }
            var ring = Qs($"quest_select_length_{(q.IsPlot ? "plot" : "generated")}_{Mathf.Clamp(q.Length, 0, 4)}.png") ?? Qs($"quest_select_length_generated_{Mathf.Clamp(q.Length, 0, 5)}.png");
            if (ring != null) GUI.DrawTexture(hover ? new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8) : r, ring);
            int tier = q.Difficulty >= 6 ? 6 : q.Difficulty >= 5 ? 5 : q.Difficulty >= 3 ? 3 : 1;
            var badge = Qs($"quest_select_{q.Type}_{tier}.png") ?? Qs($"quest_select_explore_{tier}.png");
            if (badge != null) GUI.DrawTexture(new Rect(c.x - 20, c.y - 20, 40, 40), badge);
            if (hover) Gui.Tip($"{q.DifficultyName} · {Cap(q.Size)} · {HamletUi.Pretty(q.Type)}");
            if (Gui.Hotspot(r)) SelectQuest(q);
        }
        if (rows > 1)
        {
            float scrollX = pos.x + (_expeditionStyle ? -34 : 86);
            var up = new Rect(scrollX, pos.y + 56, 26, 20);
            var down = new Rect(scrollX, pos.y + 108, 26, 20);
            if (row > 0)
            {
                ExpeditionSkin.Text(up, "−", 24, ExpeditionSkin.Ivory, TextAnchor.MiddleCenter);
                if (Gui.Hotspot(up)) row--;
            }
            if (row < rows - 1)
            {
                ExpeditionSkin.Text(down, "+", 24, ExpeditionSkin.Ivory, TextAnchor.MiddleCenter);
                if (Gui.Hotspot(down)) row++;
            }
            ExpeditionSkin.Text(new Rect(scrollX - 18, pos.y + 80, 60, 20), $"{row + 1}/{rows}", 17, ExpeditionSkin.Ivory, TextAnchor.MiddleCenter);
            ExpeditionSkin.Tip(new Rect(scrollX - 18, pos.y + 52, 52, 80), $"Scroll quests: row {row + 1} of {rows}");
        }
        _questRows[zone] = row;
    }

    private static string GoalLine(QuestOffer q)
    {
        S.Campaign.Goals.Goals.TryGetValue(q.GoalId ?? "", out var goal);
        return q.Type switch
        {
            "explore" => "Explore 90% of the rooms.",
            "cleanse" => "Clear every room battle.",
            "kill_boss" => $"Find and slay the {HamletUi.Pretty(ZoneEncounters.BossKey(q.BossId))}.",
            "gather" when goal != null => $"Gather {goal.Amount} {HamletUi.Pretty(goal.QuestItem ?? goal.CurioName)} from the {HamletUi.Pretty(goal.CurioName)}s.",
            "activate" or "inventory_activate" when goal != null =>
                $"Find {goal.Amount} {HamletUi.Pretty(goal.CurioName)}" + (goal.NeedsItem ? $" and use the {HamletUi.Pretty(goal.StartingItems[0].Id)} you carry on them." : " and activate them."),
            _ => HamletUi.Pretty(q.Type),
        };
    }

    private void DrawQuestScroll(QuestOffer q)
    {
        if (_expeditionStyle) { DrawPaintedQuestScroll(q); return; }
        var at = new Vector2(125, 132);
        var scroll = Qs("quest_select.questverbose_bg.png");
        if (scroll != null) GUI.DrawTexture(new Rect(at.x, at.y, 400, 843), scroll);
        else Gui.Fill(new Rect(at.x, at.y, 400, 843), new Color(0, 0, 0, 0.85f));

        Gui.Text(new Rect(at.x + 20, at.y + 120, 360, 44), S.Zones.ZoneName(q.Dungeon), 34, Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
        Gui.Text(new Rect(at.x + 20, at.y + 160, 360, 30), $"{q.DifficultyName} · {Cap(q.Size)} · {HamletUi.Pretty(q.Type)}{(q.IsPlot ? " · Plot" : "")}", 20, Gui.Dd1Class, TextAnchor.MiddleCenter);
        Gui.Text(new Rect(at.x + 34, at.y + 200, 340, 160),
            (q.IsPlot ? "A quest of consequence. Its rewards are great, and so is its danger.\n\n" : "") +
            (Homecoming.MinResolveFor(q.Difficulty) > 0
                ? $"Only heroes of resolve {Homecoming.MinResolveFor(q.Difficulty)} or higher dare go."
                : $"Heroes of resolve {Homecoming.MaxResolveFor(q.Difficulty)} or lower will join; the experienced scorn easy work."), 18, Gui.Dd1Text);

        string camp = q.Length >= 3 ? "Two camps allowed" : q.Length == 2 ? "One camp allowed" : "No camping";
        Gui.Text(new Rect(at.x + 58, at.y + 376, 320, 28), camp, 18, Gui.Dd1Class, TextAnchor.MiddleLeft);
        Gui.Text(new Rect(at.x + 34, at.y + 420, 340, 32), "Goal", 26, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
        Gui.Text(new Rect(at.x + 40, at.y + 452, 330, 80), GoalLine(q), 19, Gui.Dd1Text);

        Gui.Text(new Rect(at.x + 20, at.y + 520, 360, 32), "Rewards", 26, Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
        for (int i = 0; i < q.Rewards.Count && i < 8; i++)
        {
            var rw = q.Rewards[i];
            var r = new Rect(at.x + 42 + (i % 4) * 80, at.y + 562 + (i / 4) * 150, 72, 144);
            var icon = rw.Type == "trinket" ? Art.Dd1("panels", "icons_equip", "trinket", "inv_trinket+_unknown.png") ?? null : Art.InventoryIcon(rw.Type, rw.Amount, rw.Type == "gold" ? 1750 : 99);
            if (icon != null) GUI.DrawTexture(r, icon, ScaleMode.ScaleToFit);
            else Gui.Fill(r, new Color(0.1f, 0.08f, 0.06f, 0.9f));
            Gui.Text(new Rect(r.x - 6, r.yMax - 30, r.width + 12, 28), rw.Type != "trinket" ? rw.Amount.ToString() : rw.Id == null || LootDrop.IsTrinketRarity(rw.Id) ? HamletUi.Pretty(rw.Id ?? "trinket") : HeroSheet.TrinketName(rw.Id), rw.Type == "trinket" ? 14 : 22, Color.white, TextAnchor.LowerCenter);
        }
    }

    private static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

    /// <summary>The four places of the party, between the lowest quests and the Ancestor's words.</summary>
    internal static readonly Vector2 PartyPlate = new(754f, 878f);

    private string _partyName;
    private float _namedAt;

    /// <summary>DD1 calls four heroes who belong together by a name; until then the page says how many have been chosen.</summary>
    private void DrawPartyName(Rect at)
    {
        string name = null;
        if (_party.Count == ExpeditionFormation.Places)
        {
            var classes = Enumerable.Range(0, ExpeditionFormation.Places).Select(cell => E.Hero(PartyHeroAtCell(cell))?.ClassId).ToList();
            name = Dd1Text.Get("party_names", "party_name_" + S.Campaign.PartyNames.Of(classes));
        }
        if (name != _partyName)
        {
            (_partyName, _namedAt) = (name, Time.unscaledTime);
            if (name != null) Dd1Audio.Play("/ui/town/party_comp");
        }
        if (name == null)
        {
            ExpeditionSkin.OutlinedHeading(at, $"The party  ·  {_party.Count}/4", 30f, ExpeditionSkin.Ivory, TextAnchor.MiddleCenter);
            return;
        }
        float shown = Mathf.SmoothStep(0f, 1f, Time.unscaledTime - _namedAt);
        ExpeditionSkin.OutlinedHeading(at, name, 34f, new Color(Gui.Dd1Name.r, Gui.Dd1Name.g, Gui.Dd1Name.b, shown), TextAnchor.MiddleCenter);
    }

    private void DrawPartySlots(Vector2 at)
    {
        var plate = Art.Dd1("campaign", "town", "embark_party", "embark_party.background.png");
        if (plate != null) GUI.DrawTexture(new Rect(at.x, at.y, 412, 113), plate);
        else Gui.Fill(new Rect(at.x, at.y, 412, 113), new Color(0, 0, 0, 0.8f));
        DrawPartyName(new Rect(at.x - 60f, at.y - 62f, 532f, 48f));
        var slotBg = Art.Dd1("campaign", "town", "hero_slot", "hero_slot.background.png");
        // DD1 lines the party up facing right: rank 4 on the left, rank 1 on the right.
        for (int s = 0; s < 4; s++)
        {
            int rank = 3 - s;
            var r = new Rect(at.x + 22 + s * 93, at.y + 16, 80, 80);
            string heroId = PartyHeroAtCell(s);
            if (heroId != null && CrawlUi.RightClicked(r)) _sheetHeroId = heroId;
            if (_expeditionStyle) ExpeditionSkin.Slot(r, heroId != null);
            else if (slotBg != null) GUI.DrawTexture(r, slotBg);
            ExpeditionSkin.Text(new Rect(r.x + 24, r.yMax + 4, 32, 25), (rank + 1).ToString(), 20, ExpeditionSkin.Muted, TextAnchor.MiddleCenter);
            if (Drag.Hovering<HeroDrag>(r)) Gui.Fill(new Rect(r.x, r.yMax + 2, r.width, 4), Gui.Gold);
            if (Drag.Drop<HeroDrag>(r, out var dropped)) { DropHero(dropped, rank); break; }
            if (heroId == null) continue;
            var h = E.Hero(heroId);
            string cls = h.ClassId;
            Drag.Source(r, new HeroDrag(h.Id, rank), rect =>
            {
                var icon = Art.HeroIcon(cls);
                if (icon != null) Art.DrawSprite(new Rect(rect.x + 4, rect.y + 4, 72, 72), icon);
            });
            bool carried = Drag.Payload is HeroDrag hd && hd.HeroId == h.Id;
            var sprite = Art.HeroIcon(h.ClassId);
            if (sprite != null && !carried) Art.DrawSprite(new Rect(r.x + 4, r.y + 4, 72, 72), sprite);
            if (r.Contains(Event.current.mousePosition) && !Drag.Active)
                ExpeditionSkin.Tip(r, $"{h.Name} · Rank {rank + 1}\nDrag onto another hero to swap · Click to remove\nRight-click to inspect equipment");
            if (Gui.Hotspot(r) && !Drag.JustDropped) { Leave(h.Id); break; }
        }
    }

    // ================================================================ provisioner

    private static readonly Rect Window = new(144, 132, 1395, 776);

    private void DrawProvisioner()
    {
        var q = _quest;
        int length = q?.Length ?? 1;
        DrawProvisionBackdrop(length);

        DrawStore(length);
        DrawPack();

        int cost = CartCost(), gold = E.Get(Currency.Gold);
        var goldIcon = Art.Dd1("shared", "estate", "currency.gold.large_icon.png");
        if (goldIcon != null) GUI.DrawTexture(new Rect(820, 920, 72, 72), goldIcon);
        ExpeditionSkin.Text(new Rect(900, 924, 630, 40), $"{Gui.Num(gold, "#,0")} gold" + (cost > 0 ? $"   −{Gui.Num(cost, "#,0")} supplies" : ""), 29, cost > gold ? ExpeditionSkin.Red : ExpeditionSkin.Brass, heading: true);

        if (DrawProvisioningBack()) return;

        var heroes = Heroes();
        string why = Embark.WhyCantEmbark(E, _quest, heroes, S.Hamlet.AnyResolveCanEmbark);
        int minFood = S.Provisioner.MinimumFood(length);
        bool lowFood = _cart.Count(Supply.Food) < minFood, noTorch = _cart.Count(Supply.Torch) == 0;
        bool fewTrinkets = Embark.TrinketWarning(S.Campaign, _quest, heroes);   // DD1: under half the trinket slots filled
        // DD1's own questions (localization: town_provision_*), asked one at a time, most important first.
        var warnings = new List<string>(3);
        if (why == null)
        {
            if (lowFood) warnings.Add(S.Lore?.Text("town_provision_not_enough_food_confirm_format")?.Replace("%d", minFood.ToString()) ?? $"Less than {minFood} food: the party may starve.");
            if (noTorch) warnings.Add("No torches: the dark will press in.");
            if (fewTrinkets) warnings.Add(S.Lore?.Text("town_provision_no_trinkets_equipped") ?? "Your party is not fully outfitted with trinkets. Really embark?");
        }
        string warn = PendingWarning(warnings, _confirmedWarnings);
        if (warn != null)
            ExpeditionSkin.Text(new Rect(1040, 962, 520, 112), warn + (_armedWarning == warn ? "\nEmbark again to go anyway." : ""), 22, ExpeditionSkin.Red, TextAnchor.MiddleRight);
        if (why != null || cost > gold) ExpeditionSkin.Text(new Rect(1080, 978, 480, 90), why ?? "Not enough gold for these supplies.", 22, ExpeditionSkin.Red, TextAnchor.MiddleRight);
        if (ExpeditionSkin.Button(new Rect(1580, 980, 320, 86), "Embark", why == null && cost <= gold, 40))
        {
            if (!ConfirmWarnings(warnings, _confirmedWarnings, ref _armedWarning)) return;
            if (Preview) { _error = "Read-only preview. No expedition started."; return; }
            ResetWarnings();
            var bought = new Inventory { Layout = new List<string>(_cart.Layout) };   // keep the arrangement
            foreach (var kv in _cart.Items) bought.Add(kv.Key, kv.Value);
            Dd1Audio.Play("/ui/town/set_off_button");
            TurnPage(() =>
            {
                _error = Driver.Instance.Embark(_quest, heroes, bought);
                if (_error == null) { _party.Clear(); _cart.Items.Clear(); _quest = null; _provisioning = false; }
            });
        }
    }

    // Preserve DD1's shopkeeper, shelf and pack composition (provision.layout.darkest).
    private static Rect StoreCell(int i) => new(934 + (i % 7) * 80, 164 + (i / 7) * 170, 72, 144);
    private static Rect PackCell(int i) => new(860 + (i % 8) * 80, 560 + (i / 8) * 160, 72, 144);
    private static readonly Rect StoreArea = new(814, 144, 680, 360), PackArea = new(800, 532, 720, 360);
    private const float QuestStep = 76f, QuestRing = 96f;

    private Inventory PreviewPack() => Embark.StartingPack(S.Campaign, _quest, Heroes(), _cart, S.Provisioner);

    private int BuyAmount(string id, int wanted)
        => Embark.PurchaseAmount(S.Campaign, _quest, Heroes(), _cart, S.Provisioner, S.Content.Items, id, wanted);

    private bool Buy(string id, int wanted)
    {
        int amount = BuyAmount(id, wanted);
        Dd1Audio.Play(amount > 0 ? "/ui/town/buy" : "/ui/town/button_invalid");
        if (amount <= 0) return false;
        _cart.Add(id, amount);
        return true;
    }

    private void Return(string id, int amount)
    {
        _cart.Add(id, -amount);
        Dd1Audio.Play("/ui/town/sell");
    }

    private void DrawStore(int length)
    {
        var grid = Prov("inventory_grid_background_store.png");
        if (grid != null) GUI.DrawTexture(StoreArea, grid);
        var stock = S.Hamlet.ProvisionStock(S.Provisioner, S.Content.Items, length);
        var items = S.Content.Items;
        string hovered = null;
        for (int i = 0; i < Supply.Provisioner.Length; i++)
        {
            string id = Supply.Provisioner[i];
            int max = stock.TryGetValue(id, out var m) ? m : 0, have = _cart.Count(id), left = max - have;
            var r = StoreCell(i);
            if (left > 0) Drag.Source(r, new ShelfItem(id), rect => DrawProvisionStack(rect, id, 1));
            DrawProvisionStack(r, id, Mathf.Max(left, 0), left <= 0);
            if (r.Contains(Event.current.mousePosition)) hovered = id;
            var e = Event.current;
            if (r.Contains(e.mousePosition) && e.type == EventType.MouseUp && !Drag.Active && !Drag.JustDropped)
            {
                // Shift buys up to a full stack, and puts the last stack back.
                if (e.button == 0 && left > 0) Buy(id, e.shift ? _cart.ToFullStack(id, left, items) : 1);
                else if (e.button == 1 && have > 0) Return(id, e.shift ? _cart.LastStack(id, items) : 1);
                e.Use();
            }
        }
        // A stack dragged back from the pack goes back on the shelf.
        if (Drag.Drop<PackStack>(StoreArea, out var back))
        {
            Return(back.Key, _cart.LastStack(back.Key, items));
        }
        if (Drag.Hovering<PackStack>(StoreArea)) Gui.Fill(new Rect(StoreArea.x, StoreArea.yMax - 6, StoreArea.width, 4), Gui.Gold);
        string tip = hovered != null
            ? $"{HamletUi.Pretty(hovered)}: {S.Hamlet.ProvisionPrice(S.Provisioner, items, hovered)} gold. Click buys, Shift+click buys a stack, right-click returns."
            : "Drag supplies into your pack. Drag a stack back to the shelf to return it.";
        ExpeditionSkin.Text(new Rect(814, 477, 680, 28), hovered != null ? $"{HamletUi.Pretty(hovered)} · {S.Hamlet.ProvisionPrice(S.Provisioner, items, hovered)} gold" : "Click to buy · Shift+click a stack · Right-click to return", 21, ExpeditionSkin.Ivory, TextAnchor.MiddleCenter);
        ExpeditionSkin.Tip(StoreArea, tip);
    }

    private void DrawPack()
    {
        var grid = Prov("inventory_grid_background_party.png");
        if (grid != null) GUI.DrawTexture(PackArea, grid);
        var items = S.Content.Items;
        var preview = PreviewPack();
        var stacks = preview.Arrange(items);
        _cart.Layout = new List<string>(preview.Layout);
        for (int i = 0; i < Inventory.Slots; i++)
        {
            var r = PackCell(i);
            ExpeditionSkin.Slot(r);
            var stack = stacks.Find(st => st.Slot == i);
            if (Drag.Hovering<ShelfItem>(r) || Drag.Hovering<PackStack>(r)) Gui.Fill(new Rect(r.x, r.yMax + 2, r.width, 4), Gui.Gold);
            if (stack != null)
            {
                bool paid = _cart.Count(stack.Key) > 0;
                if (paid) Drag.Source(r, new PackStack(_cart, i, stack.Key), rect => DrawProvisionStack(rect, stack.Key, stack.Count));
                if (!(Drag.Payload is PackStack carried && carried.Pack == _cart && carried.Slot == i))
                    DrawProvisionStack(r, stack.Key, stack.Count);
                var e = Event.current;
                if (r.Contains(e.mousePosition) && e.type == EventType.MouseUp && !Drag.Active && !Drag.JustDropped && (e.button == 0 || e.button == 1))
                {
                    if (paid) Return(stack.Key, 1);
                    e.Use();
                }
                if (!paid) ExpeditionSkin.Tip(r, "Starting supplies\nReserved for this expedition. Included at no cost.");
            }
            if (Drag.Drop<PackStack>(r, out var moved) && moved.Pack == _cart) _cart.Move(moved.Slot, i);
            if (Drag.Drop<ShelfItem>(r, out var bought) && Buy(bought.Id, 1))
            {
                // Put a brand new stack where it was dropped.
                var placed = _cart.Arrange(items).FindLast(st => st.Key == bought.Id);
                if (placed != null && placed.Slot != i && _cart.At(i) == null) _cart.Move(placed.Slot, i);
            }
        }
        if (stacks.Count == 0)
            ExpeditionSkin.Text(new Rect(PackArea.x, PackArea.yMax - 35, PackArea.width, 30), "The pack is empty. Drag food and torches into it.", 23, ExpeditionSkin.Muted, TextAnchor.MiddleCenter);
        if (stacks.Count > Inventory.Slots)
            ExpeditionSkin.Text(new Rect(PackArea.x, PackArea.yMax - 30, PackArea.width, 30), "Return supplies to make room for the quest items.", 22, ExpeditionSkin.Red, TextAnchor.MiddleCenter);
        ExpeditionSkin.Text(new Rect(PackArea.x, PackArea.y - 26, PackArea.width, 26), $"{stacks.Count}/{Inventory.Slots} stacks · Starting and quest supplies included", 21, ExpeditionSkin.Ivory, TextAnchor.MiddleCenter);
    }

    private int CartCost() { var hamlet = S.Hamlet; return _cart.Items.Sum(kv => hamlet.ProvisionPrice(S.Provisioner, S.Content.Items, kv.Key) * kv.Value); }
}
