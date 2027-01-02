using System;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// The upper strip of the road's page: the place the party is in, with what stands in it, and the same as a picture, which a fight
/// hangs behind its fighters.
/// </summary>
internal sealed class RoadScene
{
    private static Driver D => Driver.Instance;

    private static bool _finerSeen, _finerFails;
    private int _fightPicture;

    /// <summary>The place, what hangs in its air, what stands in it and its doors. True: the 3D scenery shows it.</summary>
    public static bool Draw(Crawl crawl, ExpeditionState exp, string zone, bool atmosphere = true,
        bool doorInput = false, Texture partyScene = null, bool waitFor3D = true, Texture live = null)
    {
        Gui.Fill(new Rect(0f, 0f, 1920f, 720f), Color.black);
        float slide = D.SceneSlide;
        var regional = RegionalScenery.For(PaintedPacks.Scenery(exp.Quest));
        var scenery = HallThings.PreviewCurio == null ? ExpeditionViewStage.Instance : null;
        var stage = live != null ? live : scenery?.TextureFor(exp);
        if (stage == null && waitFor3D && scenery is not null && (scenery.SceneComing(D) || scenery.PlaceStands)) return false;
        // The parts of the Darkest Dungeon have no flat pictures: where their place does not come, DD1's paintings stand.
        if (stage == null && regional is { PaintedOnly: true }) regional = null;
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
        else FlatScenery.Draw(crawl, exp, zone, slide, regional);
        if (atmosphere && regional != null) DungeonAtmosphereUi.DrawCurrent(stage != null);
        bool gates = scenery?.HasGates(exp) ?? false;
        bool camp = stage != null && (scenery?.ShowsCamp(exp) ?? false);
        if ((scenery is null || !scenery.IsCrossing(exp)) && !camp)
        {
            // The Shambler's dark swallows what stands in the hall.
            float left = stage != null ? 1f - scenery.Void : 1f;
            var clear = GUI.color;
            GUI.color = new Color(clear.r, clear.g, clear.b, clear.a * left);
            if (left > 0f) HallThings.Draw(crawl, exp, slide, floor, partyScene != null ? scenery : null);
            GUI.color = clear;
            var painted = gates && scenery.GatesStand ? scenery : null;
            if (!exp.InRoom) PassageDoors.DrawHallDoors(crawl, exp, zone, slide, regional != null && !gates, doorInput, floor, painted);
            else if (gates)
            {
                bool open = doorInput && !crawl.IsBlocked && crawl.CanNavigate && !UiRoot.ModalOpen;
                if (painted != null) PassageDoors.DrawRoomGates(crawl, exp, painted, open);
                else if (open) PassageDoors.DrawRoomPassages(crawl, exp);
            }
        }
        else if (!camp && floor.HasValue)
        {
            float marks = scenery.Marks(exp);
            if (marks > 0f && marks < 1f)
            {
                var tint2 = GUI.color;
                GUI.color = new Color(tint2.r, tint2.g, tint2.b, tint2.a * marks);
                HallThings.Draw(crawl, exp, slide, floor, partyScene != null ? scenery : null);
                if (exp.InRoom && scenery.GatesStand) PassageDoors.DrawRoomGates(crawl, exp, scenery, open: false);
                GUI.color = tint2;
                HallThings.CurioClicked = HallThings.TrapClicked = false;
                HallThings.CurioDrop = null;
            }
        }
        return stage != null;
    }

    /// <summary>What the torch leaves of the place and of the party in it. A camp has its fire.</summary>
    public static void DrawDark(ExpeditionState exp, float top = 0f)
    {
        var view = HallThings.PreviewCurio == null ? ExpeditionViewStage.Instance : null;
        if (exp.Camp == null && (view == null || !view.ShowsCamp(exp))) Darkness.Torch(view?.TorchOver(exp.Light) ?? exp.Light, top);
    }

    /// <param name="again">The picture to paint anew, or null for a new one.</param>
    /// <param name="live">The place as the fight's own camera sees it, or null for the crawl's view of it.</param>
    public RenderTexture Capture(RenderTexture again = null, Texture live = null)
    {
        var crawl = D.Crawl;
        var exp = D.Expedition;
        if (crawl == null || exp == null || Event.current.type != EventType.Repaint) return null;
        float fine = _finerFails ? 1f : FightBackdropLayout.Fineness(Screen.width, PaintedPacks.Detail);
        var rt = again != null ? again : new RenderTexture(Mathf.RoundToInt(Screen.width * fine), Mathf.RoundToInt(Screen.height * fine), 0,
            RenderTextureFormat.ARGB32) { name = "DD3SceneSnapshot" };
        var mouse = Event.current.mousePosition;
        try
        {
            if (again == null) rt.Create();
            else Event.current.mousePosition = new Vector2(-9999f, -9999f);
            bool uses3D = false;
            PagePicture.Paint(rt, () => uses3D = Draw(crawl, exp, ZoneBase.Of(exp.Quest.Dungeon), atmosphere: false, doorInput: false, null,
                waitFor3D: false, live));
            if (again != null) return rt;
            if (uses3D && fine > 1f && !CameOutWhole(rt, ExpeditionViewStage.Instance?.TextureFor(exp)))
            {
                _finerFails = true;
                rt.Release();
                UnityEngine.Object.Destroy(rt);
                return Capture();
            }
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

    /// <summary>The first finer picture of a session is held against the place itself: were it not whole, all pictures keep
    /// the window's size from then on.</summary>
    private static bool CameOutWhole(RenderTexture picture, Texture place)
    {
        if (_finerSeen || place == null) return true;
        bool? whole = FightBackdropLayout.ShowsWhole(
            ExpeditionViewStage.Glance(picture, FightBackdropLayout.SceneStrip(picture.width, picture.height)),
            ExpeditionViewStage.Glance(place, new Rect(0f, 0f, 1f, 1f)));
        _finerSeen = whole == true;
        if (whole == false) Plugin.Log.LogWarning("[backdrop] a picture finer than the window is not whole; fights keep the window's size");
        return whole != false;
    }

    public void KeepMoving()
    {
        var view = ExpeditionViewStage.Instance;
        if (!Dd1Backdrop.ShowsPartyScene || view == null || view.FightPicture == 0) _fightPicture = 0;
        else if (view.FightPicture != _fightPicture)
        {
            var live = view.FightTexture;
            if (live is not null && (_fightPicture != 0 || view.CheckFightPicture()))
            {
                _fightPicture = view.FightPicture;
                Capture(Dd1Backdrop.Snapshot, live);
            }
        }
    }
}
