using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>DD1 minimap drawing and pointer handling, shared by the raid screen and headless input tests.</summary>
internal sealed class CrawlMapUi
{
    // DD1's squares are 24 wide and touch; those before the doors lie half under the rooms, which are 64 wide.
    private static float Unit(DungeonMap map) => map.Doors ? 24f : 40f;
    private static Vector2 Pos(DungeonMap map, int x, int y) => new(x * Unit(map), y * Unit(map));

    private Vector2 _mapPan, _mapPress;
    private bool _mapDragging, _mapPressed;
    private string _mapSpot;
    private DungeonMap _map;
    private float _zoom = 1f;
    private readonly MapReveal _reveal = new();
    private float _bannerSince = float.NegativeInfinity;

    /// <summary>Once a picture, on screen or not. True at the moment the party has scouted something.</summary>
    public bool Watch(ExpeditionState exp)
    {
        if (Event.current.type != EventType.Repaint) return false;
        float now = Time.unscaledTime;
        object party = exp.InRoom ? exp.Map.Room(exp.RoomId) : exp.Map.Corridor(exp.CorridorId).Tiles[exp.TileIndex];
        bool scouted = _reveal.Watch(exp.Map, party, now);
        if (scouted) _bannerSince = now;
        var lit = _reveal.LitUp(now);
        if (lit.HasFlag(MapReveal.Found.Square)) Dd1Audio.Play("/general/map/scout_hallway");
        if (lit.HasFlag(MapReveal.Found.Room)) Dd1Audio.Play("/general/map/scout_room");
        if (lit.HasFlag(MapReveal.Found.Secret)) Dd1Audio.Play("/general/map/scout_secret");
        return scouted;
    }

    /// <summary>A place swells and shines for a moment as the scouts' word of it comes in.</summary>
    private static void Icon(Rect r, Texture2D icon, float glow)
    {
        if (glow > 0f)
        {
            float more = r.width * .45f * glow;
            r = new Rect(r.x - more / 2f, r.y - more / 2f, r.width + more, r.height + more);
        }
        GUI.DrawTexture(r, icon);
        if (glow <= 0f) return;
        var old = GUI.color;
        GUI.color = new Color(1f, .86f, .55f, .75f * glow * old.a);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    /// <summary>DD1's "Scouting" banner over the map while it lights up.</summary>
    private void DrawBanner(Rect area)
    {
        float since = Time.unscaledTime - _bannerSince;
        const float seconds = MapReveal.Wait + MapReveal.Longest;
        if (since > seconds || Event.current.type != EventType.Repaint) return;
        var old = GUI.color;
        GUI.color = new Color(old.r, old.g, old.b, old.a * Mathf.Clamp01(since * 5f) * Mathf.Clamp01((seconds - since) * 2f));
        var r = new Rect(area.center.x - 183f, area.y + 10f, 366f, 63f);
        if (Art.MapIcon("scoutingbanner") is { } banner) GUI.DrawTexture(r, banner);
        Gui.Text(r, Dd1Text.Get("miscellaneous", "str_scouting") ?? "Scouting", 30, Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
        GUI.color = old;
    }

    public void Draw(ExpeditionState exp, Action<int, int> walkToTile, Action<int> selectRoom)
    {
        var map = exp.Map;
        var area = new Rect(976, 739, 649, 321);   // DD1 map clip region inside panel_map
        if (_map != map)
        {
            _map = map;
            _mapSpot = null;
            _zoom = 1f;
            _mapPressed = _mapDragging = false;
        }
        Vector2 here;
        if (exp.InRoom) here = Pos(map, map.Room(exp.RoomId).X, map.Room(exp.RoomId).Y);
        else
        {
            var t = map.Corridor(exp.CorridorId).Tiles[exp.TileIndex];
            here = HallPos(map, map.Corridor(exp.CorridorId), t.Index);
        }
        // DD1: drag the map to look around; it comes back to the party when the party moves.
        string spot = exp.InRoom ? "r" + exp.RoomId : $"c{exp.CorridorId}:{exp.TileIndex}";
        if (spot != _mapSpot) { _mapSpot = spot; _mapPan = Vector2.zero; }
        var e = Event.current;
        var center = new Vector2(area.width / 2f, area.height / 2f);
        if (GUI.enabled && e.type == EventType.ScrollWheel && area.Contains(e.mousePosition))
        {
            float zoom = Mathf.Clamp(_zoom * (float)Math.Pow(1.12, -e.delta.y), 0.5f, 2f);
            // Keep the map position under the pointer fixed while scaling the map and its icons.
            var anchor = e.mousePosition - area.position - center;
            _mapPan = anchor + (_mapPan - anchor) * (zoom / _zoom);
            _zoom = zoom;
            // A wheel adjustment during a press must not become a room click on release.
            if (_mapPressed) { _mapDragging = true; GUIUtility.hotControl = 0; }
            e.Use();
        }
        if (GUI.enabled && e.type == EventType.MouseDown && e.button == 0 && area.Contains(e.mousePosition)) { _mapPress = e.mousePosition; _mapDragging = false; _mapPressed = true; }
        else if (e.type == EventType.MouseDrag && _mapPressed)
        {
            if (!_mapDragging && (e.mousePosition - _mapPress).magnitude > 5) _mapDragging = true;
            if (_mapDragging) { _mapPan += e.delta; e.Use(); }
        }
        else if (e.rawType == EventType.MouseUp && _mapPressed)
        {
            _mapPressed = false;
            if (_mapDragging) { _mapDragging = false; GUIUtility.hotControl = 0; e.Use(); }   // a drag is not a click
        }
        var offset = center - here * _zoom + _mapPan;
        bool hoveringMap = GUI.enabled && !_mapDragging && area.Contains(e.mousePosition);

        GUI.BeginGroup(area);
        var visitedNear = new HashSet<int>(map.Rooms.Where(r => r.Visited).SelectMany(r => map.Neighbours(r.Id)));

        float now = Time.unscaledTime;
        bool Seen(HallTile t) => t.Visited || t.Scouted && !_reveal.Dark(t, now);
        bool Known(Room r) => r.Visited || r.Scouted && !_reveal.Dark(r, now);
        foreach (var c in map.Corridors)
        {
            bool known = map.Room(c.RoomA).Visited || map.Room(c.RoomB).Visited || c.Tiles.Any(Seen);
            if (!known) continue;
            foreach (var t in c.Tiles)
            {
                var p = HallPos(map, c, t.Index) * _zoom + offset;
                var r = new Rect(p.x - 12 * _zoom, p.y - 12 * _zoom, 24 * _zoom, 24 * _zoom);
                string baseIcon = t.Visited ? "hall_clear" : Seen(t) ? "hall_dim" : "hall_dark";
                float glow = _reveal.Glow(t, now);
                Icon(r, Art.MapIcon(baseIcon) ?? Texture2D.whiteTexture, glow);
                string marker = Seen(t) && t.Told && !t.Resolved ? t.Content switch
                {
                    HallContent.Battle => "marker_battle",
                    HallContent.Curio => "marker_curio",
                    HallContent.Trap => "marker_trap",
                    HallContent.Obstacle => "marker_obstacle",
                    _ => null,
                } : null;
                if (marker != null && Art.MapIcon(marker) is { } m) Icon(r, m, glow);
                bool secretKnown = t.SecretRoomId >= 0 && Known(map.Room(t.SecretRoomId));
                if (secretKnown && Art.MapIcon("marker_secret") is { } star) GUI.DrawTexture(r, star);
                if (hoveringMap && r.Contains(e.mousePosition))
                {
                    string tip = marker switch
                    {
                        "marker_battle" => Label("ac_battle", "Battle"),
                        "marker_curio" => t.IsQuestGoal ? Label("quest_location", "Quest Location") : Label("ac_curio", "Curio"),
                        "marker_trap" => Label("ac_trap", "Trap"),
                        "marker_obstacle" => Label("ac_obstacle", "Obstacle"),
                        _ => null,
                    };
                    if (secretKnown) tip = Append(tip, Label("ac_hidden_door", "Secret Door"));
                    Gui.Tip(tip);
                }
                if (Gui.Hotspot(r)) walkToTile(c.Id, t.Index);
            }
        }

        foreach (var room in map.Rooms)
        {
            bool seen = Known(room), known = seen || visitedNear.Contains(room.Id);
            if (!known) continue;
            var p = Pos(map, room.X, room.Y) * _zoom + offset;
            var r = new Rect(p.x - 32 * _zoom, p.y - 32 * _zoom, 64 * _zoom, 64 * _zoom);
            string icon = seen ? RoomIcon(map, room) : "room_unknown";
            Icon(r, Art.MapIcon(icon) ?? Texture2D.whiteTexture, _reveal.Glow(room, now));
            if (room.IsSecret && Art.MapIcon("marker_secret") is { } secretMark)
                GUI.DrawTexture(new Rect(p.x - 14 * _zoom, p.y - 14 * _zoom, 28 * _zoom, 28 * _zoom), secretMark);
            if (room.Visited && room.Id != map.EntranceRoomId && Art.MapIcon("marker_room_visited") is { } v) GUI.DrawTexture(r, v);
            if (hoveringMap && r.Contains(e.mousePosition))
            {
                string tip = icon switch
                {
                    "room_boss" => Label("boss", "Boss"),
                    "room_battle" when room.CurioId != null && !room.CurioTaken && room.Content == RoomContent.GuardedTreasure
                        => Label("ac_guarded_treasure", "Room Battle with Treasure"),
                    "room_battle" when room.CurioId != null && !room.CurioTaken && room.Content == RoomContent.GuardedCurio
                        => Label("ac_guarded_curio", "Room Battle with Curio"),
                    "room_battle" => Label("ac_battle", "Battle"),
                    "room_treasure" => Label("treasure", "Treasure"),
                    "room_curio" => room.IsQuestGoal ? Label("quest_location", "Quest Location") : Label("ac_curio", "Curio"),
                    _ => null,
                };
                if (seen && room.IsQuestGoal && room.CurioId != null && !room.CurioTaken && icon != "room_curio")
                    tip = Append(tip, Label("quest_location", "Quest Location"));
                Gui.Tip(tip);
            }
            if (Gui.Hotspot(r)) selectRoom(room.Id);
        }

        var ind = Art.MapIcon("indicator");
        var hp = here * _zoom + offset;
        if (ind != null) GUI.DrawTexture(new Rect(hp.x - 25 * _zoom, hp.y - (exp.InRoom ? 70 : 52) * _zoom, 51 * _zoom, 48 * _zoom), ind);
        GUI.EndGroup();
        DrawBanner(area);
    }

    internal static string RoomIcon(DungeonMap map, Room room)
    {
        if (!room.Visited && !room.Scouted) return "room_unknown";
        if (room.Id == map.EntranceRoomId) return "room_entrance";
        if (room.Content == RoomContent.Boss && !room.Cleared) return "room_boss";
        if (room.HasBattle && !room.Cleared) return "room_battle";
        if (room.CurioId == null || room.CurioTaken) return "room_empty";
        return room.Content is RoomContent.Treasure or RoomContent.GuardedTreasure ? "room_treasure" : "room_curio";
    }

    private static string Label(string name, string fallback) => Dd1Text.Get("miscellaneous", "str_map_" + name + "_tooltip") ?? fallback;
    private static string Append(string text, string extra) => string.IsNullOrEmpty(text) ? extra : text + "\n" + extra;

    /// <summary>A hall's squares lie where they are, with a plot map's turns. The short halls of older dungeons fit between the room icons.</summary>
    private static Vector2 HallPos(DungeonMap map, Corridor c, int index)
    {
        if (map.Doors || map.Size == "plot")
        {
            var tile = c.Tiles[index];
            return Pos(map, tile.X, tile.Y);
        }
        var a = Pos(map, map.Room(c.RoomA).X, map.Room(c.RoomA).Y);
        var b = Pos(map, map.Room(c.RoomB).X, map.Room(c.RoomB).Y);
        var dir = (b - a).normalized;
        var start = a + dir * 32f;
        var end = b - dir * 32f;
        float step = (end - start).magnitude / c.Tiles.Count;
        return start + dir * (step * (index + 0.5f));
    }
}
