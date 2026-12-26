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
        public long Size;
        public int Parts, Order;
    }

    private static Task<Place> ReadPlace(ExpeditionViewPack.Scene scene) => Load(delegate 
    {
        var sceneBytes = ReadPainted(scene.File);
        var place = new Place { Content = sceneBytes };
        foreach (var current in sceneBytes.Pictures.Values) place.Size += current.Blocks.Length;
        return place;
    }, Path.GetFileName(scene.File));

    private bool Make(Place place)
    {
        if (!_canMake || !TryPaintShader()) return false;
        EnsureCamera();
        if (place.Content.Pictures.Count > 0)
        {
            UploadPicture(place.Content, place.Owned);
            return false;
        }
        if (place.Geometry == null)
        {
            place.Geometry = NewPainted(place.Owned, _root.transform);
            place.Geometry.SetActive(false);
        }
        if (place.Parts < place.Content.Model.Primitives.Count)
        {
            BuildPart(place.Content, place.Parts++, place.Owned, place.Geometry.transform, ref place.Order);
            return false;
        }
        CacheMeshes(place.Geometry, place.Meshes);
        place.Content = null;
        return true;
    }

    private static void Drop(Place place)
    {
        if (place.Content?.Pictures != null)
            foreach (var value in place.Content.Pictures.Values) TakeBack(value.Blocks);
        place.Content = null;
        foreach (var owned in place.Owned) if (owned != null) UnityEngine.Object.Destroy(owned);
        place.Owned.Clear();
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
        (ExpeditionState, int, int, int, bool) place = (exp, exp.RoomId, exp.CorridorId, exp.HeadingRoomId, _atCamp);
        var(expeditionState, num, num2, num3, flag) = _aroundFor;
        var(expeditionState2, num4, num5, num6, flag2) = place;
        if (expeditionState != expeditionState2 || num != num4 || num2 != num5 || num3 != num6 || flag != flag2)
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
        _shelf.Want(wanted);
        bool late = here != null && here.Painted && _shelf.Get(here) == null || next != null && next.Painted
            && _shelf.Get(next) == null;
        if (!late && Time.unscaledTime < _shelfRests) return;
        _slice.Restart();
        float most = late ? 12f : SliceMs;
        try
        {
            var instance = Driver.Instance;
            _canMake = ((object)instance == null || instance.Phase != Phase.Embarking) && TryPaintShader();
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
        _hasLandscape = true;
        return true;
    }

    private void ClearShelf()
    {
        if (_shelved)
        {
            _geometry = null;
            _sceneMeshes = new List<SceneMesh>();
            _shelved = false;
        }
        _shelf?.Clear();
        _shelf = null;
        _aroundFor = default;
        _around = new List<ExpeditionViewPack.Scene>();
    }
}
