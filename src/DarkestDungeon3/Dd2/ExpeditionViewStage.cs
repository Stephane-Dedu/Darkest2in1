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
    private static readonly Vector3 Origin = new(30000f, 30000f, 0);
    private const int Layer = 31;
    /// <summary>The painted skies stand 120 away. With 105 they and the farthest skyline were cut off, and the plain colour behind
    /// everything stood in for them.</summary>
    private const float Near = .18f, Far = 140f;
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
        new(scene => Load(() => ReadStage(scene.File), Path.GetFileName(scene.File)));
    private SceneBytes _pendingUpload;
    private Shader _paintShader, _vertexPaint;
    private AsyncOperationHandle<Shader> _vertexPaintHandle;
    private AsyncOperationHandle<Shader> _paintHandle;
    private Camera _camera;
    private RenderTexture _target;
    private bool _partyAlone;
    private readonly SceneColours _colours = new();

    /// <summary>The colour table the painted places and the party on the road are finished with.</summary>
    internal Texture ColourTable => _colours.MenuTable;
    private GameObject _root, _geometry;
    private int _inspectFrame = -100;
    private float _focus;
    private float _viewX;
    private bool _hasLandscape;

    private const float ComingPatience = 10f, ShadeSeconds = 0.4f;
    private float _comingSince = -1f;
    private bool _wantPainted, _atCamp, _nightfall;
    private ExpeditionViewPack.Scene _next;

    private sealed class SceneBytes
    {
        public GltfModel Model;
        public Dictionary<string, byte[]> Textures;
        public Dictionary<string, SharedPaints.Page> Pictures;
        public long OwnBytes;           // of pages no other place had read
        public Dictionary<string, Texture2D> Uploaded;
        public List<(Vector3[] Points, Vector2[] Uv)> Shapes;
        public readonly Dictionary<byte[], byte[]> Hd = new();
        public int DetailCount;
        public bool Native;
        public SceneBytes Landscape, Landing;
        public bool TwoWay;
        public bool Painted => Pictures != null;
    }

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
        ReleaseRun();
        ReleaseFarewell();
        _colours.Dispose();
        _closeColours.Dispose();
        if (Instance == this) Instance = null;
    }

    internal void Inspect() => _inspectFrame = Time.frameCount;

    internal Texture TextureFor(ExpeditionState exp)
    {
        return _target != null && _target.IsCreated() && Scenery(exp?.Quest) == _region && _frames.CanPresent(exp) && !FadedMemory.Here(exp)
            ? _target : null;
    }

    /// <summary>The place is up, even if its camera has not drawn it yet: the dark holds for that frame, not a flat painting.</summary>
    internal bool PlaceStands => _geometry != null && !_plateFailed;

    internal bool WaitingForBattleScene(Driver driver)
    {
        var exp = driver?.Expedition;
        if (Plugin.Expedition3D?.Value != true || exp?.Quest == null || driver.Crawl == null ||
            Scenery(exp.Quest) != _region || FadedMemory.Here(exp))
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

    internal bool SceneComing(Driver driver)
    {
        if (!ScenePending(driver))
        {
            _comingSince = -1f;
            return false;
        }
        if (_comingSince < 0f) _comingSince = Time.unscaledTime;
        return Time.unscaledTime - _comingSince < 10f;
    }

    private bool ScenePending(Driver driver)
    {
        var exp = driver?.Expedition;
        var expedition3D = Plugin.Expedition3D;
        if (expedition3D == null || !expedition3D.Value || exp?.Quest == null || driver.Crawl == null
            || FadedMemory.Here(exp) || IsCrossing(exp))
            return false;
        if (Scenery(exp.Quest) != _region || _catalogLoad != null)
        {
            if (RegionalScenery.For(Scenery(exp.Quest)) != null)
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
        var light = _choice.LightAt(_viewX, px, _mirrored);
        if (_atCamp) light = light.Burning(HeroLight.Flicker(Time.unscaledTime));
        if (_void > 0f) light = HeroLight.Mix(light, Starlight, _void);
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
            return name + (_sky >= 1f ? "-stars" : _past >= 1f ? "-past" : "") + "-fight";
        }
        if (driver.Phase != Phase.Crawling) return null;
        if (RunsThroughGate) return null;
        if (IsCrossing(exp))
        {
            if (!OnRoad || !_roadRendered) return null;
            return _region + "-road";
        }
        if (!(TextureFor(exp) != null)) return null;
        if (_void > 0f) return _sky < 1f ? null : name + "-stars";
        if (_past > 0f) return null;
        return name;
    }

    /// <summary>QA fixtures: the finished hall frame's camera, and where the camera rests once the current step ends.</summary>
    internal bool HallCamera(Driver driver, out float drawn, out float focus, out float settled)
    {
        drawn = focus = settled = 0;
        var exp = driver?.Expedition;
        var corridor = exp == null || exp.InRoom ? null : driver.Crawl?.CurrentCorridor;
        if (corridor == null || _choice is not { IsHall: true } || !_frames.TryGetCompletedCamera(exp, out drawn, out focus))
            return false;
        settled = _choice.ViewX(exp.TileIndex, corridor.Tiles.Count, exp.HeadingRoomId != corridor.RoomB, driver.SettledSlide);
        return true;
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
            _colours.Finish(_fightTarget);
            FightPicture++;
            return;
        }
        if (camera == PartyCamera && _geometry != null)
        {
            _partyClip = camera.projectionMatrix * camera.worldToCameraMatrix;
            _partyFrames.Complete();
            if (_partyAlone) _frames.CompleteElsewhere();
            _partyAlone = false;
            (_drawnCurios, _nextCurios) = (_nextCurios, _drawnCurios);
            _partyRenderedAt = Time.frameCount;
            NearShown = Closing ? _close.Near : 0f;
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
        TickFarewell(driver?.Phase);
        TickStars(driver, exp);
        TickPast(driver);
        DrawFight(driver, exp);
        Shade = driver?.Phase is not (Phase.Crawling or Phase.Fighting) ? 0f : SceneComing(driver) ? 1f
            : Mathf.MoveTowards(Shade, _nightfall ? 1f : 0f,
                Mathf.Min(0.1f, Time.unscaledDeltaTime) / (_nightfall ? NightfallSeconds : 0.4f));
        string folder = Plugin.NativeRoomSceneryPath?.Value;
        string region = Scenery(exp?.Quest);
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
            bool painted = (_painted = HasPainted(region));
            _catalogLoad = Load(() => ReadCatalog(folder, region, painted), region);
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
        bool inFight = battleSnapshot || ClosesInFight(driver);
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
        TickImages(exp);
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
                    if (plate != null) UploadPanorama(plate);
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
        _viewX = party;
        int waterFrame = _waterMaterials.Count == 0 ? 0 : ExpeditionWater.Frame(Time.unscaledTime);
        bool dark = _void > 0f || _past > 0f || Burning;
        bool moved = _frames.Request(exp, x, _focus, waterFrame) || IsCrossing(exp) || _gatesChanged || directionChanged || dark || _keep || AltarGlows || ImageMoves
            || TickCloseUp();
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
            var place = BehindSheet(Matrix4x4.Translate(Origin), _camera);
            if (byHand) DrawPlace(place, _camera);
            DrawBurning(Matrix4x4.Translate(Origin), _camera);
            DrawGates(exp, scene, place, _camera);
            DrawProps(place, _camera);
            DrawStars(scene, Matrix4x4.Translate(Origin), x, _camera);
        }
        _camera.enabled = redraw;
    }

    private static Task<T> Load<T>(Func<T> reader, string label) where T : class => Task.Run(() =>
    {
        try { return reader(); }
        catch (Exception e) { Plugin.Log.LogWarning($"[expedition3d] {label}: {e.Message}; retaining painted scenery"); return null; }
    });

    private static SceneBytes ReadScene(string file) => ReadModel(file, false);

    private static SceneBytes ReadModel(string file, bool native)
    {
        var model = GltfModel.Load(file);
        CheckStatic(model);
        var textures = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        long total = 0;
        foreach (var material in model.Materials)
        {
            if (material.BaseColor == null || textures.ContainsKey(material.BaseColor)) continue;
            var info = new FileInfo(material.BaseColor);
            if (!info.Exists || info.Length > PrivateRoomScenery.MaxFileBytes || (total += info.Length) > 64 * 1024 * 1024)
                throw new InvalidDataException("3D texture missing or over budget");
            var bytes = File.ReadAllBytes(info.FullName);
            if (!TextureHeader(bytes)) throw new InvalidDataException("Expected a PNG texture no larger than 4096 pixels per side");
            textures.Add(material.BaseColor, bytes);
        }
        var scene = new SceneBytes { Model = model, Textures = textures };
        scene.Native = native;
        if (!native) ReadHd(scene);
        return scene;
    }

    private static void CheckStatic(GltfModel model)
    {
        if (model.Joints.Length != 0 || model.Animations.Count > 0 || model.Nodes.Count > 768 || model.Primitives.Count == 0
            || model.Primitives.Count > 768 || ((IEnumerable<GltfModel.Primitive>)model.Primitives)
            .Sum((Func<GltfModel.Primitive, long>)(part => part.VertexCount)) > 600000)
            throw new InvalidDataException("3D expedition scene exceeds the static mesh budget");
        foreach (var node in model.Nodes)
        {
            int count = 0;
            for (int parent = node.Parent; parent >= 0; parent = model.Nodes[parent].Parent)
            {
                if (parent >= model.Nodes.Count || ++count > 64)
                    throw new InvalidDataException("Invalid 3D scene hierarchy");
            }
        }
    }

    // Run on the scene reader thread. Keep the original kit and its safety limits intact.
    private static void ReadHd(SceneBytes scene)
    {
        var root = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location) ?? ".", "data");
        var folders = new[] { Path.Combine(root, "expedition-detail"), Path.Combine(root, "expedition-hd") }
            .Where(Directory.Exists).ToArray();
        if (folders.Length == 0) return;
        long packed = 0, pixels = 0;
        using var sha = System.Security.Cryptography.SHA256.Create();
        foreach (var pair in scene.Textures)
        {
            if (!Path.GetFileName(pair.Key).StartsWith("paint-", StringComparison.Ordinal)) continue;
            var src = pair.Value;
            string key = BitConverter.ToString(sha.ComputeHash(src)).Replace("-", "").ToLowerInvariant();
            foreach (var folder in folders)
            try
            {
                var file = new FileInfo(Path.Combine(folder, key + ".png"));
                if (!file.Exists || file.Length < 33 || file.Length > 40L << 20 || packed + file.Length > 256L << 20) continue;
                var bytes = File.ReadAllBytes(file.FullName);
                int Size(byte[] b, int i) => b[i] << 24 | b[i+1] << 16 | b[i+2] << 8 | b[i+3];
                int w = Size(bytes, 16), h = Size(bytes, 20);
                if (!TextureHeader(bytes, 8192) || (long)w*h > 4096L*4096 ||
                    pixels + (long)w*h > 240000000 ||
                    !(w == 2*Size(src,16) && h == 2*Size(src,20) ||
                      w == 4*Size(src,16) && h == 4*Size(src,20))) continue;
                scene.Hd.Add(src, bytes);
                packed += bytes.Length;
                pixels += (long)w*h;
                if (Path.GetFileName(folder) == "expedition-detail") scene.DetailCount++;
                break;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Plugin.Log.LogWarning($"[expedition3d] HD {key}: {e.Message}");
            }
        }
    }

    private static bool TextureHeader(byte[] bytes, uint limit = 4096)
    {
        if (bytes.Length < 33 || bytes[0] != 137 || bytes[1] != 80 || bytes[2] != 78 || bytes[3] != 71 ||
            bytes[12] != 'I' || bytes[13] != 'H' || bytes[14] != 'D' || bytes[15] != 'R') return false;
        uint Size(int index) => (uint)bytes[index] << 24 | (uint)bytes[index + 1] << 16 |
            (uint)bytes[index + 2] << 8 | bytes[index + 3];
        return Size(16) > 0 && Size(16) <= limit && Size(20) > 0 && Size(20) <= limit;
    }

    private bool TryPaintShader()
    {
        if (!_colours.Ready()) return false;
        if (!_vertexPaintHandle.IsValid() && _vertexPaint == null)
        {
            _vertexPaint = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (_vertexPaint == null) _vertexPaintHandle = NativeAssets.Load<Shader>(
                "Packages/com.unity.render-pipelines.universal/Shaders/Particles/ParticlesUnlit.shader");
        }
        if (_vertexPaintHandle.IsValid() && !_vertexPaintHandle.IsDone) return false;
        if (_vertexPaintHandle.IsValid() && _vertexPaintHandle.Status == AsyncOperationStatus.Succeeded)
            _vertexPaint = _vertexPaintHandle.Result;
        if (_vertexPaint != null && !_vertexPaint.isSupported) _vertexPaint = null;
        if (_paintShader != null && _paintShader.isSupported) return true;
        if (!_paintHandle.IsValid())
        {
            _paintShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (_paintShader != null && _paintShader.isSupported) return true;
            _paintHandle = NativeAssets.Load<Shader>("Packages/com.unity.render-pipelines.universal/Shaders/Unlit.shader");
        }
        if (!_paintHandle.IsDone) return false;
        if (_paintHandle.Status == AsyncOperationStatus.Succeeded) _paintShader = _paintHandle.Result;
        if (_paintShader == null || !_paintShader.isSupported)
            throw new InvalidOperationException("DD2 unlit scenery shader is unavailable");
        return true;
    }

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
            ConfigureUrp(cameraObject);
            _target = new RenderTexture(1, 1, 24) { name = "DD3 Expedition 3D" };
            _partyScreen.Match(_camera, _target, Detail);
        }
    }

    private static void ConfigureUrp(GameObject cameraObject)
    {
        var type = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
        if (type == null) throw new InvalidOperationException("DD2 forward camera data is unavailable");
        var pipeline = GraphicsSettings.currentRenderPipeline;
        var renderers = pipeline?.GetType().GetField("m_RendererDataList", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.GetValue(pipeline) as Array;
        int index = -1;
        if (renderers != null)
            for (int slot = 0; slot < renderers.Length; slot++)
                if (renderers.GetValue(slot) is UnityEngine.Object renderer && renderer.name == "Universal_Featureless_ForwardRenderer")
                { index = slot; break; }
        var setRenderer = type.GetMethod("SetRenderer");
        if (index < 0 || setRenderer == null) throw new InvalidOperationException("DD2 forward scenery renderer is unavailable");
        var data = cameraObject.AddComponent(type);
        type.GetProperty("renderPostProcessing")?.SetValue(data, false);
        type.GetProperty("renderShadows")?.SetValue(data, false);
        type.GetProperty("requiresDepthTexture")?.SetValue(data, false);   // DD2 copies the depth for every camera; no paint asks for it
        setRenderer.Invoke(data, new object[] { index });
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
        CloseCamera(scene, x, ref eye, ref anchor, ref width, ref horizontal, ref vertical);
        float height = width * .375f;
        _camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(anchor - eye));
        _camera.projectionMatrix = Matrix4x4.Frustum(-width * horizontal, width * (1 - horizontal),
            -height * vertical, height * (1 - vertical), Near, FarNow);
        _camera.farClipPlane = FarNow;
        uint ambient = RegionalScenery.For(_region).Ambient;
        _camera.backgroundColor = OnRoad ? RoadSky : new Color32((byte)(ambient >> 16), (byte)(ambient >> 8), (byte)ambient, 255);
    }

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

    private GameObject BuildGeometry(SceneBytes content, List<UnityEngine.Object> owned, Transform parent,
        Dictionary<byte[], Texture2D> surfaces = null, List<Vector3> lamps = null)
    {
        if (content.Painted) return BuildPainted(content, owned, parent);
        surfaces ??= new Dictionary<byte[], Texture2D>();
        int hdCount = 0;
        Texture2D Surface(string path)
        {
            var bytes = content.Textures[path];
            if (surfaces.TryGetValue(bytes, out var existing)) return existing;
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = Path.GetFileName(path) };
            owned.Add(texture);
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 8;
            bool enhanced = false;
            if (content.Hd.TryGetValue(bytes, out var hd))
            {
                try { enhanced = texture.LoadImage(hd, true); }
                catch (Exception e) { Plugin.Log.LogWarning($"[expedition3d] HD {texture.name}: {e.Message}"); }
            }
            if (enhanced)
            {
                texture.mipMapBias = -.55f;
                hdCount++;
            }
            else if (!texture.LoadImage(bytes, true)) throw new InvalidDataException($"Could not decode {texture.name}");
            surfaces.Add(bytes, texture);
            return texture;
        }
        // DD2's packaged particle shader draws opaque quads for masked foliage.
        // Its sprite shader samples the atlas alpha on both sides of these crossed cards.
        var cardShader = Shader.Find("Sprites/Default");
        var referenced = new HashSet<int>(content.Model.Primitives.Select(p => p.Material));
        var materials = content.Model.Materials.Select((info, index) =>
        {
            if (!referenced.Contains(index)) return null;
            bool water = ExpeditionWater.IsAnimated(_region, info);
            bool card = (info.Mask || info.Blend) && cardShader != null && cardShader.isSupported;
            var material = new Material(card ? cardShader : !water && _vertexPaint != null ? _vertexPaint : _paintShader) { name = info.Name };
            owned.Add(material);
            if (!card) material.SetFloat("_ZWrite", 1);
            var color = info.BaseColorFactor;
            if (color.Length != 4) throw new InvalidDataException("Invalid 3D material color");
            material.SetColor(card ? "_Color" : "_BaseColor", new Color(color[0], color[1], color[2], color[3]));
            if (content.Native && !water && info.BaseColor != null)
            {
                // Light the native materials in the unlit expedition renderer.
                // Keep source pixels, UVs and the alpha channel intact.
                float exposure = _region == "dd2_city" ? 1.65f : _region == "dd2_forest" ? 1.34f : 1.1f;
                material.SetColor(card ? "_Color" : "_BaseColor",
                    new Color(color[0] * exposure, color[1] * exposure, color[2] * exposure, color[3]));
            }
            // The first two haze bands cross the bridge ramp. Keep the
            // cobbles and grass at matching contrast until the far bank.
            if (content.Native && _region == "dd2_farm" && card && info.Name == "Mist" && color[3] < .3f)
                material.SetColor("_Color", new Color(color[0], color[1], color[2], color[3] * .38f));
            if (info.BaseColor != null)
            {
                var texture = Surface(info.BaseColor);
                if (info.Name == "Strata") texture.wrapMode = TextureWrapMode.Mirror;
                if (info.Name == "Firmament") texture.wrapMode = TextureWrapMode.Clamp;
                material.SetTexture(card ? "_MainTex" : "_BaseMap", texture);
                if (water && parent != null)
                {
                    texture.wrapMode = TextureWrapMode.Repeat;
                    _waterMaterials.Add(material);
                }
            }
            if (!card && info.DoubleSided) material.SetFloat("_Cull", (float)CullMode.Off);
            if (!card && (info.Mask || info.Blend))
            {
                material.SetFloat("_Cutoff", Mathf.Clamp01(info.Cutoff));
                material.SetFloat("_AlphaClip", 1);
                material.EnableKeyword("_ALPHATEST_ON");
                material.renderQueue = (int)RenderQueue.AlphaTest;
            }
            return material;
        }).ToArray();
        if (hdCount != 0) Plugin.Log.LogInfo($"[expedition3d] {_region} HD surfaces loaded {hdCount}/{content.Hd.Count}, detail sheets selected {content.DetailCount}");
        var geometry = new GameObject("DD3 private expedition scene");
        owned.Add(geometry);
        geometry.transform.SetParent(parent, false);
        var nodes = content.Model.Nodes.Select(node => new GameObject(node.Name) { layer = Layer }.transform).ToArray();
        for (int index = 0; index < nodes.Length; index++)
            nodes[index].SetParent(geometry.transform, false);
        for (int index = 0; index < nodes.Length; index++)
        {
            var src = content.Model.Nodes[index]; var node = nodes[index];
            if (src.Parent >= 0) node.SetParent(nodes[src.Parent], false);
            node.localPosition = new Vector3(src.Translation[0], src.Translation[1], src.Translation[2]);
            node.localRotation = new Quaternion(src.Rotation[0], src.Rotation[1], src.Rotation[2], src.Rotation[3]);
            node.localScale = new Vector3(src.Scale[0], src.Scale[1], src.Scale[2]);
        }
        foreach (var part in content.Model.Primitives)
        {
            if (part.VertexCount == 0 || part.Node < 0 || part.Node >= nodes.Length ||
                part.Material < 0 || part.Material >= materials.Length || part.Triangles.Length == 0)
                throw new InvalidDataException("3D scene primitive needs geometry, node and material");
            var paint = materials[part.Material];
            bool veil = content.Model.Materials[part.Material].Blend && paint.name is "Mist" or "Halo" or "Shadow";
            if (veil && paint.shader != cardShader) continue;
            var mesh = new Mesh { name = part.Mesh, indexFormat = part.VertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            owned.Add(mesh);
            var points = new Vector3[part.VertexCount];
            var uv = part.Uv == null ? null : new Vector2[part.VertexCount];
            for (int index = 0; index < points.Length; index++)
            {
                points[index] = new Vector3(part.Positions[index * 3], part.Positions[index * 3 + 1], part.Positions[index * 3 + 2]);
                if (uv != null) uv[index] = new Vector2(part.Uv[index * 2], part.Uv[index * 2 + 1]);
            }
            mesh.vertices = points;
            if (uv != null) mesh.uv = uv;
            mesh.triangles = part.Triangles;
            if (veil)
                PaintVeil(mesh, uv);
            else if (lamps?.Count > 0 && (paint.shader == _vertexPaint || paint.shader == cardShader))
                LightVault(mesh, points, lamps);
            else if (_vertexPaint != null && paint.shader == _vertexPaint && paint.name != "Firmament" && paint.name != "Glass")
            {
                PaintRelief(mesh, points, nodes[part.Node], paint.name == "Strata");
            }
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            var render = new GameObject(part.Mesh) { layer = Layer };
            render.transform.SetParent(nodes[part.Node], false);
            render.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = render.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = materials[part.Material];
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
        return geometry;
    }

    private void UploadPanorama(Texture2D plate)
    {
        var material = new Material(_paintShader) { name = plate.name };
        _resources.Add(material);
        material.SetTexture("_BaseMap", plate);
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Cull", (float)CullMode.Off);
        // Sample rows on both surfaces to retain the neutral painting's perspective UVs.
        var rows = new List<float>();
        for (int y = -96; y < 810; y += 12) rows.Add(y);
        rows.Add(ExpeditionPanorama.WallFoot);
        rows.Sort();
        var points = new Vector3[rows.Count * 2];
        var uv = new Vector2[points.Length];
        var indices = new int[(rows.Count - 1) * 6];
        for (int r = 0; r < rows.Count; r++)
        {
            int i = r * 2;
            for (int edge = 0; edge < 2; edge++)
            {
                var v = _panorama.Vertex(edge == 0 ? _panorama.Left : _panorama.Right, rows[r]);
                points[i + edge] = new Vector3(v.X, v.Y, v.Z);
                uv[i + edge] = new Vector2(v.U, v.V);
            }
            if (r + 1 == rows.Count) break;
            int j = r * 6;
            indices[j] = i; indices[j+1] = i+1; indices[j+2] = i+2;
            indices[j+3] = i+2; indices[j+4] = i+1; indices[j+5] = i+3;
        }
        var mesh = new Mesh { name = "Expedition floor and back wall" };
        _resources.Add(mesh);
        mesh.vertices = points; mesh.uv = uv; mesh.triangles = indices;
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        _geometry = new GameObject(mesh.name) { layer = Layer };
        _geometry.transform.SetParent(_root.transform, false);
        _geometry.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = _geometry.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    private void ReleaseScene()
    {
        ClearPartyScene();
        _void = _sky = 0f;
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
        ReleaseStars();
        ReleaseHalo();
        ReleaseBeyond();
        ReleaseImages();
        ReleaseGates();
        ReleaseScene();
        ReleaseCamera();
        LeaveCamp();
        ClearProps();
        if (_vertexPaintHandle.IsValid()) Addressables.Release(_vertexPaintHandle);
        _vertexPaintHandle = default;
        _vertexPaint = null;
        if (_paintHandle.IsValid()) Addressables.Release(_paintHandle);
        _paintHandle = default;
        _paintShader = null;
        _directory = null; _region = null; _choice = null; _catalog = null;
        _plate = null; _panorama = null;
        _catalogLoad = null;
    }
}
