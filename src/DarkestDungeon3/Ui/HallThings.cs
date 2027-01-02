using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// What stands in the hall or the room: curios, obstacles and traps. A place of the 3D scenery shows its own, and here they are only
/// pointed at; where there is none they are drawn. Either way a click on them, or something dropped on them, is kept here until the
/// scrolls ask for it (<see cref="RoadScrolls"/>).
/// </summary>
internal static class HallThings
{
    private static Session S => Session.Current;

    /// <summary>Debug (F6): show this curio in front of the party instead of what's really there.</summary>
    public static string PreviewCurio;

    // The party's curio was clicked / had an inventory item dropped on it this frame (DD1's ways to interact).
    public static bool CurioClicked, TrapClicked;
    public static string CurioDrop;

    /// <summary>Where the curio within reach is on the screen, as it was last drawn.</summary>
    public static Rect Reach { get; private set; }
    public static int ReachFrame { get; private set; } = -10;

    private const float PropX = SceneStands.CurioAt;

    private static bool _clicks;

    /// <summary>DD1's key was pressed before a curio, or before a trap that was spotted.</summary>
    public static void Touch(bool trap) => (CurioClicked, TrapClicked) = (!trap, trap);

    /// <summary>The props along the hallway, scrolling with it; in a room, the room's curio.</summary>
    /// <param name="clicks">No page lies over the scene. A page is drawn after these, and its buttons may lie right on a thing that
    /// would take their clicks.</param>
    public static void Draw(Crawl crawl, ExpeditionState exp, float slide, ExpeditionViewPack.FloorFrame? floor = null,
        ExpeditionViewStage partyView = null, bool clicks = false)
    {
        _clicks = clicks;
        if (PreviewCurio != null) { DrawThing("curios", PreviewCurio, false, PropX, hoverable: true, 0); return; }
        // A place of the 3D scenery shows its own objects; here they are only pointed at.
        var place = floor != null ? ExpeditionViewStage.Instance : null;
        if (exp.InRoom)
        {
            var room = crawl.CurrentRoom;
            bool memory = FadedMemory.Here(exp);
            if (room?.CurioId != null && place?.Shows(-1) == true) PointAt(place, "curios", -1, !memory && !room.CurioTaken);
            else if (room?.CurioId != null)
            {
                var roomPlacement = floor?.Project(PropX);
                DrawThing("curios", room.CurioId, room.CurioTaken,
                    roomPlacement?.X ?? (PropX + slide + (memory ? 260 : 0)),
                    hoverable: !memory, floorOffset: roomPlacement?.FloorOffset ?? 0, partyView: partyView);
            }
            if (memory) DrawThing("curios", FadedMemory.CurioId, false, PropX + slide, hoverable: true, 0);
            return;
        }
        var c = crawl.CurrentCorridor;
        int dir = exp.HeadingRoomId == c.RoomB ? 1 : -1;
        var panorama = floor == null ? FlatScenery.HallPlate(exp, c) : null;
        for (int i = 0; i < c.Tiles.Count; i++)
        {
            int k = (i - exp.TileIndex) * dir;
            var tile = c.Tiles[i];
            if (!tile.InPlainSight()) continue;
            string kind = tile.Content switch
            {
                HallContent.Curio => "curios",
                HallContent.Obstacle => "obstacles",
                _ => "traps",
            };
            if (place?.Shows(i) == true)
            {
                if (k == 0) PointAt(place, kind, i, !tile.Resolved);
                continue;
            }
            var placement = floor?.Project(PropX, i);
            float x = placement?.X ??
                (PropX + CorridorSceneMotion.PropOffset(panorama?.width ?? 0, panorama?.height ?? 0, c.Tiles.Count, k, slide));
            DrawThing(kind, tile.ContentId, kind == "curios" && tile.Resolved, x,
                hoverable: k == 0, floorOffset: placement?.FloorOffset ?? 0, partyView: partyView, tile: i);
        }
    }

    /// <summary>
    /// Exact native paintings where the private pack is ready; other identities retain their original art.
    /// </summary>
    private static void DrawThing(string kind, string id, bool used, float x, bool hoverable, float floorOffset,
        ExpeditionViewStage partyView = null, int tile = -1)
    {
        if (x < -400 || x > 2320) return;
        if (id == FadedMemory.CurioId)
        {
            var texture = Art.Png(System.IO.Path.Combine(Session.SaveDir, "cache", "memory", "faded_memory.png"));
            var area = new Rect(x - 110, CrawlUi.Feet - 315, 220, 330);
            if (texture != null) GUI.DrawTexture(area, texture, ScaleMode.ScaleToFit);
            else { Gui.Fill(area, new Color(0.07f, 0.06f, 0.08f, 0.9f)); Gui.Text(area, "Faded Memory", 26, Gui.Dd1Name, TextAnchor.MiddleCenter); }
            if (hoverable) WithinReach(area);
            if (hoverable && area.Contains(Event.current.mousePosition))
            {
                Gui.Tip("Faded Memory\nA remnant of another age. Its horrors have not forgotten you.");
                if (_clicks && Gui.Hotspot(area)) CurioClicked = true;
            }
            return;
        }
        float floor = CrawlUi.Feet + floorOffset;
        var feet = new Vector2(x, floor + 10);
        if (kind == "curios" && partyView != null &&
            partyView.CurioAt(tile, id, used, hoverable, Event.current.mousePosition, out var worldHit, out var worldArea))
        {
            if (hoverable && !used) WithinReach(worldArea);
            if (worldHit) Offer(worldArea);
            return;
        }
        if (kind == "curios" && NativeCurioArt.TryGet(id, used, out var nativeTexture, out var painting))
        {
            var placement = painting.At(feet.x, feet.y);
            var area = new Rect(placement.Left, placement.Top, placement.Width, placement.Height);
            bool hover = hoverable && !used && placement.Hit(Event.current.mousePosition.x, Event.current.mousePosition.y);
            if (hoverable && !used) WithinReach(area);
            if (hover) Offer(area);
            var colour = GUI.color;
            if (hover) GUI.color = colour * new Color(1.15f, 1.11f, 1.03f, 1f);
            GUI.DrawTexture(area, nativeTexture, ScaleMode.StretchToFill);
            GUI.color = colour;
            return;
        }
        string folder = kind switch
        {
            "curios" => "props/shared/curios/" + S.Content.Curios.SpriteOf(id),
            "obstacles" => S.Content.Obstacles?.Get(id)?.Folder,
            _ => S.Content.Traps?.FolderOf(id),
        };
        if (folder != null) folder = S.Dd1.PathOf(folder.Split('/'));
        SpineArt.Picture pic;
        bool highlight = false;
        if (kind == "curios")
        {
            var closed = SpineArt.Curio(folder, false);
            bool hover = hoverable && !used && closed != null && closed.Hit(feet, 1f, Event.current.mousePosition);
            if (hoverable && !used && closed != null)
            {
                var area = closed.RectAt(feet);
                WithinReach(area);
                if (hover) Offer(area);
            }
            pic = used ? SpineArt.Curio(folder, true) : closed;
            highlight = hover;
        }
        else
        {
            pic = SpineArt.Get(folder, "idle", sl => sl.Name != "active" && !sl.Name.StartsWith("dust") && sl.Name != "splash" && sl.Name != "foam");
            // A spotted trap in the party's square: click it to disarm (DD1).
            if (kind == "traps" && hoverable && pic != null)
            {
                var area = pic.RectAt(feet);
                bool hover = pic.Hit(feet, 1f, Event.current.mousePosition);
                if (hover) Gui.Text(new Rect(area.center.x - 120, area.y - 30, 240, 26), "Click to disarm", 18, Color.white, TextAnchor.MiddleCenter);
                if (hover && _clicks && Gui.Hotspot(area)) TrapClicked = true;
            }
        }

        var shadow = Art.Overlay("charactershadow_med.png");
        if (pic != null)
        {
            var r = pic.RectAt(feet);
            if (shadow != null) GUI.DrawTexture(new Rect(feet.x - r.width * 0.45f, feet.y - 30, r.width * 0.9f, 50), shadow);
            var colour = GUI.color;
            if (highlight) GUI.color = colour * new Color(1.15f, 1.11f, 1.03f, 1f);
            pic.Draw(feet);
            GUI.color = colour;
            return;
        }
        if (used || kind == "curios" || SpineArt.IsComing(folder, "idle")) return; // A pending painting is never a blue minimap icon in the world.
        string icon = kind switch { "curios" => "marker_curio", "obstacles" => "marker_obstacle", _ => "marker_trap" };
        var tex = Art.MapIcon(icon);
        if (tex == null) return;
        var ir = new Rect(x - 75, floor - 150, 150, 150);
        Gui.Fill(new Rect(ir.x - 10, ir.yMax + 2, ir.width + 20, 14), new Color(0, 0, 0, 0.4f));
        GUI.DrawTexture(ir, tex, ScaleMode.ScaleToFit);
    }

    /// <summary>The object on the party's square, which the place draws: click a curio or drop something on it, click a
    /// spotted trap to disarm it (DD1).</summary>
    private static void PointAt(ExpeditionViewStage place, string kind, int spot, bool open)
    {
        if (!open || kind == "obstacles") return;
        bool pointed = place.PropAt(spot, Event.current.mousePosition, out var area);
        if (kind == "curios" && area.width > 0f) WithinReach(area);
        if (!pointed) return;
        if (kind == "curios") Offer(area);
        else
        {
            Gui.Text(new Rect(area.center.x - 120, area.y - 30, 240, 26), "Click to disarm", 18, Color.white, TextAnchor.MiddleCenter);
            if (_clicks && Gui.Hotspot(area)) TrapClicked = true;
        }
    }

    /// <summary>The curio before the party, under the mouse. Something may still be dropped on it while its own page is open.</summary>
    private static void Offer(Rect area)
    {
        if (_clicks && Gui.Hotspot(area)) CurioClicked = true;
        if ((_clicks || RoadScrolls.Reading) && Drag.Drop<PackStack>(area, out var dropped)) CurioDrop = dropped.Key;
    }

    private static void WithinReach(Rect area) => (Reach, ReachFrame) = (area, Time.frameCount);
}
