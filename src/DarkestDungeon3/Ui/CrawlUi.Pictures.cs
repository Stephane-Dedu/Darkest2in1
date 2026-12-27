using System;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Dd2;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>The crawl's scene as a picture, which a fight hangs behind its fighters.</summary>
internal sealed partial class CrawlUi
{
    private static bool _finerSeen, _finerFails;
    private int _fightPicture;

    /// <param name="again">The picture to paint anew, or null for a new one.</param>
    /// <param name="live">The place as the fight's own camera sees it, or null for the crawl's view of it.</param>
    public RenderTexture CaptureScene(RenderTexture again = null, Texture live = null)
    {
        var crawl = D.Crawl;
        var exp = D.Expedition;
        if (crawl == null || exp == null || Event.current.type != EventType.Repaint) return null;
        float fine = _finerFails ? 1f : FightBackdropLayout.Fineness(Screen.width, ExpeditionViewStage.PictureDetail);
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
            if (uses3D && fine > 1f && !CameOutWhole(rt, ExpeditionViewStage.Instance?.TextureFor(exp)))
            {
                _finerFails = true;
                rt.Release();
                UnityEngine.Object.Destroy(rt);
                return CaptureScene();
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

    /// <summary>Draw a part of the page into a picture of the whole window, however fine that is. Unity lays the interface out
    /// in the pixels of the picture it draws into, and only the window's own size is known to come out whole: a finer
    /// picture is put together from pieces of that size.</summary>
    private static void Paint(RenderTexture picture, Action draw)
    {
        int wide = Screen.width, high = Screen.height;
        if (picture.width == wide && picture.height == high)
        {
            PaintPiece(picture, Matrix4x4.identity, draw);
            return;
        }
        var fine = new Vector3((float)picture.width / wide, (float)picture.height / high, 1f);
        var piece = RenderTexture.GetTemporary(wide, high, 0, picture.format);
        try
        {
            for (int top = 0; top < picture.height; top += high)
                for (int left = 0; left < picture.width; left += wide)
                {
                    PaintPiece(piece, Matrix4x4.TRS(new Vector3(-left, -top, 0f), Quaternion.identity, fine), draw);
                    int w = Mathf.Min(wide, picture.width - left), h = Mathf.Min(high, picture.height - top);
                    Graphics.CopyTexture(piece, 0, 0, 0, high - h, w, h, picture, 0, 0, left, picture.height - top - h);
                }
        }
        finally { RenderTexture.ReleaseTemporary(piece); }
    }

    /// <summary>One picture of the window's size: the page through <paramref name="part"/>, in the picture's pixels.</summary>
    private static void PaintPiece(RenderTexture picture, Matrix4x4 part, Action draw)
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
            GUI.matrix = part * canvas;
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
}
