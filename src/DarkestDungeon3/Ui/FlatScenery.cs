using System.Linq;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// The dungeon as flat pictures, for where no place of the 3D scenery stands: a region's panorama where there is one, DD1's own rooms
/// and hallway strips everywhere else.
/// </summary>
internal static class FlatScenery
{
    public static void Draw(Crawl crawl, ExpeditionState exp, string zone, float slide, RegionalScenery regional)
    {
        float nativeAlpha = regional == null ? 0 : RegionSceneryArt.Alpha(regional.Region);
        var panoramaChoice = regional == null ? null : exp.InRoom
            ? RegionSceneryArt.RoomChoice(regional, exp.Seed, crawl.CurrentRoom)
            : RegionSceneryArt.CorridorChoice(regional, exp.Seed, crawl.CurrentCorridor.Id);
        bool completeScene = RegionSceneryArt.RoomAlpha(panoramaChoice?.FileName) >= .999f
            && (!exp.InRoom || RegionSceneryArt.PrivateRoom(panoramaChoice?.FileName));
        // A battle cover fades the complete scene. Drawing tiled roads below a
        // translucent complete painting reveals a second, differently moving floor.
        if (!completeScene)
        {
            if (nativeAlpha < 1) DrawDd1(crawl, exp, zone, slide);
            if (nativeAlpha > 0) DrawRegion(crawl, exp, regional, slide, nativeAlpha);
        }
        if (regional != null && exp.InRoom) DrawRoom(regional, exp.Seed, crawl.CurrentRoom, nativeAlpha);
        if (regional != null && !exp.InRoom)
        {
            var corridor = crawl.CurrentCorridor;
            bool reverse = exp.HeadingRoomId != corridor.RoomB;
            var choice = RegionSceneryArt.CorridorChoice(regional, exp.Seed, corridor.Id);
            float panoramaAlpha = RegionSceneryArt.RoomAlpha(choice?.FileName);
            CorridorPanoramaUi.Draw(RegionSceneryArt.RoomTextureFor(choice?.FileName),
                CorridorPanoramaLayout.ViewProgress(exp.TileIndex, corridor.Tiles.Count, reverse, slide), panoramaAlpha,tileCount:corridor.Tiles.Count);
        }
    }

    /// <summary>The whole picture behind a hallway, once it covers everything; null where the hallway is put together from layers.</summary>
    public static Texture2D HallPlate(ExpeditionState expedition, Corridor corridor)
    {
        var plan = RegionalScenery.For(PaintedPacks.Scenery(expedition.Quest));
        var choice = plan != null ? RegionSceneryArt.CorridorChoice(plan, expedition.Seed, corridor.Id) : null;
        return RegionSceneryArt.RoomAlpha(choice?.FileName) >= .999f ? RegionSceneryArt.RoomTextureFor(choice?.FileName) : null;
    }

    private static void DrawDd1(Crawl crawl, ExpeditionState exp, string zone, float slide)
    {
        if (exp.InRoom)
        {
            var tex = exp.RoomId == exp.Map.EntranceRoomId ? Art.EntranceWall(zone) : Art.RoomWall(zone, exp.RoomId);
            if (tex != null) GUI.DrawTexture(new Rect(slide, 0, 1920, 720), tex);
        }
        else
        {
            // DD1's hallway is one strip: [end wall][door][squares...][door][end wall], with its far and middle
            // layers scrolling slower behind the walls' gaps. Screen-right is the way the party is heading.
            var c = crawl.CurrentCorridor;
            int n = c.Tiles.Count;
            bool towardB = exp.HeadingRoomId == c.RoomB;
            int here = towardB ? exp.TileIndex : n - 1 - exp.TileIndex;   // the party's square, counted along the heading
            float walked = (here * 720f - slide) + (towardB ? 0 : 7 * 720f);
            Parallax(Art.CorridorBackground(zone), walked * 0.25f);
            Parallax(Art.CorridorMid(zone), walked * 0.55f);
            var top = Art.ForegroundTop(zone);
            var bottom = Art.ForegroundBottom(zone);
            for (int k = -3; k <= 3; k++)
            {
                int h = here + k;
                float x = 600 + k * 720 + slide;
                if (x > 1920 || x + 720 < 0) continue;
                Texture2D tex = null;
                bool mirror = false;
                if (h >= 0 && h < n) tex = Art.CorridorWall(zone, c.Id * 3 + (towardB ? h : n - 1 - h));
                else if (h == -1 || h == n) { tex = Art.CorridorDoor(zone); mirror = h == -1; }   // DD1's door art has its doorway on the right
                else if (h == -2 || h == n + 1) { tex = Art.EndHall(zone); mirror = h == -2; }
                if (tex != null) GUI.DrawTextureWithTexCoords(new Rect(x, 0, 720, 720), tex, mirror ? new Rect(1, 0, -1, 1) : new Rect(0, 0, 1, 1));
                if (h < -2 || h > n + 1) continue;
                if (top != null) GUI.DrawTexture(new Rect(x, 0, 720, top.height), top);
                if (bottom != null) GUI.DrawTexture(new Rect(x, 720 - bottom.height, 720, bottom.height), bottom);
            }
        }
    }

    private static void DrawRegion(Crawl crawl, ExpeditionState exp, RegionalScenery plan, float slide, float alpha)
    {
        var old = GUI.color;
        GUI.color = new Color(old.r, old.g, old.b, old.a * alpha);
        uint ambient = plan.Ambient;
        Gui.Fill(new Rect(0, 0, Gui.W, 720), new Color(((ambient >> 16) & 255) / 255f,
            ((ambient >> 8) & 255) / 255f, (ambient & 255) / 255f));
        bool reverse = !exp.InRoom && exp.HeadingRoomId != crawl.CurrentCorridor.RoomB;
        float camera = exp.InRoom ? exp.RoomId * 13 * 720f - slide
            : CorridorSceneryLayout.Camera(crawl.CurrentCorridor.Id, exp.TileIndex, reverse, slide);
        float opening = exp.InRoom ? 1 : CorridorSceneryLayout.Opening(exp.TileIndex, crawl.CurrentCorridor.Tiles.Count, reverse, slide);
        try
        {
            var sceneColor = GUI.color;
            foreach (var layer in plan.Layers.Where(layer => !layer.Ground))
            {
                GUI.color = new Color(sceneColor.r, sceneColor.g, sceneColor.b,
                    sceneColor.a * (layer.Parallax >= 0.35f ? 1 - 0.45f * opening : 1));
                DrawLayer(layer, camera, reverse);
            }
            GUI.color = sceneColor;
            // Open outdoor locations share the same walkway; no wall or doorway interrupts the landscape.
            foreach (var layer in plan.Layers.Where(layer => layer.Ground)) DrawLayer(layer, camera, reverse);
        }
        finally { GUI.color = old; }
    }

    private static void DrawRoom(RegionalScenery plan, int seed, Room room, float nativeAlpha)
    {
        var choice = RegionSceneryArt.RoomChoice(plan, seed, room);
        var texture = RegionSceneryArt.RoomTextureFor(choice?.FileName);
        bool fullFloor = RegionSceneryArt.PrivateRoom(choice?.FileName);
        RoomPanoramaUi.Draw(texture, choice?.Mirror ?? false,
            RegionSceneryArt.RoomAlpha(choice?.FileName) * (fullFloor ? 1 : nativeAlpha),
            fullFloor, plan.Layers.First(layer => layer.Ground).Top);
    }

    private static void DrawLayer(SceneryLayer layer, float camera, bool reverse)
    {
        var tex = RegionSceneryArt.Texture(layer.AssetKey);
        if (tex == null) return;
        var old = GUI.color;
        GUI.color = new Color(old.r * ((layer.Tint >> 16) & 255) / 255f,
            old.g * ((layer.Tint >> 8) & 255) / 255f, old.b * (layer.Tint & 255) / 255f, old.a);
        try
        {
            foreach (var tile in CorridorSceneryLayout.Tiles(camera * layer.Parallax, layer.Width, reverse))
            {
                var rect = new Rect(tile.X, layer.Top, layer.Width, layer.Height);
                if (!layer.Ground)
                    GUI.DrawTextureWithTexCoords(rect, tex, tile.Mirror ? new Rect(1, 0, -1, 1) : new Rect(0, 0, 1, 1));
                else
                    CorridorGroundUi.Draw(rect, tex, tile.Mirror);
            }
        }
        finally { GUI.color = old; }
    }

    /// <summary>A 720-wide layer repeated across the screen, scrolled by <paramref name="offset"/> pixels.</summary>
    private static void Parallax(Texture2D tex, float offset)
    {
        if (tex == null) return;
        float x0 = -(((offset % 720f) + 720f) % 720f);
        for (float x = x0; x < 1920; x += 720) GUI.DrawTexture(new Rect(x, 0, 720, 720), tex);
    }
}
