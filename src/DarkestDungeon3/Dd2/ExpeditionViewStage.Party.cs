using System;
using System.Collections.Generic;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using DarkestDungeon3.Ui;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

internal sealed partial class ExpeditionViewStage
{
    private List<SceneMesh> _sceneMeshes = new();
    private readonly ExpeditionViewFrames _partyFrames = new();
    private readonly NativeCameraTarget _partyScreen = new();
    private RenderTexture _partyTarget;
    private int _partyRenderedAt = -2;
    private bool _partyCameraFailed;
    private Matrix4x4 _partyClip;

    private const long MostKept = 1258291200L;
    private const float SliceMs = 2.5f, HurryMs = 12f;
    /// <summary>When a thing of the place is drawn: what one sees through, so much later what comes out of the exits, and what stands close to the eye.</summary>
    internal const int SeeThrough = 2501, ExitsAfter = 300, AtTheLens = 3001;
    private const float PicturesPerSecond = 30f;

    internal Vector2? PartyContact(float rankX) => HeroStage.Instance == null ? null : OnThePage(HeroStage.Instance.WorldFloor(rankX));

    /// <summary>Where the party's last picture shows a point of the stage it stands on, on the scene's strip (1920 by 720).</summary>
    internal Vector2? OnThePage(Vector3 point)
    {
        var clip = _partyClip * new Vector4(point.x, point.y, point.z, 1);
        if (clip.w <= 0) return null;
        return new Vector2((1 + clip.x / clip.w) * 960, (1 - clip.y / clip.w) * 360);
    }
    internal Camera PartyCamera { get; private set; }

    internal Texture PartyTextureFor(ExpeditionState expedition)
    {
        if (!HeroStage.Lit || !Plugin.HeroModels.Value || _partyTarget == null || !_partyTarget.IsCreated() ||
            Time.frameCount - _partyRenderedAt > 1 || TextureFor(expedition) == null ||
            !_partyFrames.TryGetCompletedCamera(expedition, out float px, out float pf) ||
            !_frames.TryGetCompletedCamera(expedition, out float sx, out float sf)) return null;
        return px == sx && pf == sf ? _partyTarget : null;
    }

    private void CacheSceneMeshes()
    {
        PaintedBuilder.Cache(_geometry, _sceneMeshes, _resources);
        foreach (var part in _sceneMeshes)
            if (part.Turned != part.Paint && _waterMaterials.Contains(part.Paint)) _waterMaterials.Add(part.Turned);
    }

    /// <summary>The place with the party standing in it, in one picture. False: it isn't drawn this frame.</summary>
    private bool DrawPartyInScene(ExpeditionState exp, ExpeditionViewPack.Scene scene, float x, float view)
    {
        var heroes = HeroStage.Instance;
        if (_partyCameraFailed || !Plugin.HeroModels.Value || !HeroStage.Lit || heroes?.Texture == null
            || HallThings.PreviewCurio != null)
            return false;
        try
        {
            if (PartyCamera == null)
            {
                var owner = new GameObject("DD3 expedition party camera");
                owner.transform.SetParent(base.transform, worldPositionStays: false);
                try { PartyCamera = heroes.CreateExpeditionCamera(owner); }
                catch { UnityEngine.Object.Destroy(owner); throw; }
                PartyCamera.depth = _camera.depth + 1f;
                PartyCamera.cullingMask |= int.MinValue;
                PartyCamera.orthographic = false;
                PartyCamera.allowMSAA = false;
                PartyCamera.useOcclusionCulling = false;
            }
            if (_partyTarget == null)
                _partyTarget = new RenderTexture(1, 1, 24) { name = "DD3 expedition with native party" };
            if (_partyScreen.Match(PartyCamera, _partyTarget, Detail))
            {
                _partyFrames.Clear();
                _partyRenderedAt = -2;
            }
            float scale = 1920f / (100f * scene.Width);
            var floor = heroes.WorldFloor(scene.AnchorX);
            var regionToParty = Matrix4x4.TRS(floor - Vector3.right * (x * scale), Quaternion.identity,
                Vector3.one * scale);
            var relativeEye = _camera.transform.position - (Origin + Vector3.right * x);
            PartyCamera.transform.SetPositionAndRotation(floor + relativeEye * scale, _camera.transform.rotation);
            PartyCamera.nearClipPlane = Near;
            PartyCamera.farClipPlane = FarNow;
            PartyCamera.projectionMatrix = _camera.projectionMatrix;
            PartyCamera.backgroundColor = _camera.backgroundColor;
            var place = _sheet.Behind(regionToParty, PartyCamera);
            DrawPlace(place, PartyCamera);
            DrawBurning(regionToParty, PartyCamera);
            DrawGates(exp, scene, place, PartyCamera);
            DrawProps(place, PartyCamera);
            _stars.Draw(scene, regionToParty, view, PartyCamera);
            _curios.Draw(this, exp, scene, regionToParty, Apart, _paints.Plain);
            DrawRun(exp, scene, x, view, regionToParty);
            _partyFrames.Request(exp, view, _focus);
            PartyCamera.enabled = true;
            return true;
        }
        catch (Exception ex)
        {
            _partyCameraFailed = true;
            ReleasePartyCamera();
            Plugin.Log.LogWarning("[expedition3d] Native party camera: " + ex.Message);
            return false;
        }
    }

    private readonly CloseUpShot _shot = new();

    /// <summary>The camera goes in on a hero while the page asks for it in every frame.</summary>
    internal void CloseOn(in CloseView view) => _shot.Show(view);

    /// <summary>How near the camera was when it drew the party's last picture.</summary>
    internal float NearShown { get; private set; }

    /// <summary>The party's last picture, also while no new one comes for a moment.</summary>
    internal Texture ClosePicture => _partyTarget != null && _partyTarget.IsCreated() ? _partyTarget : null;

    /// <summary>A hero's light, which a close-up changes.</summary>
    internal HeroLight LightFor(uint hero, in HeroLight light) => _shot.LightFor(hero, light);

    /// <summary>The colour table of the party's picture.</summary>
    internal Texture PartyTable => _shot.Table(ColourTable);

    private readonly SceneCurios _curios = new();

    /// <summary>Whether the party's last picture shows this painted curio, and whether the pointer is on it.</summary>
    internal bool CurioAt(int tile, string id, bool used, bool interactive, Vector2 mouse, out bool hit, out Rect area) => _curios.At(tile, id, used, interactive, mouse, out hit, out area);

    private readonly DustClouds _dust = new();
    private readonly PassingShapeView _passing = new();

    /// <summary>What the party's run does: the dust of its feet, and what goes by close before the eye.</summary>
    private void DrawRun(ExpeditionState exp, ExpeditionViewPack.Scene scene, float party, float view, Matrix4x4 space)
    {
        if (!scene.Painted || Apart)
        {
            _dust.Skip();
            return;
        }
        ExpeditionMapEffects.Prepare();
        _dust.Draw(scene, _region, party, space, PartyCamera);
        _passing.Draw(exp, scene, Squares(exp), _shapeMeshes, RunsThroughGate, view, space, PartyCamera);
    }

    /// <summary>The heap on this square comes down in a cloud of dust.</summary>
    internal void Collapse(int spot)
    {
        if (TryStand(spot, out var stand) && PropIndex?.TryGet(stand.Name, out var size) == true) _dust.Fall(stand.X, size.Left, size.Right);
    }

    private void ClearPartyScene()
    {
        _curios.Clear();
        _sceneMeshes = new List<SceneMesh>();
        _partyFrames.Clear();
        _partyRenderedAt = -2;
        if (PartyCamera != null) PartyCamera.enabled = false;
    }

    private void ReleasePartyCamera()
    {
        if (PartyCamera != null)
        {
            PartyCamera.enabled = false;
            PartyCamera.targetTexture = null;
            Destroy(PartyCamera.gameObject);
            PartyCamera = null;
        }
        if (_partyTarget != null) { _partyTarget.Release(); Destroy(_partyTarget); _partyTarget = null; }
        _partyFrames.Clear();
        _partyRenderedAt = -2;
    }
}
