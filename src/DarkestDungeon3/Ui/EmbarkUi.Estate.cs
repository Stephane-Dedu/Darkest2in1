using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Dd2;
using UnityEngine;

namespace DarkestDungeon3.Ui;

internal sealed partial class EmbarkUi
{
    private static readonly Rect WholeValley = new(935f, 70f, 190f, 44f);
    // Between the letter and the roster. Without a letter the valley has the left of the page as well.
    private const float MiddleBesideLetter = 1030f, MiddleAlone = 860f, SignHeight = 288f;
    private const float QuestStep = 76f, QuestRing = 96f;
    private const int QuestsInRow = 8;
    private static Texture2D _shade, _letterShade;
    private float _dawn, _letter;
    private int _lastDrawn = -10;
    private string _pointedAt;
    private static EstateStage Valley => ExpeditionMapCheck.Enabled ? null : EstateStage.Instance;

    private static string LocationOf(QuestOffer quest) =>
        quest == null ? null : quest.Dungeon == QuestBoard.DarkestDungeon ? quest.Dungeon : ZoneBase.Of(quest.Dungeon);

    private bool DrawValley()
    {
        EstateStage valley = Valley;
        if (valley is null || !valley.Available) return false;
        valley.Request();
        if (Event.current.type != EventType.Repaint) return true;
        if (Time.frameCount - _lastDrawn > 2)
        {
            _dawn = 0f;
            valley.Open(LocationOf(_quest));
            _letter = LetterOut(valley) ? 1f : 0f;
        }
        _lastDrawn = Time.frameCount;
        _letter = Mathf.MoveTowards(_letter, LetterOut(valley) ? 1f : 0f, Time.unscaledDeltaTime * 1.6f);
        valley.Middle = Mathf.Lerp(MiddleAlone, MiddleBesideLetter, Mathf.SmoothStep(0f, 1f, _letter));
        valley.Follow(Event.current.mousePosition);
        var canvas = new Rect(0f, 0f, 1920f, 1080f);
        Gui.Fill(canvas, new Color(0.022f, 0.021f, 0.03f));
        if (valley.Ready)
        {
            _dawn = Mathf.MoveTowards(_dawn, 1f, Time.unscaledDeltaTime * 2.4f);
            var color = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, _dawn));
            GUI.DrawTexture(canvas, valley.Texture);
            GUI.color = color;
        }
        GUI.DrawTexture(canvas, Shade);
        if (_letter > 0f)
        {
            var color = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, _letter);
            GUI.DrawTexture(canvas, LetterShade);
            GUI.color = color;
        }
        return true;
    }

    private bool LetterOut(EstateStage valley) => _quest != null || valley.Location != null;

    /// <summary>The quest's letter comes in from the left when a quest or a region is chosen.</summary>
    private void DrawLetter()
    {
        if (_letter < 1f)
        {
            var color = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 1f - _letter);
            ExpeditionSkin.TextFit(new Rect(124f, 122f, 400f, 64f), "Every mark is a quest. Choose one, or a region, to come closer.", 23,
                ExpeditionSkin.Ivory, TextAnchor.UpperCenter);
            GUI.color = color;
        }
        if (_letter <= 0f) return;
        float aside = -560f * (1f - Mathf.SmoothStep(0f, 1f, _letter));
        if (aside < 0f) GUI.BeginGroup(new Rect(aside, 0f, 1920f, 1080f));
        if (_quest != null) DrawQuestScroll(_quest); else DrawEmptyQuestPanel();
        if (aside < 0f) GUI.EndGroup();
    }

    /// <summary>The regions that have a place on this estate's map.</summary>
    private static bool OnTheMap(string location) =>
        location == QuestBoard.DarkestDungeon || CampaignRegions.AtLocation(E, location).Count > 0;

    private void DrawValleyRegions()
    {
        EstateStage valley = Valley;
        if (valley?.Estate == null) return;
        var mouse = Event.current.mousePosition;
        string pointed = null, there = valley.Location;
        foreach (string location in EstateViews.Round)
        {
            if (!OnTheMap(location)) continue;
            float near = valley.Near(location), away = 0f;
            foreach (string other in EstateViews.Round) if (other != location) away = Mathf.Max(away, valley.Near(other));
            // The other regions' names are gone before the eye passes them.
            float seen = 1f - Mathf.Clamp01((away - near) * 1.8f);
            if (seen <= .02f) continue;
            var areas = location == QuestBoard.DarkestDungeon ? new[] { location } : CampaignRegions.AtLocation(E, location);
            string zone = location;
            if (location != QuestBoard.DarkestDungeon && (!_mapAreas.TryGetValue(location, out zone) || !areas.Contains(zone)))
                zone = _mapAreas[location] = areas[0];
            var anchor = Vector2.Lerp(valley.Sign(location), new Vector2(valley.Middle, SignHeight), near);
            float half = Mathf.Max(156f, QuestRow(zone) / 2f), left = Mathf.Lerp(30f, 540f, Mathf.SmoothStep(0f, 1f, _letter));
            anchor.x = Mathf.Clamp(anchor.x, left + half, RosterColumn.X - 14f - half);
            var color = GUI.color;
            bool enabled = GUI.enabled;
            GUI.color = new Color(1f, 1f, 1f, seen);
            GUI.enabled = enabled && seen > .7f;
            if (DrawRegionPlate(zone, location, anchor, areas, near) && GUI.enabled) pointed = location;
            GUI.color = color;
            GUI.enabled = enabled;
        }
        if (there != null) DrawWayAround(valley, there);
        if (pointed == null && GUI.enabled && !Drag.Active && OverValley(mouse) && !OverWayAround(there, mouse))
        {
            string picked = valley.Pick(mouse);
            if (picked != null && picked != there && OnTheMap(picked))
            {
                pointed = picked;
                if (Gui.Hotspot(new Rect(mouse.x - 6f, mouse.y - 6f, 12f, 12f), what: picked, over: ButtonSounds.OverHouse)) GoTo(picked);
            }
        }
        if (Event.current.type == EventType.Repaint) valley.Hover(_pointedAt = pointed);
    }

    /// <summary>The camera flies to a region and its first quest is laid out.</summary>
    private void GoTo(string location)
    {
        string zone = location == QuestBoard.DarkestDungeon ? location : _mapAreas[location];
        if (zone != _focusedZone || _quest?.Dungeon != zone) FocusArea(zone);
        Valley.Fly(location);
    }

    /// <summary>What is seen of the valley: beside the letter when it is out, above the party.</summary>
    private bool OverValley(Vector2 p) => p.x > (_letter > 0f ? 530f : 20f) && p.x < RosterColumn.X - 16 && p.y > 110f && p.y < 830f;

    private static Rect Turn(int way) => new(way < 0 ? 536f : 1366f, 440f, 164f, 104f);

    private static bool OverWayAround(string there, Vector2 mouse) =>
        there != null && (WholeValley.Contains(mouse) || Turn(-1).Contains(mouse) || Turn(1).Contains(mouse));

    /// <summary>From a region the eye turns to the one beside it, or draws back over the whole valley.</summary>
    private void DrawWayAround(EstateStage valley, string there)
    {
        var e = Event.current;
        bool free = GUI.enabled && _sheetHeroId == null;
        bool key = free && e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape;
        bool right = free && e.type == EventType.MouseDown && e.button == 1 && OverValley(e.mousePosition);
        var color = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, valley.Near(there));
        if (ExpeditionButton(WholeValley, "The whole valley", enabled: true, 21) || key || right)
        {
            if (key || right) e.Use();
            valley.Fly(null);
        }
        for (int way = -1; way <= 1; way += 2)
        {
            string beside = EstateViews.Beside(there, way, OnTheMap);
            if (beside == null) continue;
            var r = Turn(way);
            bool hover = GUI.enabled && r.Contains(e.mousePosition);
            var tint = (hover ? ExpeditionSkin.Brass : ExpeditionSkin.Ivory) * GUI.color;
            ExpeditionSkin.Sprite(new Rect(r.center.x - 24f, r.y, 48f, 60f), "ui_arrow", tint, fit: true, flip: way > 0);
            string name = AreaName(beside == QuestBoard.DarkestDungeon ? beside : _mapAreas[beside]);
            ExpeditionSkin.OutlinedHeading(new Rect(r.x, r.y + 64f, r.width, 34f), name, 25f, hover ? ExpeditionSkin.Brass : ExpeditionSkin.Ivory, TextAnchor.MiddleCenter);
            bool turned = free && e.type == EventType.KeyDown && e.keyCode == (way < 0 ? KeyCode.LeftArrow : KeyCode.RightArrow);
            if (turned) e.Use();
            if (Gui.Hotspot(r) || turned) GoTo(beside);
        }
        GUI.color = color;
    }

    private bool DrawRegionPlate(string zone, string location, Vector2 anchor, IReadOnlyList<string> areas, float near)
    {
        var mouse = Event.current.mousePosition;
        bool num = zone == "darkestdungeon";
        bool focused = zone == _focusedZone;
        bool canSwitch = areas.Count > 1;
        var plate = new Rect(anchor.x - 126f, anchor.y - 136f, 282f, 84f);
        var body = new Rect(plate.x + 4f, plate.y + 2f, 240f, 58f);
        bool hover = body.Contains(mouse) || _pointedAt == location;
        var art = Qs(num ? "dungeon_no_progressionbar.png" : "dungeon_progressionbar.png");
        if (art is not null) GUI.DrawTexture(plate, art);
        else Gui.Fill(body, ExpeditionSkin.Ink);
        E.ZoneXp.TryGetValue(zone, out var xp);
        int level = S.Campaign.ZoneLevel(xp);
        if (!num)
        {
            var thresholds = S.Campaign.ZoneLevelThresholds;
            bool more = thresholds.Count > level + 1;
            Gui.Fill(new Rect(width: 188f * (more
                ? Mathf.Clamp01((float)(xp - thresholds[level]) / Mathf.Max(1f, thresholds[level + 1] - thresholds[level]))
                : 1f), x: plate.x + 20f, y: plate.y + 43f, height: 5f), new Color(0.8f, 0.6f, 0.3f, 0.95f) * GUI.color);
            ExpeditionSkin.OutlinedHeading(new Rect(plate.x + 206f, plate.y + 33f, 36f, 32f), level.ToString(), 25f,
                ExpeditionSkin.Ivory, TextAnchor.MiddleCenter);
            ExpeditionSkin.Tip(new Rect(plate.x + 204f, plate.y + 4f, 40f, 58f),
                $"{AreaName(zone)}, level {level}\n"
                + (more ? $"{xp} of {thresholds[level + 1]} experience" : $"{xp} experience, the highest level"));
        }
        Color colour = focused ? new Color(0.95f, 0.8f, 0.48f) : (hover ? Color.white : ExpeditionSkin.Ivory);
        if (canSwitch)
        {
            string nextZone = areas[(areas.ToList().IndexOf(zone) + 1) % areas.Count];
            int waiting = E.Quests.Count(q => q.Dungeon == nextZone);
            var next = new Rect(plate.x + 184f, plate.y + 6f, 24f, 30f);
            ExpeditionSkin.Sprite(next, "ui_arrow",
                (next.Contains(mouse) ? Color.white : (waiting > 0 ? ExpeditionSkin.Brass : ExpeditionSkin.Muted))
                * GUI.color, fit: true, flip: true);
            ExpeditionSkin.Tip(next, "Switch to " + AreaName(nextZone)
                + waiting switch { 1 => "\n1 quest waits there", 0 => "\nNo quests there this week",
                _ => $"\n{waiting} quests wait there" });
            if (Gui.Hotspot(next)) FocusArea(nextZone);
        }
        ExpeditionSkin.OutlinedHeading(new Rect(plate.x + 2f, plate.y + 1f, canSwitch ? 178 : 202, 40f), AreaName(zone),
            31f, colour, TextAnchor.MiddleRight);
        if (Gui.Hotspot(body)) GoTo(location);
        if (!num && !CampaignRegions.Unlocked(E, S.Campaign, zone))
        {
            var chain = Qs("locked_dungeon.png");
            if (chain is not null) GUI.DrawTexture(new Rect(anchor.x - 36f, anchor.y - 72f, 72f, 72f), chain);
            ExpeditionSkin.OutlinedHeading(new Rect(anchor.x - 170f, anchor.y - 8f, 340f, 32f),
                $"Opens after {CampaignRegions.UnlockAfter(S.Campaign, zone)} quests", 21f, ExpeditionSkin.Muted,
                TextAnchor.MiddleCenter);
            if (hover) return body.Contains(mouse);
            return false;
        }
        return DrawRegionQuests(zone, location, anchor, mouse) || body.Contains(mouse);
    }

    // A region's quests hang in one row under its name. A long row closes up.
    private static float StepOf(int count) => Mathf.Min(QuestStep, 6 * QuestStep / Mathf.Max(1, count));

    private static float QuestRow(string zone)
    {
        int count = Mathf.Min(QuestsInRow, E.Quests.Count(q => q.Dungeon == zone));
        return (count - 1) * StepOf(count) + QuestStep;
    }

    private bool DrawRegionQuests(string zone, string location, Vector2 anchor, Vector2 mouse)
    {
        var quests = E.Quests.Where(q => q.Dungeon == zone).ToList();
        if (quests.Count == 0) return false;
        int rows = (quests.Count + QuestsInRow - 1) / QuestsInRow;
        _questRows.TryGetValue(zone, out var row);
        row = Mathf.Clamp(row, 0, rows - 1);
        int first = row * QuestsInRow;
        int count = Mathf.Min(quests.Count, first + QuestsInRow) - first;
        float step = StepOf(count);
        float left = anchor.x - (count - 1) * step / 2f;
        float y = anchor.y - 34f;
        var area = new Rect(left - QuestStep / 2f, y - QuestStep / 2f, (count - 1) * step + QuestStep, QuestStep);
        bool over = area.Contains(mouse);
        if (rows > 1 && over && Event.current.type == EventType.ScrollWheel)
        {
            row = Mathf.Clamp(row + (Event.current.delta.y > 0f ? 1 : -1), 0, rows - 1);
            Event.current.Use();
        }
        for (int i = 0; i < count; i++)
        {
            var quest = quests[first + i];
            var centre = new Vector2(left + i * step, y);
            var button = new Rect(centre.x - step / 2f + 2f, centre.y - 36f, step - 4f, 72f);
            DrawQuestSeal(centre, quest, button.Contains(mouse));
            if (Gui.Hotspot(button))
            {
                SelectQuest(quest);
                Valley.Fly(location);
            }
        }
        if (rows > 1)
        {
            var up = new Rect(area.xMax, y - 34f, 28f, 26f);
            var r = new Rect(area.xMax, y + 8f, 28f, 26f);
            ExpeditionSkin.OutlinedHeading(up, "−", 26f, row > 0 ? ExpeditionSkin.Ivory
                : ExpeditionSkin.Muted, TextAnchor.MiddleCenter);
            ExpeditionSkin.OutlinedHeading(r, "+", 26f, row < rows - 1 ? ExpeditionSkin.Ivory
                : ExpeditionSkin.Muted, TextAnchor.MiddleCenter);
            if (Gui.Hotspot(up)) row = Mathf.Max(0, row - 1);
            if (Gui.Hotspot(r)) row = Mathf.Min(rows - 1, row + 1);
            var both = new Rect(up.x, up.y, 28f, 68f);
            ExpeditionSkin.Tip(both, $"More quests: row {row + 1} of {rows}");
            over |= both.Contains(mouse);
        }
        _questRows[zone] = row;
        return over;
    }

    private void DrawQuestSeal(Vector2 at, QuestOffer quest, bool hover)
    {
        if (quest == _quest)
        {
            var blood = Qs("quest_select_selected.png");
            if (blood is not null) GUI.DrawTexture(Around(at, 192f), blood);
        }
        float grow = hover ? 1.08f : 1f;
        var ring = Qs($"quest_select_length_{(quest.IsPlot ? "plot" : "generated")}_{Mathf.Clamp(quest.Length, 0, 4)}.png")
            ?? Qs($"quest_select_length_generated_{Mathf.Clamp(quest.Length, 0, 5)}.png");
        if (ring != null) GUI.DrawTexture(Around(at, QuestRing * grow), ring);
        int tier = quest.Difficulty >= 6 ? 6 : (quest.Difficulty >= 5 ? 5 : (quest.Difficulty < 3 ? 1 : 3));
        var sign = Qs($"quest_select_{quest.Type}_{tier}.png") ?? Qs($"quest_select_explore_{tier}.png");
        if (sign is not null) GUI.DrawTexture(Around(at, 48f * grow), sign);
        ExpeditionSkin.Tip(Around(at, 72f), QuestName(quest) + "\n" + quest.DifficultyName + " · " + Cap(quest.Size)
            + (quest.IsPlot ? " · Plot quest" : ""));
        static Rect Around(Vector2 c, float size) => new Rect(c.x - size / 2f, c.y - size / 2f, size, size);
    }

    // The page's own shadow: under the heading, the roster and the party.
    private static Texture2D Shade => _shade ? _shade : _shade = Alpha("Quest map shade", 96, 54, (x, y) =>
        1f - (1f - .58f * Rise(.79f, .94f, x)) * (1f - .54f * Rise(.7f, .98f, y)) * (1f - .34f * (1f - Rise(0f, .16f, y))));

    // What the letter brings with it.
    private static Texture2D LetterShade => _letterShade ? _letterShade : _letterShade =
        Alpha("Quest letter shade", 96, 4, (x, _) => .62f * (1f - Rise(.02f, .36f, x)));

    private static float Rise(float from, float to, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, x));

    private static Texture2D Alpha(string name, int width, int height, Func<float, float, float> alpha)
    {
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                pixels[y * width + x] = new Color32(4, 3, 7,
                    (byte)(255f * Mathf.Clamp01(alpha(((float)x + 0.5f) / (float)width,
                    1f - ((float)y + 0.5f) / (float)height))));
            }
        }
        var texture2D = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false);
        texture2D.name = name;
        texture2D.wrapMode = TextureWrapMode.Clamp;
        texture2D.filterMode = FilterMode.Bilinear;
        texture2D.SetPixels32(pixels);
        texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        return texture2D;
    }
}
