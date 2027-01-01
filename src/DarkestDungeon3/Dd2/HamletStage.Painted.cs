using System;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

internal sealed partial class HamletStage
{
    private static bool _paintedRefused;
    private bool _paintedWanted;
    private readonly PaintedScene _paintedTown = new("painted town", "Hamlet", mostPages: 24, mostBytes: 482344960L, mostCorners: 1200000, drift: 3f);

    private static readonly Vector2[] Around = { Vector2.zero, new Vector2(-9f, 0f), new Vector2(9f, 0f),
        new Vector2(0f, -9f), new Vector2(0f, 9f) };

    private (Vector2 Point, Vector3 Eye, string Id) _picked;

    private PaintedTown Town => (PaintedTown)_paintedTown.Manifest;

    private bool BeginPainted()
    {
        _painted = false;
        _paintedWanted = Plugin.PaintedScenery?.Value ?? false;
        if (!_paintedWanted || _paintedRefused || !SystemInfo.SupportsTextureFormat(TextureFormat.BC7)) return false;
        string packs = ExpeditionViewStage.PaintedRoot;
        try
        {
            if (!PackFiles.Exists(Path.Combine(packs, PaintedTown.Folder, PaintedTown.Manifest))) return false;
        }
        catch (Exception ex) { RefusePainted(ex.Message); return false; }
        _painted = true;
        _camera.nearClipPlane = 4f;
        _camera.farClipPlane = 1200f;
        _camera.cullingMask = int.MinValue;
        _camera.backgroundColor = new Color(0.1f, 0.075f, 0.07f);
        _paintedTown.Begin(_root, () =>
        {
            var town = PaintedTown.Load(packs) ?? throw new FileNotFoundException("The painted town has no manifest");
            var model = GltfModel.Load(Path.Combine(packs, PaintedTown.Folder, PaintedTown.Scene));
            AcademyHouse.Build(town, model);
            return (town, model);
        });
        Plugin.Log.LogInfo("[hamlet 3d] loading the painted town");
        return true;
    }

    private static void RefusePainted(string why)
    {
        _paintedRefused = true;
        Plugin.Log.LogWarning("[hamlet 3d] painted town: " + why + "; building it the earlier way");
    }

    private bool PaintedChoiceChanged() => (Plugin.PaintedScenery?.Value ?? false) != _paintedWanted;

    private bool AdvancePainted()
    {
        if (!_paintedTown.Advance()) return false;
        var town = Town;
        Houses = town.Services.Keys.ToArray();
        foreach (var house in _paintedTown.Places)
        {
            var box = town.Services[house.Key];
            var building = new Building { Id = house.Key };
            building.Bounds.SetMinMax(PaintedScene.At(box.Min) + Origin, PaintedScene.At(box.Max) + Origin);
            building.Renderers.AddRange(house.Value);
            _buildings.Add(building);
        }
        if (_buildings.Count != Houses.Count)
            throw new InvalidDataException("no picture of " + string.Join(", ", Houses.Where(s => _buildings.All(b => b.Id != s))));
        var (red, green, blue) = town.SmokeColour;
        foreach (var top in town.Smoke) AddChimneySmoke(_root, PaintedScene.At(top), PaintedScene.Layer, new Color(red, green, blue, 0.2f));
        _paintedTown.Animate(0f);
        Plugin.Log.LogInfo($"[hamlet 3d] painted town: {_paintedTown.Told}, {town.Smoke.Count} chimneys, {_paintedTown.Crows} crows in "
            + $"{Time.unscaledTime - _started:0.0} s; target {_texture.width}x{_texture.height}/{_texture.graphicsFormat}");
        return true;
    }

    private string PickPainted(Vector2 point)
    {
        var eye = _camera.transform.localPosition;
        if (point == _picked.Point && eye == _picked.Eye) return _picked.Id;
        _picked = (Point: point, Eye: eye, Id: FindPainted(point));
        return _picked.Id;
    }

    private string FindPainted(Vector2 point)
    {
        foreach (var offset in Around)
            if (_paintedTown.At(_camera, point.x + offset.x, point.y + offset.y) is { } id) return id;
        return null;
    }

    private Vector2? VisiblePainted(string id)
    {
        foreach (var face in Town.Faces[id])
        {
            var p = _camera.WorldToViewportPoint(PaintedScene.At(face) + Origin);
            var point = new Vector2(p.x * 1920f, (1f - p.y) * 1080f);
            if (point.x > 120f && point.x < 1540f && point.y > 100f && point.y < 950f && FindPainted(point) == id)
                return point;
        }
        return null;
    }

    private void ClearPainted()
    {
        _paintedTown.Clear();
        _painted = false;
        _picked = default;
    }
}
