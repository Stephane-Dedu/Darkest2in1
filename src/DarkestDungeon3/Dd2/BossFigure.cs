using System;
using System.IO;
using System.Threading.Tasks;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.ResourceManagement.AsyncOperations;
using Object = UnityEngine.Object;

namespace DarkestDungeon3.Dd2;

/// <summary>One private boss mesh. DrawnFoes keeps the original poses, sounds and bursts for this actor.</summary>
internal sealed class BossFigure
{
    private readonly string _name;
    private readonly float _height;

    private BossFigure(string name, float height) => (_name, _height) = (name, height);

    private Task<(BossMotion Motion, byte[] Picture)> _reading;
    private BossMotion _motion;
    private Mesh _mesh;
    private Texture2D _picture;
    private Material _solid, _fade;
    private MaterialPropertyBlock _tint;
    private Vector3[] _points;
    private (int From, int To, float Blend) _last = (-1, -1, 0f);

    internal static BossFigure Begin(string family)
    {
        // Only known families can resolve private files. Heights stay fixed throughout each fight.
        var (stem, name, height) = family switch
        {
            "swine_prince" => ("prince", "Swine Prince", 3.3f),
            "necromancer" => ("necromancer", "Necromancer", 2.85f),
            // As tall as DD1's four drawings at BossMotion.Share. The heart's mesh is slimmer than its drawing: between the two.
            "formless_melee" => ("head", "Flesh head", 1.65f),
            "formless_guard" => ("spine", "Flesh spine", 1.82f),
            "formless_weak" => ("heart", "Flesh heart", 1.4f),
            "formless_ranged" => ("rear", "Flesh rear", 1.75f),
            "prophet" => ("prophet", "Prophet", 3f),     // as tall as DD1 draws them, SpineFigure.Unit
            "siren" => ("siren", "Siren", 2.62f),
            "hag" => ("hag", "Hag", 3.2f),
            _ => (null, null, 0f)
        };
        if (stem == null) return null;
        try
        {
            PaintReady();
            string root = Plugin.HeroModelPath?.Value;
            if (string.IsNullOrEmpty(root)) return null;
            string folder = Path.Combine(root, family);
            string mesh = Path.Combine(folder, stem + ".bin"), png = Path.Combine(folder, stem + ".png");
            if (!File.Exists(mesh) || !File.Exists(png)) return null;
            // Read while the fight is coming in. Only the main thread touches Unity objects.
            return new BossFigure(name, height) { _reading = Task.Run(() =>
            {
                using var file = File.OpenRead(mesh);
                var motion = BossMotion.Read(file);
                if (new FileInfo(png).Length > 20L << 20) throw new InvalidDataException("Boss picture is too large");
                var bytes = File.ReadAllBytes(png);
                int Size(int at) => bytes[at] << 24 | bytes[at + 1] << 16 | bytes[at + 2] << 8 | bytes[at + 3];
                if (bytes.Length < 33 || Size(0) != unchecked((int)0x89504e47) || Size(4) != 0x0d0a1a0a
                    || Size(8) != 13 || Size(12) != 0x49484452 || Size(16) is < 1 or > 2048 || Size(20) is < 1 or > 2048)
                    throw new InvalidDataException("Expected a boss PNG at most 2048 pixels per side");
                return (motion, bytes);
            }) };
        }
        catch (Exception e) { Warn(e); return null; }
    }

    private static Shader _shader;
    private static AsyncOperationHandle<Shader> _shaderAsset;

    /// <summary>
    /// DD2 has the paint among its assets, not in memory: asking for it by name alone finds nothing in a fight, and every
    /// boss stayed a drawing. It is read once and kept. False while it is on its way.
    /// </summary>
    private static bool PaintReady()
    {
        if (_shader != null && _shader.isSupported) return true;
        if (!_shaderAsset.IsValid())
        {
            _shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (_shader != null && _shader.isSupported) return true;
            _shaderAsset = NativeAssets.Load<Shader>("Packages/com.unity.render-pipelines.universal/Shaders/Unlit.shader");
        }
        if (!_shaderAsset.IsDone) return false;
        if (_shaderAsset.Status == AsyncOperationStatus.Succeeded) _shader = _shaderAsset.Result;
        if (_shader != null && _shader.isSupported) return true;
        _shader = null;
        throw new InvalidOperationException("Missing unlit paint shader");
    }

    private void Build(BossMotion motion, byte[] png)
    {
        var shader = _shader;
        _picture = new Texture2D(2, 2, TextureFormat.RGBA32, true, false)
        {
            name = _name + " paint", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear, anisoLevel = 4
        };
        if (!_picture.LoadImage(png, markNonReadable: true) || _picture.width > 2048 || _picture.height > 2048)
            throw new InvalidDataException("Cannot load boss paint");
        _solid = new Material(shader) { name = _name, hideFlags = HideFlags.HideAndDontSave };
        if (!_solid.HasProperty("_BaseMap") || !_solid.HasProperty("_BaseColor"))
            throw new InvalidOperationException("Missing unlit paint properties");
        _solid.SetTexture("_BaseMap", _picture);
        _solid.SetFloat("_Cull", (float)CullMode.Off);
        _solid.SetFloat("_ZWrite", 1f);
        // Only the entrance and departure blend with the curtain. Keep depth for the limbs in both passes.
        _fade = new Material(_solid) { name = _name + " fade", renderQueue = FightDark.MonstersQueue };
        _fade.SetFloat("_Surface", 1f);
        _fade.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        _fade.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        _fade.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        _fade.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        _fade.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        _tint = new MaterialPropertyBlock();

        _motion = motion;
        _points = new Vector3[motion.UV.Length / 2];
        var uv = new Vector2[_points.Length];
        for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(motion.UV[i * 2], motion.UV[i * 2 + 1]);
        _mesh = new Mesh { name = _name, hideFlags = HideFlags.HideAndDontSave };
        _mesh.MarkDynamic();
        Pose("idle", 0f);
        _mesh.uv = uv;
        _mesh.triangles = motion.Indices;
        Plugin.Log.LogInfo($"[drawn] {_name} in 3D, {_points.Length} vertices and {motion.Indices.Length / 3} triangles");
    }

    private void Pose(string action, float seconds)
    {
        var sample = _motion.Sample(action, seconds);
        if (sample == _last) return;     // held poses and the other cameras use the same vertices
        var a = _motion.Poses[sample.From];
        var b = _motion.Poses[sample.To];
        float At(int i) => a[i] + (b[i] - a[i]) * sample.Blend;
        for (int i = 0, j = 0; i < _points.Length; i++, j += 3)
            _points[i] = new Vector3(At(j), At(j + 1), At(j + 2));
        _mesh.vertices = _points;
        _mesh.RecalculateBounds();
        _last = sample;
    }

    /// <summary>False keeps DD1's drawing visible while loading or if this one figure fails.</summary>
    internal bool Draw(string action, float seconds, Vector3 feet, HeroLight light, float seen, Camera camera, int layer)
    {
        try
        {
            if (_reading != null)
            {
                if (!_reading.IsCompleted || !PaintReady()) return false;
                var data = _reading.GetAwaiter().GetResult();
                _reading = null;
                Build(data.Motion, data.Picture);
            }
            if (_motion == null) return false;
            if (seen <= .004f) return true;
            var paint = seen < 1f ? _fade : _solid;
            if (_mesh == null || _picture == null || paint == null || paint.shader == null || !paint.shader.isSupported)
                throw new InvalidOperationException("Boss mesh or paint became unavailable");
            Pose(action, seconds);
            var (r, g, b) = light.Even(.9f, .225f, 0f, 1.6f);
            float exposure = Mathf.Pow(2f, -FightEffects.RestExposure);
            _tint.SetColor("_BaseColor", new Color(r * exposure, g * exposure, b * exposure, seen).gamma);
            // The export faces left in the arena's own axes. Let the moving fight camera see its other angles.
            Graphics.DrawMesh(_mesh, Matrix4x4.TRS(feet, Quaternion.identity, Vector3.one * _height),
                paint, layer, camera, 0, _tint, ShadowCastingMode.Off, receiveShadows: false);
            return true;
        }
        catch (Exception e) { Release(); Warn(e); return false; }
    }

    private static void Warn(Exception e) => Plugin.Log.LogWarning("[drawn] Using DD1's boss drawing: " + e.Message);

    internal void Release()
    {
        if (_mesh != null) Object.Destroy(_mesh);
        if (_fade != null) Object.Destroy(_fade);
        if (_solid != null) Object.Destroy(_solid);
        if (_picture != null) Object.Destroy(_picture);
        _reading = null;
        _motion = null;
        _points = null;
    }
}
