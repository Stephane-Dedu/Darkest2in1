using System;
using System.Collections.Generic;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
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
    private const string PaintedFolder = "expedition-painted";
    private const int MaxPictures = 20, SeeThrough = 2501, ExitsAfter = 300, AtTheLens = 3001;
    private const long MaxUnpacked = 419430400L;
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
        CacheMeshes(_geometry, _sceneMeshes, _resources);
        foreach (var part in _sceneMeshes)
            if (part.Turned != part.Paint && _waterMaterials.Contains(part.Paint)) _waterMaterials.Add(part.Turned);
    }

    /// <summary>The place with the party standing in it, in one picture. False: it isn't drawn this frame.</summary>
    private bool DrawPartyInScene(ExpeditionState exp, ExpeditionViewPack.Scene scene, float x, float view)
    {
        var heroes = HeroStage.Instance;
        if (_partyCameraFailed || !Plugin.HeroModels.Value || !HeroStage.Lit || heroes?.Texture == null
            || CrawlUi.PreviewCurio != null)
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
            PartyCamera.farClipPlane = 105f;
            PartyCamera.projectionMatrix = _camera.projectionMatrix;
            PartyCamera.backgroundColor = _camera.backgroundColor;
            var sceneryToParty = regionToParty
                * Matrix4x4.TRS(_geometry.transform.localPosition, _geometry.transform.localRotation,
                _geometry.transform.localScale);
            foreach (var sceneMesh in _sceneMeshes) DrawPart(sceneMesh, sceneryToParty, PartyCamera);
            DrawGates(exp, scene, regionToParty, PartyCamera);
            DrawProps(regionToParty, PartyCamera);
            DrawStars(scene, regionToParty, view, PartyCamera);
            DrawSceneCurios(exp, scene, regionToParty);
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

    private void ClearPartyScene()
    {
        ClearCurios();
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
