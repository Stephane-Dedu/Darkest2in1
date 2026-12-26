using System; // woven
using System.Collections.Concurrent; // woven
using System.Collections.Generic; // woven
using System.Diagnostics; // woven
using System.IO; // woven
using System.Linq; // woven
using System.Reflection; // woven
using System.Security.Cryptography; // woven
using System.Threading.Tasks; // woven
using BepInEx.Configuration; // woven
using DarkestDungeon3.Core.Dungeon; // woven
using DarkestDungeon3.Core.Expedition; // woven
using DarkestDungeon3.Core.Presentation; // woven
using DarkestDungeon3.Runtime; // woven
using DarkestDungeon3.Ui; // woven
using UnityEngine; // woven
using UnityEngine.AddressableAssets; // woven
using UnityEngine.Rendering; // woven
using UnityEngine.ResourceManagement.AsyncOperations; // woven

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
        if ((object)driver == null || driver.Phase != Phase.Fighting) FightPicture = 0;
        else
        {
            if (_fightFailed) return;
            var liveFightScenery = Plugin.LiveFightScenery;
            if (liveFightScenery == null || !liveFightScenery.Value || !_painted || _geometry == null || _camera == null
                || _choice == null || exp == null || !Dd1Backdrop.ShowsPartyScene || Dd2Combat.Returning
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
                DrawGates(exp, _choice, Matrix4x4.Translate(Origin + Aside), _fightCamera);
                _fightCamera.enabled = true;
            }
            catch (Exception ex) { StopFight(ex.Message); }
        }
    }

    internal bool CheckFightPicture()
    {
        Texture live = FightTexture;
        if ((object)live == null) return false;
        var small = RenderTexture.GetTemporary(16, 6, 0, RenderTextureFormat.ARGB32);
        var read = new Texture2D(16, 6, TextureFormat.RGBA32, mipChain: false);
        var previous = RenderTexture.active;
        try
        {
            Graphics.Blit(live, small);
            RenderTexture.active = small;
            read.ReadPixels(new Rect(0f, 0f, 16f, 6f), 0, 0);
            int low = 255;
            int high = 0;
            var pixels = read.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
            {
                var pixel = pixels[i];
                int brightest = Mathf.Max(pixel.r, Mathf.Max(pixel.g, pixel.b));
                low = Mathf.Min(low, brightest);
                high = Mathf.Max(high, brightest);
            }
            if (high - low >= 8) return true;
            StopFight($"the picture came out empty ({low} to {high})");
            return false;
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
