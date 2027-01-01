using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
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

    /// <summary>The party's models have been seen in the stage's picture and may be shown.</summary>
    public static bool Lit => Instance is { } stage && stage != null && stage._checked && !RendersBlack && Time.frameCount > stage._checkedFrame;

    /// <summary>The party's models are still on their way: loading, or not seen in the stage's picture yet.</summary>
    internal static bool Coming => Plugin.HeroModels.Value && Instance != null && !RendersBlack && !Lit;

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

    /// <summary>The models drew nothing (looked at once they loaded): the crawl uses DD2's flat art instead.</summary>
    public static bool RendersBlack { get; private set; }

    internal static bool Camping => Instance != null && Instance._camping;
    internal static int FootfallCount { get; private set; }
    internal static (float X, float Force, uint Hero) Footfall(int index) => Footfalls[index % Footfalls.Length];

    /// <summary>The hero who stands in <paramref name="slot"/> sets a foot down.</summary>
    internal static void FootDown(Transform slot, Vector3 foot, float force)
    {
        if (Instance == null || Instance._root == null) return;
        Footfalls[FootfallCount++ % Footfalls.Length] = (Instance._root.InverseTransformPoint(foot).x * PixelsPerUnit, force,
            Instance._heroes.Find(h => h.slot == slot).guid);
    }

    internal static int Recent(int next) => Mathf.Max(next, FootfallCount - Footfalls.Length / 2);
    private bool _checked;
    private int _checkedFrame = int.MaxValue;
    internal const float PixelsPerUnit = 100f;         // 1920x720 virtual pixels = 19.2 x 7.2 world units
    private static readonly Vector3 Origin = new(20000f, 20000f, 0f);

    private Camera _camera;
    private RenderTexture _texture;
    private Transform _root;
    private readonly List<(uint guid, Transform slot, ActorBhv actor)> _heroes = new();
    private readonly List<uint> _party = new();
    private bool _camping;
    private bool _waitingForCreator;
    private readonly Dictionary<ActorBhv, bool> _campPoses = new();
    private HeroCombatPalette _palette;

    public static float HeroScale = 1f;
    /// <summary>Signed ground speed in world units per second; backing up uses half the forward speed.</summary>
    public static float WalkSpeed;
    public static float WalkDistancePixels;

    public static float TurnedBack;
    private static readonly (float X, float Force, uint Hero)[] Footfalls = new (float, float, uint)[32];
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
    internal bool HasHeroModel(uint guid)
    {
        foreach (var hero in _heroes)
            if (hero.guid == guid && PresentationReady(hero.actor)) return true;
        return false;
    }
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

    /// <summary>Where a hero's head is on this stage now, or null.</summary>
    internal Vector3? Head(uint guid)
    {
        var actor = _heroes.Find(h => h.guid == guid).actor;
        return PresentationReady(actor) ? ActorHeads.Of(actor) : null;
    }

    /// <summary>Where the stage's own picture shows a point of it (1920 by 720).</summary>
    internal Vector2 OnThePage(Vector3 point)
    {
        var at = _root.InverseTransformPoint(point) * PixelsPerUnit;
        return new Vector2(at.x, 720f - at.y);
    }

    internal Camera CreateExpeditionCamera(GameObject owner)
    {
        var camera = owner.AddComponent<Camera>();
        camera.CopyFrom(_camera);
        camera.enabled = false;
        if (_urpData != null)
        {
            var type = _urpData.GetType();
            var data = owner.GetComponent(type) ?? owner.AddComponent(type);
            if (_mainRenderer >= 0) _setRenderer?.Invoke(data, new object[] { _mainRenderer });
            type.GetProperty("renderPostProcessing")?.SetValue(data, false);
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
    private Texture _savedTable;
    private bool _graded, _ownTable;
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

    /// <summary>This camera draws the party on the road or under a fight's cover.</summary>
    internal static bool Films(Camera camera) => camera != null
        && (Instance != null && camera == Instance._camera || camera == ExpeditionViewStage.Instance?.PartyCamera);

    private void OnBeginCamera(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam)
    {
        bool expedition = cam == ExpeditionViewStage.Instance?.PartyCamera;
        if (cam != _camera && !expedition) return;
        _savedFog = Shader.GetGlobalFloat(FogEnabled);
        _savedAmbient = Shader.GetGlobalColor(Ambient);
        _savedAmbientNoShadow = Shader.GetGlobalColor(AmbientNoShadow);
        _savedUnityFog = RenderSettings.fog;
        // A fight behind the cover brings its arena's colour table and then switches the grading off. These pictures
        // keep the road's until the fight itself shows through: without it the heroes turned yellow halfway.
        if (Dd2Grading.Known && (expedition ? ExpeditionViewStage.Instance.PartyTable : ExpeditionViewStage.Instance?.ColourTable) is { } table)
        {
            _ownTable = true;
            _savedTable = Dd2Grading.Table;
            _graded = Dd2Grading.On;
            Dd2Grading.Table = table;
            Dd2Grading.On = true;
        }
        Shader.SetGlobalFloat(FogEnabled, 0f);
        float lighting = expedition ? Plugin.HeroModelBrightness.Value : 1f;
        var ambient = StageAmbient;
        if (expedition)
        {
            ambient *= Core.Dungeon.RegionalScenery.Of(Runtime.Driver.Instance?.Expedition?.Quest) switch
            {
                "dd2_city" => new Color(1.34f, 1.18f, 1.12f),
                "dd2_farm" => new Color(1.27f, 1.22f, 1.12f),
                "dd2_forest" => new Color(1.14f, 1.25f, 1.40f),
                "dd2_coast" => new Color(1.12f, 1.24f, 1.33f),
                "darkestdungeon_1" or "darkestdungeon_2" => new Color(1.32f, 1.16f, 1.24f),
                "darkestdungeon_3" => new Color(1.32f, 1.12f, 1.2f),
                "darkestdungeon_4" => new Color(1.38f, 1.16f, 1.22f),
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
        if (!_ownTable) return;
        _ownTable = false;
        Dd2Grading.Table = _savedTable;
        Dd2Grading.On = _graded;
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

    /// <summary>Show these actors, rank 1 first, at DD1's rank positions. A hero already standing here keeps the model:
    /// only a newcomer to the party has everyone made again.</summary>
    public void SetParty(IReadOnlyList<uint> guids, IReadOnlyList<float> rankX, bool camping = false)
    {
        if (!SameParty(guids) && AllHere(guids)) Regroup(guids);
        if (SameParty(guids))
        {
            // On the road the others step up when someone falls; to the camp and back they are put there in the dark.
            bool stepUp = _presentingHeroes && !camping && !_camping;
            _camping = camping;
            // Camp entry, leaving camp and changing a living hero's rank must move the existing actor.
            // Actor loading is independent of formation; rebuilding here loses pose and flashes the fallback art.
            if (!_blending)
                for (int i = 0; i < _heroes.Count && i < rankX.Count; i++)
                {
                    var slot = _heroes[i].slot;
                    if (slot == null) continue;
                    float x = rankX[i] / PixelsPerUnit, back = 0f;
                    if (_directed.TryGetValue(guids[i], out var place)) (x, back) = (x + place.Side / PixelsPerUnit, place.Back);
                    else if (stepUp && _directed.Count == 0) x = Mathf.MoveTowards(slot.localPosition.x, x, StepUpSpeed * Time.unscaledDeltaTime);
                    slot.localPosition = new Vector3(x, (720f - FeetY) / PixelsPerUnit, back);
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
        _party.AddRange(guids);

        for (int i = 0; i < guids.Count && i < rankX.Count; i++)
        {
            var slot = new GameObject("DD3HeroSlot" + i).transform;
            slot.SetParent(_root, false);
            slot.localPosition = new Vector3(rankX[i] / PixelsPerUnit, (720f - FeetY) / PixelsPerUnit, 0f);
            slot.localRotation = CorridorHeroMotion.Standing;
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
        LookAgain();
    }

    private const float StepUpSpeed = 5.5f;   // a rank in a third of a second

    // Where a close-up has somebody stand: to the side of their own place, in the road's pixels, and away from the viewer.
    private readonly Dictionary<uint, (float Side, float Back)> _directed = new();

    internal void Direct(uint guid, float side, float back) => _directed[guid] = (side, back);

    /// <summary>Everybody back to their own places.</summary>
    internal void AtEase() => _directed.Clear();

    /// <summary>How far to the side of their own place this hero stands now.</summary>
    internal float Aside(uint guid) => _directed.TryGetValue(guid, out var place) ? place.Side : 0f;

    private bool AllHere(IReadOnlyList<uint> guids) =>
        _heroes.Count > 0 && guids.Count > 0 && guids.All(g => _heroes.Any(h => h.guid == g && h.slot != null));

    private bool SameParty(IReadOnlyList<uint> guids)
    {
        if (_party.Count == 0 || _party.Count != guids.Count) return false;
        for (int i = 0; i < guids.Count; i++) if (_party[i] != guids[i]) return false;
        return true;
    }

    /// <summary>Someone fell, or the ranks changed: the dead leave the stage and the others take their new order.</summary>
    private void Regroup(IReadOnlyList<uint> guids)
    {
        foreach (var hero in _heroes)
            if (!guids.Contains(hero.guid)) Dismiss(hero.slot, hero.actor);
        var standing = guids.Select(g => _heroes.First(h => h.guid == g)).ToList();
        _heroes.Clear();
        _heroes.AddRange(standing);
        _party.Clear();
        _party.AddRange(guids);
    }

    /// <summary>A fight ends and some of the party fell in it: the others go back to the road in closed ranks, as they
    /// stand in the fight, and nobody slides on the way.</summary>
    internal void CloseRanks()
    {
        if (_heroes.TrueForAll(h => !Dd2Api.IsDead(h.guid))) return;
        Regroup(_heroes.Where(h => !Dd2Api.IsDead(h.guid)).Select(h => h.guid).ToList());
        for (int i = 0; i < _heroes.Count; i++)
            if (_heroes[i].slot is { } slot && _steps.TryGetValue(slot, out var step))
                step.X = HeroFormation.X(i, camping: false) / PixelsPerUnit;
    }

    private void Dismiss(Transform slot, ActorBhv actor)
    {
        if (actor != null)
        {
            if (_motion.TryGetValue(actor, out var motion)) { motion.Release(); _motion.Remove(actor); }
            _motionUnavailable.Remove(actor);
            _campPoses.Remove(actor);
            _formFailed.Remove(actor);
            _shown.Remove(actor);
            _showFailed.Remove(actor);
            _fitted.Remove(actor);
            foreach (var renderer in actor.GetComponentsInChildren<Renderer>(true)) _fallbackVisibility.Remove(renderer);
        }
        if (slot == null) return;
        _steps.Remove(slot);
        _feet.Remove(slot);
        Destroy(slot.gameObject);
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
        _steps.Clear();
        _feet.Clear();
        _blending = false;
        _party.Clear();
    }

    private bool _presentingHeroes;
    internal static bool Presenting => Instance != null && Instance._presentingHeroes;

    public void SetVisible(bool visible)
    {
        _presentingHeroes = visible;
        var driver = Runtime.Driver.Instance;
        bool combined = visible && (driver?.Phase == Runtime.Phase.Crawling || ResolveStage.Shows != 0) && Ui.CrawlUi.PreviewCurio == null &&
            ExpeditionViewStage.Instance?.PartyTextureFor(driver.Expedition) != null;
        if (driver?.Phase == Runtime.Phase.Crawling) _crawlCamera = combined ? ExpeditionViewStage.Instance.PartyCamera : null;
        if (_camera != null) _camera.enabled = visible && !combined;
        UpdatePalette();
    }

    /// <summary>What a fight in place needs to know of a stage hero.</summary>
    private sealed class BattleStep
    {
        public float X, Scale;                       // its corridor place: slot x (units) and scale
        public float Aside;                          // how much further round the crawl's camera saw it than this stage's
        public float Yaw;                            // how far round the fight shows it
    }

    private readonly Dictionary<Transform, BattleStep> _steps = new();
    private readonly Dictionary<Transform, float> _feet = new();
    private bool _blending;
    private float _battleTurn;
    private Camera _crawlCamera;   // the camera that drew the party into the crawl's last picture, if it wasn't ours

    // How far round DD2's fight shows its ranks, front first, until this fight has been measured: its camera stands
    // before the middle of the field, so it sees the back ranks more from the front.
    private static readonly float[] UsualYaws = { 94f, 100f, 107f, 112f };

    /// <summary>
    /// DD1's battle start where the party stands: the heroes take up the fight's stance (<paramref name="turn"/> 0..1)
    /// and glide onto the places DD2's fight shows them (<paramref name="move"/> 0..1; Dd1Backdrop.HeroTargets), as large
    /// and turned as far as there. The fight then shows through with nothing jumping. 0, 0 is the corridor layout as the
    /// crawl's last picture showed it.
    /// </summary>
    internal void SetBattleBlend(IReadOnlyDictionary<uint, Dd1Backdrop.HeroPlace> targets, float move, float turn)
    {
        _battleTurn = turn;
        for (int rank = 0; rank < _heroes.Count; rank++)
        {
            var (guid, slot, actor) = _heroes[rank];
            if (slot == null) continue;
            if (!_steps.TryGetValue(slot, out var step))
            {
                _steps[slot] = step = new BattleStep { X = slot.localPosition.x, Scale = slot.localScale.x };
                if (_crawlCamera != null)
                    step.Aside = -CorridorHeroMotion.Yaw(slot.position - _crawlCamera.transform.position);
            }
            step.Yaw = UsualYaws[Mathf.Min(rank, UsualYaws.Length - 1)];
            if (targets == null || actor == null || !targets.TryGetValue(guid, out var target) || target.Size <= 1f) continue;
            var own = actor.transform;
            step.Yaw = Mathf.Lerp(step.Yaw, Mathf.DeltaAngle(own.localEulerAngles.y, target.Yaw), move);
            float size = target.Size / (PixelsPerUnit * Mathf.Max(0.001f, own.localScale.y));
            slot.localPosition = new Vector3(Mathf.Lerp(step.X, target.X / PixelsPerUnit, move), slot.localPosition.y, slot.localPosition.z);
            slot.localScale = Vector3.one * Mathf.Lerp(step.Scale, size, move);
            _feet[slot] = Mathf.Lerp(FeetY, target.Feet, move);
        }
        _blending = true;
    }

    /// <summary>The fight is over: the heroes are back in the corridor layout.</summary>
    internal void EndBattleBlend()
    {
        if (!_blending) return;
        _blending = false;
        foreach (var (_, slot, _) in _heroes)
        {
            if (slot == null || !_steps.TryGetValue(slot, out var step)) continue;
            slot.localPosition = new Vector3(step.X, slot.localPosition.y, slot.localPosition.z);
            slot.localScale = Vector3.one * step.Scale;
        }
        _steps.Clear();
        _feet.Clear();
    }

    /// <summary>The same hero stands on this stage and in DD2's fight. The one still hidden takes up the other's idle
    /// where it is, so that the change from one picture to the other doesn't show.</summary>
    internal void MatchIdle(IEnumerable<ActorBhv> fighters, bool stageLeads)
    {
        foreach (var fighter in fighters)
        {
            var own = fighter == null ? null : _heroes.FirstOrDefault(h => h.guid == fighter.GetActorGuid()).actor;
            if (own == null || own.IsLoading || own.IsTimelinePlaying || fighter.IsTimelinePlaying) continue;
            Animator mine = own.GetCurrentAnimator(), theirs = fighter.GetCurrentAnimator();
            var (lead, follow) = stageLeads ? (mine, theirs) : (theirs, mine);
            if (lead == null || follow == null || !lead.isInitialized || !follow.isInitialized
                || lead.IsInTransition(0) || follow.IsInTransition(0)) continue;
            var idle = lead.GetCurrentAnimatorStateInfo(0);
            if (follow.GetCurrentAnimatorStateInfo(0).fullPathHash == idle.fullPathHash)
                follow.Play(idle.fullPathHash, 0, Mathf.Repeat(idle.normalizedTime, 1f));
        }
    }

    internal static bool Fresh => Instance != null && Time.frameCount - Instance._lastHeroFrame <= 1;

    private float _nextLayerFix;

    // The combat pose drew nothing once: use the road pose from then on.
    private static bool _combatPoseFailed;
    private readonly HashSet<ActorBhv> _shown = new();
    private readonly HashSet<ActorBhv> _showFailed = new();
    private readonly HashSet<ActorBhv> _fitted = new();

    private (Vector3 Ambient, float Gain) _lightNow;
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

    private void UpdatePalette()
    {
        // Whatever light is around it, this stage lacks what makes DD2's own fight view brighter, so the gain stays:
        // lowering it with the arena's light left the heroes at half their brightness until the fight showed through.
        float modelGain = Mathf.Max(0f, Plugin.HeroModelBrightness.Value);
        (_palette ??= new HeroCombatPalette(this, corridor: true)).Brighten(modelGain);
        var probe = RenderSettings.ambientProbe;
        _lightNow = (new Vector3(probe[0, 0], probe[1, 0], probe[2, 0]), modelGain);
    }

    internal static string LightState => Instance == null ? "" : Instance.DescribeLight();

    private string DescribeLight() =>
        $"ambient {_lightNow.Ambient.x:0.000} {_lightNow.Ambient.y:0.000} {_lightNow.Ambient.z:0.000}, gain {_lightNow.Gain:0.0}, "
            + $"{(_camera != null && _camera.enabled ? "stage" : "3D scene")}, first hero x{_firstLight.R:0.00} {_firstLight.G:0.00} {_firstLight.B:0.00}, "
            + $"lamps {_firstLight.Left.Strength:0.0} left {_firstLight.Right.Strength:0.0} right";

    private void LateUpdate()
    {
        WalkContactErrorPixels = 0;
        ShowCombatPose();
        if (_light != null) _light.intensity = LightIntensity;
        foreach (var k in _keyLights) if (k != null) k.intensity = LightIntensity * 2f;
        LookForParty();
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
                if (fallback || _fallbackVisibility.Count > 0) foreach (var r in actor.GetComponentsInChildren<Renderer>(true))
                {
                    if (fallback) { if (!_fallbackVisibility.ContainsKey(r)) _fallbackVisibility[r] = r.forceRenderingOff; r.forceRenderingOff = true; }
                    else if (_fallbackVisibility.TryGetValue(r, out bool original)) { r.forceRenderingOff = original; _fallbackVisibility.Remove(r); }
                }
            }
            _palette.Apply(actor);
            LightHero(slot, actor, _heroes[i].guid);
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
            if (!_camping) TurnHero(slot, motion);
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

    private void TurnHero(Transform slot, CorridorHeroMotion motion)
    {
        if (_blending && _steps.TryGetValue(slot, out var step))
        {
            if (motion != null) motion.Turn(_battleTurn, step.Aside, step.Yaw, Time.unscaledDeltaTime);
            else slot.localRotation = Quaternion.Euler(0f,
                Mathf.Lerp(CorridorHeroMotion.StandingYaw + step.Aside, step.Yaw, _battleTurn), 0f);
        }
        else motion?.Face(Mathf.Abs(WalkDistancePixels) > .000001f, TurnedBack, Time.unscaledDeltaTime);
    }

    private void LightHero(Transform slot, ActorBhv actor, uint hero)
    {
        float x = slot.localPosition.x * 100f;
        var view = ExpeditionViewStage.Instance;
        var exp = Driver.Instance?.Expedition;
        var light = _camping && (view is null || !view.LightsCamp(exp))
            ? HeroLight.Campfire((960f - x) / 100f, HeroLight.Flicker(Time.unscaledTime), view?.ShowsCamp(exp) ?? false)
            .Scaled(ExpeditionViewStage.LightStrength) : (view != null ? view.LightOnFigure(x) : HeroLight.None);
        if (view != null) light = view.LightFor(hero, in light);
        if (slot == _heroes[0].slot) _firstLight = light;
        _palette.Light(actor, in light, FittedHeight * HeroScale);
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
    }

    /// <summary>A hero shows what has come over them, in a motion DD2 made for it. Not every model has one.</summary>
    /// <param name="blend">Seconds from the motion before into this one; 0 begins it at once.</param>
    internal void Act(uint guid, string state, float blend = 0f)
    {
        var actor = _heroes.Find(h => h.guid == guid).actor;
        if (!PresentationReady(actor) || !actor.HasAnimatorState(state)) return;
        if (blend > 0f && actor.GetCurrentAnimator() is { } animator) animator.CrossFadeInFixedTime(state, blend);
        else actor.SetAnimatorState(state);
    }

    /// <summary>And stands, or sits at the fire, as before.</summary>
    internal void Rest(uint guid)
    {
        var actor = _heroes.Find(h => h.guid == guid).actor;
        if (!PresentationReady(actor)) return;
        if (_camping) _campPoses.Remove(actor);
        else actor.SetIdleAnimatorState(.25f);
    }

    // DD2's fight shows a unit of its models 189 px high, and their bodies are about 1.72 units tall. The party on the
    // road is as large as in the fight, so that nobody shrinks when one begins, and one size for all of DD2's heroes
    // keeps the Leper larger than the Grave Robber. Imported heroes are brought to the height of DD2's.
    private const float FightScale = 1.89f, NativeHeight = 1.72f, FittedHeight = NativeHeight * FightScale;

    private void FitHeroes()
    {
        foreach (var (_, slot, actor) in _heroes)
            FitHero(slot, actor);
    }

    private void FitHero(Transform slot, ActorBhv actor)
    {
        if (_blending || slot == null || !PresentationReady(actor) || _fitted.Contains(actor)) return;
        var shieldbreaker = actor.GetComponent<ShieldbreakerModel>();
        var exported = actor.GetComponent<ExportedHeroModel>();
        float scale = Mathf.Max(0.01f, slot.lossyScale.y);
        float height = exported is { Ready: true } ? exported.BodyHeight / scale
            : shieldbreaker is { Ready: true } ? shieldbreaker.BodyHeight / scale : NativeHeight;
        float fit = Mathf.Clamp(FittedHeight / Mathf.Max(0.1f, height), 0.5f, 6f);
        slot.localScale = Vector3.one * HeroScale * fit;
        _fitted.Add(actor);
        Plugin.Log.LogInfo($"[stage] hero {actor.GetActorGuid()}: body {height:0.00} units -> scale {fit:0.00}");
    }

    private readonly List<Light> _keyLights = new();

    // ---- The first picture of a party ----

    private const float LastModelSeconds = 2.5f;   // wait this long for the slowest model once the first is there
    private const float DrawnSeconds = 1.2f;       // and this long for them to show up in the picture
    private const int GlanceWidth = 240, GlanceHeight = 90, Seen = 24;
    private int _lastHeroFrame = -1, _probeAfter = -1;
    private float _firstReady = -1f, _probeFrom = -1f;
    private Texture2D _glance;

    /// <summary>A party just made: nothing of it has been seen yet.</summary>
    private void LookAgain()
    {
        _firstReady = _probeFrom = -1f;
        _checked = false;
        RendersBlack = false;
    }

    /// <summary>
    /// Look for the party in the stage's own picture. Its models are shown as soon as they draw at all. Only if nothing
    /// appears does the crawl fall back to DD2's flat hero art, after one more try in the road pose.
    /// </summary>
    private void LookForParty()
    {
        if (_checked || _texture == null || _camera == null || !_camera.enabled) return;
        float now = Time.unscaledTime;
        if (!_heroes.Any(h => PresentationReady(h.actor))) { _firstReady = _probeFrom = -1f; return; }
        if (_firstReady < 0f) _firstReady = now;
        if (_probeFrom < 0f)
        {
            if (now - _firstReady < LastModelSeconds && _heroes.Any(h => h.actor != null && !_showFailed.Contains(h.actor) && !PresentationReady(h.actor))) return;
            _probeFrom = now;
            _probeAfter = Time.frameCount;
            return;
        }
        // A hidden Unity window can keep updating the crawl without rendering cameras.
        // Wait for a fresh frame of this party before looking at the picture.
        if (_lastHeroFrame <= _probeAfter || Time.frameCount - _lastHeroFrame > 1) return;
        int visible = Glance();
        if (visible < Seen && now - _probeFrom < DrawnSeconds) return;
        _checked = true;
        _checkedFrame = Time.frameCount;
        RendersBlack = visible < Seen;
        if (RendersBlack) ReportUnseen();
        if (RendersBlack && !_combatPoseFailed && Plugin.HeroModelPose.Value != "neutral")
        {
            // The combat pose drew nothing: spawn the party again in the road pose before giving up on the models.
            _combatPoseFailed = true;
            Plugin.Log.LogInfo($"[stage] hero models: {visible} visible samples in the combat pose -> trying the road pose");
            _party.Clear();
            LookAgain();
            return;
        }
        if (!RendersBlack)
        {
            FitHeroes();
            _nextMotionBind = 0f;   // and let them walk from the first step
        }
        Plugin.Log.LogInfo($"[stage] hero models: {visible} of {GlanceWidth * GlanceHeight} samples drawn {now - _firstReady:0.00} s after the first loaded -> "
            + (RendersBlack ? "nothing there, using DD2's flat art" : "shown"));
    }

    /// <summary>How many points of a small copy of the picture have a hero on them. Small, so reading it back is cheap.</summary>
    private int Glance()
    {
        var small = RenderTexture.GetTemporary(GlanceWidth, GlanceHeight, 0, RenderTextureFormat.ARGB32);
        var before = RenderTexture.active;
        try
        {
            Graphics.Blit(_texture, small);
            RenderTexture.active = small;
            if (_glance == null) _glance = new Texture2D(GlanceWidth, GlanceHeight, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            _glance.ReadPixels(new Rect(0, 0, GlanceWidth, GlanceHeight), 0, 0);
        }
        finally
        {
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(small);
        }
        int visible = 0;
        foreach (var point in _glance.GetPixels32()) if (point.a > 20) visible++;
        return visible;
    }

    /// <summary>QA fixtures: say what each model that did not show up looks like to Unity.</summary>
    private void ReportUnseen()
    {
        if (!Ui.CrawlSceneryCheck.OwnsSession) return;
        foreach (var (_, slot, actor) in _heroes)
        {
            if (actor == null || slot == null) continue;
            var body = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .OrderByDescending(r => r.bounds.size.sqrMagnitude).FirstOrDefault();
            if (body == null) continue;
            Plugin.Log.LogInfo($"[stage check] {actor.GetActorGuid()} layer={body.gameObject.layer}, active={body.gameObject.activeInHierarchy}, enabled={body.enabled}, hidden={body.forceRenderingOff}, body={body.bounds}, viewport={_camera.WorldToViewportPoint(body.bounds.center)}, shader={body.sharedMaterial?.shader?.name}, camera mask={_camera.cullingMask}");
        }
    }
}
