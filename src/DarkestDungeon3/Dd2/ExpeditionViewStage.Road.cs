using System;
using System.Collections.Generic;
using System.IO;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

internal sealed partial class ExpeditionViewStage
{
    // An independent stretch of road shares the region's original skyline.
    // The side cameras remain free to finish the destination while the selected
    // path is on screen. No fixture, tile, encounter or movement cost is added.
    private bool _twoWay, _reverseRoad;
    private static Vector3 RoadOrigin => Origin + Vector3.right * 400;
    private readonly List<SceneMesh> _roadParts = new();
    private readonly NativeCameraTarget _roadScreen = new();
    private Camera _roadCamera;
    private RenderTexture _roadTarget;
    private bool _roadRendered, _roadFailed;
    private bool OnRoad => _roadParts.Count != 0 && !_roadFailed;
    internal float ApproachTime
    {
        get
        {
            if (!_throughGate)
            {
                if (!OnRoad) return 0.82f;
                return 1.28f;
            }
            return GatePassage.LeaveSeconds(_way) + 0.05f;
        }
    }
    private float ArrivalTime
    {
        get
        {
            if (!_throughGate)
            {
                if (!OnRoad) return 0.7f;
                return 1.12f;
            }
            return 1f;
        }
    }

    private Color RoadSky => _region switch
    {
        "dd2_city" => new Color32(166, 68, 38, 255),
        "dd2_farm" => new Color32(177, 136, 68, 255),
        "dd2_forest" => new Color32(89, 131, 137, 255),
        _ => new Color32(100, 154, 149, 255)
    };

    private void CacheRoad(SceneBytes model)
    {
        _twoWay = model.TwoWay;
        _paintedRoad = model.Painted;
        var lamps = _twoWay && _region == "dd2_city" ? KitBuilder.VaultLamps(model) : null;
        var obj = BuildGeometry(model, _gateAssets, null, null, lamps);
        obj.SetActive(false);
        PaintedBuilder.Cache(obj, _roadParts, _gateAssets);
    }

    // Measurements from the original road meshes. Follow the underpass ramp
    // and the crown of the bridge instead of flying through either surface.
    private static float Deck(string region, float z) => region switch
    {
        "dd2_city" => -2.78f * ExpeditionPassage.Ease((25 - Mathf.Abs(z)) / 15),
        "dd2_farm" => .99f * Mathf.Max(0, Mathf.Sin(z * Mathf.PI / 20)),
        _ => 0
    };

    private (Vector3 Eye, Vector3 Aim) RoadPose(string region, float t)
    {
        if (_paintedRoad)
        {
            var(e, a) = PaintedScenery.Road(t, -6f, 12f);
            return (Eye: new Vector3(e.Item1, e.Item2, e.Item3), Aim: new Vector3(a.Item1, a.Item2, a.Item3));
        }
        var (start, end) = region switch
        {
            "dd2_city" => (-19f, 6.45f),
            "dd2_farm" => (-3.75f, 13.4f),
            "dd2_forest" => (-16.5f, 6.5f),
            _ => (-17f, 7.4f)
        };
        if (_twoWay)
        {
            (start, end) = region switch
            {
                "dd2_city" => (-15.3f, 15.3f),
                "dd2_farm" => (-1f, 21f),
                "dd2_forest" => (-13f, 13f),
                _ => (-9f, 19f)
            };
            if (_reverseRoad) t = 1 - t;
        }
        float direction = _reverseRoad ? -1 : 1;
        float z = Mathf.Lerp(start, end, t);
        float x = .39f * Mathf.Sin((t - .18f) * Mathf.PI * 1.35f);
        return (new Vector3(x, 2.13f + Deck(region, z), z),
            new Vector3(x * .42f, 1.66f + Deck(region, z + 5 * direction), z + 7 * direction));
    }

    private float RoadSeconds => !_arriving ? Mathf.Min(ApproachTime, Time.unscaledTime - _crossStart)
        : ApproachTime + (_arrivedAt < 0 ? 0 : Mathf.Max(0, Time.unscaledTime - _arrivedAt));

    private float RoadOpacity => ExpeditionPassage.Ease((RoadSeconds - .24f) / .32f)
        * ExpeditionPassage.Ease((ApproachTime + ArrivalTime - RoadSeconds - .21f) / .31f);

    private void DrawRoad(ExpeditionState exp)
    {
        if (!IsCrossing(exp) || !OnRoad) return;
        try
        {
            if (_roadCamera == null)
            {
                var go = new GameObject("DD3 regional road lens");
                go.transform.SetParent(transform, false);
                _roadCamera = go.AddComponent<Camera>();
                _roadCamera.enabled = false;
                _roadCamera.clearFlags = CameraClearFlags.SolidColor;
                _roadCamera.cullingMask = 1 << Layer;
                _roadCamera.allowMSAA = false;
                _roadCamera.useOcclusionCulling = false;
                _roadCamera.nearClipPlane = Near;
                _roadCamera.farClipPlane = Far;
                _roadCamera.depth = -25;
                PaintRenderer.Use(go);
                _roadTarget = new RenderTexture(1, 1, 24) { name = "DD3 3D adjoining road" };
            }
            if (_roadScreen.Match(_roadCamera, _roadTarget, Detail)) _roadRendered = false;
            float t = Mathf.Clamp01((RoadSeconds - .22f) / (ApproachTime + ArrivalTime - .42f));
            var (eye, aim) = RoadPose(_region, t);
            _roadCamera.backgroundColor = RoadSky;
            _roadCamera.transform.SetPositionAndRotation(RoadOrigin + eye, Quaternion.LookRotation(aim - eye));
            float w = Near * .78f, h = w * .375f;
            _roadCamera.projectionMatrix = Matrix4x4.Frustum(-w, w, -h, h, Near, Far);
            var origin = Matrix4x4.Translate(RoadOrigin);
            foreach (var roadPart in _roadParts) DrawPart(roadPart, origin, _roadCamera);
            // Only turn the distant scenery and fog bands. Keep the actual
            // bridge, piers, arches and their light sources fixed on the route.
            float centre = _region == "dd2_farm" ? 10 : _region == "dd2_coast" ? 5 : 0;
            var horizon = !_reverseRoad ? origin : Matrix4x4.TRS(RoadOrigin + Vector3.forward * (2 * centre),
                Quaternion.Euler(0, 180, 0), Vector3.one);
            foreach (var p in _horizonParts)
            {
                Graphics.DrawMesh(p.Mesh, horizon * p.Local, p.Material, Layer, _roadCamera, 0, null, ShadowCastingMode.Off,
                    receiveShadows: false, null, LightProbeUsage.Off, null);
            }
            _roadCamera.enabled = true;
        }
        catch (Exception e)
        {
            _roadFailed = true;
            ReleaseRoadCamera();
            Plugin.Log.LogWarning("[expedition3d] Road camera unavailable: " + e.Message);
        }
    }

    private void ReleaseRoadCamera()
    {
        if (_roadCamera != null)
        {
            _roadCamera.enabled = false;
            _roadCamera.targetTexture = null;
            Destroy(_roadCamera.gameObject);
        }
        if (_roadTarget != null) { _roadTarget.Release(); Destroy(_roadTarget); }
        _roadTarget = null;
        _roadCamera = null;
        _roadRendered = false;
    }
}
