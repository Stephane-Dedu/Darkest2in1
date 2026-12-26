using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Combat;
using Assets.Code.Utils;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// DD1 fights where the party stands: the arena DD2 loaded for the fight has its scenery hidden (its lights stay, so
/// the actors are lit as usual) and a screen-filling quad behind the actors shows the DD1 room or hallway square the
/// fight started in, its floor at the heroes' feet. The quad hangs from the camera that drew the scenery.
/// </summary>
internal static class Dd1Backdrop
{
    public static bool Ready { get; private set; }
    public static Camera SceneCamera => _sceneryCamera;
    public static int QuadLayer => _quadLayer;
    public static Mesh SharedQuad => QuadMesh();
    private static bool _failed;
    private static float _startedAt;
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
    private static float _distance = 15f;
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
        float patience = view.TextureFor(driver?.Expedition) == null ? 8f : 1.5f;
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
        return UnityEngine.Object.FindObjectsOfType<CombatActorBhv>()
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
        if (!SetupPoll.Due(Time.unscaledTime, true)) return;
        // While DD2 still changes scenes nothing can be ready: the clocks for giving up start after that.
        if (_startedAt < 0 || Dd2Api.Modes?.IsChangingState() == true) _startedAt = Time.unscaledTime;
        var setupWatch = Stopwatch.StartNew();
        try
        {
            if (SingletonMonoBehaviour<ArenaBhv>.Instance == null)
            {
                GiveUpAfter(15f, "no arena");
                return;
            }
            var heroes = Driver.Instance?.Party?.Guids?.ToHashSet() ?? new HashSet<uint>();
            var actors = UnityEngine.Object.FindObjectsOfType<CombatActorBhv>()
                .Where(a => a != null && a.ActorInstance != null).ToList();
            PaletteActors.Clear();
            PaletteActors.AddRange(actors.Where(a => heroes.Contains(a.GetActorGuid())).Select(a => a.CachedActorBhv)
                .Where(a => a != null));
            var heroRenderers = actors.Where(a => heroes.Contains(a.GetActorGuid()))
                .SelectMany(a => a.GetComponentsInChildren<Renderer>())
                .Where(renderer => renderer is SkinnedMeshRenderer || renderer is MeshRenderer).ToList();
            if (heroRenderers.Count == 0)
            {
                GiveUpAfter(30f, "no hero models yet");
                return;
            }
            var spared = new HashSet<int> { LayerMask.NameToLayer("Characters"), LayerMask.NameToLayer("ForUI"),
                LayerMask.NameToLayer("UI") };
            var scenes = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
                .Where(sc => sc.isLoaded).ToList();
            var renderers = scenes.SelectMany(sc => sc.GetRootGameObjects())
                .Where(g => !g.name.StartsWith("DD3", StringComparison.Ordinal))
                .SelectMany(g => g.GetComponentsInChildren<Renderer>(true)).ToList();
            var scenery = renderers.Where(r => r is MeshRenderer or SkinnedMeshRenderer or SpriteRenderer
                && !spared.Contains(r.gameObject.layer) && r.GetComponentInParent<ActorBhv>() == null).ToList();
            Plugin.Log.LogInfo("[backdrop] scenes: "
                + string.Join(", ", scenes.Select(sc => $"{sc.name} ({scenery.Count(renderer => renderer.gameObject.scene == sc)})")));
            if (scenery.Count == 0)
            {
                GiveUpAfter(15f, "no scenery found");
                return;
            }
            int layer = scenery.GroupBy(renderer => renderer.gameObject.layer).OrderByDescending(g => g.Count()).First()
                .Key;
            if (_snapshot != null)
            {
                int characters = LayerMask.NameToLayer("Characters");
                var props = renderers.Where(r => r is MeshRenderer or SkinnedMeshRenderer or SpriteRenderer
                    && r.gameObject.layer == characters && r.GetComponentInParent<ActorBhv>() == null
                    && r.gameObject.scene.name.StartsWith("combat_arena", StringComparison.Ordinal)).ToList();
                if (props.Count > 0)
                {
                    Plugin.Log.LogInfo($"[backdrop] {props.Count} arena props on the characters' layer hidden: "
                        + string.Join(", ", props.Select(renderer => renderer.name).Distinct().Take(12)));
                }
                scenery.AddRange(props);
                var kept = renderers.Where(renderer => spared.Contains(renderer.gameObject.layer)
                    && renderer.GetComponentInParent<ActorBhv>() == null && !props.Contains(renderer) && renderer.enabled
                    && renderer.gameObject.activeInHierarchy).ToList();
                Plugin.Log.LogInfo($"[backdrop] {kept.Count} non-actor renderers kept on the characters/UI layers: "
                    + string.Join(", ", kept.Select(renderer => renderer.name + " ("
                    + LayerMask.LayerToName(renderer.gameObject.layer) + ", " + renderer.gameObject.scene.name + ")")
                    .Distinct().Take(15)));
            }
            var cam = Camera.allCameras.Where(c => c.enabled && c.targetTexture == null
                && (c.cullingMask & (1 << layer)) != 0).OrderBy(c => c.depth).FirstOrDefault() ?? Camera.main;
            if (cam == null)
            {
                GiveUpAfter(15f, "no camera");
                return;
            }
            float feetY = heroRenderers.Average(renderer => cam.WorldToScreenPoint(new Vector3(renderer.bounds.center.x,
                renderer.bounds.min.y, renderer.bounds.center.z)).y);
            float distance = (_distance = Mathf.Min(actors.SelectMany(a => a.GetComponentsInChildren<Renderer>())
                .Where(renderer => renderer is SkinnedMeshRenderer || renderer is MeshRenderer)
                .Select(renderer => Vector3.Dot(renderer.bounds.center - cam.transform.position, cam.transform.forward))
                .DefaultIfEmpty(10f).Max() + 6f, cam.farClipPlane * 0.9f));
            var material = Material();
            if (material == null)
            {
                _failed = true;
                return;
            }
            _texture = Compose(1080f - feetY * 1080f / (float)Screen.height);
            if (_texture == null)
            {
                _failed = true;
                return;
            }
            material.mainTexture = _texture;
            MeasureHeroes(cam, actors.Where(a => heroes.Contains(a.GetActorGuid())));
            foreach (var r in scenery)
            {
                if (r != null && r.enabled && !r.forceRenderingOff)
                {
                    r.forceRenderingOff = true;
                    Hidden.Add(r);
                }
            }
            int ambient = 0;
            foreach (var r2 in renderers)
            {
                string type = r2.GetType().Name;
                if ((type == "ParticleSystemRenderer" || type == "VFXRenderer") && r2.enabled && !r2.forceRenderingOff
                    && r2.GetComponentInParent<ActorBhv>() == null)
                {
                    r2.forceRenderingOff = true;
                    Hidden.Add(r2);
                    ambient++;
                }
            }
            Plugin.Log.LogInfo($"[backdrop] {ambient} ambient particle/VFX renderers hidden");
            SetDd2Fog(restore: false);
            SetDepthOfField(restore: false);
            if (_snapshot != null) SetDd2Lut(restore: false);
            if (UrpCameraData != null)
            {
                var camData = cam.GetComponent(UrpCameraData);
                if (camData is not null)
                {
                    Plugin.Log.LogInfo("[backdrop] fight camera anti-aliasing: "
                        + UrpCameraData.GetProperty("antialiasing")?.GetValue(camData));
                }
            }
            var keep = new HashSet<int> { LayerMask.NameToLayer("Characters"), LayerMask.NameToLayer("Deferred"),
                LayerMask.NameToLayer("Foreground"), LayerMask.NameToLayer("ForUI"), LayerMask.NameToLayer("UI"), 0 };
            foreach (var p in renderers) if (p.GetType().Name == "ParticleSystemRenderer") keep.Add(p.gameObject.layer);
            var array = UnityEngine.Object.FindObjectsOfType<Light>();
            foreach (var light in array) keep.Add(light.gameObject.layer);
            _sceneryMask = 0;
            _sceneryLayers = 0;
            foreach (var l in scenery.Select(renderer => renderer.gameObject.layer).Distinct())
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
            Plugin.Log.LogInfo($"[combat timing] DD1 backdrop setup {setupWatch.ElapsedMilliseconds} ms, ready after {(Time.unscaledTime - _startedAt) * 1000f:0} ms");
            Plugin.Log.LogInfo($"[backdrop] DD1 scene behind the fight: {Hidden.Count} arena renderers hidden, scenery layers 0x{_sceneryMask:X} culled, backdrop on layer {_quadLayer}, camera {cam.name}, distance {distance:0.0}, feet at {feetY:0}px");
        }
        catch (Exception ex)
        {
            _failed = true;
            End();
            Plugin.Log.LogError("[backdrop] failed, DD2's arena stays: " + ex);
        }
    }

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
        SetDepthOfField(false);
        UndoExposure();
        try
        {
            RefreshAtmosphere();
            foreach (var cam in Camera.allCameras)
            {
                if (cam == null || !cam.enabled || cam.targetTexture != null || !IsBaseCamera(cam)) continue;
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
                    quad.transform.SetParent(cam.transform, false);
                    quad.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
                    var mr = quad.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = _material;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    Quads[cam] = quad;
                }
                float d = Mathf.Min(_distance, cam.farClipPlane * 0.9f);
                quad.transform.localPosition = new Vector3(0, 0, d);
                quad.transform.localRotation = Quaternion.identity;
                float h = cam.orthographic ? cam.orthographicSize * 2f : 2f * d * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                // DD1's art may run a little past the screen edges; the party's own scene sits exactly where it was.
                float over = _snapshot != null ? 1.002f : 1.02f;
                quad.transform.localScale = new Vector3(h * cam.aspect * over, h * over, 1f);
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
            GL.LoadPixelMatrix(0,1920,1080,0);
            Graphics.DrawTexture(new Rect(0,0,1920,720),_snapshot,
                FightBackdropLayout.SceneStrip(_snapshot.width,_snapshot.height),0,0,0,0);
            GUI.color = Color.white;
            Ui.DungeonAtmosphereUi.DrawFrozen(graphics: true);
        }
        finally
        {
            if (pushed) GL.PopMatrix();
            RenderTexture.active = previous;
            GUI.color = colour;
        }
    }

    private static float _nextScan;
    private static readonly HashSet<int> Seen = new();
    private static readonly Type ParticleSystemType = Type.GetType("UnityEngine.ParticleSystem, UnityEngine.ParticleSystemModule");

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
            var spared = new HashSet<int> { LayerMask.NameToLayer("Characters"), LayerMask.NameToLayer("ForUI"), LayerMask.NameToLayer("UI") };
            int hidden = 0;
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (root.name.StartsWith("DD3", StringComparison.Ordinal)) continue;
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!Seen.Add(r.GetInstanceID())) continue;
                        if (!(r is MeshRenderer or SkinnedMeshRenderer or SpriteRenderer) || !r.enabled || r.forceRenderingOff) continue;
                        // Only the layers the arena's scenery used (skill close-ups and props), never an actor's part.
                        if (spared.Contains(r.gameObject.layer) || (_sceneryLayers & (1 << r.gameObject.layer)) == 0) continue;
                        if (r.GetComponentInParent<ActorBhv>() != null) continue;
                        string n = r.gameObject.name.ToLowerInvariant();
                        if (n.Contains("vfx") || n.Contains("fx_") || n.StartsWith("fx")) continue;
                        string shader = r.sharedMaterial != null && r.sharedMaterial.shader != null ? r.sharedMaterial.shader.name.ToLowerInvariant() : "";
                        if (shader.Contains("vfx") || shader.Contains("particle") || shader.Contains("additive") || shader.Contains("/fx")) continue;
                        if (ParticleSystemType != null && r.GetComponentInParent(ParticleSystemType) != null) continue;
                        r.forceRenderingOff = true;
                        Hidden.Add(r);
                        hidden++;
                    }
                }
            }
            if (hidden > 0) Plugin.Log.LogInfo($"[backdrop] hid {hidden} more DD2 scenery renderers");
        }
        catch (Exception e) { Plugin.Log.LogWarning("[backdrop] scan: " + e.Message); }
    }

    private static readonly Type UrpCameraData = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");

    /// <summary>URP overlay cameras draw on top of a base camera: only base cameras get a backdrop.</summary>
    private static bool IsBaseCamera(Camera cam)
    {
        if (UrpCameraData == null) return true;
        var data = cam.GetComponent(UrpCameraData);
        var type = data == null ? null : UrpCameraData.GetProperty("renderType")?.GetValue(data);
        return type == null || Convert.ToInt32(type) == 0;
    }

    private static readonly System.Reflection.FieldInfo FogPassEnabled =
        typeof(ActorBhv).Assembly.GetType("Assets.Code.Rendering.DDFog")?.GetField("FogPassEnabled", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
    private static bool? _fogWas;

    private static readonly System.Reflection.FieldInfo LutPassEnabled =
        typeof(ActorBhv).Assembly.GetType("Assets.Code.Rendering.LUT")?.GetField("LutPassEnabled", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
    private static bool? _lutWas;

    /// <summary>DD2's colour grading pass (LUT.LutPassEnabled, the per-region tint applied after post-processing) off
    /// while a fight in place shows the party's scene, back to what it was after.</summary>
    private static void SetDd2Lut(bool restore)
    {
        if (LutPassEnabled == null) return;
        if (!restore)
        {
            _lutWas ??= (bool)LutPassEnabled.GetValue(null);
            LutPassEnabled.SetValue(null, false);
            Plugin.Log.LogInfo($"[backdrop] DD2 colour grading off for the fight in place (was {(_lutWas == true ? "on" : "off")})");
        }
        else if (_lutWas is bool was)
        {
            LutPassEnabled.SetValue(null, was);
            _lutWas = null;
        }
    }

    private static readonly Type VolumeManagerType = Type.GetType("UnityEngine.Rendering.VolumeManager, Unity.RenderPipelines.Core.Runtime");
    private static readonly Type ColorAdjustmentsType = Type.GetType("UnityEngine.Rendering.Universal.ColorAdjustments, Unity.RenderPipelines.Universal.Runtime");
    private static float _loggedExposure = float.NaN;

    /// <summary>The post exposure DD2's volumes apply this frame (EV), which our unlit backdrop must not receive.</summary>
    private static float PostExposure()
    {
        try
        {
            var manager = VolumeManagerType?.GetProperty("instance")?.GetValue(null);
            var stack = manager?.GetType().GetProperty("stack")?.GetValue(manager);
            var adjustments = stack?.GetType().GetMethod("GetComponent", new[] { typeof(Type) })?.Invoke(stack, new object[] { ColorAdjustmentsType });
            if (adjustments == null) return 0f;
            if (adjustments.GetType().GetProperty("active")?.GetValue(adjustments) is false) return 0f;
            var parameter = adjustments.GetType().GetField("postExposure")?.GetValue(adjustments);
            if (parameter?.GetType().GetProperty("overrideState")?.GetValue(parameter) is false) return 0f;
            return parameter?.GetType().GetProperty("value")?.GetValue(parameter) is float ev ? ev : 0f;
        }
        catch { return 0f; }
    }

    /// <summary>In place: the backdrop is drawn 2^-EV as bright, so DD2's exposure brings it back to the scene's own
    /// colours (HDR camera target; DD2's tone mapping is off for these fights).</summary>
    private static void UndoExposure()
    {
        if (_snapshot == null || _material == null) return;
        float ev = PostExposure();
        float gain = Mathf.Pow(2f, -ev);
        _material.color = new Color(gain, gain, gain, 1f);
        if (float.IsNaN(_loggedExposure) || Mathf.Abs(ev - _loggedExposure) > 0.01f)
        {
            _loggedExposure = ev;
            bool hdr = _sceneryCamera != null && _sceneryCamera.allowHDR;
            Plugin.Log.LogInfo($"[backdrop] DD2 post exposure {ev:0.00} EV: backdrop drawn x{gain:0.00} (camera HDR {hdr})");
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

    /// <summary>
    /// DD2's post-processing volumes blur by depth (URP DepthOfField). Our DD1 backdrop and monsters are drawn
    /// without depth, so they counted as far background and came out blurred. Off while the DD1 scene is up (DD1 has
    /// no depth blur), back on after. By reflection: URP isn't referenced.
    /// </summary>
    // DD2's post effects that smear flat DD1 art: off while the DD1 scene is up. DD2 switches them per skill on each
    // volume's own profile copy (PostProcessingManager.SetEffects), so they are held off every frame, on the shared
    // profile and on the copy, and put back as they were found when the fight ends.
    private static readonly string[] FlatArtSpoilers =
    {
        "DepthOfField", "MotionBlur", "LensDistortion", "ChromaticAberration", "PaniniProjection", "FilmGrain",
        // DD2's per-arena colour grading (the forest exterior's red cast): DD1 shows its art as painted.
        "ColorLookup", "ChannelMixer", "ColorCurves", "LiftGammaGain", "ShadowsMidtonesHighlights",
        "SplitToning", "WhiteBalance", "Bloom", "Vignette",
    };
    private static readonly PostEffectGuard Effects = new();
    private static float _nextVolumeScan;
    private static readonly Type VolumeType = Type.GetType("UnityEngine.Rendering.Volume, Unity.RenderPipelines.Core.Runtime");

    private static void SetDepthOfField(bool restore)
    {
        try
        {
            if (restore)
            {
                Effects.Restore();
                _nextVolumeScan = 0f;
                return;
            }
            if (VolumeType == null) return;
            if (Time.unscaledTime >= _nextVolumeScan)
            {
                _nextVolumeScan = Time.unscaledTime + 1f;
                int before = Effects.Count;
                foreach (var volume in UnityEngine.Object.FindObjectsOfType(VolumeType))
                {
                    // The shared profile and the volume's own copy (profileRef; reading "profile" would make a copy).
                    var profiles = new[] { VolumeType.GetField("sharedProfile")?.GetValue(volume), VolumeType.GetProperty("profileRef")?.GetValue(volume) };
                    foreach (var profile in profiles.Where(p => p != null).Distinct())
                    {
                        if (profile.GetType().GetField("components")?.GetValue(profile) is not System.Collections.IEnumerable components) continue;
                        foreach (var c in components)
                        {
                            if (c == null) continue;
                            if (c.GetType().Name == "ColorAdjustments")
                            {
                                // Keep native postExposure and active state: DD2 hero materials depend on them.
                                Effects.NeutralParameter(c, "colorFilter", Color.white);
                                Effects.NeutralParameter(c, "contrast", 0f);
                                Effects.NeutralParameter(c, "hueShift", 0f);
                                Effects.NeutralParameter(c, "saturation", 0f);
                            }
                            else if (FlatArtSpoilers.Contains(c.GetType().Name)) Effects.Disable(c);
                            // In place the backdrop must keep the scene's own colours: no tone curve either.
                            else if (_snapshot != null && c.GetType().Name == "Tonemapping") Effects.Disable(c);
                        }
                    }
                }
                if (Effects.Count != before)
                    Plugin.Log.LogInfo($"[backdrop] holding {Effects.Count} post-effect fields; native exposure preserved, bloom/vignette off");
            }
            Effects.Apply();
        }
        catch (Exception e) { Plugin.Log.LogWarning("[backdrop] post effects: " + e.Message); }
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
        FightLight.End();
        _heroPalette?.Dispose();
        _heroPalette = null;
        PaletteActors.Clear();
        Seen.Clear();
        SetDd2Fog(true);
        SetDd2Lut(true);
        SetDepthOfField(true);
        if (_material != null) _material.color = Color.white;
        _loggedExposure = float.NaN;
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
        var rt = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32) { name = "DD3Backdrop" };
        rt.Create();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        GL.Clear(true, true, Color.black);
        GL.PushMatrix();
        GL.LoadPixelMatrix(0, 1920, 1080, 0);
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
            Graphics.DrawTexture(new Rect(0, top, 1920, 720), _snapshot, strip, 0, 0, 0, 0);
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

    private static Mesh _mesh;

    private static Mesh QuadMesh()
    {
        if (_mesh != null) return _mesh;
        _mesh = new Mesh { name = "DD3BackdropQuad" };
        _mesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(0.5f, -0.5f, 0) };
        _mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
        _mesh.triangles = new[] { 0, 1, 2, 2, 3, 0 };
        _mesh.RecalculateBounds();
        return _mesh;
    }

    /// <summary>An unlit textured material DD2's pipeline draws (in its transparent pass, depth-tested so actors stay in front).</summary>
    private static Material Material()
    {
        if (_material != null) return _material;
        foreach (var name in new[] { "Sprites/Default", "Universal Render Pipeline/Unlit", "UI/Default", "Unlit/Texture" })
        {
            var shader = Shader.Find(name);
            if (shader == null) continue;
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            if (_material.HasProperty("unity_GUIZTestMode")) _material.SetInt("unity_GUIZTestMode", (int)CompareFunction.LessEqual);
            if (_material.HasProperty("_BaseMap")) _material.SetTexture("_BaseMap", Texture2D.whiteTexture);
            Plugin.Log.LogInfo("[backdrop] drawing with " + name);
            return _material;
        }
        Plugin.Log.LogWarning("[backdrop] no unlit shader found");
        return null;
    }
}
