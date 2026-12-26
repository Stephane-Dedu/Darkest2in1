using UnityEngine.AddressableAssets.ResourceLocators; // woven
using UnityEngine.Rendering; // woven
using System;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;

namespace DarkestDungeon3.Dd2;

/// <summary>Original Onyx Blade flame RGBA, attached to the original weapon bone.</summary>
internal sealed class VilhelmBlackflame : IDisposable
{
    private GameObject _root;
    private ParticleSystem _particles;
    private ParticleSystem _coreParticles;
    private GameObject _coreRoot;
    private Material _material;
    private static Texture2D _texture;
    private ParticleSystemRenderer _renderer;
    private AsyncOperationHandle<Material> _template;
    private static IResourceLocation _templateLocation;
    private float _weight;
    internal bool Visible => _weight>.01f;
    internal int ParticleCount => (_particles!=null ? _particles.particleCount : 0)+(_coreParticles!=null ? _coreParticles.particleCount : 0);
    internal bool MaterialReady => _material!=null;
    private float _diagnoseAt;
    private int _diagnosed;

    internal static VilhelmBlackflame Create(Transform weapon,GltfModel model,Matrix4x4 bind,int layer)
    {
        string path=Path.Combine(SoulsHeroClasses.Folder,"vfx","blackflame.png");
        if (!File.Exists(path)) { Plugin.Log.LogWarning("[vilhelm] private black-flame atlas is missing"); return null; }
        var result=new VilhelmBlackflame();
        try { result.Build(weapon, model, bind, layer, path); return result; }
        catch (Exception ex)
        {
            result.Dispose();
            Plugin.Log.LogWarning("[vilhelm] black flame: " + ex.Message);
            return null;
        }
    }

    private static Texture2D Atlas(string path)
    {
        if (_texture != null) return _texture;
        if (new FileInfo(path).Length > 8388608) throw new FormatException("Oversized flame atlas");
        var atlas = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false) { name = "Onyx Blade native flame",
            hideFlags = HideFlags.DontUnloadUnusedAsset, wrapMode = TextureWrapMode.Clamp };
        if (atlas.LoadImage(File.ReadAllBytes(path), markNonReadable: true) && atlas.width == 1024 && atlas.height == 1024)
            return _texture = atlas;
        UnityEngine.Object.Destroy(atlas);
        throw new FormatException("Invalid 8x8 flame atlas");
    }

    private void Build(Transform weapon, GltfModel model, Matrix4x4 bind, int layer, string path)
    {
        Atlas(path);
        if (_templateLocation == null)
        {
            foreach (var locator in Addressables.ResourceLocators)
            {
                foreach (var key in locator.Keys)
                {
                    if (!locator.Locate(key, typeof(Material), out var locations)) continue;
                    foreach (var location in locations)
                    {
                        if (string.Equals(location.InternalId,
                            "Assets/Data/Biome/City/VFX/material/vfx_burningcity_torch_fire_soft_sim_03.mat",
                            StringComparison.OrdinalIgnoreCase))
                            _templateLocation = location;
                    }
                }
            }
        }
        if (_templateLocation == null)
            throw new InvalidOperationException("Native combat flame material is unavailable");
        _template = Addressables.LoadAssetAsync<Material>(_templateLocation);
        var vertices = model.Primitives.Where(p => p.Mesh.Contains("Onyx"))
            .SelectMany(p => Enumerable.Range(0, p.VertexCount)
            .Select(i => bind.MultiplyPoint3x4(new Vector3(p.Positions[i * 3], p.Positions[i * 3 + 1],
            p.Positions[i * 3 + 2])))).ToArray();
        if (vertices.Length == 0) throw new FormatException("Onyx Blade geometry missing");
        var bounds = new Bounds(vertices[0], Vector3.zero);
        var array = vertices;
        foreach (var v in array) bounds.Encapsulate(v);
        int axis = !(bounds.size.x > bounds.size.y) ? (bounds.size.y > bounds.size.z ? 1 : 2)
            : (!(bounds.size.x > bounds.size.z) ? 2 : 0);
        Vector3 direction = axis switch { 1 => Vector3.up, 0 => Vector3.right, _ => Vector3.forward };
        float length = bounds.size[axis];
        _root = new GameObject("Onyx Blade black flame") { layer = 0 };
        _root.transform.SetParent(weapon, worldPositionStays: false);
        _root.transform.localPosition = bounds.center;
        _root.transform.localRotation = Quaternion.FromToRotation(Vector3.up, direction);
        _particles = _root.AddComponent<ParticleSystem>();
        _particles.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = _particles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.maxParticles = 80;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.useUnscaledTime = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.12f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.42f);
        main.startColor = new Color(0.75f, 0.71f, 0.82f, 0.65f);
        var shape = _particles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(0.025f, length * 0.72f, 0.025f);
        var emission = _particles.emission;
        emission.rateOverTime = 0f;
        var sheet = _particles.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = 8;
        sheet.numTilesY = 8;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;
        sheet.timeMode = ParticleSystemAnimationTimeMode.FPS;
        sheet.fps = 30f;
        sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f);
        var colour = _particles.colorOverLifetime;
        colour.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.7f, 0.6f),
            new GradientAlphaKey(0f, 1f) });
        colour.color = gradient;
        _renderer = _particles.GetComponent<ParticleSystemRenderer>();
        _renderer.renderMode = ParticleSystemRenderMode.Billboard;
        _renderer.shadowCastingMode = ShadowCastingMode.Off;
        _coreRoot = UnityEngine.Object.Instantiate(_root, weapon, worldPositionStays: false);
        _coreRoot.name = "Onyx Blade dark flame";
        _coreParticles = _coreRoot.GetComponent<ParticleSystem>();
        var core = _coreParticles.main;
        core.maxParticles = 40;
        core.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.48f);
        core.startColor = new Color(0.008f, 0.006f, 0.012f, 0.95f);
        _coreParticles.GetComponent<ParticleSystemRenderer>().sortingFudge = 0.05f;
        _coreParticles.Play();
        _particles.Play();
        Plugin.Log.LogInfo($"[vilhelm] black-flame atlas ready; original weapon extent {length:0.00}m, axis {axis}");
    }
    private void PrepareMaterial()
    {
        if (_material!=null || !_template.IsValid() || !_template.IsDone || _template.Status!=AsyncOperationStatus.Succeeded || _template.Result==null) return;
        // This shader's UniversalForward pass uses the transparent queue. Retain
        // the native material's queue and blend/depth states.
        _material=new Material(_template.Result) { name="Onyx Blade black flame" };
        var tags=Enumerable.Range(0,_material.shader.passCount).Select(i => _material.shader.FindPassTagValue(i,new UnityEngine.Rendering.ShaderTagId("LightMode")).name).ToArray();
        foreach (string property in new[] { "_Texture","_MainTex" }) if (_material.HasProperty(property)) _material.SetTexture(property,_texture);
        foreach (string property in new[] { "_Color","_BaseColor","_Tint" }) if (_material.HasProperty(property)) _material.SetColor(property,Color.white);
        void Set(string property,float value) { if (_material.HasProperty(property)) _material.SetFloat(property,value); }
        Set("_Alpha",1); Set("_Power",1); Set("_RGBAlpha",0); Set("_Use_LerpColor",0);
        Set("_CameraFade",0); Set("_DepthFade",0); Set("_Cull",0);
        // The DS3 atlas has independent alpha, including its near-black core.
        _material.DisableKeyword("_RGBALPHA_ON");
        _material.DisableKeyword("_USE_LERPCOLOR_ON"); _material.DisableKeyword("_CAMERAFADE_ON"); _material.DisableKeyword("_DEPTHFADE_ON");
        _renderer.sharedMaterial=_material;
        _coreParticles.GetComponent<ParticleSystemRenderer>().sharedMaterial=_material;
        Plugin.Log.LogInfo("[vilhelm] native flame material ready: "+_material.shader.name+"; queue "+_material.renderQueue+"; passes "+string.Join(",",tags));
    }
    internal void Update(bool active,bool ignition,float delta)
    {
        if (_particles==null) return;
        PrepareMaterial();
        _weight=Mathf.MoveTowards(_weight,active ? 1 : 0,Mathf.Max(0,delta)*8);
        var emission=_particles.emission; emission.rateOverTime=_weight*(ignition ? 35 : 20);
        var coreEmission=_coreParticles.emission; coreEmission.rateOverTime=_weight*(ignition ? 85 : 50);
        if (_weight>.5f && _diagnosed<3 && Time.unscaledTime>_diagnoseAt && Environment.GetCommandLineArgs().Contains("-dd3-vilhelm-check"))
        {
            _diagnoseAt=Time.unscaledTime+1; _diagnosed++;
            var renderer=_particles.GetComponent<ParticleSystemRenderer>();
            Plugin.Log.LogInfo($"[vilhelm flame sample] count={ParticleCount}; playing={_particles.isPlaying}; visible={renderer.isVisible}; enabled={renderer.enabled}; hidden={renderer.forceRenderingOff}; bounds={renderer.bounds}; scale={_root.transform.lossyScale}");
        }
    }
    public void Dispose()
    {
        if (_root!=null) UnityEngine.Object.Destroy(_root);
        if (_coreRoot!=null) UnityEngine.Object.Destroy(_coreRoot);
        if (_material!=null) UnityEngine.Object.Destroy(_material);
        if (_template.IsValid()) Addressables.Release(_template);
    }
}
