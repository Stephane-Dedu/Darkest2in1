using System;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Rendering;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;

namespace DarkestDungeon3.Dd2;

/// <summary>The Onyx Blade's own black flame, as the picture of it that came with the sword: along the blade, in his left
/// hand, or loose in the world. Two layers of the same picture make it: a full black body, and over it the picture's fine
/// veins in a pale violet, which let it be seen on a dark ground.</summary>
internal sealed class VilhelmBlackflame : IDisposable
{
    private GameObject _root;
    private ParticleSystem _particles;
    private ParticleSystem _coreParticles;
    private GameObject _coreRoot;
    private Material _body, _veins;
    private static Texture2D _texture;
    private ParticleSystemRenderer _renderer;
    private AsyncOperationHandle<Material> _template;
    private static IResourceLocation _templateLocation;
    private float _weight, _size, _rises;
    private Vector3 _centre;
    internal bool Visible => _weight>.01f;
    internal int ParticleCount => (_particles!=null ? _particles.particleCount : 0)+(_coreParticles!=null ? _coreParticles.particleCount : 0);
    internal bool MaterialReady => _body!=null;
    private float _diagnoseAt;
    private int _diagnosed;

    /// <summary>The flame along the blade.</summary>
    internal static VilhelmBlackflame Create(Transform weapon,GltfModel model,Matrix4x4 bind)
    {
        var points=model.Primitives.Where(p => p.Mesh.Contains("Onyx")).SelectMany(p => Enumerable.Range(0,p.VertexCount)
            .Select(i => bind.MultiplyPoint3x4(new Vector3(p.Positions[i*3],p.Positions[i*3+1],p.Positions[i*3+2])))).ToArray();
        if (points.Length==0) { Plugin.Log.LogWarning("[vilhelm] black flame: the export has no Onyx Blade"); return null; }
        var blade=new Bounds(points[0],Vector3.zero);
        foreach (var point in points) blade.Encapsulate(point);
        int axis=blade.size.x>blade.size.y ? (blade.size.x>blade.size.z ? 0 : 2) : blade.size.y>blade.size.z ? 1 : 2;
        var along=axis switch { 0 => Vector3.right,1 => Vector3.up,_ => Vector3.forward };
        return Make(weapon,blade.center,Quaternion.FromToRotation(Vector3.up,along),new Vector3(.025f,blade.size[axis]*.72f,.025f),1,loose:false);
    }
    /// <summary>The flame that gathers in the hollow of his left hand and stands upright however the hand is turned: the
    /// picture's flame begins at its lower edge.</summary>
    internal static VilhelmBlackflame InHand(Transform hand,Vector3 hollow) =>
        Make(hand,hollow,Quaternion.identity,new Vector3(.06f,.06f,.06f),.8f,loose:false,rises:.1f);
    /// <summary>Flame that stays where it was let go: see <see cref="Let"/>.</summary>
    internal static VilhelmBlackflame Loose(Transform owner) => Make(owner,Vector3.zero,Quaternion.identity,Vector3.one*.01f,1,loose:true);

    private static VilhelmBlackflame Make(Transform parent,Vector3 centre,Quaternion turned,Vector3 box,float size,bool loose,float rises=0)
    {
        string path=Path.Combine(SoulsHeroClasses.Folder,"vfx","blackflame.png");
        if (!File.Exists(path)) { Plugin.Log.LogWarning("[vilhelm] private black-flame atlas is missing"); return null; }
        var result=new VilhelmBlackflame { _size=size,_rises=rises,_centre=centre };
        try { result.Build(parent,centre,turned,box,loose,path); return result; }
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

    private void Build(Transform parent, Vector3 centre, Quaternion turned, Vector3 box, bool loose, string path)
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
        _root = new GameObject("Onyx Blade black flame") { layer = 0 };
        _root.transform.SetParent(parent, worldPositionStays: false);
        _root.transform.localPosition = centre;
        _root.transform.localRotation = turned;
        _particles = _root.AddComponent<ParticleSystem>();
        _particles.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = _particles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.maxParticles = loose ? 240 : 80;
        main.simulationSpace = loose ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
        main.useUnscaledTime = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.12f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.28f * _size, 0.42f * _size);
        main.startColor = new Color(0.86f, 0.80f, 1f, 0.9f);
        var shape = _particles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = box;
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
        _coreRoot = UnityEngine.Object.Instantiate(_root, parent, worldPositionStays: false);
        _coreRoot.name = "Onyx Blade dark flame";
        _coreParticles = _coreRoot.GetComponent<ParticleSystem>();
        var core = _coreParticles.main;
        core.maxParticles = loose ? 160 : 40;
        core.startSize = new ParticleSystem.MinMaxCurve(0.32f * _size, 0.48f * _size);
        core.startColor = new Color(0.008f, 0.006f, 0.012f, 0.95f);
        _coreParticles.GetComponent<ParticleSystemRenderer>().sortingFudge = 0.05f;
        _coreParticles.Play();
        _particles.Play();
    }
    private void PrepareMaterial()
    {
        if (_body!=null || !_template.IsValid() || !_template.IsDone || _template.Status!=AsyncOperationStatus.Succeeded || _template.Result==null) return;
        _body=Paint("Onyx Blade dark flame",Color.white,.45f);
        _veins=Paint("Onyx Blade black flame",new Color(1.5f,1.36f,1.9f,1),1.15f);
        _coreParticles.GetComponent<ParticleSystemRenderer>().sharedMaterial=_body;
        _renderer.sharedMaterial=_veins;
        Plugin.Log.LogInfo("[vilhelm] native flame material ready: "+_body.shader.name+"; queue "+_body.renderQueue);
    }
    /// <summary>DD2's own flame material with his picture on it. A power under 1 fills the thin parts of the picture, one above
    /// 1 leaves only its veins.</summary>
    private Material Paint(string name,Color tint,float power)
    {
        // This shader's UniversalForward pass uses the transparent queue. Retain the native material's queue and blend/depth states.
        var paint=new Material(_template.Result) { name=name };
        foreach (string property in new[] { "_Texture","_MainTex" }) if (paint.HasProperty(property)) paint.SetTexture(property,_texture);
        foreach (string property in new[] { "_Color","_BaseColor" }) if (paint.HasProperty(property)) paint.SetColor(property,Color.white);
        if (paint.HasProperty("_Tint")) paint.SetColor("_Tint",tint);
        void Set(string property,float value) { if (paint.HasProperty(property)) paint.SetFloat(property,value); }
        Set("_Alpha",1); Set("_Power",power); Set("_RGBAlpha",0); Set("_Use_LerpColor",0);
        Set("_CameraFade",0); Set("_DepthFade",0); Set("_Cull",0);
        // The DS3 atlas has independent alpha, including its near-black core.
        foreach (string word in new[] { "_RGBALPHA_ON","_USE_LERPCOLOR_ON","_CAMERAFADE_ON","_DEPTHFADE_ON" }) paint.DisableKeyword(word);
        return paint;
    }
    /// <summary>A puff of loose flame at a point of the world, on its way at so many metres a second.</summary>
    internal void Let(Vector3 at,Vector3 speed,float size,float life,int count=1)
    {
        if (_particles==null || _body==null) return;
        for (int i=0;i<count;i++)
        {
            var puff=new ParticleSystem.EmitParams { position=at+UnityEngine.Random.insideUnitSphere*(size*.25f),velocity=speed*UnityEngine.Random.Range(.85f,1.15f),
                startSize=size*UnityEngine.Random.Range(.8f,1.2f),startLifetime=life*UnityEngine.Random.Range(.8f,1.2f) };
            _coreParticles.Emit(puff,1);
            _particles.Emit(puff,1);
        }
    }
    /// <summary>Burns on at a strength from 0 to 1.</summary>
    internal void Update(float strength,bool ignition,float delta)
    {
        if (_particles==null) return;
        PrepareMaterial();
        if (_rises>0)
        {
            var parent=_root.transform.parent;
            _coreRoot.transform.position=_root.transform.position=parent.TransformPoint(_centre)+Vector3.up*(_rises*parent.lossyScale.y);
        }
        _weight=Mathf.MoveTowards(_weight,Mathf.Clamp01(strength),Mathf.Max(0,delta)*8);
        var emission=_particles.emission; emission.rateOverTime=_weight*(ignition ? 35 : 20);
        var coreEmission=_coreParticles.emission; coreEmission.rateOverTime=_weight*(ignition ? 85 : 50);
        if (_weight>.5f && _diagnosed<3 && Time.unscaledTime>_diagnoseAt && SoulsHeroClasses.Checking)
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
        if (_body!=null) UnityEngine.Object.Destroy(_body);
        if (_veins!=null) UnityEngine.Object.Destroy(_veins);
        if (_template.IsValid()) Addressables.Release(_template);
    }
}
