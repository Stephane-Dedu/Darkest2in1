using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Combat;
using Assets.Code.Utils;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// DD1 fights where the party stands: the arena DD2 loaded for the fight has its scenery hidden (its lights stay, so
/// the actors are lit as usual) and a curtain behind the actors shows the DD1 room or hallway square the fight started
/// in, its floor at the heroes' feet (see FightCamera.Hang).
/// </summary>
internal static class Dd1Backdrop
{
    public static bool Ready { get; private set; }
    public static Camera SceneCamera => _sceneryCamera;
    public static int QuadLayer => _quadLayer;
    public static Mesh SharedQuad => QuadMesh();
    private static bool _failed;
    private static float _startedAt;
    // DD2's own fight scenes: the battle's and its arena's. Its road lies hidden in another one.
    private const string FightScenes = "combat";
    private static readonly List<Renderer> Found = new();
    private static readonly List<GameObject> Roots = new();
    private static Camera[] _cameras = new Camera[8];
    // Every other frame or so: the fight shows as soon as DD2's heroes are in place (the scan is cheap until then).
    private static readonly DeferredPoll SetupPoll = new(0.03f);
    private static readonly List<Renderer> Hidden = new();
    private static RenderTexture _texture;
    private static Material _material;
    // One backdrop per camera drawing the scene (DD2's skill close-ups may film with another camera), and the
    // cameras' original culling masks: the arena's scenery layers stay culled for the whole fight, so DD2 scenery
    // that appears later (close-up backgrounds) never shows; the backdrop itself sits on a layer of its own.
    private static readonly Dictionary<Camera, GameObject> Quads = new();
    private static readonly Dictionary<Camera, int> Masks = new();
    private static int _sceneryMask, _sceneryLayers, _quadLayer = 31;
    private static Camera _sceneryCamera;
    private static HeroCombatPalette _heroPalette;
    private static readonly List<ActorBhv> PaletteActors = new();
    private const float SceneLoadWait = 8f;

    /// <summary>A fight is about to start here: forget the last one. A fight that starts in place keeps the scene the
    /// crawl last drew (see <see cref="TakeSnapshot"/>), also in DD2's regions instead of their arenas.</summary>
    public static void Reset(bool nativeArena = false, bool inPlace = false)
    {
        End();
        Ready = false;
        _failed = nativeArena ? !inPlace : !Plugin.Dd1BackdropOn.Value;
        WantsSnapshot = inPlace && !_failed;
        _startedAt = -1f;
        SetupPoll.Reset();
    }

    /// <summary>The fight waits for the crawl to hand over the corridor or room it is drawing.</summary>
    public static bool WantsSnapshot { get; private set; }
    internal static bool CanCaptureSnapshot(Driver driver)
    {
        if (!WantsSnapshot) return false;
        var view = ExpeditionViewStage.Instance;
        if (view is null || !view.WaitingForBattleScene(driver)) return true;
        float patience = view.TextureFor(driver?.Expedition) == null ? SceneLoadWait : 1.5f;
        if (_startedAt >= 0f) return Time.unscaledTime - _startedAt >= patience;
        return false;
    }

    private static RenderTexture _snapshot;
    internal const string Snapshot3D = "DD3Expedition3DSnapshot";

    /// <summary>The scene the fight started in, or null (see <see cref="TakeSnapshot"/>).</summary>
    public static RenderTexture Snapshot => _snapshot;

    internal static bool ShowsPartyScene => Ready && _snapshot != null && _snapshot.name == Snapshot3D;

    /// <summary>How far down (virtual px) the fight shows the crawl's scene: its floor sits at DD2's heroes' feet.</summary>
    public static float SceneShift { get; private set; }

    /// <summary>How DD2's fight shows a hero: where it stands, in virtual px, how many px a unit of its model is high, and
    /// how far round the fight's camera sees it, in degrees (see CorridorHeroMotion.Yaw). It is read from the actor
    /// itself, not from its bones, which are anywhere in an animation at that moment.</summary>
    internal readonly struct HeroPlace
    {
        public readonly float X, Feet, Size, Yaw;
        public HeroPlace(float x, float feet, float size, float yaw)
        {
            X = x;
            Feet = feet;
            Size = size;
            Yaw = yaw;
        }
    }

    private static readonly Dictionary<uint, HeroPlace> Targets = new();

    /// <summary>Each hero's place in the fight, by actor guid. The corridor heroes glide there before the fight shows
    /// (HeroStage.SetBattleBlend).</summary>
    internal static IReadOnlyDictionary<uint, HeroPlace> HeroTargets => Targets;

    /// <summary>Measure the heroes where DD2's fight shows them now (they move during a fight; see HeroTargets).</summary>
    public static void RefreshHeroTargets()
    {
        if (!Ready || _sceneryCamera == null) return;
        try { MeasureHeroes(_sceneryCamera, HeroesInFight()); }
        catch (Exception e) { Plugin.Log.LogWarning("[backdrop] hero places: " + e.Message); }
    }

    private static List<CombatActorBhv> HeroesInFight()
    {
        var heroes = Driver.Instance?.Party?.Guids?.ToHashSet() ?? new HashSet<uint>();
        return Dd2Figures.Fighting
            .Where(a => a != null && a.ActorInstance != null && heroes.Contains(a.GetActorGuid())).ToList();
    }

    /// <summary>The party stands on the stage and in DD2's fight: the hidden one of the two takes up the other's idle
    /// (see HeroStage.MatchIdle).</summary>
    internal static void MatchIdle(bool stageLeads)
    {
        if (HeroStage.Instance == null) return;
        try { HeroStage.Instance.MatchIdle(HeroesInFight().Select(a => a.CachedActorBhv), stageLeads); }
        catch (Exception e) { Plugin.Log.LogWarning("[backdrop] idle: " + e.Message); }
    }

    private static void MeasureHeroes(Camera cam, IEnumerable<CombatActorBhv> heroes)
    {
        Targets.Clear();
        float s = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
        float ox = (Screen.width - 1920f * s) / 2f, oy = (Screen.height - 1080f * s) / 2f;
        Vector3 OnScreen(Vector3 world)
        {
            var p = cam.WorldToScreenPoint(world);
            return new Vector3((p.x - ox) / s, (Screen.height - p.y - oy) / s, p.z);
        }
        foreach (var hero in heroes)
        {
            var stands = hero.transform.position;
            Vector3 feet = OnScreen(stands), above = OnScreen(stands + cam.transform.up);
            if (feet.z <= 0) continue;
            Targets[hero.GetActorGuid()] = new HeroPlace(feet.x, feet.y, (feet.y - above.y) * hero.transform.lossyScale.y,
                Mathf.DeltaAngle(CorridorHeroMotion.Yaw(stands - cam.transform.position), hero.transform.eulerAngles.y));
        }
        Plugin.Log.LogInfo("[backdrop] heroes in the fight: " + string.Join(", ",
            Targets.Select(t => $"{t.Key}@{t.Value.X:0},{t.Value.Feet:0} size {t.Value.Size:0} turned {t.Value.Yaw:0}")));
    }

    /// <summary>The crawl's scene at the moment the fight started (screen-sized, drawn on the letterboxed
    /// 1920x1080 canvas). Null keeps DD2's arena.</summary>
    public static void TakeSnapshot(RenderTexture scene)
    {
        if (!WantsSnapshot) { Release(scene); return; }
        WantsSnapshot = false;
        Release(_snapshot);
        _snapshot = scene;
        if (scene == null)
        {
            Ui.DungeonAtmosphereUi.Unfreeze();
            _failed = true;
            Plugin.Log.LogInfo("[backdrop] no scene snapshot: DD2's arena stays");
        }
    }

    private static void Release(RenderTexture rt)
    {
        if (rt == null) return;
        rt.Release();
        UnityEngine.Object.Destroy(rt);
    }

    /// <summary>Called every frame of a fight until it is set up (DD2's arena and actors load over a few frames).</summary>
    public static void Update()
    {
        if (Ready || _failed) return;
        if (WantsSnapshot)
        {
            // The crawl hands it over on its next repaint; without one the arena stays.
            if (_startedAt < 0) _startedAt = Time.unscaledTime;
            else if (Time.unscaledTime - _startedAt > 8.5f) TakeSnapshot(null);
            return;
        }
        if (!_allStand && !SetupPoll.Due(Time.unscaledTime, true)) return;
        // While DD2 still changes scenes nothing can be ready: the clocks for giving up start after that.
        if (_startedAt < 0 || Dd2Api.Modes?.IsChangingState() == true) _startedAt = Time.unscaledTime;
        try
        {
            using var _ = FrameTally.Time("the place behind the fight");
            if (!(_steps ??= SetUp()).MoveNext()) _steps = null;
        }
        catch (Exception ex)
        {
            _failed = true;
            End();
            Plugin.Log.LogError("[backdrop] failed, DD2's arena stays: " + ex);
        }
    }

    private static IEnumerator _steps;
    private static bool _allStand;
    private static float _firstStands = -1f;
    private const float LastHeroWait = .5f;

    /// <summary>A step a frame, under the cover of the road, so that no frame of a fight's start takes long: the party stands, all that DD2
    /// shows is looked through, our own picture is made, and then it takes the place of DD2's.</summary>
    private static IEnumerator SetUp()
    {
        List<CombatActorBhv> party;
        List<Renderer> models;
        while (!PartyStands(out party, out models)) yield return null;
        _allStand = true;
        double took = 0;
        var watch = Stopwatch.StartNew();
        LookAtDd2(out var scenery, out var props, out var ambient);
        while (scenery.Count == 0)
        {
            GiveUpAfter(15f, "no scenery found");
            yield return null;
            LookAtDd2(out scenery, out props, out ambient);
        }
        int layer = scenery.GroupBy(renderer => renderer.gameObject.layer).OrderByDescending(g => g.Count()).First().Key;
        // The arena's own figures would stand in the party's scene.
        if (_snapshot != null) scenery.AddRange(props);
        took += watch.Elapsed.TotalMilliseconds;
        yield return null;

        watch.Restart();
        Camera cam;
        while ((cam = CameraOf(layer)) == null)
        {
            GiveUpAfter(15f, $"no camera for layer {layer} among " + string.Join(", ", Camera.allCameras.Select(c =>
                $"{c.name} {(c.enabled ? "" : "off ")}{(c.targetTexture != null ? "to a picture " : "")}0x{c.cullingMask:X}")));
            yield return null;
        }
        float feetY = models.Where(renderer => renderer != null).Select(renderer => cam.WorldToScreenPoint(new Vector3(
            renderer.bounds.center.x, renderer.bounds.min.y, renderer.bounds.center.z)).y).DefaultIfEmpty(Screen.height * .37f).Average();
        var material = Material();
        _texture = material == null ? null : Compose(1080f - feetY * 1080f / (float)Screen.height);
        if (_texture == null)
        {
            _failed = true;
            yield break;
        }
        material.mainTexture = _texture;
        took += watch.Elapsed.TotalMilliseconds;
        yield return null;

        watch.Restart();
        if (cam == null) cam = CameraOf(layer);
        party.RemoveAll(hero => hero == null);
        if (cam == null || party.Count == 0)
        {
            _failed = true;
            yield break;
        }
        var row = party.Aggregate(Vector3.zero, (sum, hero) => sum + hero.transform.position) / party.Count;
        FightCamera.Begin(cam, row, holds: _snapshot != null);
        MeasureHeroes(cam, party);
        foreach (var r in scenery) Hide(r);
        foreach (var r in ambient) Hide(r);
        SetDd2Fog(restore: false);
        FightEffects.Forget();
        if (_snapshot != null) SetDd2Lut(restore: false);
        var keep = new HashSet<int> { LayerMask.NameToLayer("Characters"), LayerMask.NameToLayer("Deferred"),
            LayerMask.NameToLayer("Foreground"), LayerMask.NameToLayer("ForUI"), LayerMask.NameToLayer("UI"), 0 };
        keep.UnionWith(_particleLayers);
        keep.UnionWith(LightLayers);
        _sceneryMask = 0;
        _sceneryLayers = 0;
        foreach (var l in scenery.Where(renderer => renderer != null).Select(renderer => renderer.gameObject.layer).Distinct())
        {
            _sceneryLayers |= 1 << l;
            if (!keep.Contains(l)) _sceneryMask |= 1 << l;
        }
        _sceneryCamera = cam;
        FightLight.Begin(cam);
        foreach (var hidden in Hidden) Seen.Add(hidden.GetInstanceID());
        _nextScan = Time.unscaledTime + 0.5f;
        _quadLayer = layer;
        _sceneryMask &= ~(1 << layer);
        Ready = true;
        Tick();
        took += watch.Elapsed.TotalMilliseconds;
        Plugin.Log.LogInfo($"[combat timing] DD1 backdrop setup {took:0} ms in three frames, ready after {(Time.unscaledTime - _startedAt) * 1000f:0} ms");
        Plugin.Log.LogInfo($"[backdrop] DD1 scene behind the fight: {Hidden.Count} arena renderers hidden, scenery layers 0x{_sceneryMask:X} culled, backdrop on layer {_quadLayer}, camera {cam.name}, feet at {feetY:0}px");
    }

    /// <summary>DD2's heroes are there with their models, which come one after another (see <see cref="FightersInTurn"/>).</summary>
    private static bool PartyStands(out List<CombatActorBhv> party, out List<Renderer> models)
    {
        party = null;
        models = new List<Renderer>();
        if (SingletonMonoBehaviour<ArenaBhv>.Instance == null)
        {
            GiveUpAfter(15f, "no arena");
            return false;
        }
        party = HeroesInFight();
        PaletteActors.Clear();
        PaletteActors.AddRange(party.Select(a => a.CachedActorBhv).Where(a => a != null));
        int without = 0;
        foreach (var hero in party)
        {
            int before = models.Count;
            models.AddRange(hero.GetComponentsInChildren<Renderer>().Where(renderer => renderer is SkinnedMeshRenderer || renderer is MeshRenderer));
            if (models.Count == before) without++;
        }
        if (models.Count > 0)
        {
            if (_firstStands < 0f) _firstStands = Time.unscaledTime;
            return without == 0 || Time.unscaledTime - _firstStands > LastHeroWait;
        }
        GiveUpAfter(30f, "no hero models yet");
        return false;
    }

    /// <summary>The camera that draws DD2's scenery to the screen.</summary>
    private static Camera CameraOf(int layer) =>
        Camera.allCameras.Where(c => c.enabled && c.targetTexture == null && (c.cullingMask & (1 << layer)) != 0)
            .OrderBy(c => c.depth).FirstOrDefault() ?? Camera.main;

    /// <summary>Every frame of the fight once set up: each camera drawing the scene to the screen gets the backdrop
    /// (sized to its current view) and keeps the scenery layers culled.</summary>
    public static void Tick()
    {
        if (!Ready || _material == null) return;
        if (_sceneryCamera != null)
        {
            foreach (var actor in PaletteActors)
                (_heroPalette ?? (_heroPalette = new HeroCombatPalette(_sceneryCamera))).Apply(actor);
            FightLight.Tick(_heroPalette, PaletteActors, _sceneryCamera);
        }
        HideNewScenery();
        if (_snapshot != null)
        {
            // DD2 brightens the whole picture by its resting exposure: the scene goes in as much darker.
            float gain = Mathf.Pow(2f, -FightEffects.RestExposure);
            if (_material.color.r != gain) _material.color = new Color(gain, gain, gain, 1f);
        }
        try
        {
            RefreshAtmosphere();
            int count = Camera.allCamerasCount;
            if (_cameras.Length < count) _cameras = new Camera[count];
            count = Camera.GetAllCameras(_cameras);
            FightCloseUp.Look(_cameras, count);
            for (int i = 0; i < count; i++)
            {
                var cam = _cameras[i];
                if (cam.targetTexture != null || !IsBaseCamera(cam)) continue;
                // Only cameras that film the fight (the one that drew the scenery, or any drawing scenery or
                // characters): never DD2's interface cameras.
                int original = Masks.TryGetValue(cam, out var m0) ? m0 : cam.cullingMask;
                int characters = LayerMask.NameToLayer("Characters");
                int filmMask = _sceneryLayers | (characters >= 0 ? 1 << characters : 0);
                if (cam != _sceneryCamera && (original & filmMask) == 0) continue;
                if (!Masks.ContainsKey(cam)) Masks[cam] = cam.cullingMask;
                cam.cullingMask = (cam.cullingMask & ~_sceneryMask) | (1 << _quadLayer);
                if (!Quads.TryGetValue(cam, out var quad) || quad == null)
                {
                    quad = new GameObject("DD3Backdrop") { layer = _quadLayer };
                    quad.AddComponent<MeshFilter>().sharedMesh = Curtain();
                    var mr = quad.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = _material;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    Quads[cam] = quad;
                }
                FightCamera.Hang(cam, quad.transform);
                DrawnFoes.Draw(cam, _quadLayer);
                Blows.Draw(cam, _quadLayer);
                FightDark.Draw(cam, _quadLayer, quad.transform);
            }
        }
        catch (Exception e) { Plugin.Log.LogWarning("[backdrop] tick: " + e.Message); }
    }

    // Redraw into the existing backdrop RT, before the combat cameras render. Native actors remain in front;
    // a static snapshot contains no particles, so successive frames never leave smoke trails behind.
    private static void RefreshAtmosphere()
    {
        if (_snapshot == null || _texture == null || Core.Expedition.FadedMemory.Active(Driver.Instance?.Expedition)) return;
        var previous = RenderTexture.active;
        var colour = GUI.color;
        bool pushed = false;
        try
        {
            RenderTexture.active = _texture;
            GL.Clear(true, true, Color.black);
            GL.PushMatrix(); pushed = true;
            GL.LoadPixelMatrix(0, 1920, 1080 + _over, 0);
            Graphics.DrawTexture(new Rect(0, _over, 1920, 720), _snapshot,
                FightBackdropLayout.SceneStrip(_snapshot.width,_snapshot.height),0,0,0,0);
            GUI.color = Color.white;
            Ui.DungeonAtmosphereUi.DrawFrozen(graphics: true, yOffset: _over);
            PageEdges.Lay(_snapshot, _over, FightCloseUp.Share);
        }
        finally
        {
            if (pushed) GL.PopMatrix();
            RenderTexture.active = previous;
            GUI.color = colour;
        }
    }

    private static float _over;                        // so many rows of the page's picture lie above the scene (PageEdges)

    private static float _nextScan;
    private static readonly HashSet<int> Seen = new();
    private static readonly HashSet<int> _particleLayers = new();
    private static readonly HashSet<int> LightLayers = new();
    private static readonly List<Light> Lights = new();

    /// <summary>The layers of DD2's figures and interface, which are never scenery.</summary>
    private static int Spared()
    {
        int mask = 0;
        foreach (string name in new[] { "Characters", "ForUI", "UI" })
            if (LayerMask.NameToLayer(name) is >= 0 and var layer) mask |= 1 << layer;
        return mask;
    }

    private static void Hide(Renderer r)
    {
        if (r == null || !r.enabled || r.forceRenderingOff) return;
        r.forceRenderingOff = true;
        Hidden.Add(r);
    }

    /// <summary>One walk over all that DD2 has loaded: its scenery, the figures standing about in its arenas, and the
    /// smoke and dust no fighter brings.</summary>
    private static void LookAtDd2(out List<Renderer> scenery, out List<Renderer> props, out List<Renderer> ambient)
    {
        scenery = new List<Renderer>();
        props = new List<Renderer>();
        ambient = new List<Renderer>();
        _particleLayers.Clear();
        LightLayers.Clear();
        int spared = Spared(), characters = LayerMask.NameToLayer("Characters");
        var told = new List<string>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            bool arena = scene.name.StartsWith("combat_arena", StringComparison.Ordinal);
            int before = scenery.Count;
            scene.GetRootGameObjects(Roots);
            foreach (var root in Roots)
            {
                if (root.name.StartsWith("DD3", StringComparison.Ordinal)) continue;
                root.GetComponentsInChildren(true, Found);
                foreach (var r in Found)
                {
                    int layer = r.gameObject.layer;
                    if (r is MeshRenderer or SkinnedMeshRenderer or SpriteRenderer)
                    {
                        var kind = (spared & (1 << layer)) == 0 ? scenery : arena && layer == characters ? props : null;
                        if (kind != null && r.GetComponentInParent<ActorBhv>() == null) kind.Add(r);
                    }
                    else if (r is ParticleSystemRenderer || r.GetType().Name == "VFXRenderer")
                    {
                        if (r is ParticleSystemRenderer) _particleLayers.Add(layer);
                        if (r.enabled && r.GetComponentInParent<ActorBhv>() == null) ambient.Add(r);
                    }
                }
                root.GetComponentsInChildren(false, Lights);
                foreach (var light in Lights) LightLayers.Add(light.gameObject.layer);
            }
            told.Add($"{scene.name} ({scenery.Count - before})");
        }
        Found.Clear();
        Lights.Clear();
        Roots.Clear();
        Plugin.Log.LogInfo($"[backdrop] scenes: {string.Join(", ", told)}; {props.Count} figures of the arena, {ambient.Count} particle effects");
    }

    /// <summary>
    /// DD2 adds scenery during a fight (skill close-up backgrounds, props): twice a second, hide any new scenery
    /// renderer, so only DD1's scene shows behind the actors. Actors, effects (anything with a particle system or
    /// named as an effect), our own objects and the character/UI layers are left alone.
    /// </summary>
    private static void HideNewScenery()
    {
        if (Time.unscaledTime < _nextScan) return;
        _nextScan = Time.unscaledTime + 0.5f;
        try
        {
            int spared = Spared(), hidden = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded || !scene.name.StartsWith(FightScenes, StringComparison.OrdinalIgnoreCase)) continue;
                scene.GetRootGameObjects(Roots);
                foreach (var root in Roots)
                {
                    if (root.name.StartsWith("DD3", StringComparison.Ordinal)) continue;
                    root.GetComponentsInChildren(true, Found);
                    foreach (var r in Found)
                    {
                        if (!Seen.Add(r.GetInstanceID())) continue;
                        if (!(r is MeshRenderer or SkinnedMeshRenderer or SpriteRenderer) || !r.enabled || r.forceRenderingOff) continue;
                        // Only the layers the arena's scenery used (skill close-ups and props), never an actor's part.
                        int layer = 1 << r.gameObject.layer;
                        if ((spared & layer) != 0 || (_sceneryLayers & layer) == 0) continue;
                        if (r.GetComponentInParent<ActorBhv>() != null) continue;
                        string n = r.gameObject.name.ToLowerInvariant();
                        if (n.Contains("vfx") || n.Contains("fx_") || n.StartsWith("fx")) continue;
                        string shader = r.sharedMaterial != null && r.sharedMaterial.shader != null ? r.sharedMaterial.shader.name.ToLowerInvariant() : "";
                        if (shader.Contains("vfx") || shader.Contains("particle") || shader.Contains("additive") || shader.Contains("/fx")) continue;
                        if (r.GetComponentInParent<ParticleSystem>() != null) continue;
                        Hide(r);
                        hidden++;
                    }
                }
            }
            if (hidden > 0) Plugin.Log.LogInfo($"[backdrop] hid {hidden} more DD2 scenery renderers");
        }
        catch (Exception e) { Plugin.Log.LogWarning("[backdrop] scan: " + e.Message); }
    }

    /// <summary>URP overlay cameras draw on top of a base camera: only base cameras get a backdrop.</summary>
    private static bool IsBaseCamera(Camera cam) =>
        !cam.TryGetComponent<UniversalAdditionalCameraData>(out var data) || data.renderType == CameraRenderType.Base;

    private static readonly System.Reflection.FieldInfo FogPassEnabled =
        typeof(ActorBhv).Assembly.GetType("Assets.Code.Rendering.DDFog")?.GetField("FogPassEnabled", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
    private static bool? _fogWas;

    private static bool? _lutWas;

    /// <summary>DD2's colour grading pass (the per-region tint applied after post-processing) off while a fight in place
    /// shows the party's scene, back to what it was after.</summary>
    private static void SetDd2Lut(bool restore)
    {
        if (!Dd2Grading.Known) return;
        if (!restore)
        {
            _lutWas ??= Dd2Grading.On;
            Dd2Grading.On = false;
            Plugin.Log.LogInfo($"[backdrop] DD2 colour grading off for the fight in place (was {(_lutWas == true ? "on" : "off")})");
        }
        else if (_lutWas is bool was)
        {
            Dd2Grading.On = was;
            _lutWas = null;
        }
    }

    /// <summary>DD2's fog pass (DDFog.FogPassEnabled) off while our backdrop shows, back to what it was after.</summary>
    private static void SetDd2Fog(bool restore)
    {
        if (FogPassEnabled == null) return;
        if (!restore)
        {
            _fogWas ??= (bool)FogPassEnabled.GetValue(null);
            FogPassEnabled.SetValue(null, false);
        }
        else if (_fogWas is bool was)
        {
            FogPassEnabled.SetValue(null, was);
            _fogWas = null;
        }
    }

    private static void GiveUpAfter(float seconds, string why)
    {
        if (Time.unscaledTime - _startedAt < seconds) return;
        _failed = true;
        Plugin.Log.LogInfo("[backdrop] not set up (" + why + "): DD2's arena stays");
    }

    /// <summary>Waiting on the backdrop: hold the DD1 scene a little longer (until it's in place or given up).</summary>
    public static bool Pending => !Ready && !_failed;

    /// <summary>The fight is over: give DD2 its arena back.</summary>
    public static void End()
    {
        (_steps, _allStand, _firstStands) = (null, false, -1f);
        FightLight.End();
        _heroPalette?.Dispose();
        _heroPalette = null;
        PaletteActors.Clear();
        Seen.Clear();
        SetDd2Fog(true);
        SetDd2Lut(true);
        FightCamera.End();
        if (_material != null) _material.color = Color.white;
        foreach (var r in Hidden) if (r != null) r.forceRenderingOff = false;
        Hidden.Clear();
        foreach (var kv in Masks) if (kv.Key != null) kv.Key.cullingMask = kv.Value;
        Masks.Clear();
        foreach (var q in Quads.Values) if (q != null) UnityEngine.Object.Destroy(q);
        Quads.Clear();
        if (_texture != null) { _texture.Release(); UnityEngine.Object.Destroy(_texture); }
        _texture = null;
        Release(_snapshot);
        _snapshot = null;
        Ui.DungeonAtmosphereUi.Unfreeze();
        WantsSnapshot = false;
        Ready = false;
    }

    /// <summary>The DD1 scene where the party stands, on a 1920x1080 canvas, its floor (y 680 of the 720 strip) at
    /// <paramref name="feetY"/> pixels from the top; black around it.</summary>
    private static RenderTexture Compose(float feetY)
    {
        var d = Driver.Instance;
        var exp = d?.Expedition;
        var crawl = d?.Crawl;
        if (exp == null || crawl == null) return null;
        bool memory = Core.Expedition.FadedMemory.Active(exp);
        string zone = Core.Dungeon.ZoneBase.Of(memory ? exp.FadedMemory.Dungeon : exp.Quest.Dungeon);
        var size = FightBackdropLayout.PageSize(Screen.width, Screen.height, PaintedPacks.Detail);
        // A camera that leans aside looks past the picture's edge: it goes on mirrored there.
        _over = _snapshot != null && !memory ? FightBackdropLayout.Over : 0f;
        var rt = new RenderTexture(size.X, (int)(size.Y * (1f + _over / FightBackdropLayout.CanvasHeight) + .5f), 0, RenderTextureFormat.ARGB32)
            { name = "DD3Backdrop", wrapMode = TextureWrapMode.Mirror };
        rt.Create();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        GL.Clear(true, true, Color.black);
        GL.PushMatrix();
        GL.LoadPixelMatrix(0, 1920, 1080 + _over, 0);
        float top = feetY - 680f;
        // The party's own scene stays exactly where it was on screen; DD2's heroes stand within a few pixels of
        // the corridor's floor line, and the stage heroes step onto them (HeroStage.SetBattleBlend).
        if (_snapshot != null && !memory) top = 0f;
        SceneShift = top;
        void Draw(Texture2D tex, float x, float y, float w, float h, bool mirror = false)
        {
            if (tex == null) return;
            Graphics.DrawTexture(new Rect(x, y, w, h), tex, mirror ? new Rect(1, 0, -1, 1) : new Rect(0, 0, 1, 1), 0, 0, 0, 0);
        }
        if (_snapshot != null && !memory)
        {
            // The scene exactly as the crawl showed it, its floor at the heroes' feet like DD1's own art.
            var strip = FightBackdropLayout.SceneStrip(_snapshot.width, _snapshot.height);
            Graphics.DrawTexture(new Rect(0, _over, 1920, 720), _snapshot, strip, 0, 0, 0, 0);
            Plugin.Log.LogInfo($"[backdrop] {(exp.InRoom ? "room " + exp.RoomId : "corridor " + crawl.CurrentCorridor.Id)} where the fight started ({_snapshot.width}x{_snapshot.height} snapshot)");
        }
        else if (memory || exp.InRoom)
        {
            var wall = memory ? Art.BossRoomWall(zone, exp.FadedMemory.BossId, exp.FadedMemory.Difficulty)
                : exp.RoomId == exp.Map.EntranceRoomId ? Art.EntranceWall(zone) : Art.RoomWall(zone, exp.RoomId);
            Plugin.Log.LogInfo("[backdrop] " + (memory ? "memory boss room " + exp.FadedMemory.BossId : "room " + exp.RoomId));
            Draw(wall, 0, top, 1920, 720);
        }
        else
        {
            var c = crawl.CurrentCorridor;
            int n = c.Tiles.Count;
            bool towardB = exp.HeadingRoomId == c.RoomB;
            int here = towardB ? exp.TileIndex : n - 1 - exp.TileIndex;
            float slide = -d.WalkProgress * 720f;
            foreach (var layer in new[] { Art.CorridorBackground(zone), Art.CorridorMid(zone) })
                for (float x = -720; x < 1920; x += 720) Draw(layer, x, top, 720, 720);
            var fgTop = Art.ForegroundTop(zone);
            var fgBottom = Art.ForegroundBottom(zone);
            for (int k = -2; k <= 2; k++)
            {
                int h = here + k;
                float x = 600 + k * 720 + slide;
                if (h >= 0 && h < n) Draw(Art.CorridorWall(zone, c.Id * 3 + (towardB ? h : n - 1 - h)), x, top, 720, 720);
                else if (h == -1 || h == n) Draw(Art.CorridorDoor(zone), x, top, 720, 720, mirror: h == -1);
                else if (h == -2 || h == n + 1) Draw(Art.EndHall(zone), x, top, 720, 720, mirror: h == -2);
                else continue;
                if (fgTop != null) Draw(fgTop, x, top, 720, fgTop.height);
                if (fgBottom != null) Draw(fgBottom, x, top + 720 - fgBottom.height, 720, fgBottom.height);
            }
        }
        GL.PopMatrix();
        RenderTexture.active = prev;
        return rt;
    }

    private static Mesh _mesh, _curtain;
    private const float Margin = 0.35f, Beside = .6f;

    private static Mesh QuadMesh() => _mesh != null ? _mesh : _mesh = Flat("DD3BackdropQuad", 0f);

    // How light the page is at its columns. DD2 looks over its right edge at every critical hit, and farther where the camera follows a boss. There it goes on
    // mirrored, and grows dark, so that nobody sees the same house twice.
    private static readonly (float At, float Light)[] Columns = { (-Beside, .05f), (-.3f, .3f), (-.12f, .78f), (0f, 1f), (1f, 1f), (1.12f, .78f), (1.3f, .3f), (1f + Beside, .05f) };

    /// <summary>The scene's page with a third of it more above and below, and more than half of it on either side.</summary>
    private static Mesh Curtain()
    {
        if (_curtain == null)
        {
            _curtain = new Mesh { name = "DD3BackdropCurtain" };
            _curtain.vertices = Columns.SelectMany(c => new[] { new Vector3(c.At - .5f, -.5f - Margin, 0f), new Vector3(c.At - .5f, .5f + Margin, 0f) }).ToArray();
            _curtain.colors = Columns.SelectMany(c => Enumerable.Repeat(new Color(c.Light, c.Light, c.Light, 1f), 2)).ToArray();
            _curtain.triangles = Enumerable.Range(0, Columns.Length - 1).SelectMany(i => new[] { 2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 3, 2 * i + 2, 2 * i }).ToArray();
            _curtain.RecalculateBounds();
        }
        float page = FightBackdropLayout.CanvasHeight / (FightBackdropLayout.CanvasHeight + _over);
        _curtain.uv = Columns.SelectMany(c => new[] { new Vector2(c.At, -Margin * page), new Vector2(c.At, (1f + Margin) * page) }).ToArray();
        return _curtain;
    }

    private static Mesh Flat(string name, float margin)
    {
        float side = 0.5f + margin, from = -margin, to = 1f + margin;
        var mesh = new Mesh { name = name };
        mesh.vertices = new[] { new Vector3(-side, -side, 0), new Vector3(-side, side, 0), new Vector3(side, side, 0), new Vector3(side, -side, 0) };
        mesh.uv = new[] { new Vector2(from, from), new Vector2(from, to), new Vector2(to, to), new Vector2(to, from) };
        mesh.triangles = new[] { 0, 1, 2, 2, 3, 0 };
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>An unlit textured material DD2's pipeline draws (in its transparent pass, depth-tested so actors stay in front).</summary>
    private static Material Material()
    {
        if (_material != null) return _material;
        foreach (var name in new[] { "Sprites/Default", "Universal Render Pipeline/Unlit", "UI/Default", "Unlit/Texture" })
        {
            var shader = Shader.Find(name);
            if (shader == null) continue;
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, renderQueue = FightDark.SceneQueue };
            if (_material.HasProperty("unity_GUIZTestMode")) _material.SetInt("unity_GUIZTestMode", (int)CompareFunction.LessEqual);
            if (_material.HasProperty("_BaseMap")) _material.SetTexture("_BaseMap", Texture2D.whiteTexture);
            Plugin.Log.LogInfo("[backdrop] drawing with " + name);
            return _material;
        }
        Plugin.Log.LogWarning("[backdrop] no unlit shader found");
        return null;
    }
}
