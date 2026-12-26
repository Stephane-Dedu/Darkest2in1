using Assets.Code.Actor; // woven
using DarkestDungeon3.Core.Campaign; // woven
using DarkestDungeon3.Core.Dd1; // woven
using DarkestDungeon3.Core.Presentation; // woven
using System.Linq; // woven
using System; // woven
using System.Collections.Generic;
using System.IO;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using DarkestDungeon3.Dd2;
using UnityEngine;

namespace DarkestDungeon3.Ui;

internal sealed partial class CrawlUi
{
    private static readonly Dictionary<string,Texture2D> DoorImages=new();
    private const float NumberSeconds = 1.9f, NumberRow = 36f, TrayIcon = 28f;
    private static Texture2D DoorImage(string zone)
    {
        string file=Art.ZoneArtOf(zone)?.Door;
        if (file==null) return null;
        if (DoorImages.TryGetValue(file,out var cached)) return cached;
        Texture2D texture=null;
        if (File.Exists(file))
        {
            texture=new Texture2D(2,2,TextureFormat.RGBA32,false) {name="DD3 corridor passage",hideFlags=HideFlags.HideAndDontSave};
            if (texture.LoadImage(File.ReadAllBytes(file)))
            {
                var pixels=texture.GetPixels32();
                for(int y=0;y<texture.height;y++) for(int x=0;x<texture.width;x++)
                {
                    int i=y*texture.width+x;
                    pixels[i].a=(byte)(pixels[i].a*CorridorDoorLayout.Alpha(x/(float)(texture.width-1),y/(float)(texture.height-1)));
                }
                texture.SetPixels32(pixels);texture.Apply(false,true);
            }
            else { UnityEngine.Object.Destroy(texture);texture=null; }
        }
        DoorImages[file]=texture;return texture;
    }

    private static void DrawRoomGates(Crawl crawl, ExpeditionState exp, ExpeditionViewStage view, bool open)
    {
        var room = crawl.CurrentRoom;
        Vector2 mouse = open ? Event.current.mousePosition : new Vector2(-9999f, -9999f);
        if (open && view.GateOnScreen(exp, ahead: false, out var back))
        {
            var target = Behind(GatePassage.WayBack(exp));
            if (back.Contains(mouse)) Gui.PassageTip("Go back " + GatePassage.Compass(room, target), back.center.x);
            if (Gui.Hotspot(back))
            {
                D.SelectMapRoom(target.Id);
                return;
            }
        }
        if (!view.GateOnScreen(exp, ahead: true, out var on)) return;
        var ways = view.WaysOn(exp);
        bool sign = false;
        Rect board;
        float tilt;
        for (int i = 0; i < ways.Count && view.BoardOnScreen(exp, i, out board, out tilt); i++)
        {
            sign = true;
            var target2 = Behind(ways[i]);
            bool hover = board.Contains(mouse);
            var matrix = GUI.matrix;
            GUI.matrix = matrix * Matrix4x4.TRS(board.center, Quaternion.Euler(0f, 0f, tilt), Vector3.one)
                * Matrix4x4.Translate(-board.center);
            float size = Mathf.Min(30f, board.height - 8f);
            var icon = Art.MapIcon(CrawlMapUi.RoomIcon(exp.Map, target2));
            if ((object)icon != null)
                GUI.DrawTexture(new Rect(board.x + 14f, board.center.y - size / 2f, size, size), icon);
            string name = GatePassage.Compass(room, target2);
            if (name.Length > 0) name = char.ToUpperInvariant(name[0]) + name.Substring(1);
            ExpeditionSkin.OutlinedHeading(new Rect(board.x + 20f + size, board.y, board.width - size - 30f, board.height),
                name, name.Length > 6 ? 20 : 25, hover ? Gui.Gold : Gui.Dd1Name, TextAnchor.MiddleCenter);
            GUI.matrix = matrix;
            if (hover) Gui.PassageTip("Take this passage", board.center.x);
            if (open && Gui.Hotspot(board))
            {
                D.SelectMapRoom(target2.Id);
                return;
            }
        }
        if (open)
        {
            if (on.Contains(mouse))
                Gui.PassageTip(sign ? "Choose a way on the sign" : "Take this passage", on.center.x);
            if (Gui.Hotspot(on) && !sign && ways.Count > 0) D.SelectMapRoom(Behind(ways[0]).Id);
        }
        Room Behind(int corridor) => exp.Map.Room(exp.Map.Corridor(corridor).Other(room.Id));
    }

    private static void DrawRoomPassages(Crawl crawl, ExpeditionState exp)
    {
        var room = crawl.CurrentRoom;
        foreach (int id in room.CorridorIds)
        {
            int other = exp.Map.Corridor(id).Other(room.Id);
            float x = ExpeditionPassage.RoomAnchor(exp.Map, room, id);
            var area = new Rect(x - 130, 300, 260, 345);
            var mouse = Event.current.mousePosition;
            if (!area.Contains(mouse))
            {
                var stage = ExpeditionViewStage.Instance;
                if (stage == null || !stage.OverRaisedLamp(exp, id, mouse, out area)) continue;
            }
            string tip = "Take this passage";
            if (room.CorridorIds.Count > 1)
            {
                // Use the same axis orientation as the map and never reveal hidden room content.
                var target = exp.Map.Room(other);
                string ns = target.Y < room.Y ? "north" : target.Y > room.Y ? "south" : "";
                string ew = target.X < room.X ? "west" : target.X > room.X ? "east" : "";
                if (ns.Length + ew.Length > 0) tip += " " + ns + ew;
            }
            if (room.CorridorIds.Count > 1) Gui.PassageTip(tip, x);
            else Gui.Tip(tip);
            if (Gui.Hotspot(area)) { D.SelectMapRoom(other); return; }
        }
    }

    private static void DrawDoors(Crawl crawl, ExpeditionState exp, string zone, float slide, bool native, bool input,
        ExpeditionViewPack.FloorFrame? floor, ExpeditionViewStage gates)
    {
        var c = crawl.CurrentCorridor;
        bool reverse = exp.HeadingRoomId != c.RoomB;
        var plate = !floor.HasValue ? CorridorPlate(exp, c) : null;
        var array = new bool[] { false, true };
        foreach (var ahead in array)
        {
            int room = ahead ? exp.HeadingRoomId : c.Other(exp.HeadingRoomId);
            var placement = floor?.Door(ahead);
            float x = placement?.Item1 ?? CorridorDoorLayout.X(plate?.width ?? 0, plate?.height ?? 0, c.Tiles.Count,
                exp.TileIndex, reverse, ahead, slide);
            if (x < -240f || x > 2160f) continue;
            float floorOffset = placement?.Item2 ?? 0f;
            float labelY = 210f + floorOffset;
            bool enabled = input && crawl.CanEnterDoor(room) && !D.DoorTransitioning && !UiRoot.ModalOpen;
            var hit = new Rect(x - 132f, labelY, 264f, 470f);
            if (gates != null)
            {
                if (!gates.GateOnScreen(exp, ahead, out hit)) continue;
                x = Mathf.Clamp(hit.center.x, 136f, 1784f);
                labelY = hit.y + 96f;
            }
            bool hover = enabled && hit.Contains(Event.current.mousePosition);
            var old = GUI.color;
            if (native)
            {
                var door = DoorImage(zone);
                if ((object)door != null)
                {
                    if (hover) GUI.color = new Color(old.r * 1.2f, old.g * 1.12f, old.b * 0.96f, old.a);
                    GUI.DrawTexture(new Rect(x - 230f, 680f + floorOffset - 434.44446f, 460f, 460f), door);
                    GUI.color = old;
                }
            }
            if (input && crawl.CanEnterDoor(room))
            {
                Gui.Fill(new Rect(x - 108f, labelY, 216f, 34f), new Color(0f, 0f, 0f, old.a * 0.78f));
                Gui.Text(new Rect(x - 130f, labelY, 260f, 34f), ahead ? "Enter room" : "Return to room", 22f, hover
                    ? Gui.Gold : Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
            }
            if (input && !D.DoorTransitioning && hit.Contains(Event.current.mousePosition))
                Gui.Tip(enabled ? "Click the passage to enter this room." : "Approach this passage to enter the room.");
            if (enabled && Gui.Hotspot(hit) && D.EnterDoor(room)) Dd1Audio.Play("/general/map/room_transition");
        }
    }
}
