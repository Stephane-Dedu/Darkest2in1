using System; // woven
using System.Collections.Generic; // woven
using System.Linq; // woven
using DarkestDungeon3.Core.Campaign; // woven
using DarkestDungeon3.Core.Campaign.Town; // woven
using DarkestDungeon3.Core.Dd1; // woven
using DarkestDungeon3.Core.Dungeon; // woven
using DarkestDungeon3.Core.Expedition; // woven
using DarkestDungeon3.Core.Presentation; // woven
using DarkestDungeon3.Dd2; // woven
using DarkestDungeon3.Runtime; // woven
using UnityEngine; // woven

namespace DarkestDungeon3.Ui;

internal sealed partial class EmbarkUi
{
    private static readonly Rect WholeValley = new(546f, 122f, 190f, 44f);
    private static Texture2D _shade, _spot;
    private float _dawn, _focus;
    private int _lastDrawn = -10;
    private Vector2 _spotAt = new(960f, 420f);
    private string _pointedAt;
    private static EstateStage Valley => ExpeditionMapCheck.Enabled ? null : EstateStage.Instance;

    private bool DrawValley()
    {
        EstateStage valley = Valley;
        if ((object)valley == null || !valley.Available) return false;
        valley.Request();
        if (Event.current.type != EventType.Repaint) return true;
        if (Time.frameCount - _lastDrawn > 2)
        {
            _dawn = 0f;
            _focus = 0f;
            valley.Lean(null);
        }
        _lastDrawn = Time.frameCount;
        var canvas = new Rect(0f, 0f, 1920f, 1080f);
        Gui.Fill(canvas, new Color(0.022f, 0.021f, 0.03f));
        if (valley.Ready)
        {
            _dawn = Mathf.MoveTowards(_dawn, 1f, Time.unscaledDeltaTime * 2.4f);
            var color = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, _dawn));
            GUI.DrawTexture(canvas, valley.Texture);
            GUI.color = color;
            DrawFocus(valley);
        }
        GUI.DrawTexture(canvas, Shade);
        return true;
    }

    private void DrawFocus(EstateStage valley)
    {
        var spot = valley.Spot(valley.Location);
        _focus = Mathf.MoveTowards(_focus, spot.HasValue ? 1 : 0, Time.unscaledDeltaTime * 1.6f);
        if (spot.HasValue)
        {
            _spotAt = _focus < 0.05f ? spot.Value.Item1
                : Vector2.Lerp(_spotAt, spot.Value.Item1, 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime));
        }
        if (!(_focus <= 0f))
        {
            var color = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, _focus);
            GUI.DrawTexture(new Rect(_spotAt.x - 1920f, _spotAt.y - 1080f, 3840f, 2160f), Spot);
            GUI.color = color;
        }
    }

    private void DrawValleyRegions()
    {
        EstateStage valley = Valley;
        var estate = valley?.Estate;
        if (estate == null) return;
        var mouse = Event.current.mousePosition;
        string pointed = null;
        string[] map3DOrder = Map3DOrder;
        foreach (var location in map3DOrder)
        {
            bool mountain = location == "darkestdungeon";
            IReadOnlyList<string> readOnlyList;
            if (!mountain) readOnlyList = CampaignRegions.AtLocation(E, location);
            else
            {
                var readOnlyList2 = new string[] { location };
                readOnlyList = readOnlyList2;
            }
            var areas = readOnlyList;
            if (areas.Count != 0)
            {
                string zone = location;
                if (!mountain && (!_mapAreas.TryGetValue(location, out zone) || !areas.Contains(zone)))
                    zone = (_mapAreas[location] = areas[0]);
                var place = estate.Places[location];
                var color = GUI.color;
                if (valley.Location != null && valley.Location != location && _pointedAt != location)
                    GUI.color = new Color(1f, 1f, 1f, Mathf.Lerp(1f, 0.5f, _focus));
                if (DrawRegionPlate(zone, location, new Vector2(place.LabelX, place.LabelY), areas)) pointed = location;
                GUI.color = color;
            }
        }
        bool key = Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape;
        bool right = Event.current.type == EventType.MouseDown && Event.current.button == 1 && OverMap(mouse);
        bool leaning = valley.Location != null;
        if (leaning && (ExpeditionButton(WholeValley, "The whole valley", enabled: true, 21) || (key || right)
            && GUI.enabled && _sheetHeroId == null))
        {
            if (key || right) Event.current.Use();
            valley.Lean(null);
        }
        if (pointed == null && GUI.enabled && !Drag.Active && OverMap(mouse) && (!leaning || !WholeValley.Contains(mouse)))
        {
            string picked = valley.Pick(mouse);
            if (picked != null && (picked == "darkestdungeon" || CampaignRegions.AtLocation(E, picked).Count > 0))
            {
                pointed = picked;
                if (Gui.Hotspot(new Rect(mouse.x - 6f, mouse.y - 6f, 12f, 12f)))
                {
                    string zone2 = picked == "darkestdungeon" ? picked : _mapAreas[picked];
                    if (zone2 != _focusedZone) FocusArea(zone2);
                    valley.Lean(picked);
                }
            }
        }
        if (Event.current.type == EventType.Repaint) valley.Hover(_pointedAt = pointed);
    }

    private bool DrawRegionPlate(string zone, string location, Vector2 anchor, IReadOnlyList<string> areas)
    {
        var mouse = Event.current.mousePosition;
        bool num = zone == "darkestdungeon";
        bool focused = zone == _focusedZone;
        bool canSwitch = areas.Count > 1;
        var plate = new Rect(anchor.x - 126f, anchor.y - 136f, 282f, 84f);
        var body = new Rect(plate.x + 4f, plate.y + 2f, 240f, 58f);
        bool hover = body.Contains(mouse) || _pointedAt == location;
        var art = Qs(num ? "dungeon_no_progressionbar.png" : "dungeon_progressionbar.png");
        if ((object)art != null) GUI.DrawTexture(plate, art);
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
        if (Gui.Hotspot(body))
        {
            FocusArea(zone);
            Valley.Lean(location);
        }
        if (!num && !CampaignRegions.Unlocked(E, S.Campaign, zone))
        {
            var chain = Qs("locked_dungeon.png");
            if ((object)chain != null) GUI.DrawTexture(new Rect(anchor.x - 36f, anchor.y - 72f, 72f, 72f), chain);
            ExpeditionSkin.OutlinedHeading(new Rect(anchor.x - 170f, anchor.y - 8f, 340f, 32f),
                $"Opens after {CampaignRegions.UnlockAfter(S.Campaign, zone)} quests", 21f, ExpeditionSkin.Muted,
                TextAnchor.MiddleCenter);
            if (hover) return body.Contains(mouse);
            return false;
        }
        if (!DrawRegionQuests(zone, location, anchor, mouse)) return body.Contains(mouse);
        return true;
    }

    private bool DrawRegionQuests(string zone, string location, Vector2 anchor, Vector2 mouse)
    {
        var quests = E.Quests.Where(q => q.Dungeon == zone).ToList();
        if (quests.Count == 0) return false;
        int rows = (quests.Count + 3) / 4;
        _questRows.TryGetValue(zone, out var row);
        row = Mathf.Clamp(row, 0, rows - 1);
        int first = row * 4;
        int count = Mathf.Min(quests.Count, first + 4) - first;
        float left = anchor.x - (float)(count - 1) * 76f / 2f;
        float y = anchor.y - 34f;
        var area = new Rect(left - 38f, y - 38f, (float)(count - 1) * 76f + 76f, 76f);
        bool over = area.Contains(mouse);
        if (rows > 1 && over && Event.current.type == EventType.ScrollWheel)
        {
            row = Mathf.Clamp(row + (Event.current.delta.y > 0f ? 1 : (-1)), 0, rows - 1);
            Event.current.Use();
        }
        for (int i = 0; i < count; i++)
        {
            var quest = quests[first + i];
            var centre = new Vector2(left + (float)i * 76f, y);
            var button = new Rect(centre.x - 36f, centre.y - 36f, 72f, 72f);
            DrawQuestSeal(centre, quest, button.Contains(mouse));
            if (Gui.Hotspot(button))
            {
                SelectQuest(quest);
                Valley.Lean(location);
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
            if ((object)blood != null) GUI.DrawTexture(Around(at, 192f), blood);
        }
        float grow = hover ? 1.08f : 1f;
        var ring = Qs($"quest_select_length_{(quest.IsPlot ? "plot" : "generated")}_{Mathf.Clamp(quest.Length, 0, 4)}.png")
            ?? Qs($"quest_select_length_generated_{Mathf.Clamp(quest.Length, 0, 5)}.png");
        if (ring != null) GUI.DrawTexture(Around(at, 96f * grow), ring);
        int tier = quest.Difficulty >= 6 ? 6 : (quest.Difficulty >= 5 ? 5 : (quest.Difficulty < 3 ? 1 : 3));
        var sign = Qs($"quest_select_{quest.Type}_{tier}.png") ?? Qs($"quest_select_explore_{tier}.png");
        if ((object)sign != null) GUI.DrawTexture(Around(at, 48f * grow), sign);
        ExpeditionSkin.Tip(Around(at, 72f), QuestName(quest) + "\n" + quest.DifficultyName + " · " + Cap(quest.Size)
            + (quest.IsPlot ? " · Plot quest" : ""));
        static Rect Around(Vector2 c, float size) => new Rect(c.x - size / 2f, c.y - size / 2f, size, size);
    }

    private static Texture2D Shade
    {
        get
        {
            if (!_shade)
            {
                return _shade = Alpha("Quest map shade", 96, 54, (x, y) => 
                {
                    float num = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.36f, x));
                    float num2 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.79f, 0.94f, x));
                    float num3 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 0.98f, y));
                    float num4 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.16f, y));
                    return 1f - (1f - 0.62f * num) * (1f - 0.58f * num2) * (1f - 0.54f * num3) * (1f - 0.34f * num4);
                });
            }
            return _shade;
        }
    }

    private static Texture2D Spot
    {
        get
        {
            if (!_spot)
            {
                return _spot = Alpha("Quest map spot", 128, 72, (x, y) => 
                {
                    float num = (x - 0.5f) / 0.215f;
                    float num2 = (y - 0.5f) / 0.27f;
                    return 0.46f * Mathf.SmoothStep(0f, 1f,
                        Mathf.InverseLerp(0.55f, 1.55f, Mathf.Sqrt(num * num + num2 * num2)));
                });
            }
            return _spot;
        }
    }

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
