using System;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// The dungeon, laid out like DD1's raid screen (positions from DD1's scripts/layout/screen.raid.darkest):
/// scene and party on top, torch above, banner + hero panel bottom-left, map/inventory bottom-right.
/// </summary>
internal sealed partial class CrawlUi
{
    private const float Feet = 680;

    private bool _inventoryTab;
    private float _confirmRetreatUntil;   // a second click by then leaves the quest
    private string _sheetHeroId;   // the hero whose DD1 sheet is open (right-click)
    private int _fightPicture;

    /// <summary>A right-click on this rect (used up, so nothing else sees it).</summary>
    internal static bool RightClicked(Rect r)
    {
        var e = Event.current;
        if (e.type != EventType.MouseDown || e.button != 1 || !r.Contains(e.mousePosition)) return false;
        e.Use();
        return true;
    }
    private string _campSkillPending, _campSkillUser;   // a camp skill waiting for its target
    private float _campPanelAt = -1f;

    private static Session S => Session.Current;
    private static Driver D => Driver.Instance;

    public void Draw()
    {
        var crawl = D.Crawl;
        var exp = D.Expedition;
        if (crawl == null || exp == null) return;
        string zone = Core.Dungeon.ZoneBase.Of(exp.Quest.Dungeon);   // DD1 props and art fallback
        if (D.SelectedHeroId == null || !D.Party.Alive.Contains(D.SelectedHeroId)) D.SelectedHeroId = D.Party.Alive.FirstOrDefault();
        // While a hero sheet is open, the dungeon under it is only painted: clicks belong to the sheet.
        if (_sheetHeroId != null && Event.current.type != EventType.Repaint && S.Save.Estate.Hero(_sheetHeroId) is { } open)
        {
            UiRoot.ModalOpen = true;
            HeroSheet.Draw(open, id => _sheetHeroId = id, () => _sheetHeroId = null, readOnly: true, cycle: exp.Party);
            return;
        }

        if (Event.current.type == EventType.Repaint && _curioPanel != null && _curioPanel == CrawlInventoryInput.CurioPanelKey(crawl))
            ExpeditionViewStage.Instance?.Inspect();
        var view = PreviewCurio == null ? ExpeditionViewStage.Instance : null;
        var partyScene = view?.PartyTextureFor(exp);
        DrawScene(crawl, exp, zone, doorInput: _curioPanel == null && _sheetHeroId == null, partyScene: partyScene);
        if (exp.Camp == null)
        {
            _campPanelAt = -1f;
            _campSkillPending = null;
        }
        else if (view is null || !view.PaintsCamp(exp)) DrawFlatCampfire();
        WatchHeroes(exp);
        float partyAlpha = view != null ? (view.PartyVisibility(exp) * view.Marks(exp)) : 1f;
        if (partyAlpha > 0)
        {
            var original = GUI.color;
            GUI.color = new Color(original.r, original.g, original.b, original.a * partyAlpha);
            DrawHeroes(exp, partyInScene: partyScene != null);
            DrawNumbers(exp, partyScene != null);
            GUI.color = original;
        }
        if (view != null && view.Outgoing(exp, out float opacity) is { } outgoing && opacity > 0)
        {
            var tint = GUI.color;
            GUI.color = new Color(tint.r, tint.g, tint.b, tint.a * opacity);
            GUI.DrawTexture(new Rect(0, 0, Gui.W, 720), outgoing);
            GUI.color = tint;
        }
        float fade = Mathf.Max(D.FadeAlpha, view?.Shade ?? 0f);
        if (fade > 0.001f) Gui.Fill(new Rect(0, 0, Gui.W, 720), new Color(0, 0, 0, fade));
        DrawFrame(crawl, exp);
        UiRoot.ModalOpen = false;
        if (_sheetHeroId != null && S.Save.Estate.Hero(_sheetHeroId) is { } sheetHero)
        {
            UiRoot.ModalOpen = true;
            Gui.Fill(new Rect(0, 0, Gui.W, Gui.H), new Color(0, 0, 0, 0.55f));
            HeroSheet.Draw(sheetHero, id => _sheetHeroId = id, () => _sheetHeroId = null, readOnly: true, cycle: exp.Party);
            Gui.DrawAnnouncement();
            return;
        }
        if (DrawSpoils(crawl)) UiRoot.ModalOpen = true;
        else if (DrawCurioResult(exp)) UiRoot.ModalOpen = true;   // a scroll to read first
        else if (DrawHunger(crawl, exp)) UiRoot.ModalOpen = true;
        else if (exp.Camp != null) DrawCamp(crawl, exp);
        else { DrawPrompt(crawl, exp); DrawSecretControls(crawl, exp); }
        Gui.DrawAnnouncement(exp.Camp != null ? CampNoticeY : Gui.NoticeY);
    }

    /// <summary>What frames the scene: the torch and the quest above, the party's panel and the map below.</summary>
    /// <param name="top">How much of the upper row is left: a fight has DD2's own, so it goes while the heroes turn to
    /// the enemy and comes back with the road. The way out keeps its icon, which the fight has in the same place.</param>
    private void DrawFrame(Crawl crawl, ExpeditionState exp, float? top = null)
    {
        var old = GUI.color;
        GUI.color = new Color(old.r, old.g, old.b, old.a * (top ?? 1f));
        if (exp.Camp == null) DrawTorch(exp.Light);
        DrawQuestInfo(crawl, exp);
        GUI.color = old;
        DrawWayOut(crawl, exp, top);
        try { DrawHud(exp); }
        catch (NullReferenceException) { }   // DD2 tearing its actors down (leaving the dungeon)
        if (_map.Watch(exp)) _inventoryTab = false;   // the scouts are back: the map is what they talk about
        if (_inventoryTab || LootWaiting(crawl)) DrawInventory(crawl, exp); else DrawMap(exp);
    }

    /// <summary>The dungeon scene and the party only (painted while DD2 sets up a fight), at this opacity.</summary>
    /// <param name="layout">A fight in place: 0 the crawl's layout, 1 the fight's (the scene sits where the fight shows
    /// it, the stage heroes stand where DD2 put them).</param>
    public void DrawBackdrop(float alpha, float layout = 0f)
    {
        var crawl = D.Crawl;
        var exp = D.Expedition;
        if (crawl == null || exp == null) return;
        if (alpha >= 1f)
        {
            DrawCover(crawl, exp, layout);
            return;
        }
        // Fading, the page goes as one picture: its parts one by one would let the wall show through the heroes.
        var page = RenderTexture.GetTemporary(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
        try
        {
            Paint(page, () => DrawCover(crawl, exp, layout));
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, Gui.W, Gui.H), page, FightBackdropLayout.Canvas(page.width, page.height));
            GUI.color = old;
        }
        finally { RenderTexture.ReleaseTemporary(page); }
    }

    private void DrawCover(Crawl crawl, ExpeditionState exp, float layout)
    {
        // The stage has drawn no heroes this frame: the party in the scene's own picture stands in for them.
        if (layout <= 0f && !HeroStage.Fresh && ExpeditionViewStage.Instance?.PartyTextureFor(exp) is { } walk)
        {
            Gui.Fill(new Rect(0, 0, Gui.W, Gui.H), Color.black);
            DrawScene(crawl, exp, Core.Dungeon.ZoneBase.Of(exp.Quest.Dungeon), partyScene: walk);
            DrawHeroes(exp, partyInScene: true);
            DrawFrame(crawl, exp, 1f - Dd2Combat.TurnBlend);
            return;
        }
        if (Dd1Backdrop.Snapshot is { } snapshot)
        {
            // A fight in place: the fight shows this same scene, so one opaque copy crossfades without darkening.
            // Only what the scene leaves uncovered is filled, as the fight's backdrop does.
            float top = Dd1Backdrop.SceneShift * layout;
            if (top > 0f) Gui.Fill(new Rect(0, 0, Gui.W, top), Color.black);
            Gui.Fill(new Rect(0, top + 720, Gui.W, Gui.H - top - 720), Color.black);
            GUI.DrawTextureWithTexCoords(new Rect(0, top, Gui.W, 720), snapshot, FightBackdropLayout.SceneStrip(snapshot.width, snapshot.height));
            DungeonAtmosphereUi.DrawFrozen(yOffset: top);
        }
        else
        {
            Gui.Fill(new Rect(0, 0, Gui.W, Gui.H), Color.black);
            DrawScene(crawl, exp, Core.Dungeon.ZoneBase.Of(exp.Quest.Dungeon));
        }
        DrawHeroes(exp, marks: 1f - layout);
        if (ExpeditionViewStage.Instance?.Shade is { } shade && shade > 0f)
            Gui.Fill(new Rect(0, 0, Gui.W, 720 + Dd1Backdrop.SceneShift * layout), new Color(0, 0, 0, shade));
        DrawFrame(crawl, exp, 1f - Dd2Combat.TurnBlend);
    }

    public RenderTexture CaptureScene(RenderTexture again = null, Texture live = null)
    {
        var crawl = D.Crawl;
        var exp = D.Expedition;
        if (crawl == null || exp == null || Event.current.type != EventType.Repaint) return null;
        float fine = FightBackdropLayout.Fineness(Screen.width, ExpeditionViewStage.PictureDetail);
        var rt = again != null ? again : new RenderTexture(Mathf.RoundToInt(Screen.width * fine), Mathf.RoundToInt(Screen.height * fine), 0,
            RenderTextureFormat.ARGB32) { name = "DD3SceneSnapshot" };
        var mouse = Event.current.mousePosition;
        try
        {
            if (again == null) rt.Create();
            else Event.current.mousePosition = new Vector2(-9999f, -9999f);
            bool uses3D = false;
            Paint(rt, () => uses3D = DrawScene(crawl, exp, ZoneBase.Of(exp.Quest.Dungeon), atmosphere: false, doorInput: false, null,
                waitFor3D: false, live));
            if (again != null) return rt;
            if (uses3D) rt.name = "DD3Expedition3DSnapshot";
            DungeonAtmosphereUi.Freeze(uses3D);
            return rt;
        }
        catch (Exception ex)
        {
            if (again != null)
            {
                ExpeditionViewStage.Instance?.StopFight(ex.Message);
                return null;
            }
            Plugin.Log.LogWarning("[backdrop] scene snapshot failed: " + ex.Message);
            rt.Release();
            UnityEngine.Object.Destroy(rt);
            return null;
        }
        finally { if (again != null) Event.current.mousePosition = mouse; }
    }

    /// <summary>Draw a part of the page into a picture of the whole window, however fine that is.</summary>
    private static void Paint(RenderTexture picture, Action draw)
    {
        var previous = RenderTexture.active;
        var color = GUI.color;
        var canvas = GUI.matrix;
        bool pushed = false;
        try
        {
            RenderTexture.active = picture;
            GL.PushMatrix();
            pushed = true;
            GL.LoadPixelMatrix(0f, Screen.width, Screen.height, 0f);
            GUI.matrix = Matrix4x4.identity;
            GUI.matrix = canvas;
            GL.Clear(clearDepth: true, clearColor: true, Color.black);
            GUI.color = Color.white;
            draw();
        }
        finally
        {
            GUI.color = color;
            if (pushed) GL.PopMatrix();
            RenderTexture.active = previous;
            GUI.matrix = Matrix4x4.identity;
            GUI.matrix = canvas;
        }
    }

    public void KeepSceneMoving()
    {
        var view = ExpeditionViewStage.Instance;
        if (!Dd1Backdrop.ShowsPartyScene || view == null || view.FightPicture == 0) _fightPicture = 0;
        else if (view.FightPicture != _fightPicture)
        {
            var live = view.FightTexture;
            if (live is not null && (_fightPicture != 0 || view.CheckFightPicture()))
            {
                _fightPicture = view.FightPicture;
                CaptureScene(Dd1Backdrop.Snapshot, live);
            }
        }
    }

    private static bool DrawScene(Crawl crawl, ExpeditionState exp, string zone, bool atmosphere = true,
        bool doorInput = false, Texture partyScene = null, bool waitFor3D = true, Texture live = null)
    {
        Gui.Fill(new Rect(0f, 0f, 1920f, 720f), Color.black);
        float slide = D.SceneSlide;
        var regional = RegionalScenery.For(exp.Quest.Dungeon);
        var scenery = PreviewCurio == null ? ExpeditionViewStage.Instance : null;
        var stage = live != null ? live : scenery?.TextureFor(exp);
        if (stage == null && waitFor3D && scenery is not null && (scenery.SceneComing(D) || scenery.PlaceStands)) return false;
        ExpeditionViewPack.FloorFrame? floor = null;
        if (stage != null)
        {
            var frame = new Rect(0f, 0f, 1920f, 720f);
            float visibility = scenery.PartyVisibility(exp);
            if (partyScene == null || visibility < 1f) GUI.DrawTexture(frame, stage);
            if (partyScene != null && visibility > 0f)
            {
                var tint = GUI.color;
                GUI.color = new Color(tint.r, tint.g, tint.b, tint.a * visibility);
                GUI.DrawTexture(frame, partyScene);
                GUI.color = tint;
            }
            floor = scenery.FloorFrameFor(exp, exp.InRoom ? null : crawl.CurrentCorridor);
        }
        else DrawPaintedScene(crawl, exp, zone, slide, regional);
        if (atmosphere && regional != null) DungeonAtmosphereUi.DrawCurrent(stage != null);
        bool gates = scenery?.HasGates(exp) ?? false;
        bool camp = stage != null && (scenery?.ShowsCamp(exp) ?? false);
        if ((scenery is null || !scenery.IsCrossing(exp)) && !camp)
        {
            // The Shambler's dark swallows what stands in the hall.
            float left = stage != null ? 1f - scenery.Void : 1f;
            var clear = GUI.color;
            GUI.color = new Color(clear.r, clear.g, clear.b, clear.a * left);
            if (left > 0f) DrawProps(crawl, exp, slide, floor, partyScene != null ? scenery : null);
            GUI.color = clear;
            var painted = gates && scenery.GatesStand ? scenery : null;
            if (!exp.InRoom) DrawDoors(crawl, exp, zone, slide, regional != null && !gates, doorInput, floor, painted);
            else if (gates)
            {
                bool open = doorInput && !crawl.IsBlocked && crawl.CanNavigate && !UiRoot.ModalOpen;
                if (painted != null) DrawRoomGates(crawl, exp, painted, open);
                else if (open) DrawRoomPassages(crawl, exp);
            }
        }
        else if (!camp && floor.HasValue)
        {
            float marks = scenery.Marks(exp);
            if (marks > 0f && marks < 1f)
            {
                var tint2 = GUI.color;
                GUI.color = new Color(tint2.r, tint2.g, tint2.b, tint2.a * marks);
                DrawProps(crawl, exp, slide, floor, partyScene != null ? scenery : null);
                if (exp.InRoom && scenery.GatesStand) DrawRoomGates(crawl, exp, scenery, open: false);
                GUI.color = tint2;
                CurioClicked = (TrapClicked = false);
                CurioDrop = null;
            }
        }
        if (!camp) Darkness.Torch(stage != null ? scenery.TorchOver(exp.Light) : exp.Light);
        return stage != null;
    }

    private static void DrawPaintedScene(Crawl crawl, ExpeditionState exp, string zone, float slide, RegionalScenery regional)
    {
        float nativeAlpha = regional == null ? 0 : RegionSceneryArt.Alpha(exp.Quest.Dungeon);
        var panoramaChoice = regional == null ? null : exp.InRoom
            ? RegionSceneryArt.RoomChoice(regional, exp.Seed, crawl.CurrentRoom)
            : RegionSceneryArt.CorridorChoice(regional, exp.Seed, crawl.CurrentCorridor.Id);
        bool completeScene = RegionSceneryArt.RoomAlpha(panoramaChoice?.FileName) >= .999f
            && (!exp.InRoom || RegionSceneryArt.PrivateRoom(panoramaChoice?.FileName));
        // A battle cover fades the complete scene. Drawing tiled roads below a
        // translucent complete painting reveals a second, differently moving floor.
        if (!completeScene)
        {
            if (nativeAlpha < 1) DrawLegacyScene(crawl, exp, zone, slide);
            if (nativeAlpha > 0) DrawRegionalScene(crawl, exp, regional, slide, nativeAlpha);
        }
        if (regional != null && exp.InRoom) DrawRoomPanorama(regional, exp.Seed, crawl.CurrentRoom, nativeAlpha);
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

    private static void DrawLegacyScene(Crawl crawl, ExpeditionState exp, string zone, float slide)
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

    private static void DrawRegionalScene(Crawl crawl, ExpeditionState exp, RegionalScenery plan, float slide, float alpha)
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
                DrawSceneryLayer(layer, camera, reverse);
            }
            GUI.color = sceneColor;
            // Open outdoor locations share the same walkway; no wall or doorway interrupts the landscape.
            foreach (var layer in plan.Layers.Where(layer => layer.Ground)) DrawSceneryLayer(layer, camera, reverse);
        }
        finally { GUI.color = old; }
    }

    private static void DrawRoomPanorama(RegionalScenery plan, int seed, Room room, float nativeAlpha)
    {
        var choice = RegionSceneryArt.RoomChoice(plan, seed, room);
        var texture = RegionSceneryArt.RoomTextureFor(choice?.FileName);
        bool fullFloor = RegionSceneryArt.PrivateRoom(choice?.FileName);
        RoomPanoramaUi.Draw(texture, choice?.Mirror ?? false,
            RegionSceneryArt.RoomAlpha(choice?.FileName) * (fullFloor ? 1 : nativeAlpha),
            fullFloor, plan.Layers.First(layer => layer.Ground).Top);
    }

    private static void DrawSceneryLayer(SceneryLayer layer, float camera, bool reverse)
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

    /// <summary>
    /// Exact native paintings where the private pack is ready; other identities retain their original art.
    /// </summary>
    /// <summary>Debug (F6): show this curio in front of the party instead of what's really there.</summary>
    public static string PreviewCurio;

    // The opt-in unsaved preview exercises these same draw/input paths without
    // starting a native run or selecting an estate.
    internal void DrawCurioPreview(Crawl crawl, ExpeditionState expedition)
    {
        DrawProps(crawl, expedition, 0);
        DrawPrompt(crawl, expedition);
    }

    /// <summary>The props along the hallway, scrolling with it; in a room, the room's curio.</summary>
    private static void DrawProps(Crawl crawl, ExpeditionState exp, float slide, ExpeditionViewPack.FloorFrame? floor = null,
        ExpeditionViewStage partyView = null)
    {
        if (PreviewCurio != null) { DrawProp("curios", PreviewCurio, false, PropX, hoverable: true); return; }
        if (exp.InRoom)
        {
            var room = crawl.CurrentRoom;
            bool memory = FadedMemory.Here(exp);
            if (room?.CurioId != null)
            {
                var roomPlacement = floor?.Project(PropX);
                DrawPlacedProp("curios", room.CurioId, room.CurioTaken,
                    roomPlacement?.X ?? (PropX + slide + (memory ? 260 : 0)),
                    hoverable: !memory, floorOffset: roomPlacement?.FloorOffset ?? 0, partyView: partyView);
            }
            if (memory) DrawProp("curios", FadedMemory.CurioId, false, PropX + slide, hoverable: true);
            return;
        }
        var c = crawl.CurrentCorridor;
        int dir = exp.HeadingRoomId == c.RoomB ? 1 : -1;
        var panorama = floor == null ? CorridorPlate(exp, c) : null;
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
            var placement = floor?.Project(PropX, i);
            float x = placement?.X ??
                (PropX + CorridorSceneMotion.PropOffset(panorama?.width ?? 0, panorama?.height ?? 0, c.Tiles.Count, k, slide));
            DrawPlacedProp(kind, tile.ContentId, kind == "curios" && tile.Resolved, x,
                hoverable: k == 0, floorOffset: placement?.FloorOffset ?? 0, partyView: partyView, tile: i);
        }
    }

    private static Texture2D CorridorPlate(ExpeditionState expedition, Corridor corridor)
    {
        var plan = RegionalScenery.For(expedition.Quest.Dungeon);
        var choice = plan != null ? RegionSceneryArt.CorridorChoice(plan, expedition.Seed, corridor.Id) : null;
        return RegionSceneryArt.RoomAlpha(choice?.FileName) >= .999f ? RegionSceneryArt.RoomTextureFor(choice?.FileName) : null;
    }

    // The unsaved curio preview calls this five-argument entry point by name.
    private static void DrawProp(string kind, string id, bool used, float x, bool hoverable) =>
        DrawPlacedProp(kind, id, used, x, hoverable, 0);

    private static void DrawPlacedProp(string kind, string id, bool used, float x, bool hoverable, float floorOffset,
        ExpeditionViewStage partyView = null, int tile = -1)
    {
        if (x < -400 || x > 2320) return;
        if (id == FadedMemory.CurioId)
        {
            var texture = Art.Png(System.IO.Path.Combine(Session.SaveDir, "cache", "memory", "faded_memory.png"));
            var area = new Rect(x - 110, Feet - 315, 220, 330);
            if (texture != null) GUI.DrawTexture(area, texture, ScaleMode.ScaleToFit);
            else { Gui.Fill(area, new Color(0.07f, 0.06f, 0.08f, 0.9f)); Gui.Text(area, "Faded Memory", 26, Gui.Dd1Name, TextAnchor.MiddleCenter); }
            if (hoverable && area.Contains(Event.current.mousePosition))
            {
                Gui.Tip("Faded Memory\nA remnant of another age. Its horrors have not forgotten you.");
                if (Gui.Hotspot(area)) CurioClicked = true;
            }
            return;
        }
        float floor = Feet + floorOffset;
        var feet = new Vector2(x, floor + 10);
        if (kind == "curios" && partyView != null &&
            partyView.CurioAt(tile, id, used, hoverable, Event.current.mousePosition, out var worldHit, out var worldArea))
        {
            if (worldHit) InteractWithPainting(worldArea);
            return;
        }
        if (kind == "curios" && NativeCurioArt.TryGet(id, used, out var nativeTexture, out var painting))
        {
            var placement = painting.At(feet.x, feet.y);
            var area = new Rect(placement.Left, placement.Top, placement.Width, placement.Height);
            bool hover = hoverable && !used && placement.Hit(Event.current.mousePosition.x, Event.current.mousePosition.y);
            if (hover) InteractWithPainting(area);
            var colour = GUI.color;
            if (hover) GUI.color = colour * new Color(1.15f, 1.11f, 1.03f, 1f);
            GUI.DrawTexture(area, nativeTexture, ScaleMode.StretchToFill);
            GUI.color = colour;
            return;
        }
        string spriteId = kind == "curios" ? S.Content.Curios.SpriteOf(id) : id;
        string folder = S.Dd1.PathOf("props", "shared", kind, spriteId ?? "");
        SpineArt.Picture pic;
        bool highlight = false;
        if (kind == "curios")
        {
            var closed = SpineArt.Curio(folder, false);
            bool hover = hoverable && !used && closed != null && closed.Hit(feet, 1f, Event.current.mousePosition);
            if (hoverable && !used && closed != null)
            {
                var area = closed.RectAt(feet);
                if (hover && Gui.Hotspot(area)) CurioClicked = true;
                if (hover && Drag.Drop<PackStack>(area, out var dropped)) CurioDrop = dropped.Key;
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
                if (hover && Gui.Hotspot(area)) TrapClicked = true;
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
        if (used || kind == "curios") return; // A pending painting is never a blue minimap icon in the world.
        string icon = kind switch { "curios" => "marker_curio", "obstacles" => "marker_obstacle", _ => "marker_trap" };
        var tex = Art.MapIcon(icon);
        if (tex == null) return;
        var ir = new Rect(x - 75, floor - 150, 150, 150);
        Gui.Fill(new Rect(ir.x - 10, ir.yMax + 2, ir.width + 20, 14), new Color(0, 0, 0, 0.4f));
        GUI.DrawTexture(ir, tex, ScaleMode.ScaleToFit);
    }

    private const float PropX = 1040;

    private static void InteractWithPainting(Rect area)
    {
        if (Gui.Hotspot(area)) CurioClicked = true;
        if (Drag.Drop<PackStack>(area, out var dropped)) CurioDrop = dropped.Key;
    }

    // The party's curio was clicked / had an inventory item dropped on it this frame (DD1's ways to interact).
    private static bool CurioClicked, TrapClicked;
    private static string CurioDrop;
    private string _curioPanel;   // the curio whose panel is open ("where:id")

    // ---------------- party ----------------

    /// <param name="marks">How much of the shadows, bars and pips at the DD1 rank positions is left: they go while a
    /// fight in place moves the stage heroes to their battle places, where DD2 has its own.</param>
    private void DrawHeroes(ExpeditionState exp, float marks = 1f, bool partyInScene = false)
    {
        var shadow = Art.Overlay("charactershadow_med.png");
        var selected = Art.Overlay("selected_1.png");
        var target = _campSkillPending == null ? null : Art.Overlay("target_h_1.png");
        bool camping = ExpeditionViewStage.Seated(exp);
        // DD2's animated hero models, rendered off-screen at DD1's rank positions (see HeroStage).
        // DD2's hero models once the stage has found a way to light them; DD2's hero art until then.
        var models = Plugin.HeroModels.Value && Dd2.HeroStage.Lit ? Dd2.HeroStage.Instance?.Texture : null;
        if (models != null && !partyInScene) GUI.DrawTexture(new Rect(0f, 0f, 1920f, 720f), models);
        if (models != null && marks <= 0f) return;
        var page = GUI.color;
        if (models != null) GUI.color = new Color(page.r, page.g, page.b, page.a * marks);
        for (int rank = 0; rank < exp.Party.Count && rank < 4; rank++)
        {
            string id = exp.Party[rank];
            var hero = S.Save.Estate.Hero(id);
            uint guid = D.Party.Guid(id);
            var actor = Dd2Api.Actor(guid);
            bool dead = actor == null || Dd2Api.IsDead(guid);
            float x = Core.Presentation.HeroFormation.X(rank, camping);
            var contact = partyInScene ? ExpeditionViewStage.Instance?.PartyContact(x) : null;
            x = contact?.x ?? x;
            float feet = contact?.y ?? Feet;

            if (shadow != null) GUI.DrawTexture(new Rect(x - 85, feet - 30, 170, 50), shadow);
            bool aim = !dead && _campSkillPending != null && id != _campSkillUser;
            if (aim && target != null) GUI.DrawTexture(new Rect(x - 87f, feet - 196f, 175f, 206f), target);
            else if (!dead && id == D.SelectedHeroId && selected != null)
                GUI.DrawTexture(new Rect(x - 87f, feet - 196f, 175f, 206f), selected);

            var old = GUI.color;
            if (dead) GUI.color = new Color(0.3f, 0.3f, 0.3f, 0.6f * old.a);
            bool shownModel = models != null && !dead && Dd2.HeroStage.Instance.HasHeroModel(guid);
            var sprite = shownModel ? null : Art.HeroFigure(hero?.ClassId);
            bool large = sprite != null && sprite != Art.Portrait(hero?.ClassId);
            // At camp the two front ranks sit on the far side of the fire, facing back toward it.
            bool facingLeft = Core.Presentation.HeroFormation.FacesLeft(rank, camping);
            // DD1's walk: each hero bobs a little, out of step with the others.
            float bob = Mathf.Abs(HeroStage.WalkSpeed) > .01f && !camping
                ? Mathf.Abs(Mathf.Sin((float)D.SceneTravel / 50 + rank * 1.3f)) * -9f : 0;
            if (sprite != null) Art.DrawSprite(large ? new Rect(x - 120, feet - 420 + bob, 240, 430) : new Rect(x - 80, feet - 230 + bob, 160, 220), sprite, flipX: facingLeft);
            else if (models == null) Gui.Text(new Rect(x - 80, feet - 150, 160, 60), hero?.Name, 26, Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
            GUI.color = old;

            if (!dead)
            {
                // DD1: a red health bar and ten stress pips at the hero's feet.
                Gui.Bar(new Rect(x - 55, feet + 10, 110, 9), Dd2Api.HpFraction(actor), Gui.Dd1Health);
                DrawStressPips(x - 50, feet + 24, actor.Stress, actor.StressMax);
                Gui.Tip(new Rect(x-55,feet+22,110,18).Contains(Event.current.mousePosition) ? Dd1Stress.Description(actor) : null);
                DrawTray(id, actor, x, feet);
            }
            else Gui.Text(new Rect(x - 80, feet + 6, 160, 30), "Dead", 22, Gui.Blood, TextAnchor.UpperCenter, heading: true);

            var hit = new Rect(x - 80, feet - 240, 160, 290);
            if (RightClicked(hit)) _sheetHeroId = id;   // DD1: right-click a hero for their sheet
            if (!dead && Drag.Hovering<PackStack>(hit)) Gui.Fill(new Rect(x - 60, feet + 40, 120, 4), Gui.Gold);
            if (!dead && Drag.Drop<PackStack>(hit, out var supply)) UseItemOn(id, supply.Key, D.Crawl);
            if (aim && hit.Contains(Event.current.mousePosition))
                Gui.Fill(new Rect(x - 60f, feet + 40f, 120f, 4f), new Color(0.35f, 0.85f, 0.2f));
            if (!dead && Gui.Hotspot(hit))
            {
                if (aim)
                {
                    D.UseCampSkill(_campSkillUser, _campSkillPending, id);
                    _campSkillPending = null;
                }
                else if (_campSkillPending != null) Dd1Audio.Play("/ui/shared/button_invalid");
                else D.SelectedHeroId = id;
            }
        }
        GUI.color = page;
    }

    private static void DrawStressPips(float x, float y, float stress, float max)
    {
        var full = Art.Overlay("stress_pip_full.png");
        var over = Art.Overlay("stress_pip_full_overstressed.png");
        var empty = Art.Overlay("stress_pip_empty.png");
        const int pips = 10;
        for (int i = 0; i < pips; i++)
        {
            var tex = i < stress-10 ? over ?? full : i < stress ? full : empty;
            if (tex != null) GUI.DrawTexture(new Rect(x + i * 10, y, 9, 11), tex);
        }
    }

    // ---------------- torch ----------------

    private static void DrawTorch(float light)
    {
        var torch = Art.Overlay("torch.png");
        Gui.At(torch, 510, 28);
        float f = Mathf.Clamp01(light / 100f);
        var warm = Color.Lerp(new Color(0.55f, 0.25f, 0.08f), new Color(1f, 0.82f, 0.4f), f);
        // DD1's gauge burns down from both ends toward the flame.
        Gui.Fill(new Rect(936 - 400 * f, 115, 400 * f, 5), warm);
        Gui.Fill(new Rect(984, 115, 400 * f, 5), warm);
        var flame = Art.TorchFlame;
        if (flame != null)
        {
            float s = 26 + 22 * f;
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, (0.45f + 0.55f * f) * old.a);
            GUI.DrawTexture(new Rect(960 - s / 2, 98 - s / 2, s, s), flame);
            GUI.color = old;
        }
        Gui.Text(new Rect(760, 148, 400, 30), CrawlRules.BandName(light), 24, Gui.Dd1Name, TextAnchor.UpperCenter, heading: true);
        if (Gui.Hotspot(new Rect(910, 60, 100, 90))) D.UseTorch();   // DD1: click the torch to light a new one
    }

    // ---------------- quest info ----------------

    private void DrawQuestInfo(Crawl crawl, ExpeditionState exp)
    {
        Gui.At(Art.Overlay("quest_log.png"), 12, 20);
        Gui.Text(new Rect(100, 22, 420, 36), $"{exp.Quest.DifficultyName} {HamletUi.Pretty(exp.Quest.Type)}", 30, Gui.Dd1Name, heading: true);
        Gui.Text(new Rect(100, 58, 460, 60), GoalText(exp), 21, Gui.Dd1Text);
    }

    // The way out: home with the quest done, or out of it unfinished.
    private void DrawWayOut(Crawl crawl, ExpeditionState exp, float? covering)
    {
        var old = GUI.color;
        var words = new Color(old.r, old.g, old.b, old.a * (covering ?? 1f));
        if (exp.QuestComplete)
        {
            bool canLeave = covering != null || crawl.CanLeaveExpedition;
            var home = Art.Panel("quest_return_to_hamlet.png");
            GUI.color = canLeave ? words : new Color(0.4f, 0.4f, 0.4f, words.a);
            var r = Gui.At(home, 16, 112);
            GUI.color = words;
            if (home == null) r = new Rect(16, 112, 220, 50);
            if ((home == null ? Gui.DdButton(r, "Return home", canLeave) : canLeave && Gui.Hotspot(r)) && covering == null) D.Leave();
            Gui.Text(new Rect(r.xMax + 10, r.y + 18, 300, 30), "Return to the Hamlet", 22, canLeave ? Gui.Gold : Gui.Dim, heading: true);
            if (!canLeave && r.Contains(Event.current.mousePosition)) Gui.Tip("Collect all quest items before returning.");
        }
        else if (exp.Quest?.CanRetreat != false)   // DD1: some plot quests can't be abandoned
        {
            var r = Gui.RetreatPlace;
            if (Art.Panel("retreat_button.png") is { } retreat) GUI.DrawTexture(r, retreat);
            bool sure = Time.unscaledTime < _confirmRetreatUntil;
            if (covering == null && !crawl.IsBlocked && crawl.CanLeaveExpedition && Gui.Hotspot(r))
            {
                if (sure) { _confirmRetreatUntil = 0f; D.Leave(); return; }
                _confirmRetreatUntil = Time.unscaledTime + 4f;
                Gui.Announce(exp.Quest?.RetreatKillCount > 0
                    ? S.Lore?.Text("retreat_raid_party_kill_darkestdungeon_confirm_question") ?? "The fiends are closing in and a random hero must give their life to ensure the others will escape from the Darkest Dungeon. Really abandon quest?"
                    : S.Lore?.Text("retreat_confirm_raid_question") ?? "Are you sure you want to retreat? The heroes will suffer the stress of defeat...", 3.5f);
            }
            GUI.color = words;
            Gui.Text(new Rect(r.xMax + 10, r.y + 14, 380, 36), sure ? "Click again to retreat" : S.Lore?.Text("retreat_raid_tooltip") ?? "Abandon Quest",
                22, sure ? Gui.Blood : Gui.Dim, TextAnchor.MiddleLeft, heading: true);
        }
        GUI.color = old;
    }

    private static string GoalText(ExpeditionState exp)
    {
        var map = exp.Map;
        var goal = exp.Goal;
        switch (exp.Quest.Type)
        {
            case "explore":
                return $"Explore rooms: {map.QuestRooms.Count(r => r.Visited)} / {Crawl.ExploreRoomTarget(exp)}";
            case "cleanse":
                return $"Clear room battles: {map.Rooms.Count(r => r.HasBattle && r.Cleared)} / {map.Rooms.Count(r => r.HasBattle)}";
            case "kill_boss":
                return $"Slay {HamletUi.Pretty(Core.Expedition.ZoneEncounters.BossKey(exp.Quest.BossId))}";
            default:
                return goal != null ? $"{HamletUi.Pretty(goal.CurioName)}: {Crawl.QuestCurioProgress(exp)} / {goal.Amount}" : "";
        }
    }

    // ---------------- bottom HUD ----------------

    private void DrawHud(ExpeditionState exp)
    {
        Gui.Fill(new Rect(0, 720, Gui.W, 360), Color.black);
        Gui.At(Art.Panel("panel_transition.png"), 0, 710);
        var side = Art.Panel("side_decor.png");
        Gui.At(side, 0, 720);
        Gui.At(side, 1670, 720, flipX: true);
        Gui.At(Art.Panel("panel_banner.png"), 207, 720);
        Gui.At(Art.Panel("panel_hero.png"), 240, 856);
        Gui.At(Art.Panel(_inventoryTab ? "panel_inventory.png" : "panel_map.png"), 960, 720);

        // Tabs on the right edge of the map panel (DD1 panel.map tab_placement 672,252, 48 x 90): the map above,
        // the inventory bag below; each panel's art lights its own tab.
        var mapTab = new Rect(960 + 672, 720 + 162, 48, 90);
        var bagTab = new Rect(960 + 672, 720 + 252, 48, 90);
        if (Gui.Hotspot(mapTab)) _inventoryTab = false;
        if (Gui.Hotspot(bagTab)) _inventoryTab = true;
        if (mapTab.Contains(Event.current.mousePosition)) Gui.Text(new Rect(mapTab.x - 120, mapTab.y - 26, 160, 24), "Map", 17, Gui.Dd1Text, TextAnchor.MiddleRight);
        if (bagTab.Contains(Event.current.mousePosition)) Gui.Text(new Rect(bagTab.x - 160, bagTab.y - 26, 200, 24), "Inventory", 17, Gui.Dd1Text, TextAnchor.MiddleRight);

        var hero = S.Save.Estate.Hero(D.SelectedHeroId);
        var actor = Dd2Api.Actor(D.Party.Guid(D.SelectedHeroId ?? ""));
        if (hero == null || actor == null) return;

        // Banner (DD1 panel.banner.darkest): portrait, name and class, then the five skill slots above "1-5". The iron
        // crown rings the portrait of a hero whose resolve broke, or held, and pushes the words aside.
        string trait = Dd1Stress.Trait(actor);
        bool afflicted = Dd1Stress.Afflicted(actor);
        if (trait != null) Gui.At(Art.Panel(afflicted ? "seal.affliction.png" : "seal.heroic.png"), 271, 733);
        var portrait = Art.HeroIcon(hero.ClassId, actor.ActorDataMode?.Id);
        if (portrait != null) Art.DrawSprite(new Rect(262, 738, 96, 96), portrait);
        if (RightClicked(new Rect(250, 728, 270, 120))) _sheetHeroId = hero.Id;
        float left = trait != null ? 404 : 366, wide = 516 - left;
        float nameSize = 30;
        while (nameSize > 18 && ExpeditionSkin.Width(hero.Name, nameSize, heading: true) > wide - 4) nameSize -= 2;
        Gui.Text(new Rect(left, 742, wide, 36), hero.Name, nameSize, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
        Gui.Text(new Rect(left, 780, wide, 26), HamletUi.Pretty(hero.ClassId), 18, Gui.Dd1Class, TextAnchor.MiddleLeft);
        if (trait != null) Gui.Text(new Rect(left, 804, wide, 24), Dd1Stress.Name(trait), 18, afflicted ? Gui.Blood : Gui.Gold, TextAnchor.MiddleLeft);
        else Gui.Text(new Rect(left, 804, wide, 24), $"Resolve {hero.ResolveLevel}", 17, Gui.Dd1Class, TextAnchor.MiddleLeft);
        if (!DrawCampSkills(exp, hero.Id)) DrawSkillRow(hero, actor);

        // Hero panel (DD1 panel.hero.darkest at 240,856): health at (130,11) in red, stress at (130,40) in grey,
        // then DD1's one column of stats at (60,72) in its "stat" font (ubuntu_small): grey label, white value.
        Gui.Text(new Rect(370, 862, 200, 28), $"{actor.HpRounded:0}/{actor.CurrentHpMax:0}", 22, new Color(0.75f, 0f, 0f), TextAnchor.MiddleLeft);
        Gui.Text(new Rect(370, 891, 200, 28), $"{Core.Expedition.ResolveStress.Dd1(actor.Stress):0.#}/200", 20, new Color(0.75f, 0.73f, 0.67f), TextAnchor.MiddleLeft);
        DrawStats(hero.Id, actor);

        // Equipment (hero_equipment 238,0) and trinkets (hero_trinket 453,0), in the panel's painted frames.
        string dd1Class = S.Campaign.HeroUpgrades.Dd1Class(hero.ClassId);
        var weapon = new Rect(512, 906, 72, 144);
        var armour = new Rect(604, 906, 72, 144);
        if (Art.Dd1("heroes", dd1Class, "icons_equip", $"eqp_weapon_{Mathf.Clamp(hero.WeaponRank, 0, 4)}.png") is { } w) GUI.DrawTexture(weapon, w);
        if (Art.Dd1("heroes", dd1Class, "icons_equip", $"eqp_armour_{Mathf.Clamp(hero.ArmorRank, 0, 4)}.png") is { } a) GUI.DrawTexture(armour, a);
        if (weapon.Contains(Event.current.mousePosition))
            Gui.Tip($"Weapon rank {hero.WeaponRank + 1}\n{Dd2Heroes.EquipmentText("weapon", hero.WeaponRank)}");
        if (armour.Contains(Event.current.mousePosition))
            Gui.Tip($"Armour rank {hero.ArmorRank + 1}\n{Dd2Heroes.EquipmentText("armour", hero.ArmorRank)}");
        for (int i = 0; i < 2 && i < hero.Trinkets.Count; i++)
        {
            var r2 = new Rect(718 + i * 92, 906f, 72f, 144f);
            if (hero.TrinketAt(i) != null)
            {
                HeroSheet.TrinketIcon(r2, hero.Trinkets[i]);
                if (r2.Contains(Event.current.mousePosition)) HeroSheet.TrinketTip(hero.Trinkets[i]);
            }
        }
    }

    /// <summary>The selected hero's equipped DD2 combat skills in DD1's five banner slots (upgraded ones marked +).</summary>
    private void DrawSkillRow(Core.Campaign.HeroRecord hero, Assets.Code.Actor.ActorInstance actor)
    {
        var skills = Dd2.HeroSkills.ForClass(hero.ClassId);
        if (skills == null) return;
        var equipped = Dd2.HeroSkills.EquippedForCurrentMode(actor);
        for (int i = 0; i < 5 && i < equipped.Count; i++)
        {
            string id = equipped[i];
            string baseId = actor.GetCombatBaseSkillId(actor.GetCombatSkillInstance(id));
            var skill = skills.Find(sk => sk.Id == baseId);
            var r = new Rect(520 + i * 76, 755, 72, 72);
            var icon = skill == null ? null : Dd2.HeroPathBridge.Icon(hero, skill);
            if (icon != null) Art.DrawSprite(r, icon);
            else Gui.Text(r, Dd2.HeroSkills.Name(baseId), 15, Gui.Dd1Text, TextAnchor.MiddleCenter);
            if (id.EndsWith("_u")) Gui.Text(new Rect(r.x + 40, r.y + 46, 30, 26), "+", 22, Gui.Gold, TextAnchor.MiddleRight, heading: true);
            if (r.Contains(Event.current.mousePosition))
            {
                Gui.Tip(HeroSkills.Name(baseId) + (id.EndsWith("_u") ? " (mastered)" : "") + "\n"
                    + HeroPathBridge.SkillDescription(id));
            }
        }
    }

    // ---------------- map ----------------

    private readonly CrawlMapUi _map = new();

    private void DrawMap(ExpeditionState exp) => _map.Draw(exp, WalkTo, Choose);

    private static void WalkTo(int hall, int tile)
    {
        Dd1Audio.Play("/ui/dungeon/button_room");
        D.WalkToTile(hall, tile);
    }

    private static void Choose(int room)
    {
        Dd1Audio.Play("/ui/dungeon/button_room");
        D.SelectMapRoom(room);
    }

    // ---------------- inventory ----------------

    private static Rect PackCell(int i) => new(960 + 20 + (i % 8) * 80, 720 + 28 + (i / 8) * 160, 72, 144);
    private int _inventoryPage;

    private void DrawInventory(Crawl crawl, ExpeditionState exp)
    {
        var items = S.Content.Items;
        var stacks = exp.Pack.Arrange(items);
        int pages = Mathf.Max(1, (exp.Pack.Layout.Count + Inventory.Slots - 1) / Inventory.Slots);
        _inventoryPage = Mathf.Clamp(_inventoryPage, 0, pages - 1);
        if (pages > 1)
        {
            if (Gui.DdButton(new Rect(1660, 718, 90, 28), "‹", _inventoryPage > 0, 20)) _inventoryPage--;
            Gui.Text(new Rect(1750, 718, 65, 28), $"{_inventoryPage + 1}/{pages}", 19, Gui.Dd1Text, TextAnchor.MiddleCenter);
            if (Gui.DdButton(new Rect(1815, 718, 90, 28), "›", _inventoryPage + 1 < pages, 20)) _inventoryPage++;
        }
        for (int i = 0; i < Inventory.Slots; i++)
        {
            var r = PackCell(i);
            int slot = i + _inventoryPage * Inventory.Slots;
            var stack = stacks.Find(st => st.Slot == slot);
            if (Drag.Hovering<PackStack>(r)) Gui.Fill(new Rect(r.x, r.yMax + 2, r.width, 4), Gui.Gold);
            if (Drag.Drop<PackStack>(r, out var moved) && moved.Pack == exp.Pack) { exp.Pack.Move(moved.Slot, slot); continue; }
            if (stack == null) continue;
            string key = stack.Key;
            int count = stack.Count, limit = items.StackLimit(key);
            Drag.Source(r, new PackStack(exp.Pack, slot, key), rect => ItemArt.Stack(rect, key, count, limit));
            bool carried = Drag.Payload is PackStack c && c.Pack == exp.Pack && c.Slot == slot;
            if (!carried) ItemArt.Stack(r, key, count, limit);
            if (r.Contains(Event.current.mousePosition) && !Drag.Active)
                Gui.Text(new Rect(960, 1050, 960, 26), Core.Campaign.JournalPages.TryPage(key, out _)
                    ? "Journal Page: bring it back to the Hamlet; shift+click to discard one."
                    : _curioPanel != null && _curioPanel == CrawlInventoryInput.CurioPanelKey(crawl)
                        ? $"{HamletUi.Pretty(key)}: right-click to use on this curio, or drag it into the item slot."
                        : $"{HamletUi.Pretty(key)}: click or right-click to use on {S.Save.Estate.Hero(D.SelectedHeroId)?.Name ?? "the party"}, drag onto a hero, shift+click to drop one.", 17, Gui.Dd1Text, TextAnchor.MiddleCenter);
            bool shift = Event.current.shift;
            if (CrawlInventoryInput.RightClick(r, crawl, _curioPanel,
                    curio => UseOnCurio(crawl, curio, key), () => UseItem(key, crawl))) continue;
            if (Gui.Hotspot(r) && !Drag.JustDropped)
            {
                // DD1: shift+click throws one away to make room (quest items can't be).
                if (shift) { if (crawl.Discard(key)) { Dd1Audio.Play("/general/items/discard"); S.Persist(); } else Gui.Announce("That can't be left behind."); }
                else UseItem(key, crawl);
            }
        }
    }

    /// <summary>A supply dropped on a hero: select them and use it on them.</summary>
    private static void UseItemOn(string heroId, string key, Crawl crawl)
    {
        D.SelectedHeroId = heroId;
        UseItem(key, crawl);
    }

    private static void UseItem(string key, Crawl crawl)
    {
        string done = D.UseSupply(D.SelectedHeroId, key);
        if (done != null) { Gui.Announce(done); return; }
        if (key == Supply.Food && crawl.IsFull(D.SelectedHeroId)) { Gui.Announce("This hero is full."); return; }
        if (key == Supply.Torch) D.UseTorch();
        else if (key == Supply.Firewood && crawl.CanCamp) D.MakeCamp();
        else if (key is Supply.Bandage or Supply.Antivenom or Supply.Laudanum or Supply.Herbs)
            Gui.Announce("Nothing to treat now. Keep it for curios.");
    }

    private const float CampX = 732f, RespiteY = -14f, MealY = -6f, CampNoticeY = 268f, RespiteHeight = 124f;
    private const float UnrollSeconds = 0.22f;

    private static void DrawSecretControls(Crawl crawl, ExpeditionState exp)
    {
        if (exp.Camp != null || crawl.IsBlocked) return;
        bool returning = crawl.CurrentRoom?.IsSecret == true;
        if (!returning && !crawl.CanEnterSecretRoom) return;
        var button = new Rect(1600, 630, 300, 56);
        if (Gui.DdButton(button, returning ? "Return to Corridor" : "Enter Secret Room", size: 23))
        {
            if (returning) D.ExitSecretRoom(); else D.EnterSecretRoom();
        }
    }

    private void DrawCamp(Crawl crawl, ExpeditionState exp)
    {
        if (!CampOpen(exp)) return;
        float down = CampPanelOffset(exp);
        if (!exp.Camp.Ate)
        {
            DrawMeal(crawl, exp, down);
            return;
        }
        bool ready = crawl.CanContinueCamp;
        var band = new Rect(732f, -14f + down, 456f, 124f);
        var scroll = Scroll("event_scroll_campingrespite.png");
        if (scroll != null) GUI.DrawTextureWithTexCoords(band, scroll, new Rect(0f, 0.47679323f, 1f, 0.5232068f));
        else Gui.Fill(new Rect(band.x + 20f, band.y + 30f, 416f, 82f), new Color(0.03f, 0.04f, 0.07f, 0.94f));
        Gui.Text(new Rect(band.x + 58f, band.y + 37f, 220f, 73f), Words("camping_respite_title", "Respite"), 40f,
            Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
        Gui.Text(new Rect(band.x + 270f, band.y + 37f, 74f, 73f), exp.Camp.RespiteLeft.ToString(), 46f,
            exp.Camp.RespiteLeft > 0 ? Gui.Gold : Gui.Dim, TextAnchor.MiddleRight, heading: true);
        if (new Rect(band.x + 20f, band.y + 30f, 416f, 84f).Contains(Event.current.mousePosition))
        {
            Gui.Tip(Words("camping_respite_title", "Respite") + "\n"
                + Words("camping_respite_description",
                "Use Camping skills to bolster your party's physical and mental health.")
                + "\nClick a hero to see their skills below. What is left when you rest is lost.");
        }
        var rest = new Rect(831.5f, band.y + 114f, 257f, 68f);
        if (CampButton(rest, Words("camping_respite_rest", "REST"), ready))
        {
            _campSkillPending = null;
            D.BreakCamp();
        }
        else
        {
            if (_campSkillPending == null) return;
            if (exp.Camp == null || crawl.WhyCantUseCampSkill(_campSkillUser, _campSkillPending) != null
                || !D.Party.Alive.Contains(_campSkillUser) || Event.current.type == EventType.MouseDown
                && Event.current.button == 1)
            {
                if (Event.current.type == EventType.MouseDown) Event.current.Use();
                _campSkillPending = null;
            }
            else
            {
                ExpeditionSkin.OutlinedHeading(new Rect(560f, rest.yMax + 4f, 800f, 36f),
                    Dd1Text.CampSkillName(_campSkillPending) + ": choose who receives it", 26f, ExpeditionSkin.Ivory,
                    TextAnchor.MiddleCenter);
            }
        }
    }
}
