using DarkestDungeon3.Core.Dungeon; // woven
using DarkestDungeon3.Core.Expedition; // woven
using DarkestDungeon3.Runtime; // woven
using DarkestDungeon3.Ui; // woven
using HarmonyLib; // woven
using System.IO; // woven
using System.Reflection; // woven
using System; // woven
using UnityEngine.Rendering; // woven
using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// DD2's real, animated hero models for the DD1 corridor: the party is spawned far away from everything and filmed
/// by its own camera into a render texture, which the crawl screen draws where DD1 stands its heroes. Same actor
/// creation call DD2's results screen uses (ActorCreateGameObjectBhv). The heroes stay on DD2's "Characters" layer:
/// DD2's deferred pass only lights renderers on the layers of its DeferredRenderFeature mask (a private layer came
/// out black). If they still render black, the stage notices and the crawl falls back to DD2's flat hero art.
/// </summary>
[DefaultExecutionOrder(10000)]
internal sealed class HeroStage : MonoBehaviour
{
    public static HeroStage Instance { get; private set; }

    private static int _layer = -1;
    private static int Layer => _layer >= 0 ? _layer : _layer = LayerMask.NameToLayer("Characters") is var l && l >= 0 ? l : 31;

    /// <summary>The heroes are lit and shown (the search for a camera setup that lights them succeeded).</summary>
    public static bool Lit
    {
        get
        {
            if (Instance != null && Instance._checked && !RendersBlack && Instance._search == null)
                return Time.frameCount > Instance._checkedFrame;
            return false;
        }
    }

    // The camera setups to try: each URP renderer DD2 has, with DD2's character layer and its UI-character layer.
    private List<(int Renderer, int Layer, bool Post)> _search;
    private readonly List<(int Renderer, int Layer, bool Post, float Brightness)> _results = new();
    private Component _urpData;
    private System.Reflection.MethodInfo _setRenderer;
    private int _mainRenderer = -1;

    /// <summary>The layers DD2's deferred lighting draws and lights (its DeferredRenderFeature mask).</summary>
    private static int DeferredMask()
    {
        int mask = 1 << Layer;
        try
        {
            var type = typeof(ActorBhv).Assembly.GetType("Assets.Code.Rendering.RendererFeatures.DeferredRenderFeature");
            var field = type?.GetField("layerMask");
            if (type != null && field != null)
                foreach (var f in Resources.FindObjectsOfTypeAll(type))
                    mask |= ((LayerMask)field.GetValue(f)).value;
        }
        catch (System.Exception e) { Plugin.Log.LogWarning("[stage] deferred mask: " + e.Message); }
        return mask;
    }

    /// <summary>The models came out black (checked once they loaded): the crawl uses DD2's flat art instead.</summary>
    public static bool RendersBlack { get; private set; }

    internal static bool Camping => Instance != null && Instance._camping;
    internal static int FootfallCount { get; private set; }
    internal static (float X, float Force) Footfall(int index) => Footfalls[index % Footfalls.Length];

    internal static void FootDown(Vector3 foot, float force)
    {
        if (!(Instance == null) && !(Instance._root == null))
        {
            Footfalls[FootfallCount % Footfalls.Length] = (X: Instance._root.InverseTransformPoint(foot).x * 100f,
                Force: force);
            FootfallCount++;
        }
    }

    internal static int Recent(int next) => Mathf.Max(next, FootfallCount - Footfalls.Length / 2);
    private float _loadedAt = -1f;
    private bool _checked;
    private int _checkedFrame = int.MaxValue;
    internal const float PixelsPerUnit = 100f;         // 1920x720 virtual pixels = 19.2 x 7.2 world units
    private static readonly Vector3 Origin = new(20000f, 20000f, 0f);

    private Camera _camera;
    private RenderTexture _texture;
    private Transform _root;
    private readonly List<(uint guid, Transform slot, ActorBhv actor)> _heroes = new();
    private string _partyKey;
    private bool _camping;
    private bool _waitingForCreator;
    private readonly Dictionary<ActorBhv, bool> _campPoses = new();
    private HeroCombatPalette _palette;
    private Vector3 _roadEnvironment, _roadShadow;
    private bool _haveRoadLighting;

    private bool _haveArenaLighting;
    private Vector3 _arenaEnvironment, _arenaShadow;
    private float _foughtAt = -100f;

    public static float HeroScale = 1f;
    /// <summary>Signed ground speed in world units per second; backing up uses half the forward speed.</summary>
    public static float WalkSpeed;
    public static float WalkDistancePixels;

    public static float TurnedBack;
    private static readonly (float X, float Force)[] Footfalls = new (float, float)[32];
    internal float WalkingSpeedLimit
    {
        get
        {
            float speed = 640f;
            foreach (var hero in _heroes)
            {
                var actor = hero.actor;
                if (actor != null && actor.GetComponent<ExportedHeroModel>() == null
                    && _motion.TryGetValue(actor, out var motion))
                    speed = Mathf.Min(speed, CorridorSceneMotion.WalkingSpeedForLeg(motion.ProjectedLegPixels));
            }
            return speed;
        }
    }
    public static float WalkContactErrorPixels { get; private set; }
    private readonly Dictionary<ActorBhv, CorridorHeroMotion> _motion = new();
    private readonly HashSet<ActorBhv> _motionUnavailable = new();
    private readonly Dictionary<Renderer, bool> _fallbackVisibility = new();
    internal bool HasHeroModel(uint guid) => _heroes.Any(h => h.guid == guid && PresentationReady(h.actor));
    /// <summary>QA fixtures: the art mode a hero's stage model shows now, or null.</summary>
    internal string DrawnForm(uint guid)
    {
        var actor = _heroes.FirstOrDefault(h => h.guid == guid).actor;
        if (actor == null || actor.IsLoading) return null;
        int index = ArtModeIndex(actor);
        return index >= 0 && index < actor.GetNumModes() ? actor.GetIdForMode(index) : null;
    }
    // Sample the two ankles relative to the slot so that camera and actor translation cancel out.
    internal bool TryMeasureStride(uint guid, out Vector3 ankles)
    {
        ankles = Vector3.zero;
        var hero = _heroes.Find(h => h.guid == guid);
        if (!PresentationReady(hero.actor) || !_motion.ContainsKey(hero.actor)) return false;
        var bones = HeroBones.Find(hero.actor.GetComponentsInChildren<Transform>());
        if (!bones.HasValue) return false;
        var rig = bones.Value;
        ankles = hero.slot.InverseTransformPoint(rig.LeftAnkle.position)
            - hero.slot.InverseTransformPoint(rig.RightAnkle.position);
        return true;
    }

    private bool PresentationReady(ActorBhv actor) => actor != null && !actor.IsLoading && _shown.Contains(actor)
        && (!SoulsHeroClasses.IsVilhelm(actor) || actor.GetComponent<ExportedHeroModel>() is { Ready: true })
        && (!ShieldbreakerModel.IsShieldbreaker(actor) || ShieldbreakerModel.IsReady(actor));
    internal static bool Owns(ActorBhv actor) => Instance != null && Instance._heroes.Any(h => h.actor == actor);
    private float _nextMotionBind;
    public static float FeetY = 680f;

    internal Vector3 WorldFloor(float virtualX) =>
        _root.TransformPoint(new Vector3(virtualX / PixelsPerUnit, (720 - FeetY) / PixelsPerUnit, 0));

    internal Camera CreateExpeditionCamera(GameObject owner)
    {
        var camera = owner.AddComponent<Camera>();
        camera.CopyFrom(_camera);
        camera.enabled = false;
        if (_urpData != null)
        {
            var type = _urpData.GetType();
            var data = owner.GetComponent(type) ?? owner.AddComponent(type);
            int renderer = _best?.Renderer ?? _mainRenderer;
            if (renderer >= 0) _setRenderer?.Invoke(data, new object[] { renderer });
            type.GetProperty("renderPostProcessing")?.SetValue(data, _best?.Post ?? false);
            type.GetProperty("renderShadows")?.SetValue(data, false);
        }
        return camera;
    }

    /// <summary>The rendered party, or null while nothing has loaded.</summary>
    public Texture Texture => _heroes.Any(h => PresentationReady(h.actor)) ? _texture : null;

    private static readonly int FogEnabled = Shader.PropertyToID("_global_fog_enabled");
    // DD2 lights characters with its own tiled lights (computed for the main camera only) plus a global ambient.
    // Our camera sees none of those lights, so it gets its own ambient: DD1's warm torchlight.
    private static readonly int Ambient = Shader.PropertyToID("_GlobalAmbientColor");
    private static readonly int AmbientNoShadow = Shader.PropertyToID("_GlobalAmbientColorWithoutShadowColor");
    private float _savedFog;
    private Color _savedAmbient, _savedAmbientNoShadow;
    private bool _savedUnityFog;
    public static Color StageAmbient = new(1.15f, 1.02f, 0.88f, 1f);

    private void Awake()
    {
        Instance = this;
        // DD2 fogs everything it renders (_global_fog_*); far from any arena the heroes fade to black. Turn the fog
        // off only while our camera renders, and put it back right after.
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += OnEndCamera;
    }

    private void OnDestroy()
    {
        _palette?.Dispose();
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= OnEndCamera;
    }

    private void OnBeginCamera(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam)
    {
        bool expedition = cam == ExpeditionViewStage.Instance?.PartyCamera;
        if (cam != _camera && !expedition) return;
        _savedFog = Shader.GetGlobalFloat(FogEnabled);
        _savedAmbient = Shader.GetGlobalColor(Ambient);
        _savedAmbientNoShadow = Shader.GetGlobalColor(AmbientNoShadow);
        _savedUnityFog = RenderSettings.fog;
        Shader.SetGlobalFloat(FogEnabled, 0f);
        float lighting = _exposure * (expedition ? Plugin.HeroModelBrightness.Value : 1f);
        var ambient = StageAmbient;
        if (expedition)
        {
            ambient *= Runtime.Driver.Instance?.Expedition?.Quest?.Dungeon switch
            {
                "dd2_city" => new Color(1.34f, 1.18f, 1.12f),
                "dd2_farm" => new Color(1.27f, 1.22f, 1.12f),
                "dd2_forest" => new Color(1.14f, 1.25f, 1.40f),
                "dd2_coast" => new Color(1.12f, 1.24f, 1.33f),
                _ => Color.white
            };
        }
        Shader.SetGlobalColor(Ambient, ambient * lighting);
        Shader.SetGlobalColor(AmbientNoShadow, ambient * lighting);
        RenderSettings.fog = false;
    }

    private void OnEndCamera(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam)
    {
        if (cam != _camera && cam != ExpeditionViewStage.Instance?.PartyCamera) return;
        if (cam == _camera) _lastHeroFrame = Time.frameCount;
        Shader.SetGlobalFloat(FogEnabled, _savedFog);
        Shader.SetGlobalColor(Ambient, _savedAmbient);
        Shader.SetGlobalColor(AmbientNoShadow, _savedAmbientNoShadow);
        RenderSettings.fog = _savedUnityFog;
    }

    private void Ensure()
    {
        if (_root != null) return;
        _root = new GameObject("DD3HeroStage").transform;
        DontDestroyOnLoad(_root.gameObject);
        _root.position = Origin;

        _texture = new RenderTexture(1920, 720, 24, RenderTextureFormat.ARGB32) { name = "DD3HeroStage" };
        var camGo = new GameObject("DD3HeroCamera");
        camGo.transform.SetParent(_root, false);
        camGo.transform.localPosition = new Vector3(19.2f / 2f, 7.2f / 2f, -20f);
        _camera = camGo.AddComponent<Camera>();
        _camera.orthographic = true;
        _camera.orthographicSize = 7.2f / 2f;
        _camera.clearFlags = CameraClearFlags.SolidColor;
        _camera.backgroundColor = new Color(0, 0, 0, 0);
        int deferredMask = DeferredMask();
        _camera.cullingMask = deferredMask;   // only the heroes are anywhere near this far-away camera
        Plugin.Log.LogInfo($"[stage] hero layer {Layer} ({LayerMask.LayerToName(Layer)}), deferred mask 0x{deferredMask:X}");
        _camera.nearClipPlane = 0.1f;
        _camera.farClipPlane = 100f;
        _camera.targetTexture = _texture;

        // URP: no post-processing or anti-aliasing on this camera (they'd touch the alpha we composite with).
        var urpData = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
        if (urpData != null)
        {
            var data = camGo.GetComponent(urpData) ?? camGo.AddComponent(urpData);
            urpData.GetProperty("renderPostProcessing")?.SetValue(data, false);
            urpData.GetProperty("renderShadows")?.SetValue(data, false);
            // DD2 draws characters with its own deferred renderer; a camera on URP's default renderer gets black
            // heroes. Use whatever renderer DD2's main camera uses.
            var main = Camera.main;
            var mainData = main != null ? main.GetComponent(urpData) : null;
            var indexField = urpData.GetField("m_RendererIndex", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            _urpData = data;
            _setRenderer = urpData.GetMethod("SetRenderer");
            if (mainData != null && indexField != null)
            {
                int index = (int)indexField.GetValue(mainData);
                _mainRenderer = index;
                _setRenderer?.Invoke(data, new object[] { index });
                Plugin.Log.LogInfo($"[stage] using renderer {index} (from {main.name})");
            }
        }

        _light = new GameObject("DD3HeroLight").AddComponent<Light>();
        _light.transform.SetParent(_root, false);
        _light.transform.rotation = Quaternion.Euler(20f, -10f, 0f);
        _light.type = LightType.Directional;
        _light.color = new Color(1f, 0.93f, 0.85f);
        _light.cullingMask = deferredMask;   // DD2 may apply a light only if its mask equals the deferred mask
    }

    private Light _light;
    public static float LightIntensity = 2.2f;

    /// <summary>Testing (F7): write the raw render texture to a PNG to inspect colour and alpha.</summary>
    public string Dump(string path)
    {
        if (_texture == null) return "no texture";
        var prev = RenderTexture.active;
        RenderTexture.active = _texture;
        var tex = new Texture2D(_texture.width, _texture.height, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, _texture.width, _texture.height), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        // Sample the alpha histogram of non-empty pixels.
        var px = tex.GetPixels32();
        int opaque = px.Count(p => p.a > 240), partial = px.Count(p => p.a > 10 && p.a <= 240);
        Destroy(tex);
        return $"{path}: opaque {opaque}, partial {partial}";
    }

    /// <summary>Show these actors, rank 1 first, at DD1's rank positions. Re-spawns only if the party changed.</summary>
    public void SetParty(IReadOnlyList<uint> guids, IReadOnlyList<float> rankX, bool camping = false)
    {
        string key = string.Join(",", guids);
        if (key == _partyKey)
        {
            _camping = camping;
            // Camp entry, leaving camp and changing a living hero's rank must move the existing actor.
            // Actor loading is independent of formation; rebuilding here loses pose and flashes the fallback art.
            if (!_blending)
                for (int i = 0; i < _heroes.Count && i < rankX.Count; i++)
                {
                    var slot = _heroes[i].slot;
                    if (slot != null)
                        slot.localPosition = new Vector3(rankX[i] / PixelsPerUnit, (720f - FeetY) / PixelsPerUnit, 0f);
                }
            return;
        }
        Clear();
        Ensure();
        _camping = camping;
        var creator = SingletonMonoBehaviour<ActorCreateGameObjectBhv>.Instance;
        if (creator == null)
        {
            if (!_waitingForCreator) Plugin.Log.LogWarning("[stage] waiting for ActorCreateGameObjectBhv");
            _waitingForCreator = true;
            return;
        }
        _waitingForCreator = false;
        _partyKey = key;

        for (int i = 0; i < guids.Count && i < rankX.Count; i++)
        {
            var slot = new GameObject("DD3HeroSlot" + i).transform;
            slot.SetParent(_root, false);
            slot.localPosition = new Vector3(rankX[i] / PixelsPerUnit, (720f - FeetY) / PixelsPerUnit, 0f);
            slot.localScale = Vector3.one * HeroScale;
            ActorBhv actor = null;
            try
            {
                // In fights DD2 spawns actors with no starting state and shows them later (Show(): the art's default
                // animator state, the combat stance facing the enemy); see ShowCombatPose. "idle_neutral" is the
                // road/inn pose, turned away from the camera; used if asked, or if the combat pose drew nothing.
                string pose = Plugin.HeroModelPose.Value == "neutral" || _combatPoseFailed ? "idle_neutral" : null;
                actor = creator.CreateActorGameObject(guids[i], slot, Layer, pose, loadSubclasses: false);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning($"[stage] actor {guids[i]}: {e.Message}"); }
            _heroes.Add((guids[i], slot, actor));

            // DD2's deferred pass lights characters with point/spot lights: give each hero a warm key light.
            var keyLight = new GameObject("DD3HeroKeyLight").AddComponent<Light>();
            keyLight.transform.SetParent(slot, false);
            keyLight.transform.localPosition = new Vector3(0.6f, 2.2f, -2.5f);
            keyLight.type = LightType.Point;
            keyLight.range = 8f;
            keyLight.intensity = LightIntensity * 2f;
            keyLight.color = new Color(1f, 0.86f, 0.66f);
            keyLight.cullingMask = _light != null ? _light.cullingMask : DeferredMask();
            _keyLights.Add(keyLight);
        }
        Plugin.Log.LogInfo($"[stage] spawning {_heroes.Count} hero models");
        _loadedAt = -1f;
        _checked = false;
        _tries = 0;
        RendersBlack = false;   // a new party gets a fresh try (the exposure found so far is kept)
    }

    public void Clear()
    {
        foreach (var p in _fallbackVisibility) if (p.Key != null) p.Key.forceRenderingOff = p.Value;
        _fallbackVisibility.Clear();
        _palette?.Clear();
        foreach (var motion in _motion.Values) motion.Restore();
        _motion.Clear();
        _motionUnavailable.Clear();
        _campPoses.Clear();
        _formFailed.Clear();
        _camping = false;
        WalkSpeed = 0;
        WalkDistancePixels = 0;
        TurnedBack = 0f;
        _shown.Clear();
        _showFailed.Clear();
        _fitted.Clear();
        foreach (var (_, slot, _) in _heroes)
            if (slot != null) Destroy(slot.gameObject);
        _heroes.Clear();
        _keyLights.Clear();
        _corridorPlaces.Clear();
        _feet.Clear();
        _blending = false;
        _partyKey = null;
    }

    private bool _presentingHeroes;

    public void SetVisible(bool visible)
    {
        _presentingHeroes = visible;
        var driver = Runtime.Driver.Instance;
        bool combined = visible && driver?.Phase == Runtime.Phase.Crawling && Ui.CrawlUi.PreviewCurio == null &&
            ExpeditionViewStage.Instance?.PartyTextureFor(driver.Expedition) != null;
        if (_camera != null) _camera.enabled = visible && !combined;
        UpdatePaletteLighting();
    }

    // Each hero's corridor place, measured on the first frame it glides: slot x (units) and scale, and where its pelvis,
    // lower ankle and head top are on the stage (virtual px), so it can land on the same bones in DD2's fight.
    private readonly Dictionary<Transform, (float X, float Scale, float RootX, float AnkleY, float Height)> _corridorPlaces = new();
    private readonly Dictionary<Transform, float> _feet = new();
    private bool _blending;

    /// <summary>
    /// DD1's battle start where the party stands: the heroes turn to the enemy (<paramref name="turn"/> 0..1) and glide
    /// onto the places DD2's fight shows them (<paramref name="move"/> 0..1; Dd1Backdrop.HeroTargets), pelvis, ankle and
    /// head on DD2's. The fight then shows through with nothing jumping. 0, 0 is the corridor layout again.
    /// </summary>
    public void SetBattleBlend(IReadOnlyDictionary<uint, Vector3> targets, float move, float turn)
    {
        if (move <= 0f && turn <= 0f)
        {
            if (!_blending) return;
            _blending = false;
            foreach (var (_, slot, actor) in _heroes)
            {
                if (slot == null) continue;
                if (_corridorPlaces.TryGetValue(slot, out var home))
                {
                    slot.localPosition = new Vector3(home.X, slot.localPosition.y, slot.localPosition.z);
                    slot.localScale = Vector3.one * home.Scale;
                }
                if (actor != null && _motion.TryGetValue(actor, out var motion)) motion.Turn(0f);
            }
            _corridorPlaces.Clear();
            _feet.Clear();
            return;
        }
        _blending = true;
        foreach (var (guid, slot, actor) in _heroes)
        {
            if (slot == null) continue;
            if (actor != null && _motion.TryGetValue(actor, out var motion)) motion.Turn(turn);
            if (!_corridorPlaces.TryGetValue(slot, out var home))
            {
                if (move <= 0f) continue;
                _corridorPlaces[slot] = home = Measure(slot, actor);
            }
            if (home.Height <= 1f || targets == null || !targets.TryGetValue(guid, out var target) || target.z <= 1f) continue;
            var (x, feet, grow) = FightTransition.Land(home.X * PixelsPerUnit, FeetY, home.RootX, home.AnkleY, home.Height,
                                                        target.x, target.y, target.z);
            slot.localPosition = new Vector3(Mathf.Lerp(home.X, x / PixelsPerUnit, move), slot.localPosition.y, slot.localPosition.z);
            slot.localScale = Vector3.one * home.Scale * Mathf.Lerp(1f, grow, move);
            _feet[slot] = Mathf.Lerp(FeetY, feet, move);
        }
    }

    /// <summary>A stage hero's place now: slot x and scale, and its pelvis x, lower ankle y and ankle-to-head height in
    /// virtual px (the stage camera shows 1920x720 virtual px as 19.2 x 7.2 units). Height 0 if its rig is unknown.</summary>
    private (float X, float Scale, float RootX, float AnkleY, float Height) Measure(Transform slot, ActorBhv actor)
    {
        var place = (slot.localPosition.x, slot.localScale.x, 0f, 0f, 0f);
        var points = actor != null && _root != null ? HeroBones.Find(actor.GetComponentsInChildren<Transform>()) : null;
        if (points == null) return place;
        Vector2 Virtual(Vector3 world)
        {
            var local = _root.InverseTransformPoint(world);
            return new Vector2(local.x * PixelsPerUnit, 720f - local.y * PixelsPerUnit);
        }
        var (root, head, leftAnkle, rightAnkle) = points.Value;
        float ankle = Mathf.Max(Virtual(leftAnkle.position).y, Virtual(rightAnkle.position).y);
        return (slot.localPosition.x, slot.localScale.x, Virtual(root.position).x, ankle, ankle - Virtual(head.position).y);
    }

    internal static bool Fresh => Instance != null && Time.frameCount - Instance._lastHeroFrame <= 1;

    private float _nextLayerFix;

    // The combat pose drew nothing once: use the road pose from then on.
    private static bool _combatPoseFailed;
    private readonly HashSet<ActorBhv> _shown = new();
    private readonly HashSet<ActorBhv> _showFailed = new();
    private readonly HashSet<ActorBhv> _fitted = new();

    private (Vector3 Ambient, string From, float Gain) _lightNow;
    private HeroLight _firstLight = HeroLight.None;

    /// <summary>Spawned with no starting state (the combat pose), a model stays hidden until shown, as DD2 does when
    /// a fight starts: show each hero once it has loaded.</summary>
    private void ShowCombatPose()
    {
        foreach (var (_, _, actor) in _heroes)
        {
            if (actor == null || !actor.IsInitialized || actor.IsLoading || _shown.Contains(actor) || _showFailed.Contains(actor)) continue;
            try
            {
                actor.Show();
                _shown.Add(actor);
            }
            catch (System.Exception e)
            {
                _showFailed.Add(actor);
                actor.gameObject.SetActive(false);
                Plugin.Log.LogWarning("[stage] show: " + e.Message);
            }
        }
    }

    private void Update()
    {
        foreach (var motion in _motion.Values) motion.Restore();
    }

    private void UpdatePaletteLighting()
    {
        // Scene load/unload precedes DD2's lighting change. Follow the actual environment instead,
        // so neither entry nor return briefly combines the road correction with arena lighting.
        var probe = RenderSettings.ambientProbe;
        var environment = new Vector3(probe[0, 0], probe[1, 0], probe[2, 0]);
        var shadowColor = Shader.GetGlobalColor("_GlobalShadowColor");
        var shadow = new Vector3(shadowColor.r, shadowColor.g, shadowColor.b);
        if (Dd2Combat.InFight) _foughtAt = Time.unscaledTime;
        bool leaving = !Dd2Combat.InFight && _haveArenaLighting && Time.unscaledTime - _foughtAt < 3f
            && Same(_arenaEnvironment, _arenaShadow);
        if (!Dd2Combat.InFight && !leaving)
        {
            _roadEnvironment = environment;
            _roadShadow = shadow;
            _haveRoadLighting = true;
        }
        bool arenaLighting = leaving || Dd2Combat.InFight && (!_haveRoadLighting || !Same(_roadEnvironment, _roadShadow));
        if (arenaLighting && !leaving)
        {
            var arenaEnvironment = environment;
            var arenaShadow = shadow;
            _arenaEnvironment = arenaEnvironment;
            _arenaShadow = arenaShadow;
            _haveArenaLighting = true;
        }
        float modelGain = arenaLighting ? 1f : Mathf.Max(0f, Plugin.HeroModelBrightness.Value);
        (_palette ??= new HeroCombatPalette(this, corridor: true)).SetArenaLighting(arenaLighting, modelGain);
        _lightNow = (Ambient: environment, From: leaving ? "leaving the arena"
            : (arenaLighting ? "arena" : "road"), Gain: modelGain);
        bool Same(Vector3 light, Vector3 shade)
        {
            if ((environment - light).sqrMagnitude <= 1E-06f) return (shadow - shade).sqrMagnitude <= 1E-06f;
            return false;
        }
    }

    internal static string LightState => Instance == null ? "" : Instance.DescribeLight();

    private string DescribeLight() =>
        $"ambient {_lightNow.Ambient.x:0.000} {_lightNow.Ambient.y:0.000} {_lightNow.Ambient.z:0.000}, {_lightNow.From}, gain {_lightNow.Gain:0.0}, "
            + $"{(_camera != null && _camera.enabled ? "stage" : "3D scene")}, first hero x{_firstLight.R:0.00} {_firstLight.G:0.00} {_firstLight.B:0.00}, "
            + $"lamps {_firstLight.Left.Strength:0.0} left {_firstLight.Right.Strength:0.0} right";

    private void LateUpdate()
    {
        WalkContactErrorPixels = 0;
        ShowCombatPose();
        if (_light != null) _light.intensity = LightIntensity * _exposure;
        foreach (var k in _keyLights) if (k != null) k.intensity = LightIntensity * 2f * _exposure;
        CheckNotBlack();
        bool bindMotion = Time.unscaledTime >= _nextMotionBind;
        for (int i = 0; i < _heroes.Count; i++)
        {
            var slot = _heroes[i].slot;
            if (slot == null) continue;
            var p = slot.localPosition;
            float feet = _feet.TryGetValue(slot, out var battleFeet) ? battleFeet : FeetY;
            slot.localPosition = new Vector3(p.x, (720f - feet) / PixelsPerUnit, p.z);
            var actor = _heroes[i].actor;
            if (actor == null || actor.IsLoading || !_shown.Contains(actor)) continue;
            if (ResyncForm(actor)) continue;
            if (bindMotion && _checked && !RendersBlack) FitHero(slot, actor);
            if (ShieldbreakerModel.IsShieldbreaker(actor))
            {
                bool fallback = !ShieldbreakerModel.IsReady(actor);
                foreach (var r in actor.GetComponentsInChildren<Renderer>(true))
                {
                    if (fallback) { if (!_fallbackVisibility.ContainsKey(r)) _fallbackVisibility[r] = r.forceRenderingOff; r.forceRenderingOff = true; }
                    else if (_fallbackVisibility.TryGetValue(r, out bool original)) { r.forceRenderingOff = original; _fallbackVisibility.Remove(r); }
                }
            }
            _palette.Apply(actor);
            LightHero(slot, actor);
            if (!_motion.TryGetValue(actor, out var motion) && !_motionUnavailable.Contains(actor)
                && _checked && !RendersBlack && (bindMotion || _camping && !_campPoses.ContainsKey(actor)))
            {
                try
                {
                    motion = CorridorHeroMotion.TryCreate(actor, slot);
                    if (motion != null) _motion.Add(actor, motion);
                }
                catch (System.Exception e)
                {
                    _motionUnavailable.Add(actor);
                    Plugin.Log.LogWarning($"[stage-walk] {actor.GetActorGuid()}: {e.Message}; retaining native pose");
                }
            }
            UpdateCampPose(actor, slot, motion);
            if (!_camping && !_blending) motion?.TurnBack(TurnedBack);
            if (!_camping) motion?.Apply(WalkDistancePixels, Time.unscaledDeltaTime, _presentingHeroes);
            if (motion != null && actor.GetComponent<ExportedHeroModel>() == null)
                WalkContactErrorPixels = Mathf.Max(WalkContactErrorPixels,motion.ContactErrorPixels);
        }
        if (bindMotion) _nextMotionBind = Time.unscaledTime + 0.5f;
        // Actor parts load asynchronously and may arrive on other layers: keep everything on ours.
        if (_root == null || Time.unscaledTime < _nextLayerFix) return;
        _nextLayerFix = Time.unscaledTime + 0.5f;
        foreach (var (_, slot, _) in _heroes)
            if (slot != null)
                foreach (var t in slot.GetComponentsInChildren<Transform>(includeInactive: true))
                    if (t.gameObject.layer != Layer) t.gameObject.layer = Layer;
    }

    private void LightHero(Transform slot, ActorBhv actor)
    {
        float x = slot.localPosition.x * 100f;
        var view = ExpeditionViewStage.Instance;
        var exp = Driver.Instance?.Expedition;
        var light = _camping && ((object)view == null || !view.LightsCamp(exp))
            ? HeroLight.Campfire((960f - x) / 100f, HeroLight.Flicker(Time.unscaledTime), view?.ShowsCamp(exp) ?? false)
            .Scaled(ExpeditionViewStage.LightStrength) : (view != null ? view.LightAt(x) : HeroLight.None);
        if (slot == _heroes[0].slot) _firstLight = light;
        _palette.Light(actor, in light, 4f * HeroScale);
    }

    private static readonly HarmonyLib.AccessTools.FieldRef<ActorBhv, int> ArtModeIndex =
        HarmonyLib.AccessTools.FieldRefAccess<ActorBhv, int>("m_ActorArtModeIndex");
    private readonly HashSet<ActorBhv> _formFailed = new();

    /// <summary>DD2 resets a transformed hero's data mode at battle end without the event that swaps its art (see
    /// StageHeroForm), so this stage model can keep the beast after an in-place fight. Switch it back, then bind
    /// its walk again on the new root.</summary>
    private bool ResyncForm(ActorBhv actor)
    {
        if (_formFailed.Contains(actor)) return false;
        try
        {
            int count = actor.GetNumModes();
            if (count < 2 || Dd2Combat.InFight) return false;
            int index = ArtModeIndex(actor);
            string drawn = index >= 0 && index < count ? actor.GetIdForMode(index) : null;
            string data = Dd2Api.Actor(actor.GetActorGuid())?.ActorDataMode?.Id;
            if (data == null || data == drawn) return false;
            var modes = new string[count];
            for (int m = 0; m < count; m++) modes[m] = actor.GetIdForMode(m);
            string target = StageHeroForm.Resync(false, actor.IsTimelinePlaying, drawn, data, modes);
            if (target == null) return false;
            if (_motion.TryGetValue(actor, out var motion))
            {
                motion.Release();
                _motion.Remove(actor);
            }
            _motionUnavailable.Remove(actor);
            _campPoses.Remove(actor);
            _fitted.Remove(actor);
            actor.SetMode(target);
            Plugin.Log.LogInfo($"[stage] hero {actor.GetActorGuid()}: form {drawn} -> {target} (data mode reset after the fight)");
            return true;
        }
        catch (System.Exception e)
        {
            _formFailed.Add(actor);
            Plugin.Log.LogWarning($"[stage] form resync {actor.GetActorGuid()}: {e.Message}; retaining drawn form");
            return false;
        }
    }

    private void UpdateCampPose(ActorBhv actor, Transform slot, CorridorHeroMotion motion)
    {
        // Fit and bind from the normal standing pose first, including a cold resume at camp.
        // Measuring a seated hero as if it were standing would enlarge it on the first frame.
        if (!_checked || RendersBlack) return;
        if (!_campPoses.TryGetValue(actor, out bool wasCamping) || wasCamping != _camping)
        {
            if (_camping)
            {
                // DD2's inn uses this state too. Imported heroes retain their own authored idle;
                // sampling a donor's sitting motion would otherwise move Vilhelm's attachment root.
                if (!SoulsHeroClasses.IsVilhelm(actor))
                {
                    if (actor.HasAnimatorState("inn_idle")) actor.SetAnimatorState("inn_idle");
                    else if (actor.HasAnimatorState("idle_neutral")) actor.SetAnimatorState("idle_neutral");
                }
            }
            else if (wasCamping) actor.SetIdleAnimatorState(.18f);
            _campPoses[actor] = _camping;
        }
        if (_camping) motion?.SetCampFacing(slot.localPosition.x * 100f > 960f, !SoulsHeroClasses.IsVilhelm(actor));
        else if (wasCamping && !_blending) motion?.Turn(0f);
    }

    private (int Renderer, int Layer, bool Post)? _best;
    private const float FittedHeight = 4f;

    /// <summary>DD1 heroes stand about 400 px tall in the 720 px scene: scale each model's body to that.</summary>
    private void FitToDd1()
    {
        foreach (var (_, slot, actor) in _heroes)
            FitHero(slot, actor);
    }

    private void FitHero(Transform slot, ActorBhv actor)
    {
        if (_blending || slot == null || !PresentationReady(actor) || _fitted.Contains(actor)) return;
        var body = actor.GetComponentsInChildren<Renderer>().Where(r => r is SkinnedMeshRenderer)
            .OrderByDescending(r => r.bounds.size.x * r.bounds.size.y).FirstOrDefault();
        if (body == null) return;
        var shieldbreaker = actor.GetComponent<ShieldbreakerModel>();
        var exported = actor.GetComponent<ExportedHeroModel>();
        float height = exported is { Ready: true } ? exported.BodyHeight
            : shieldbreaker is { Ready: true } ? shieldbreaker.BodyHeight : body.bounds.size.y;
        float unscaled = height / Mathf.Max(0.01f, slot.lossyScale.y);
        float fit = Mathf.Clamp(4.0f / Mathf.Max(0.1f, unscaled), 0.5f, 6f);
        slot.localScale = Vector3.one * HeroScale * fit;
        _fitted.Add(actor);
        Plugin.Log.LogInfo($"[stage] hero {actor.GetActorGuid()}: body {unscaled:0.00} units -> scale {fit:0.00}");
    }

    private static int RendererCount()
    {
        try
        {
            var asset = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            var field = asset?.GetType().GetField("m_RendererDataList", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return field?.GetValue(asset) is System.Array list ? list.Length : 0;
        }
        catch (System.Exception) { return 0; }
    }

    private void StartSearch()
    {
        int count = RendererCount();
        var renderers = new List<int>();
        if (_mainRenderer >= 0) renderers.Add(_mainRenderer);
        for (int i = 0; i < count; i++) if (!renderers.Contains(i)) renderers.Add(i);
        if (renderers.Count == 0) renderers.Add(-1);
        var layers = new List<int> { LayerMask.NameToLayer("Characters"), LayerMask.NameToLayer("ForUI") }.Where(l => l >= 0).Distinct().ToList();
        if (layers.Count == 0) layers.Add(Layer);
        // DD2 may rely on its post-processing (tonemapping, exposure) to bring characters up: try with and without.
        _search = renderers.SelectMany(r => layers.SelectMany(l => new[] { (r, l, false), (r, l, true) })).ToList();
        _results.Clear();
        Plugin.Log.LogInfo($"[stage] looking for a camera setup that lights the heroes: {renderers.Count} renderers x {layers.Count} layers");
        Apply(_search[0]);
    }

    /// <summary>Film the heroes with this URP renderer, on this layer (camera and lights follow).</summary>
    private void Apply((int Renderer, int Layer, bool Post) setup)
    {
        if (setup.Renderer >= 0 && _urpData != null) _setRenderer?.Invoke(_urpData, new object[] { setup.Renderer });
        _urpData?.GetType().GetProperty("renderPostProcessing")?.SetValue(_urpData, setup.Post);
        _layer = setup.Layer;
        int mask = DeferredMask() | (1 << setup.Layer);
        if (_camera != null) _camera.cullingMask = mask;
        if (_light != null) _light.cullingMask = mask;
        foreach (var k in _keyLights) if (k != null) k.cullingMask = mask;
        _nextLayerFix = 0f;   // re-layer the heroes now
    }

    private readonly List<Light> _keyLights = new();
    private float _exposure = 1f;
    private int _tries;
    private float _nextCheck;
    private int _lastHeroFrame = -1;
    private int _firstProbeFrame = -1;

    /// <summary>
    /// Once the models have loaded, read the picture back now and then and raise the stage's lights and ambient until
    /// the heroes look lit (DD2's own lighting is set up per arena, which this far-away stage doesn't have). Only if
    /// even that stays near black does the crawl fall back to DD2's flat hero art.
    /// </summary>
    private void CheckNotBlack()
    {
        if (_checked || _texture == null || _camera == null || !_camera.enabled) return;
        if (!_heroes.Any(h => PresentationReady(h.actor))) { _loadedAt = -1f; return; }
        if (_loadedAt < 0)
        {
            _loadedAt = Time.unscaledTime;
            _nextCheck = _loadedAt + 1f;
            _firstProbeFrame = Time.frameCount;
            return;
        }
        // A hidden Unity window can keep updating the crawl without rendering cameras.
        // Wait for a fresh frame of this party before testing the target's alpha.
        if (_lastHeroFrame <= _firstProbeFrame || Time.frameCount - _lastHeroFrame > 1) return;
        if (Time.unscaledTime < _nextCheck) return;
        _nextCheck = Time.unscaledTime + 0.6f;
        var prev = RenderTexture.active;
        RenderTexture.active = _texture;
        var tex = new Texture2D(_texture.width, _texture.height, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, _texture.width, _texture.height), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        var px = tex.GetPixels32();
        Destroy(tex);
        long sum = 0;
        int count = 0, visible = 0;
        for (int i = 0; i < px.Length; i += 7)
        {
            if (px[i].a > 20) visible++;
            if (px[i].a > 200) { sum += px[i].r + px[i].g + px[i].b; count++; }
        }
        float brightness = count == 0 ? 0f : sum / (count * 3f * 255f);
        // DD2's heroes are inked: fully opaque pixels are mostly outlines and shadows, so "dark" says nothing.
        // Show the models as soon as they draw at all; fall back only if nothing drew.
        _checked = true;
        _checkedFrame = Time.frameCount;
        _search = null;
        RendersBlack = visible < 200;
        if (RendersBlack && Ui.CrawlSceneryCheck.OwnsSession)
        {
            foreach (var (_, slot, actor) in _heroes)
            {
                if (actor == null || slot == null) continue;
                var body = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .OrderByDescending(r => r.bounds.size.sqrMagnitude).FirstOrDefault();
                if (body == null) continue;
                Plugin.Log.LogInfo($"[stage check] {actor.GetActorGuid()} layer={body.gameObject.layer}, active={body.gameObject.activeInHierarchy}, enabled={body.enabled}, hidden={body.forceRenderingOff}, body={body.bounds}, viewport={_camera.WorldToViewportPoint(body.bounds.center)}, shader={body.sharedMaterial?.shader?.name}, camera mask={_camera.cullingMask}");
            }
        }
        if (RendersBlack && !_combatPoseFailed && Plugin.HeroModelPose.Value != "neutral")
        {
            // The combat pose drew nothing: spawn the party again in the road pose before giving up on the models.
            _combatPoseFailed = true;
            Plugin.Log.LogInfo($"[stage] hero models: {visible} visible samples in the combat pose -> trying the road pose");
            _partyKey = null;
            _checked = false;
            RendersBlack = false;
            return;
        }
        if (!RendersBlack) FitToDd1();
        Plugin.Log.LogInfo($"[stage] hero models: {visible} visible samples (opaque brightness {brightness:0.000}) -> {(RendersBlack ? "nothing drawn, using DD2's flat art" : "shown")}");
        return;
        if (_search != null)
        {
            var setup = _search[_results.Count];
            // Post-processing may make the whole picture opaque: count only setups that keep the background clear.
            bool clear = count < px.Length / 7 * 0.6f;
            _results.Add((setup.Renderer, setup.Layer, setup.Post, count >= 200 && clear ? brightness : 0f));
            Plugin.Log.LogInfo($"[stage] renderer {setup.Renderer}, layer {LayerMask.LayerToName(setup.Layer)}, post {setup.Post}: brightness {brightness:0.000} ({count} samples{(clear ? "" : ", opaque background")})");
            if (_results.Count < _search.Count) { Apply(_search[_results.Count]); return; }
            var best = _results.OrderByDescending(r => r.Brightness).First();
            _search = null;
            _best = (best.Renderer, best.Layer, best.Post);
            Apply(_best.Value);
            Plugin.Log.LogInfo($"[stage] best: renderer {best.Renderer}, layer {LayerMask.LayerToName(best.Layer)}, post {best.Post} ({best.Brightness:0.000})");
            _nextCheck = Time.unscaledTime + 0.6f;
            return;
        }
        _tries++;
        if (count >= 200 && brightness >= 0.15f)
        {
            _checked = true;
            Plugin.Log.LogInfo($"[stage] hero models lit: brightness {brightness:0.000} at exposure {_exposure:0.0}");
            return;
        }
        if (_tries < 8 && count >= 200 && _exposure < 40f)
        {
            _exposure = Mathf.Min(40f, _exposure * Mathf.Clamp(0.25f / Mathf.Max(brightness, 0.01f), 1.5f, 4f));
            Plugin.Log.LogInfo($"[stage] hero models too dark ({brightness:0.000}), exposure -> {_exposure:0.0}");
            return;
        }
        _checked = true;
        RendersBlack = count < 200 || brightness < 0.05f;
        Plugin.Log.LogInfo($"[stage] hero models: {count} opaque samples, brightness {brightness:0.000} at exposure {_exposure:0.0} -> {(RendersBlack ? "too dark, using DD2's flat art" : "shown")}");
    }
}
