using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

internal sealed partial class ExpeditionViewStage
{
    private readonly List<SceneMesh> _gateMeshes = new();
    private readonly List<SceneMesh> _postMeshes = new();
    private readonly List<SceneMesh> _boardMeshes = new();        // up to four different ones, a way each
    private Mesh _beyondMesh, _nearMesh;
    private Material _beyondPaint, _nearPaint;
    private (ExpeditionState, int, int) _waysFor;
    private List<int> _ways = new();
    private float _viewAt, _follow, _rest;
    private bool _haveRest;
    private float _way, _wayFollow, _wayPace, _passed;
    private bool _passedArriving;
    private float _worstFrame;
    private bool _throughGate;
    private readonly List<SceneMesh> _shapeMeshes = new();
    internal bool GatesStand => _gateMeshes.Count > 0 && (_choice?.Painted ?? false);

    private void BuildGate(GateData data)
    {
        Build(data.Gate, _gateMeshes);
        Build(data.Post, _postMeshes);
        Build(data.Board, _boardMeshes);
        Build(data.Passing, _shapeMeshes);
        (_gateSolids, _postSolids, _boardSolids) = (data.GateSolids, data.PostSolids, data.BoardSolids);
        foreach (var shapeMesh in _shapeMeshes) shapeMesh.Paint.renderQueue = 3301;
        _beyondPaint = new Material(_paints.Plain) { name = "Beyond the gate" };
        _beyondPaint.SetColor("_BaseColor", Color.black);
        _beyondPaint.SetFloat("_Cull", 0f);
        _beyondMesh = new Mesh { name = "Beyond the gate" };
        _beyondMesh.vertices = new[] { new Vector3(2.38f, -9f, -19.4f), new Vector3(60f, -9f, -19.4f),
            new Vector3(2.38f, 30f, -19.4f), new Vector3(60f, 30f, -19.4f) };
        _beyondMesh.uv = new Vector2[4];
        _beyondMesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        _beyondMesh.RecalculateBounds();
        _gateAssets.Add(_beyondPaint);
        _gateAssets.Add(_beyondMesh);
        ShadeNearEnd();
        _gatesChanged = true;
        Plugin.Log.LogInfo($"[expedition3d] the gate of {_region} is up: {_gateMeshes.Count} parts{(_boardMeshes.Count > 0 ? ", with a sign" : "")}");
        void Build(SceneBytes content, List<SceneMesh> into)
        {
            if (content == null) return;
            var obj = BuildGeometry(content, _gateAssets, null);
            obj.SetActive(false);
            PaintedBuilder.Cache(obj, into, _gateAssets);
            foreach (var paint in obj.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.sharedMaterial).Distinct())
            {
                int renderQueue = paint.renderQueue;
                if (renderQueue >= SeeThrough && renderQueue < 3000) paint.renderQueue += 300;
            }
        }
    }

    // The end of the gate's wall passes right before the lens, where its paint is many times too coarse: it goes by as
    // a dark mass with lit edges, the way DD2's own foreground shapes do.
    private void ShadeNearEnd()
    {
        const float Front = -19.76f, Low = -9f, High = 30f;
        var across = new (float X, float Dark)[] { (-3.1f, 0f), (-1.7f, .88f), (1.7f, .88f), (3.1f, 0f) };
        _nearPaint = new Material(Shader.Find("Sprites/Default")) { name = "The gate at the lens", renderQueue = 3302 };
        _nearMesh = new Mesh { name = "The gate at the lens" };
        _nearMesh.vertices = across.SelectMany(p => new[] { new Vector3(p.X, Low, Front), new Vector3(p.X, High, Front) })
            .ToArray();
        _nearMesh.colors = across.SelectMany(p => Enumerable.Repeat(new Color(0f, 0f, 0f, p.Dark), 2)).ToArray();
        _nearMesh.uv = new Vector2[across.Length * 2];
        _nearMesh.triangles = Enumerable.Range(0, across.Length - 1).SelectMany(i => new[] { 0, 1, 2, 2, 1, 3 }
            .Select(corner => i * 2 + corner)).ToArray();
        _nearMesh.RecalculateBounds();
        _gateAssets.Add(_nearPaint);
        _gateAssets.Add(_nearMesh);
    }

    private void ReleaseGate()
    {
        _gateMeshes.Clear();
        _postMeshes.Clear();
        _boardMeshes.Clear();
        _shapeMeshes.Clear();
        _gateSolids = _postSolids = null;
        _boardSolids = null;
        _beyondMesh = _nearMesh = null;
        _beyondPaint = _nearPaint = null;
        _waysFor = default;
        StandStill();
    }

    internal IReadOnlyList<int> WaysOn(ExpeditionState exp)
    {
        (ExpeditionState, int, int) here = (exp, exp.RoomId, exp.CameFromCorridorId);
        var(expeditionState, num, num2) = _waysFor;
        var(expeditionState2, num3, num4) = here;
        if (expeditionState != expeditionState2 || num != num3 || num2 != num4)
        {
            _waysFor = here;
            _ways = GatePassage.WaysOn(exp);
        }
        return _ways;
    }

    private static int Squares(ExpeditionState exp) => exp.InRoom ? 0 : exp.Map.Corridor(exp.CorridorId).Tiles.Count;

    private bool Stands(ExpeditionState exp, bool ahead) =>
        !ahead || !exp.InRoom ? GatePassage.Stands(exp, ahead) : WaysOn(exp).Count > 0;

    private bool SignStands(ExpeditionState exp) => exp.InRoom && _boardMeshes.Count > 0 && WaysOn(exp).Count > 1;

    private void DrawRegionGates(ExpeditionState exp, ExpeditionViewPack.Scene scene, Matrix4x4 space, Camera cam)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            bool ahead = side > 0;
            if (!Stands(exp, ahead)) continue;
            float x = GatePassage.X(scene, Squares(exp), ahead);
            if (x - _viewAt > 24f || x - _viewAt < -16f) continue;
            var gate = space * Matrix4x4.Translate(Vector3.right * x);
            foreach (var gateMesh in _gateMeshes) DrawPart(gateMesh, gate, cam);
            Graphics.DrawMesh(_beyondMesh, ahead ? gate : (gate * Matrix4x4.Scale(new Vector3(-1f, 1f, 1f))), _beyondPaint,
                Layer, cam, 0, null, ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off, null);
            Graphics.DrawMesh(_nearMesh, gate, _nearPaint, Layer, cam, 0, null, ShadowCastingMode.Off,
                receiveShadows: false, null, LightProbeUsage.Off, null);
            if (!ahead || !SignStands(exp)) continue;
            var post = gate * Matrix4x4.Translate(new Vector3(PaintedGates.SignX, 0f, PaintedGates.SignZ));
            foreach (var postMesh in _postMeshes) DrawPart(postMesh, post, cam);
            for (int i = 0; i < WaysOn(exp).Count; i++) DrawPart(_boardMeshes[i % _boardMeshes.Count], gate * Board(i), cam);
        }
    }

    private static Matrix4x4 Board(int index) =>
        Matrix4x4.TRS(new Vector3(PaintedGates.SignX, PaintedGates.BoardY(index), PaintedGates.BoardZ),
            Quaternion.Euler(0f, 0f, PaintedGates.BoardTilt(index)), Vector3.one);

    internal bool GateOnScreen(ExpeditionState exp, bool ahead, out Rect area)
    {
        area = default;
        if (!GatesStand || _camera == null || TextureFor(exp) == null || !Stands(exp, ahead)) return false;
        float x = GatePassage.X(_choice, Squares(exp), ahead) + (ahead ? -2.15f : 2.15f);
        area = OnScreen(new Vector3(x, 0f, -2.75f), new Vector3(x, 0f, 2.75f), new Vector3(x, 5.6f, -2.75f),
            new Vector3(x, 5.6f, 2.75f));
        area = Rect.MinMaxRect(Mathf.Clamp(area.xMin, 0f, 1920f), Mathf.Clamp(area.yMin, 0f, 720f),
            Mathf.Clamp(area.xMax, 0f, 1920f), Mathf.Clamp(area.yMax, 0f, 720f));
        return area.width > 24f;
    }

    internal bool BoardOnScreen(ExpeditionState exp, int index, out Rect area, out float tilt)
    {
        area = default;
        tilt = -PaintedGates.BoardTilt(index);
        if (!GatesStand || _camera == null || TextureFor(exp) == null || !SignStands(exp)) return false;
        var middle = new Vector3(GatePassage.X(_choice, 0, ahead: true) + PaintedGates.SignX, PaintedGates.BoardY(index), PaintedGates.BoardZ);
        area = OnScreen(middle + new Vector3(-1.025f, -0.28f, 0f), middle + new Vector3(1.025f, -0.28f, 0f),
            middle + new Vector3(-1.025f, 0.28f, 0f), middle + new Vector3(1.025f, 0.28f, 0f));
        return true;
    }

    private Rect OnScreen(params Vector3[] points)
    {
        var low = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        var high = -low;
        foreach (var point in points)
        {
            var uv = _camera.WorldToViewportPoint(Origin + point);
            var pixel = new Vector2(uv.x * 1920f, (1f - uv.y) * 720f);
            low = Vector2.Min(low, pixel);
            high = Vector2.Max(high, pixel);
        }
        return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
    }

    private bool RunsThroughGate => _crossing != null && _throughGate;
    private float LeftFor => Time.unscaledTime - _crossStart;
    private float ArrivedFor => _arrivedAt < 0f ? 0f : Time.unscaledTime - _arrivedAt;

    private void StandStill()
    {
        _follow = (_passed = 0f);
        _haveRest = (_throughGate = false);
        HeroStage.TurnedBack = 0f;
    }

    private void SetOff(ExpeditionState exp, int corridor, int room, float pace)
    {
        _throughGate = GatesStand;
        if (_throughGate)
        {
            bool ahead = GatePassage.Ahead(exp, corridor, room);
            float cover = GatePassage.Cover(_choice.IsHall, ahead);
            _way = GatePassage.X(_choice, Squares(exp), ahead) - _rest - (ahead ? cover : -cover);
            _wayFollow = _follow;
            _wayPace = pace * _choice.Width / 1920f;
            _follow = (_passed = 0f);
            _passedArriving = false;
            _worstFrame = 0f;
        }
    }

    private float Move(ExpeditionState exp, ExpeditionViewPack.Scene scene, float rest, bool settle)
    {
        float dt = Time.unscaledDeltaTime;
        float view = 0f;
        float party = 0f;
        bool through = RunsThroughGate && !settle;
        if (settle || !_haveRest || through && !_arriving) _follow = 0f;
        else _follow = GatePassage.Follow(_follow, rest - _rest, Mathf.Min(dt, 0.1f));
        _rest = rest;
        _haveRest = true;
        if (through)
        {
            if (_arriving && !_passedArriving) _way = rest - GatePassage.X(scene, Squares(exp), ahead: false);
            if (_arriving) (view, party) = GatePassage.Arrive(ArrivedFor, _way, scene.IsHall);
            else (view, party) = GatePassage.Leave(LeftFor, _way, _wayFollow, _wayPace);
            if (_passedArriving == _arriving) HeroStage.WalkDistancePixels += (party - _passed) * 1920f / scene.Width;
            _passed = party;
            _passedArriving = _arriving;
            _worstFrame = Mathf.Max(_worstFrame, dt);
        }
        HeroStage.TurnedBack = through && !_arriving ? GatePassage.TurnedBack(LeftFor, _way) : 0f;
        _viewAt = rest + _follow + view;
        return rest + party;
    }

    internal bool Moves(ExpeditionState exp) => IsCrossing(exp) || _follow != 0f;

    internal float RunningIn
    {
        get
        {
            if (!RunsThroughGate || !_arriving || _choice == null) return 0f;
            return GatePassage.ArrivingPace(ArrivedFor, _choice.IsHall) * 1920f / _choice.Width;
        }
    }

    internal float ViewPixels => _choice == null ? 0f : _viewAt * 1920f / _choice.Width;
    internal bool AtGate => RunsThroughGate;

    internal bool MayWalk(ExpeditionState exp)
    {
        if (RunsThroughGate && Arriving(exp) && !exp.InRoom && _arrivedAt >= 0f)
            return RunningIn <= (HeroStage.Instance?.WalkingSpeedLimit ?? 640f);
        return false;
    }

    internal float Marks(ExpeditionState exp)
    {
        if (IsCrossing(exp) && _throughGate) return GatePassage.Marks(LeftFor, _arriving ? ArrivedFor : -1f);
        return 1f;
    }

    private void TellPassage(ExpeditionState exp)
    {
        if (_throughGate && _arriving && !(_arrivedAt < 0f) && !(ArrivedFor < 1f))
        {
            Plugin.Log.LogInfo($"[gate] into {Path.GetFileNameWithoutExtension(_choice?.File)}: away in {_handoverAt - _crossStart:0.00} s, "
                + $"the next place {(_arrivedAt - _handoverAt) * 1000f:0} ms later, worst frame {_worstFrame * 1000f:0} ms");
        }
    }
}
