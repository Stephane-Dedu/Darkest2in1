using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

internal sealed partial class ExpeditionViewStage
{
    private bool _painted, _paintedRoad;
    private sealed class GateData
    {
        internal SceneBytes Frame, Leaf, Horizon, Lanterns, Threshold, Trail, Road, Gate, Post, Board, Passing;
        internal SceneSolids GateSolids, PostSolids;
        internal List<SceneSolids> BoardSolids;

        /// <summary>Nobody builds it any more: the pages it was read for go back.</summary>
        internal void GiveBack()
        {
            foreach (var part in new[] { Trail, Road, Gate, Post, Board, Passing })
            {
                if (part?.Pictures == null) continue;
                foreach (var page in part.Pictures.Values) page.Release();
                part.Pictures.Clear();
            }
        }
    }
    private bool _doubleGate, _outdoors, _hasEntryLamp;

    // The four native entry models share this exact lamppost. Transform only
    // that mesh and its light, never the road, flank geometry or party.
    private const string EntryPost = "tex--6199875122563621423";
    private static readonly Vector3 LampBase = new(-1.34f, 0, -.045f);
    private static readonly Vector3 LampCore = new(-.86612f, 3.05712f, -.16226f);
    private const float TallScale = 1.41f;

    // At a fork the rear hero hides the left lamp. Raise the same landmark
    // on both sides of this specific room endpoint, even on a return.
    private bool TallLamp(ExpeditionState exp, Corridor corridor, int roomId)
    {
        if (!_hasEntryLamp || !_twoWay || !OnRoad) return false;
        var room = exp.Map.Room(roomId);
        return room.CorridorIds.Count > 1 && ExpeditionPassage.RoomAnchor(exp.Map, room, corridor.Id) < 400f;
    }

    private static float EntryWidth(int count) => count > 3 ? Mathf.Min(1, 2.34f / (count - 1)) : 1;
    private static Vector3 LampLift => (TallScale - 1) * (LampCore - LampBase);

    internal bool OverRaisedLamp(ExpeditionState exp, int hall, Vector2 cursor, out Rect hit)
    {
        hit = default;
        if (!exp.InRoom || _choice == null || _choice.IsHall || _camera == null || TextureFor(exp) == null)
            return false;
        var corridor = exp.Map.Corridor(hall);
        if (!TallLamp(exp, corridor, exp.RoomId)) return false;
        var lamp = LampCore + LampLift;
        lamp.x *= EntryWidth(exp.Map.Room(exp.RoomId).CorridorIds.Count);
        var point = Origin + new Vector3(GateX(exp, _choice, corridor, exp.RoomId), 0, GateDepth) + lamp;
        var uv = _camera.WorldToViewportPoint(point);
        if (uv.z <= 0) return false;
        // Join the bulb hit area to the existing entrance without leaving a dead strip.
        float top = (1 - uv.y) * 720f - 43;
        hit = new Rect(uv.x * 1920f - 43, top, 86, Mathf.Max(86, 300 - top));
        return hit.Contains(cursor);
    }

    private const float Jamb = 1.65f;
    private Task<GateData> _gateRead;
    private readonly List<(Mesh Mesh, Material Material, Matrix4x4 Local)> _horizonParts = new();
    private readonly List<UnityEngine.Object> _gateAssets = new();
    private readonly List<(Mesh Mesh, Material Material, Matrix4x4 Local, int Side)> _gateParts = new();
    private ExpeditionState _crossing;
    private int _crossHall, _crossRoom;
    private bool _fromRoom, _arriving, _gatesChanged;
    private float _crossStart, _arrivedAt = -1, _handoverAt;
    private float ThresholdSeconds => _outdoors ? .26f : .14f;
    private RenderTexture _previousSide;
    private MaterialPropertyBlock _lanternGlow;
    private const float NightfallSeconds = 0.55f;

    private void LoadGates(string folder, string region)
    {
        string path = Path.Combine(folder, "Expedition3D", region, "passage");
        bool painted = _painted;
        _gateRead = Load(delegate 
        {
            if (painted)
            {
                var gateData = ReadPaintedGates(region);
                if (gateData != null) return gateData;
            }
            if (HasRoad(region))
            {
                var sceneBytes = RegionArt(region, "travel.gltf", ApproachFolder);
                if (sceneBytes != null) sceneBytes.TwoWay = true;
                var gateData2 = new GateData { Trail = RegionArt(region, "entry.gltf", CrossingFolder),
                    Road = sceneBytes ?? RegionArt(region, "travel.gltf", CrossingFolder),
                    Horizon = RegionArt(region, "skyline.gltf", ApproachFolder)
                    ?? RegionArt(region, "skyline.gltf", CrossingFolder) };
                if (gateData2.Trail != null && gateData2.Road != null && gateData2.Horizon != null) return gateData2;
            }
            var gateData3 = new GateData { Trail = RegionArt(region, "trail.gltf", "expedition-trails") };
            if (gateData3.Trail != null) return gateData3;
            gateData3.Threshold = RegionArt(region, "threshold.gltf", "expedition-detail");
            if (gateData3.Threshold == null)
            {
                string text = Path.Combine(path, "leaf.gltf");
                string text2 = Path.Combine(path, "frame.gltf");
                if (!File.Exists(text) || !File.Exists(text2)) return (GateData)null;
                gateData3.Frame = ReadScene(text2);
                gateData3.Leaf = ReadScene(text);
            }
            gateData3.Lanterns = RegionArt(region, "lanterns.gltf");
            string text3 = Path.Combine(folder, "Expedition3D", region, "horizon.gltf");
            if (File.Exists(text3)) gateData3.Horizon = ReadScene(text3);
            return gateData3;
        }, region + " doorway");
    }

    private void ReceiveGate()
    {
        if (_gateRead == null || !_gateRead.IsCompleted) return;
        var data = _gateRead.Result;
        bool more = false;
        try
        {
            more = data?.Gate != null && !UploadPicture(data.Gate, _gateAssets);
            if (more || data == null) return;
            if (data.Gate != null)
            {
                BuildGate(data);
                return;
            }
            if (data.Road != null) CacheRoad(data.Road);
            _outdoors = data.Trail != null;
            _doubleGate = data.Threshold != null;
            var array = new SceneBytes[] { data.Trail, data.Threshold, data.Frame, data.Leaf, data.Lanterns };
            foreach (var content in array)
            {
                if (content == null) continue;
                var root = BuildGeometry(content, _gateAssets, null);
                root.SetActive(false);
                var componentsInChildren = root.GetComponentsInChildren<MeshRenderer>(true);
                foreach (var renderer in componentsInChildren)
                {
                    string name = renderer.sharedMaterial.name;
                    if (content == data.Trail && name == EntryPost) _hasEntryLamp = true;
                    if (content.Painted)
                    {
                        int renderQueue = renderer.sharedMaterial.renderQueue;
                        if (renderQueue > 2500 && renderQueue < 3000) renderer.sharedMaterial.renderQueue += 300;
                    }
                    int side = content == data.Leaf || name.StartsWith("Left.", StringComparison.Ordinal) ? -1
                        : (name.StartsWith("Right.", StringComparison.Ordinal) ? 1 : 0);
                    _gateParts.Add((renderer.GetComponent<MeshFilter>().sharedMesh, renderer.sharedMaterial,
                        root.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix, side));
                }
            }
            if (data.Horizon != null)
            {
                var background = BuildGeometry(data.Horizon, _gateAssets, null);
                background.SetActive(false);
                var componentsInChildren = background.GetComponentsInChildren<MeshRenderer>(true);
                foreach (var renderer2 in componentsInChildren)
                {
                    _horizonParts.Add((renderer2.GetComponent<MeshFilter>().sharedMesh, renderer2.sharedMaterial,
                        background.transform.worldToLocalMatrix * renderer2.transform.localToWorldMatrix));
                }
            }
            _gatesChanged = true;
            string kind = OnRoad ? "Native road"
                : (_outdoors ? "Open trail" : (_doubleGate ? "Double gate" : "Hinged gate"));
            Plugin.Log.LogInfo("[expedition3d] " + kind + " ready for " + _region);
        }
        catch (Exception ex) { ReleaseGates(); Plugin.Log.LogWarning("[expedition3d] Regional gate: " + ex.Message); }
        finally
        {
            if (!more) _gateRead = null;
        }
    }

    internal bool HasGates(ExpeditionState exp) =>
        (_gateParts.Count > 0 || GatesStand) && !_atCamp && TextureFor(exp) != null;

    internal bool BeginPassage(ExpeditionState exp, int corridor, int room, float pace)
    {
        if (!HasGates(exp) || room < 0 || corridor < 0) return false;
        ClearCrossing();
        _crossing = exp;
        _fromRoom = exp.InRoom;
        _crossHall = corridor;
        _crossRoom = room;
        var edge = exp.Map.Corridor(corridor);
        _reverseRoad = _twoWay && (_fromRoom ? (room == edge.RoomB) : (room == edge.RoomA));
        _crossStart = Time.unscaledTime;
        _roadRendered = false;
        SetOff(exp, corridor, room, pace);
        var next = BehindTheGate(exp);
        if (next != null && !next.Painted)
        {
            _sceneRead.Request(next);
            _sceneRead.TryTake(out var _);
        }
        return true;
    }

    private ExpeditionViewPack.Scene BehindTheGate(ExpeditionState exp) =>
        _fromRoom ? _catalog?.Cast(exp)?.Hall(_crossHall).Place
            : _catalog?.Cast(exp)?.Room(_crossRoom).Place;

    internal bool IsCrossing(ExpeditionState exp) => ReferenceEquals(_crossing, exp) && exp != null;
    internal bool Arriving(ExpeditionState exp) => IsCrossing(exp) && _arriving;

    // Called immediately before the canonical map mutation, while the outgoing frame is still valid.
    internal void CrossThreshold(ExpeditionState exp)
    {
        if (!IsCrossing(exp) || _arriving) return;
        var last = TextureFor(exp);
        if (last != null)
        {
            _previousSide = RenderTexture.GetTemporary(last.width, last.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(last, _previousSide);
        }
        _arriving = true;
        _handoverAt = Time.unscaledTime;
    }

    internal Texture Outgoing(ExpeditionState exp, out float opacity)
    {
        if (_throughGate)
        {
            opacity = 1f;
            if (!Arriving(exp) || !(_arrivedAt < 0f)) return null;
            return _previousSide;
        }
        if (IsCrossing(exp) && OnRoad && _roadRendered && _roadTarget != null && _roadTarget.IsCreated())
        {
            opacity = RoadOpacity;
            return _roadTarget;
        }
        opacity = _arrivedAt < 0 ? 1 : 1 - ExpeditionPassage.Ease((Time.unscaledTime - _arrivedAt) / ThresholdSeconds);
        return Arriving(exp) ? _previousSide : null;
    }

    internal void CancelPassage() => ClearCrossing();
    private void ClearCrossing()
    {
        if (_crossing != null && !_arriving) _sceneRead.Request(null);
        _gatesChanged = true;
        if (_roadCamera != null) _roadCamera.enabled = false;
        _crossing = null;         _arriving = (_throughGate = false);
_arrivedAt = -1;
        HeroStage.TurnedBack = 0f;
        if (_previousSide != null) { RenderTexture.ReleaseTemporary(_previousSide); _previousSide = null; }
    }

    private void TickPassage(ExpeditionState exp)
    {
        if (_crossing == null) return;
        if (exp != _crossing || Driver.Instance.Phase != Phase.Crawling || FadedMemory.Here(exp) || _arriving
            && (exp.InRoom == _fromRoom || (exp.InRoom ? (exp.RoomId != _crossRoom) : (exp.CorridorId != _crossHall))))
            ClearCrossing();
        else if (_arriving)
        {
            if (_arrivedAt < 0f && TextureFor(exp) != null) _arrivedAt = Time.unscaledTime;
            TellPassage(exp);
            if (_arrivedAt >= 0f && Time.unscaledTime - _arrivedAt >= ArrivalTime || Time.unscaledTime - _handoverAt > 3f)
                ClearCrossing();
        }
    }

    private (float HingeDegrees, float Approach) GatePose()
    {
        if (OnRoad)
        {
            float approach = _arriving ? (ArrivalTime + ApproachTime - RoadSeconds) / .64f : RoadSeconds / .66f;
            return (0, ExpeditionPassage.Ease(approach));
        }
        float t = _arriving ? (_arrivedAt < 0 ? 0 : (Time.unscaledTime - _arrivedAt - ThresholdSeconds) /
            (ExpeditionPassage.ArrivalSeconds - ThresholdSeconds))
            : (Time.unscaledTime - _crossStart) / ExpeditionPassage.ApproachSeconds;
        if (_outdoors) return (0, ExpeditionPassage.Ease(_arriving ? 1 - t : t));
        var pose = ExpeditionPassage.Pose(t, _arriving);
        if (!_doubleGate) return pose;
        // Complete the long part of the dolly earlier so the last metres
        // feel like walking through the lit passage on both sides.
        float step = pose.Approach;
        return (pose.HingeDegrees, step + .55f * step * (1 - step));
    }

    private static float GateX(ExpeditionState exp, ExpeditionViewPack.Scene scene, Corridor c, int room)
    {
        if (exp.InRoom) return scene.Start + (ExpeditionPassage.RoomAnchor(exp.Map, exp.Map.Room(exp.RoomId), c.Id)
            - scene.AnchorX) * scene.Width / 1920;
        bool ahead = room == exp.HeadingRoomId;
        bool reverse = exp.HeadingRoomId != c.RoomB;
        return scene.ViewX(room == c.RoomA ? 0 : c.Tiles.Count - 1, c.Tiles.Count, reverse, 0)
            + ((ahead ? 1680 : 240) - scene.AnchorX) * scene.Width / 1920;
    }

    internal float PartyVisibility(ExpeditionState exp)
    {
        if (!IsCrossing(exp) || !_throughGate)
        {
            if (!IsCrossing(exp)) return 1f;
            return 1f - ExpeditionPassage.Ease((GatePose().Approach - 0.15f) / 0.26f);
        }
        return (_arriving ? (!(_arrivedAt < 0f)) : (LeftFor < GatePassage.LeaveSeconds(_way))) ? 1 : 0;
    }

    /// <summary>The party has come out of a gate and walks into its new place, whole and in view.</summary>
    private bool CameOut => _throughGate && _arriving && _arrivedAt >= 0f;

    // Keep the projecting Sprawl lamps behind the actors in the shared depth buffer.
    private float GateDepth => _outdoors ? 2.15f : _doubleGate ? 1.79f : _region == "dd2_city" ? 2.35f : 1.1f;

    private float PassageCamera(ExpeditionState exp, ExpeditionViewPack.Scene scene,
        ref Vector3 eye, ref Vector3 aim)
    {
        if (!IsCrossing(exp) || _throughGate) return 0f;
        float t = GatePose().Approach;
        float gate = GateX(exp, scene, exp.Map.Corridor(_crossHall), _crossRoom);
        if (_outdoors)
        {
            // Keep the surrounding landscape in frame, even at closest approach.
            // At the cut both lenses project the lamp and its footing identically.
            var marker = Origin + new Vector3(gate, 1.53f, GateDepth);
            aim = Vector3.Lerp(aim, marker, t * (2 - t));
            eye = Vector3.Lerp(eye, marker + new Vector3(0, 1, -9.7f), t);
            eye.x = Mathf.Lerp(eye.x, marker.x, .35f * t);
            return t;
        }
        // Lead the dolly with the gaze. Both lenses meet at the same point relative
        // to the hinge, regardless of party position or which map edge was selected.
        var centre = Origin + new Vector3(gate, _doubleGate ? 1.94f : 1.49f, GateDepth);
        float pan = t * (2 - t);
        aim = Vector3.Lerp(aim, centre, pan);
        // Enter the shadow of the lintel. At handover both cameras see the
        // same recessed vault, independent of the outgoing room's framing.
        var stop = _doubleGate ? new Vector3(0, .013f, -1.15f) : new Vector3(0, .28f, -5.9f);
        eye = Vector3.Lerp(eye, centre + stop, t);
        eye.x = Mathf.Lerp(eye.x, centre.x, .68f * t);
        return t;
    }

    private void DrawGates(ExpeditionState exp, ExpeditionViewPack.Scene scene, Matrix4x4 space, Camera cam)
    {
        if (_atCamp || cam == null) return;
        if (GatesStand) DrawRegionGates(exp, scene, space, cam);
        else
        {
            if (_gateParts.Count == 0) return;
            var landscape = space * Matrix4x4.TRS(_geometry.transform.localPosition, Quaternion.identity,
                _geometry.transform.localScale);
            if (!_hasLandscape)
            {
                foreach (var p in _horizonParts)
                {
                    Graphics.DrawMesh(p.Mesh, landscape * p.Local, p.Material, Layer, cam, 0, null, ShadowCastingMode.Off,
                        receiveShadows: false, null, LightProbeUsage.Off, null);
                }
            }
            if (exp.InRoom)
            {
                var room = exp.Map.Room(exp.RoomId);
                {
                    foreach (var id in room.CorridorIds) Submit(exp.Map.Corridor(id), room.Id);
                    return;
                }
            }
            var c = exp.Map.Corridor(exp.CorridorId);
            Submit(c, c.RoomA);
            Submit(c, c.RoomB);
        }
        void Submit(Corridor corridor, int endpoint)
        {
            float x = GateX(exp, scene, corridor, endpoint);
            float angle = IsCrossing(exp) && _crossHall == corridor.Id && _crossRoom == endpoint ? GatePose().HingeDegrees : 0;
            // Both views of an endpoint use its room's actual spacing. Avoid
            // overlapping frames on rooms with four or more connections.
            int count = exp.Map.Room(endpoint).CorridorIds.Count;
            bool tall = TallLamp(exp, corridor, endpoint);
            float width = _paintedRoad ? 1f
                : (OnRoad ? EntryWidth(count) : (_doubleGate && count > 3 ? (1.98f / (float)(count - 1)) : 1f));
            var gate = space * Matrix4x4.TRS(new Vector3(x, 0, GateDepth), Quaternion.identity, new Vector3(width, 1, 1));
            Matrix4x4 Swing(int side)
            {
                if (angle == 0) return gate;
                var pin = Vector3.right * (_doubleGate ? side * Jamb : ExpeditionPassage.HingeX);
                // Outward swing clears the tapered reveal. The legacy single
                // leaf still opens away from the party around its original pin.
                float yaw = _doubleGate ? side * angle : angle;
                return gate * Matrix4x4.Translate(pin) * Matrix4x4.Rotate(Quaternion.Euler(0, yaw, 0))
                    * Matrix4x4.Translate(-pin);
            }
            var left = Swing(-1);
            var right = _doubleGate ? Swing(1) : gate;
            float phase = Time.unscaledTime * 6.4f + corridor.Id * 2.3f;
            float light = .94f + .11f * Mathf.Sin(phase) + .065f * Mathf.Sin(phase * 2.43f);
            foreach (var p in _gateParts)
            {
                bool glow = p.Material.name is "Halo" or "Painted.Halo" or "Painted.Pool";
                if (glow)
                {
                    _lanternGlow ??= new MaterialPropertyBlock();
                    var tint = p.Material.GetColor("_Color");
                    tint.a *= light;
                    _lanternGlow.SetColor("_Color", tint);
                }
                var pose = p.Side == 0 ? gate : p.Side < 0 ? left : right;
                if (tall)
                {
                    if (glow) pose *= Matrix4x4.Translate(LampLift);
                    else if (p.Material.name == EntryPost)
                        pose *= Matrix4x4.TRS((1 - TallScale) * LampBase, Quaternion.identity, Vector3.one * TallScale);
                }
                Graphics.DrawMesh(p.Mesh, pose * p.Local, p.Material, Layer, cam, 0, glow ? _lanternGlow : null,
                    ShadowCastingMode.Off, false, null, LightProbeUsage.Off, null);
            }
        }
    }

    private void ReleaseGates()
    {
        ReleaseRoadCamera();
        ReleaseGate();
        _roadFailed = false;
        _roadParts.Clear();
        _twoWay = (_reverseRoad = (_paintedRoad = false));
        ClearCrossing(); _gateParts.Clear(); _horizonParts.Clear();
        _gateRead?.ContinueWith(read => { if (read.Status == TaskStatus.RanToCompletion) read.Result?.GiveBack(); else _ = read.Exception; }, TaskScheduler.Default);
        _gateRead = null;
        _hasEntryLamp = _doubleGate = _outdoors = false;
        SharedPaints.Discard(_gateAssets);
    }
}

