using System;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

internal sealed partial class ExpeditionViewStage
{
    private static readonly Vector3 Aside = Vector3.right * 2000f;
    private readonly NativeCameraTarget _fightScreen = new();
    private Camera _fightCamera;
    private RenderTexture _fightTarget;
    private float _fightNext;
    private bool _fightFailed;
    internal int FightPicture { get; private set; }

    internal Texture FightTexture =>
        FightPicture <= 0 || !(_fightTarget != null) || !_fightTarget.IsCreated() ? null : _fightTarget;

    private void DrawFight(Driver driver, ExpeditionState exp)
    {
        if (_fightCamera != null) _fightCamera.enabled = false;
        if (driver is null || driver.Phase != Phase.Fighting) FightPicture = 0;
        else
        {
            if (_fightFailed) return;
            var liveFightScenery = Plugin.LiveFightScenery;
            if (liveFightScenery == null || !liveFightScenery.Value || !_painted || _geometry == null || _camera == null
                || _choice == null || exp == null || !Dd1Backdrop.ShowsPartyScene || Dd2Combat.Returning || ClosesInFight(driver)
                || Time.unscaledTime < _fightNext)
                return;
            _fightNext = Time.unscaledTime + 1f / 30f;
            try
            {
                if (_fightCamera == null)
                {
                    var owner = new GameObject("DD3 expedition fight camera");
                    owner.transform.SetParent(base.transform, worldPositionStays: false);
                    _fightCamera = owner.AddComponent<Camera>();
                    _fightCamera.enabled = false;
                    _fightCamera.clearFlags = CameraClearFlags.Color;
                    _fightCamera.cullingMask = int.MinValue;
                    _fightCamera.allowMSAA = false;
                    _fightCamera.useOcclusionCulling = false;
                    _fightCamera.depth = _camera.depth;
                    ConfigureUrp(owner);
                    _fightTarget = new RenderTexture(1, 1, 24) { name = "DD3 expedition behind a fight" };
                }
                _fightScreen.Match(_fightCamera, _fightTarget, Detail);
                _fightCamera.transform.SetPositionAndRotation(_camera.transform.position + Aside,
                    _camera.transform.rotation);
                _fightCamera.nearClipPlane = _camera.nearClipPlane;
                _fightCamera.farClipPlane = _camera.farClipPlane;
                _fightCamera.projectionMatrix = _camera.projectionMatrix;
                _fightCamera.backgroundColor = _camera.backgroundColor;
                var space = Matrix4x4.Translate(Aside) * _geometry.transform.localToWorldMatrix;
                foreach (var sceneMesh in _sceneMeshes) DrawPart(sceneMesh, space, _fightCamera);
                DrawChips(Matrix4x4.Translate(Origin + Aside), _fightCamera);
                DrawGates(exp, _choice, Matrix4x4.Translate(Origin + Aside), _fightCamera);
                DrawProps(Matrix4x4.Translate(Origin + Aside), _fightCamera);
                DrawStars(_choice, Matrix4x4.Translate(Origin + Aside), _viewAt, _fightCamera);
                _fightCamera.enabled = true;
            }
            catch (Exception ex) { StopFight(ex.Message); }
        }
    }

    internal bool CheckFightPicture()
    {
        Texture live = FightTexture;
        if (live is null) return false;
        var seen = Glance(live, new Rect(0f, 0f, 1f, 1f));
        float low = Mathf.Min(seen), high = Mathf.Max(seen);
        if (high - low >= 8f / 255f) return true;
        StopFight($"the picture came out empty ({low * 255f:0} to {high * 255f:0})");
        return false;
    }

    /// <summary>How light a part of a picture is at 16 by 6 points, from 0 to 1. The game waits for the graphics card.</summary>
    internal static float[] Glance(Texture picture, Rect part)
    {
        const int Across = 16, Down = 6;
        var small = RenderTexture.GetTemporary(Across, Down, 0, RenderTextureFormat.ARGB32);
        var read = new Texture2D(Across, Down, TextureFormat.RGBA32, mipChain: false);
        var previous = RenderTexture.active;
        try
        {
            Graphics.Blit(picture, small, part.size, part.position);
            RenderTexture.active = small;
            read.ReadPixels(new Rect(0f, 0f, Across, Down), 0, 0);
            return Array.ConvertAll(read.GetPixels32(), p => Mathf.Max(p.r, Mathf.Max(p.g, p.b)) / 255f);
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(small);
            UnityEngine.Object.Destroy(read);
        }
    }

    internal void StopFight(string why)
    {
        _fightFailed = true;
        ReleaseFight();
        Plugin.Log.LogWarning("[expedition3d] moving scenery behind a fight: " + why + "; the fight keeps a still picture");
    }

    private void ReleaseFight()
    {
        FightPicture = 0;
        if (_fightCamera != null)
        {
            _fightCamera.enabled = false;
            _fightCamera.targetTexture = null;
            UnityEngine.Object.Destroy(_fightCamera.gameObject);
            _fightCamera = null;
        }
        if (_fightTarget != null)
        {
            _fightTarget.Release();
            UnityEngine.Object.Destroy(_fightTarget);
            _fightTarget = null;
        }
    }
}
