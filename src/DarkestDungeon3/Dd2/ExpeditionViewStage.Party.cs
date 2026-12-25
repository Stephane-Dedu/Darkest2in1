using System;
using System.Collections.Generic;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

internal sealed partial class ExpeditionViewStage
{
    private readonly List<(Mesh Mesh, Material Paint, Matrix4x4 Local)> _sceneMeshes = new();
    private readonly ExpeditionViewFrames _partyFrames = new();
    private readonly NativeCameraTarget _partyScreen = new();
    private RenderTexture _partyTarget;
    private int _partyRenderedAt = -2;
    private bool _partyCameraFailed;
    private Matrix4x4 _partyClip;

    internal Vector2? PartyContact(float rankX)
    {
        if (HeroStage.Instance == null) return null;
        var point = HeroStage.Instance.WorldFloor(rankX);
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
        var toScene = _geometry.transform.worldToLocalMatrix;
        foreach (var part in _geometry.GetComponentsInChildren<MeshFilter>())
            _sceneMeshes.Add((part.sharedMesh, part.GetComponent<MeshRenderer>().sharedMaterial,
                toScene * part.transform.localToWorldMatrix));
    }

    private void DrawPartyInScene(ExpeditionState exp, ExpeditionViewPack.Scene scene, float x)
    {
        var heroes = HeroStage.Instance;
        if (_partyCameraFailed || !Plugin.HeroModels.Value || !HeroStage.Lit || heroes?.Texture == null ||
            Ui.CrawlUi.PreviewCurio != null) return;
        try
        {
            if (PartyCamera == null)
            {
                var owner = new GameObject("DD3 expedition party camera");
                owner.transform.SetParent(transform, false);
                try { PartyCamera = heroes.CreateExpeditionCamera(owner); }
                catch { Destroy(owner); throw; }
                PartyCamera.depth = _camera.depth + 1;
                PartyCamera.cullingMask |= 1 << Layer;
                PartyCamera.orthographic = false;
                PartyCamera.allowMSAA = false;
                PartyCamera.useOcclusionCulling = false;
            }
            if (_partyTarget == null)
            {
                _partyTarget = new RenderTexture(1, 1, 24) { name = "DD3 expedition with native party" };
            }
            if (_partyScreen.Match(PartyCamera, _partyTarget))
            {
                _partyFrames.Clear();
                _partyRenderedAt = -2;
            }

            // Submit the scenery in the existing animated party's world space. The actors, their
            // lights and their skeletons stay in place. Both sets of geometry use the same depth buffer.
            float scale = CorridorSceneryLayout.ViewWidth / (HeroStage.PixelsPerUnit * scene.Width);
            Vector3 floor = heroes.WorldFloor(scene.AnchorX);
            var regionToParty = Matrix4x4.TRS(floor - Vector3.right * (x * scale),
                Quaternion.identity, Vector3.one * scale);
            var relativeEye = _camera.transform.position - (Origin + Vector3.right * x);
            PartyCamera.transform.SetPositionAndRotation(floor + relativeEye * scale,
                _camera.transform.rotation);
            PartyCamera.nearClipPlane = Near;
            PartyCamera.farClipPlane = Far;
            PartyCamera.projectionMatrix = _camera.projectionMatrix;
            PartyCamera.backgroundColor = _camera.backgroundColor;
            var sceneryToParty = regionToParty * Matrix4x4.TRS(_geometry.transform.localPosition,
                _geometry.transform.localRotation, _geometry.transform.localScale);
            foreach (var part in _sceneMeshes)
                Graphics.DrawMesh(part.Mesh, sceneryToParty * part.Local, part.Paint, Layer, PartyCamera, 0, null,
                    ShadowCastingMode.Off, false, null, LightProbeUsage.Off, null);
            DrawGates(exp, scene, regionToParty, PartyCamera);
            DrawSceneCurios(exp, scene, regionToParty);
            _partyFrames.Request(exp, x, _focus);
            PartyCamera.enabled = true;
        }
        catch (Exception error)
        {
            _partyCameraFailed = true;
            ReleasePartyCamera();
            Plugin.Log.LogWarning("[expedition3d] Native party camera: " + error.Message);
        }
    }

    private void ClearPartyScene()
    {
        ClearCurios();
        _sceneMeshes.Clear();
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
