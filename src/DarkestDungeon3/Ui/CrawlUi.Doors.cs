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
            else { Object.Destroy(texture);texture=null; }
        }
        DoorImages[file]=texture;return texture;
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

    private static void DrawDoors(Crawl crawl,ExpeditionState exp,string zone,float slide,bool native,bool input,
        ExpeditionViewPack.FloorFrame? floor)
    {
        var c=crawl.CurrentCorridor;
        bool reverse=exp.HeadingRoomId!=c.RoomB;
        var plate=floor==null ? CorridorPlate(exp,c) : null;
        foreach(bool ahead in new[] {false,true})
        {
            int room=ahead ? exp.HeadingRoomId : c.Other(exp.HeadingRoomId);
            var placement=floor?.Door(ahead);
            float x=placement?.X ??
                CorridorDoorLayout.X(plate?.width ?? 0,plate?.height ?? 0,c.Tiles.Count,exp.TileIndex,reverse,ahead,slide);
            if(x < -240 || x > 2160) continue;
            float floorOffset=placement?.FloorOffset ?? 0;
            float labelY=210+floorOffset;
            bool enabled=input && crawl.CanEnterDoor(room) && !D.DoorTransitioning && !UiRoot.ModalOpen;
            var hit=new Rect(x-132,labelY,264,470);
            bool hover=enabled && hit.Contains(Event.current.mousePosition);
            var old=GUI.color;
            if(native && DoorImage(zone) is { } door)
            {
                if(hover) GUI.color=new Color(old.r*1.2f,old.g*1.12f,old.b*.96f,old.a);
                GUI.DrawTexture(new Rect(x-230,Feet+floorOffset-460*680/720f,460,460),door);
                GUI.color=old;
            }
            if (input && crawl.CanEnterDoor(room))
            {
                Gui.Fill(new Rect(x-108,labelY,216,34),new Color(0,0,0,old.a*.78f));
                Gui.Text(new Rect(x-130,labelY,260,34),ahead ? "Enter room" : "Return to room",22,
                    hover ? Gui.Gold : Gui.Dd1Name,TextAnchor.MiddleCenter,heading:true);
            }
            if (input && !D.DoorTransitioning && hit.Contains(Event.current.mousePosition))
                Gui.Tip(enabled ? "Click the passage to enter this room." : "Approach this passage to enter the room.");
            if(enabled && Gui.Hotspot(hit) && D.EnterDoor(room)) Dd1Audio.Play("/general/map/room_transition");
        }
    }
}
