using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

internal sealed partial class ExpeditionViewStage
{
    private SceneShelf<Place> _shelf;
    private bool _shelved, _canMake;
    private float _shelfRests;
    private readonly Stopwatch _slice = new();
    private List<ExpeditionViewPack.Scene> _around = new();
    private (ExpeditionState, int, int, int, bool) _aroundFor;

    private sealed class Place
    {
        public SceneBytes Content;
        public GameObject Geometry;
        public readonly List<UnityEngine.Object> Owned = new();
        public readonly List<SceneMesh> Meshes = new();
        public SceneSolids Solids;
        public long Size;
        public int Parts, Order;
    }

    private static Task<Place> ReadPlace(ExpeditionViewPack.Scene scene) => Load(delegate 
    {
        var sceneBytes = PaintedReader.Place(scene.File);
        return new Place { Content = sceneBytes, Size = sceneBytes.OwnBytes, Solids = PaintedReader.SolidsOf(sceneBytes) };
    }, Path.GetFileName(scene.File));

    private bool Make(Place place)
    {
        if (!_canMake || !TryPaintShader()) return false;
        EnsureCamera();
        if (place.Content.Pictures.Count > 0)
        {
            PaintedBuilder.Upload(place.Content, place.Owned);
            return false;
        }
        if (place.Geometry == null)
        {
            place.Geometry = PaintedBuilder.New(place.Owned, _root.transform);
            place.Geometry.SetActive(false);
        }
        if (place.Parts < place.Content.Model.Primitives.Count)
        {
            PaintedBuilder.Part(place.Content, place.Parts++, place.Owned, place.Geometry.transform, ref place.Order, _paints.Plain);
            return false;
        }
        PaintedBuilder.Cache(place.Geometry, place.Meshes, place.Owned);
        place.Content = null;
        return true;
    }

    private static void Drop(Place place)
    {
        if (place.Content?.Pictures != null)
            foreach (var page in place.Content.Pictures.Values) page.Release();
        place.Content = null;
        SharedPaints.Discard(place.Owned);
    }

    private void Stock(ExpeditionState exp, ExpeditionViewPack.Scene here, ExpeditionViewPack.Scene next)
    {
        var catalog = _catalog;
        if (catalog == null || !catalog.Painted) return;
        if (_shelf == null)
        {
            _shelf = new SceneShelf<Place>(ReadPlace, Make, place2 => place2.Size,
                Drop) { Room = Math.Min(MostKept, ((long)SystemInfo.graphicsMemorySize << 20) / 8) };
        }
        var place = (exp, exp.RoomId, exp.CorridorId, exp.HeadingRoomId, _atCamp);
        if (_aroundFor != place)
        {
            _aroundFor = place;
            _around = ScenePlan.Around(_catalog, exp, _atCamp);
        }
        var wanted = _around;
        if (next != null && next != here && wanted.Count > 1 && wanted[1] != next)
        {
            wanted.Remove(next);
            wanted.Insert(Math.Min(1, wanted.Count), next);
        }
        if (Beyond(Driver.Instance) is { } room)                                 // its door may open at any moment
        {
            wanted.Remove(room);
            wanted.Insert(room == here ? 0 : Math.Min(1, wanted.Count), room);
        }
        _shelf.Want(wanted);
        bool late = here != null && here.Painted && _shelf.Get(here) == null || next != null && next.Painted
            && _shelf.Get(next) == null;
        if (!late && Time.unscaledTime < _shelfRests) return;
        using var _ = FrameTally.Time("the next places built");
        _slice.Restart();
        float most = late ? 12f : SliceMs;
        try
        {
            var instance = Driver.Instance;
            _canMake = (instance is null || instance.Phase != Phase.Embarking) && TryPaintShader();
            while (_shelf.Tick() && _canMake && _slice.Elapsed.TotalMilliseconds < (double)most)
            {
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("[expedition3d] " + _region + ": " + ex.Message + "; one scene is missing");
        }
        _shelfRests = Time.unscaledTime + Mathf.Max(0f, (float)_slice.Elapsed.TotalMilliseconds - SliceMs) * 0.004f;
    }

    private bool Show(ExpeditionViewPack.Scene scene)
    {
        var place = _shelf?.Get(scene);
        if (place == null) return false;
        _shelved = true;
        _geometry = place.Geometry;
        _geometry.SetActive(true);
        _sceneMeshes = place.Meshes;
        _solids = place.Solids;
        _hasLandscape = true;
        return true;
    }

    private void ClearShelf()
    {
        if (_shelved)
        {
            _geometry = null;
            _sceneMeshes = new List<SceneMesh>();
            _solids = null;
            _shelved = false;
        }
        _shelf?.Clear();
        _shelf = null;
        _aroundFor = default;
        _around = new List<ExpeditionViewPack.Scene>();
    }
}
