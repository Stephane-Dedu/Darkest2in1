using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Rendering;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace DarkestDungeon3.Dd2;

internal sealed partial class ExpeditionViewStage : MonoBehaviour
{
    internal static ExpeditionViewStage Instance { get; private set; }
    internal static readonly Vector3 Origin = new(30000f, 30000f, 0);
    internal const int Layer = 31;
    /// <summary>The painted skies stand 120 away. With 105 they and the farthest skyline were cut off, and the plain colour behind
    /// everything stood in for them.</summary>
    internal const float Near = .18f, Far = 140f;
    private readonly List<UnityEngine.Object> _resources = new();
    private readonly List<Material> _waterMaterials = new();
    private readonly ExpeditionViewFrames _frames = new();
    private string _directory, _region;
    private Task<ExpeditionViewPack> _catalogLoad;
    private ExpeditionViewPack _catalog;
    private ExpeditionViewPack.Scene _choice;
    private Texture2D _plate;
    private ExpeditionPanorama _panorama;
    private int _plateTiles;
    private bool _plateMirror, _plateFailed, _mirrored;
    private readonly ExpeditionSceneRead<SceneBytes> _sceneRead =
        new(scene => Load(() => KitReader.Place(scene.File), Path.GetFileName(scene.File)));
    private SceneBytes _pendingUpload;
    private Camera _camera;
    private RenderTexture _target;
    private bool _partyAlone;
    private readonly SceneColours _colours = new();

    /// <summary>The colour table the painted places and the party on the road are finished with.</summary>
    internal Texture ColourTable => _colours.MenuTable;
    private GameObject _root, _geometry;
    private int _inspectFrame = -100;
    private float _focus;
    private bool _hasLandscape;

    /// <summary>Where the party stands along the place.</summary>
    internal float ViewX { get; private set; }

    private const float ComingPatience = 10f, ShadeSeconds = 0.4f;
    private float _comingSince = -1f;
    private bool _wantPainted, _atCamp, _nightfall;
    private ExpeditionViewPack.Scene _next;

    private void Awake()
    {
        Instance = this;
        SharedPaints.Tick();
        RenderPipelineManager.endCameraRendering += OnCameraEnded;
    }

    private void OnDestroy()
    {
        RenderPipelineManager.endCameraRendering -= OnCameraEnded;
        ResetCatalog();
        _dust.Release();
        _farewell.Release();
        _colours.Dispose();
        _shot.Dispose();
        if (Instance == this) Instance = null;
    }

    internal void Inspect() => _inspectFrame = Time.frameCount;

    private readonly LastSight _farewell = new();
    internal Texture Farewell => _farewell.Picture;

    /// <summary>Call it before the expedition ends, while the place still stands.</summary>
    internal void KeepFarewell(ExpeditionState exp) => _farewell.Keep((TextureFor(exp) ?? FightTexture) as RenderTexture);

    internal Texture TextureFor(ExpeditionState exp)
    {
        return _target != null && _target.IsCreated() && PaintedPacks.Scenery(exp?.Quest) == _region && _frames.CanPresent(exp) && !FadedMemory.Here(exp)
            ? _target : null;
    }

    /// <summary>The place is up, even if its camera has not drawn it yet: the dark holds for that frame, not a flat painting.</summary>
    internal bool PlaceStands => _geometry != null && !_plateFailed;

    internal bool WaitingForBattleScene(Driver driver)
    {
        var exp = driver?.Expedition;
        if (Plugin.Expedition3D?.Value != true || exp?.Quest == null || driver.Crawl == null ||
            PaintedPacks.Scenery(exp.Quest) != _region || FadedMemory.Here(exp))
            return false;
        if (TextureFor(exp) != null)
        {
            Corridor corridor = exp.InRoom ? null : driver.Crawl.CurrentCorridor;
            if (_choice != null)
            {
                return !_frames.ShowsSettledView(exp, _choice, corridor?.Tiles.Count ?? 0, corridor != null
                    && exp.HeadingRoomId != corridor.RoomB, driver.SettledSlide);
            }
            return false;
        }
        var scene = SceneHere(exp);
        return scene != null && (scene != _choice || !_plateFailed);
    }

    internal float Shade { get; private set; }

    private readonly Starfield _stars = new();
    private readonly AncestorImages _images = new();

    /// <summary>How far the Shambler's dark has spread over the place, 0 to 1.</summary>
    internal float Void => _stars.Void;

    /// <summary>He is on his way, and the place is there for it to happen in. A fight waits for it.</summary>
    internal bool StarsComing(Driver driver) => _painted && _geometry != null && _stars.Coming(driver);

    /// <summary>The stars have a light of their own, and so has an altar of the past: the dying torch darkens them no further.</summary>
    internal float TorchOver(float light) => Mathf.Lerp(Mathf.Lerp(light, 75f, _stars.Sky), 80f, _beyond ? 1f : _past);

    internal bool SceneComing(Driver driver)
    {
        if (!ScenePending(driver))
        {
            _comingSince = -1f;
            return false;
        }
        if (_comingSince < 0f) _comingSince = Time.unscaledTime;
        return Time.unscaledTime - _comingSince < ComingPatience;
    }

    private bool ScenePending(Driver driver)
    {
        var exp = driver?.Expedition;
        var expedition3D = Plugin.Expedition3D;
        if (expedition3D == null || !expedition3D.Value || exp?.Quest == null || driver.Crawl == null
            || FadedMemory.Here(exp) || IsCrossing(exp))
            return false;
        if (PaintedPacks.Scenery(exp.Quest) != _region || _catalogLoad != null)
        {
            if (RegionalScenery.For(PaintedPacks.Scenery(exp.Quest)) != null)
                return !string.IsNullOrWhiteSpace(Plugin.NativeRoomSceneryPath?.Value);
            return false;
        }
        if (_painted && _gateRead != null && !_plateFailed) return true;
        var scene = SceneHere(exp);
        if (scene != null)
        {
            if (scene == _choice)
            {
                if (_geometry == null) return !_plateFailed;
                return false;
            }
            return !(Burning && _shelf?.Get(scene) != null);        // it is there this very frame: no dark in between
        }
        return false;
    }

    internal ExpeditionViewPack.Scene ActiveHall(ExpeditionState exp) =>
        _choice is { IsHall: true } && TextureFor(exp) != null ? _choice : null;

    internal ExpeditionViewPack.FloorFrame? FloorFrameFor(ExpeditionState exp, Corridor corridor)
    {
        if (_choice == null || !_frames.TryGetCompletedCamera(exp, out float x, out float focus))
            return null;
        bool reverse = corridor != null && exp.HeadingRoomId != corridor.RoomB;
        return new ExpeditionViewPack.FloorFrame(_choice, corridor?.Tiles.Count ?? 0, reverse, x, focus);
    }

    internal HeroLight LightAt(float px)
    {
        if (_geometry == null || _choice is not { HasLight: true }) return HeroLight.None;
        var light = _choice.LightAt(ViewX, px, _mirrored);
        if (_atCamp) light = light.Burning(HeroLight.Flicker(Time.unscaledTime));
        if (Void > 0f) light = HeroLight.Mix(light, Starfield.Light, Void);
        if (_past > 0f) light = HeroLight.Mix(light, PastLight, _past);
        return light.Scaled(LightStrength);
    }

    // Beside the Sprawl's pyre a steel harness came out as gold.
    private const float FigureColour = 0.6f, FigureLamps = 0.75f;

    /// <summary>The place's light as it falls on whoever stands there.</summary>
    internal HeroLight LightOnFigure(float px) => LightAt(px).Calm(FigureColour, FigureLamps);

    internal static float LightStrength => Mathf.Clamp(Plugin.SceneLight?.Value ?? 1f, 0f, 2f);

    internal string ShownPlace(Driver driver)
    {
        var exp = driver?.Expedition;
        if (exp == null || _choice == null || _region == null || Shade > 0f || string.IsNullOrEmpty(_choice.File))
            return null;
        string name = _region + "-" + (_painted ? "" : "earlier-")
            + (_beyond ? "beyond-" : "") + (_atCamp ? "camp" : Path.GetFileNameWithoutExtension(_choice.File));
        if (driver.Phase == Phase.Fighting)
        {
            if (!Dd1Backdrop.ShowsPartyScene || !(Dd2Combat.CoverAlpha <= 0f)) return null;
            return name + (_stars.Sky >= 1f ? "-stars" : _past >= 1f ? "-past" : "") + "-fight";
        }
        if (driver.Phase != Phase.Crawling) return null;
        if (RunsThroughGate) return null;
        if (IsCrossing(exp))
        {
            if (!OnRoad || !_roadRendered) return null;
            return _region + "-road";
        }
        if (!(TextureFor(exp) != null)) return null;
        if (Void > 0f) return _stars.Sky < 1f ? null : name + "-stars";
        if (_past > 0f) return null;
        return name;
    }

    private void OnCameraEnded(ScriptableRenderContext _, Camera camera)
    {
        if (camera == _roadCamera)
        {
            _colours.Finish(_roadTarget);
            _roadRendered = true;
            return;
        }
        if (camera == _fightCamera && camera != null)
        {
            _colours.Finish(camera.targetTexture);
            if (camera.targetTexture == _higher) AboveFight = _higher;
            else FightPicture++;
            return;
        }
        if (camera == PartyCamera && _geometry != null)
        {
            _partyClip = camera.projectionMatrix * camera.worldToCameraMatrix;
            _partyFrames.Complete();
            if (_partyAlone) _frames.CompleteElsewhere();
            _partyAlone = false;
            _curios.Finished();
            _partyRenderedAt = Time.frameCount;
            NearShown = _shot.On ? _shot.View.Near : 0f;
        }
        if (camera != _camera || _geometry == null) return;
        KeepPicture(_target);
        _colours.Finish(_target);
        _frames.Complete();
    }

    private void LateUpdate()
    {
        SharedPaints.Tick();
        if (_roadCamera != null) _roadCamera.enabled = false;
        if (PartyCamera != null) PartyCamera.enabled = false;
        var driver = Driver.Instance;
        var exp = driver?.Expedition;
        if (driver?.Phase is Phase.Hamlet or Phase.Embarking or Phase.Off) _farewell.Release();
        _stars.Tick(driver, exp, _painted, stands: _geometry != null, _paints.Plain);
        TickPast(driver);
        DrawFight(driver, exp);
        Shade = driver?.Phase is not (Phase.Crawling or Phase.Fighting) ? 0f : SceneComing(driver) ? 1f
            : Mathf.MoveTowards(Shade, _nightfall ? 1f : 0f,
                Mathf.Min(0.1f, Time.unscaledDeltaTime) / (_nightfall ? NightfallSeconds : ShadeSeconds));
        string folder = Plugin.NativeRoomSceneryPath?.Value;
        string region = PaintedPacks.Scenery(exp?.Quest);
        if (Plugin.Expedition3D?.Value != true || string.IsNullOrWhiteSpace(folder) || RegionalScenery.For(region) == null ||
            driver.Phase is not (Phase.Embarking or Phase.Crawling or Phase.Fighting))
        {
            if (_directory != null) ResetCatalog();
            _sceneRead.TryTake(out _);
            return;
        }
        bool wantPainted = Plugin.PaintedScenery?.Value ?? false;
        if (_directory != folder || _region != region || _wantPainted != wantPainted)
        {
            ResetCatalog();
            _directory = folder;
            _region = region;
            _wantPainted = wantPainted;
            bool painted = (_painted = PaintedPacks.Has(region));
            _catalogLoad = Load(() => PaintedReader.Catalog(folder, region, painted), region);
            LoadGates(folder, region);
        }
        var catalogLoad = _catalogLoad;
        if (_catalogLoad is { IsCompleted: true })
        {
            _catalog = _catalogLoad.GetAwaiter().GetResult();
            _catalogLoad = null;
            _painted = _catalog?.Painted ?? false;
        }
        if (driver.Phase == Phase.Embarking)
        {
            _colours.Ready();
            if (_catalogLoad == null && exp.Map != null)
            {
                Stock(exp, null, null);
                TickProps(exp, hurry: true);
            }
        }
        TickPassage(exp);
        DrawRoad(exp);
        // EnterDoor can start a fight before the destination room has rendered its first frame.
        bool battleSnapshot = driver.Phase == Phase.Fighting && Dd1Backdrop.WantsSnapshot;
        bool inFight = battleSnapshot || _shot.InFight(driver);
        if ((driver.Phase != Phase.Crawling && !inFight) || driver.Crawl == null || _catalogLoad != null || FadedMemory.Here(exp))
        {
            if (_camera != null) _camera.enabled = false;
            return;
        }
        TickCamp(driver, exp);
        var corridor = exp.InRoom ? null : driver.Crawl.CurrentCorridor;
        var look = LookHere(exp, _atCamp);
        var scene = look.Place;
        Texture2D plate = null;
        if (scene == null)
        {
            var plan = RegionalScenery.For(region);
            var painting = exp.InRoom ? RegionSceneryArt.RoomChoice(plan, exp.Seed, driver.Crawl.CurrentRoom)
                : corridor == null ? null : RegionSceneryArt.CorridorChoice(plan, exp.Seed, corridor.Id);
            if (painting != null && (!exp.InRoom || RegionSceneryArt.PrivateRoom(painting.FileName)) &&
                RegionSceneryArt.RoomAlpha(painting.FileName) >= .999f)
            {
                plate = RegionSceneryArt.RoomTextureFor(painting.FileName);
                int tiles = corridor?.Tiles.Count ?? 0;
                if (plate != null && (_panorama == null || plate != _plate || _plateTiles != tiles ||
                    _plateMirror != painting.Mirror || _panorama.Scene.IsHall == exp.InRoom))
                {
                    _plate = plate;
                    _plateTiles = tiles;
                    _plateMirror = painting.Mirror;
                    _panorama = new ExpeditionPanorama(painting.FileName, plate.width, plate.height, tiles, !exp.InRoom, painting.Mirror);
                }
                if (plate != null) scene = _panorama.Scene;
            }
        }
        if (scene != _choice)
        {
            ReleaseScene();
            _choice = scene;
            _plateFailed = false;
            if (plate == null && (scene == null || !scene.Painted)) _sceneRead.Request(scene);
        }
        Stock(exp, scene, _nightfall ? _next : (IsCrossing(exp) && !_arriving ? BehindTheGate(exp) : null));
        TickProps(exp, hurry: Shade >= 1f);
        _images.Tick(exp, _choice, _viewAt);
        if (scene != null && scene.Painted && _geometry == null && !_plateFailed)
        {
            try
            {
                var gateRead = _gateRead;
                if (gateRead != null && gateRead.IsCompleted && TryPaintShader()) ReceiveGate();
                if (_gateRead == null && Show(scene))
                    Plugin.Log.LogInfo("[expedition3d] " + region + ": " + Path.GetFileName(scene.File) + " ready");
                else
                {
                    var shelf = _shelf;
                    if (shelf != null && shelf.Failed(scene)) _plateFailed = true;
                }
            }
            catch (Exception ex)
            {
                _plateFailed = true;
                Plugin.Log.LogWarning("[expedition3d] " + region + ": " + ex.Message + "; retaining painted scenery");
            }
        }
        if ((!IsCrossing(exp) || _arriving) && _sceneRead.TryTake(out var content2))
        {
            _pendingUpload = content2;
            if (content2 == null) _plateFailed = true;
        }
        if (_pendingUpload != null || plate != null && _geometry == null && !_plateFailed)
        {
            try
            {
                if (TryPaintShader())
                {
                    var loaded = _pendingUpload;
                    _pendingUpload = null;
                    EnsureCamera();
                    if (plate != null) _geometry = KitBuilder.Panorama(plate, _panorama, _paints.Plain, _resources, _root.transform);
                    else UploadScene(loaded);
                    CacheSceneMeshes();
                    Plugin.Log.LogInfo("[expedition3d] " + region + ": " + Path.GetFileName(scene.File) + " ready");
                }
            }
            catch (Exception ex2)
            {
                _plateFailed = true;
                ReleaseScene();
                ReleaseCamera();
                Plugin.Log.LogWarning("[expedition3d] " + region + ": " + ex2.Message + "; retaining painted scenery");
            }
        }
        if (_geometry == null || scene == null) return;
        ReceiveGate();
        try
        {
            if (_partyScreen.Match(_camera, _target, Detail)) _frames.Clear();
        }
        catch (Exception ex3)
        {
            _plateFailed = true;
            ReleaseScene();
            ReleaseCamera();
            Plugin.Log.LogWarning("[expedition3d] " + region + ": " + ex3.Message + "; retaining painted scenery");
            return;
        }
        if (!_frames.Tracks(exp)) { _focus = 0; _inspectFrame = -100; }
        bool reverse = corridor != null && exp.HeadingRoomId != corridor.RoomB;
        // Walking back through a hall turns it round, and so does the deal of the region's places over the map.
        bool mirror = plate == null && (reverse && scene.IsHall) != look.Turned;
        bool directionChanged = _mirrored != mirror;
        _mirrored = mirror;
        _times = corridor == null || plate != null ? 1 : scene.Times(corridor.Tiles.Count);
        _geometry.transform.localScale = new Vector3(mirror ? -1 : 1, 1, 1);
        _geometry.transform.localPosition = Vector3.right * ExpeditionPassage.SceneryX(0, scene.Start, scene.End, mirror);
        // Combat can start during a step. Render the encounter square on the very first snapshot frame,
        // including held-walk carry, even if loading consumes the remaining snapshot wait.
        bool freezeHall = inFight && corridor != null && scene.IsHall;
        float party = Move(exp, scene, scene.ViewX(exp.TileIndex, corridor?.Tiles.Count ?? 0, reverse, freezeHall
            ? driver.SettledSlide : driver.SceneSlide), inFight);
        float x = _viewAt;
        _focus = freezeHall ? 0f : Mathf.MoveTowards(_focus, _inspectFrame >= Time.frameCount - 2 ? 1f : 0f,
            Mathf.Min(.1f, Time.unscaledDeltaTime) / .32f);
        ViewX = party;
        int waterFrame = _waterMaterials.Count == 0 ? 0 : ExpeditionWater.Frame(Time.unscaledTime);
        bool dark = Void > 0f || _past > 0f || Burning;
        bool moved = _frames.Request(exp, x, _focus, waterFrame) || IsCrossing(exp) || _gatesChanged || directionChanged || dark || _keep || AltarGlows || _images.Moves(_choice, _viewAt)
            || _shot.Tick(ColourTable);
        _gatesChanged = false;
        if (moved)
        {
            SetCamera(scene, x);
            if (_waterMaterials.Count > 0)
            {
                var offset = ExpeditionWater.Offset(waterFrame);
                foreach (var material in _waterMaterials)
                    material.SetTextureOffset("_BaseMap", new Vector2(offset.U, offset.V));
            }
        }
        // The party's own picture shows the whole place. While the view moves with a walking party, the picture without
        // it would only be drawn to be covered: it waits until the view rests, or until somebody asks for it (a fight,
        // a gate the party disappears in).
        bool covers = !battleSnapshot && (!IsCrossing(exp) || CameOut) && PartyTextureFor(exp) != null;
        bool withParty = !battleSnapshot && DrawPartyInScene(exp, scene, party, x);
        _partyAlone = moved && covers && withParty && !_keep;
        bool redraw = !_partyAlone && (moved || _frames.Behind);
        // The place's own objects know nothing of the dark, nor of standing there more than once: then their parts are drawn one by one.
        bool byHand = dark || Endless;
        if (_geometry.activeSelf == byHand) _geometry.SetActive(!byHand);
        if (redraw)
        {
            var place = _sheet.Behind(Matrix4x4.Translate(Origin), _camera);
            if (byHand) DrawPlace(place, _camera);
            DrawBurning(Matrix4x4.Translate(Origin), _camera);
            DrawGates(exp, scene, place, _camera);
            DrawProps(place, _camera);
            _stars.Draw(scene, Matrix4x4.Translate(Origin), x, _camera);
        }
        _camera.enabled = redraw;
    }

    private static Task<T> Load<T>(Func<T> reader, string label) where T : class => Task.Run(() =>
    {
        try { return reader(); }
        catch (Exception e) { Plugin.Log.LogWarning($"[expedition3d] {label}: {e.Message}; retaining painted scenery"); return null; }
    });

    private readonly PaintShaders _paints = new();

    /// <summary>All there is to paint with is there: the place can be built.</summary>
    private bool TryPaintShader() => _colours.Ready() && _paints.Ready();

    private void EnsureCamera()
    {
        if (!(_camera != null))
        {
            _root = new GameObject("DD3 expedition geometry");
            _root.transform.SetParent(base.transform, worldPositionStays: false);
            _root.transform.position = Origin;
            var cameraObject = new GameObject("DD3 expedition camera");
            cameraObject.transform.SetParent(_root.transform, worldPositionStays: false);
            _camera = cameraObject.AddComponent<Camera>();
            _camera.enabled = false;
            _camera.clearFlags = CameraClearFlags.Color;
            _camera.cullingMask = int.MinValue;
            var camera = _camera;
            bool allowHDR = (_camera.allowMSAA = false);
            camera.allowHDR = allowHDR;
            _camera.nearClipPlane = Near;
            _camera.farClipPlane = Far;
            _camera.depth = -24f;
            PaintRenderer.Use(cameraObject);
            _target = new RenderTexture(1, 1, 24) { name = "DD3 Expedition 3D" };
            _partyScreen.Match(_camera, _target, Detail);
        }
    }

    private void SetCamera(ExpeditionViewPack.Scene scene, float x)
    {
        var anchor = Origin + new Vector3(x, 0, 0);
        var offset = ExpeditionViewPack.EyeOffset(_focus);
        var eye = anchor + new Vector3(offset.X, offset.Y, offset.Z);
        float neutralDistance = Vector3.Distance(eye, anchor);
        float approach = PassageCamera(Driver.Instance.Expedition, scene, ref eye, ref anchor);
        float width = Mathf.Lerp(scene.Width / neutralDistance, .94f, approach) * Near;
        float horizontal = Mathf.Lerp(scene.AnchorX / CorridorSceneryLayout.ViewWidth, .5f, approach);
        float vertical = Mathf.Lerp(40f / 720f, .5f, approach);
        _shot.Aim(scene, x, ref eye, ref anchor, ref width, ref horizontal, ref vertical);
        float height = width * .375f;
        _camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(anchor - eye));
        _camera.projectionMatrix = Matrix4x4.Frustum(-width * horizontal, width * (1 - horizontal),
            -height * vertical, height * (1 - vertical), Near, FarNow);
        _camera.farClipPlane = FarNow;
        uint ambient = RegionalScenery.For(_region).Ambient;
        _camera.backgroundColor = OnRoad ? RoadSky : new Color32((byte)(ambient >> 16), (byte)(ambient >> 8), (byte)ambient, 255);
    }

    private GameObject BuildGeometry(SceneBytes content, List<UnityEngine.Object> owned, Transform parent, Dictionary<byte[], Texture2D> surfaces = null, List<Vector3> lamps = null) =>
        content.Painted ? PaintedBuilder.Build(content, owned, parent, _paints.Plain) : KitBuilder.Build(content, _region, _paints, owned, parent, _waterMaterials, surfaces, lamps);

    private void UploadScene(SceneBytes content)
    {
        var surfaces = new Dictionary<byte[], Texture2D>();
        _geometry = BuildGeometry(content, _resources, _root.transform, surfaces);
        if (content.Landing != null)
            BuildGeometry(content.Landing, _resources, _geometry.transform, surfaces);
        if (content.Landscape == null) return;
        BuildGeometry(content.Landscape, _resources, _geometry.transform, surfaces);
        _hasLandscape = true;
    }

    private void ReleaseScene()
    {
        ClearPartyScene();
        _stars.Clear();
        _frames.Clear(); _focus = 0; _inspectFrame = -100; _sceneRead.Request(null); _pendingUpload = null;
        _haveRest = false;
        _follow = 0f;
        if (_camera != null) _camera.enabled = false;
        if (_geometry != null)
        {
            _geometry.SetActive(false);
            if (!_shelved && !_resources.Contains(_geometry)) UnityEngine.Object.Destroy(_geometry);
        }
        _geometry = null;
        _shelved = false;
        _hasLandscape = false;
        _waterMaterials.Clear();
        SharedPaints.Discard(_resources);
    }

    private void ReleaseCamera()
    {
        ClearShelf();
        ReleasePartyCamera();
        ReleaseFight();
        if (_target != null) { _target.Release(); Destroy(_target); }
        if (_root != null) { _root.SetActive(false); Destroy(_root); }
        _camera = null; _target = null; _root = null;
    }

    private void ResetCatalog()
    {
        _stars.Release();
        ReleaseHalo();
        ReleaseBeyond();
        _images.Release();
        ReleaseGates();
        ReleaseScene();
        ReleaseCamera();
        LeaveCamp();
        ClearProps();
        _paints.Release();
        _directory = null; _region = null; _choice = null; _catalog = null;
        _plate = null; _panorama = null;
        _catalogLoad = null;
    }
}
