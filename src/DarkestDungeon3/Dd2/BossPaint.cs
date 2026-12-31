using System;
using System.IO;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// DD2's own figure paint (Red Hook/Lit/Hero) on a boss that is drawn from anywhere, not worn by one of DD2's bodies: colour and ink pages,
/// a painted shadow, and the two lamps of the place, which every other fighter has too.
/// </summary>
internal sealed class BossPaint
{
    internal const string ShaderName = "Red Hook/Lit/Hero";
    /// <summary>DD2's shader takes the light from where the figure's own middle lies, seen from each corner. With that middle this far away
    /// all of it is lit from one side, as DD1 draws: from above and before, on the side of the heroes.</summary>
    internal const float Away = 60f;
    private static readonly Vector3 Light = new Vector3(-.45f, .62f, -.64f).normalized;
    // DD2's shadow on a figure is blue and pale. DD1's is nearly black already in the paint; so much is left of the light beside it.
    private static readonly Color Shade = new(.36f, .40f, .47f, 0f);
    // Measured beside DD2's own heroes in the same light: with it he is no brighter than they are.
    private const float Strength = .56f;

    private static readonly int Opacity = Shader.PropertyToID("_Opacity"), Brightness = Shader.PropertyToID("_Brightness"), Ceiling = Shader.PropertyToID("_GradientCeiling");
    private static readonly (int Colour, int Power, int From, int Far, int Falloff) Key = Lamp("_KeyPoint"), Back = Lamp("_BackPoint");
    private static (int, int, int, int, int) Lamp(string name) => (Shader.PropertyToID(name + "Color"), Shader.PropertyToID(name + "Intensity"),
        Shader.PropertyToID(name + "Pos"), Shader.PropertyToID(name + "Distance"), Shader.PropertyToID(name + "Falloff"));

    private static Material _donor;
    private readonly Material _solid, _fade, _line, _lineFade;
    private readonly Texture2D _colour, _ink, _black;
    private readonly MaterialPropertyBlock _tint = new();

    /// <summary>Where the corners have to stand in the mesh for the light to come from <see cref="Light"/>: all of them, moved by this.</summary>
    internal static readonly Vector3 Middle = Offset(Light);

    /// <summary>One of DD2's fighters has to be there: its paint is not to be found by name.</summary>
    internal static bool Ready
    {
        get
        {
            if (_donor != null && _donor.shader != null) return true;
            _donor = null;
            foreach (var actor in Dd2Figures.Fighting)
                foreach (var part in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    foreach (var paint in part.sharedMaterials)
                        if (paint != null && paint.shader != null && paint.shader.name == ShaderName && paint.shader.isSupported) { _donor = paint; return true; }
            return false;
        }
    }

    internal BossPaint(string name, PaintedPicture colour, PaintedPicture ink)
    {
        (_colour, _ink) = (Upload(colour, name + " paint", linear: false), Upload(ink, name + " ink", linear: true));
        _solid = new Material(_donor.shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
        _solid.SetTexture("_Base", _colour);
        _solid.SetTexture("_Ink", _ink);
        foreach (var word in new[] { "_FAKE_LIGHT", "_GRADIENT", "_COLOR_CONTROL", "FAKE_POINT_LIGHTS" }) _solid.EnableKeyword(word);
        _solid.SetVector("_FakeLight0", Vector4.zero);
        _solid.SetVector("_FakeLight1", Vector4.zero);
        _solid.SetFloat("_FlipShadow", 0f);
        _solid.SetFloat("_ShadowThreshold", .5f);
        _solid.SetFloat("_ShadowSmooth", 1f);
        _solid.SetColor("_ShadowColour", Shade);
        _solid.SetFloat("_ColorTintOpacity", 0f);
        _solid.SetFloat("_Saturation", 1f);
        // DD2 leaves the feet of its figures in the dark, and the heads of whoever is taller than a man. Only the first is wanted here.
        _solid.SetFloat("_GradientOpacity", .6f);
        _solid.SetFloat("_GradientOffset", .1f);
        _solid.SetFloat("_GradientSpread", 1f);
        _solid.SetFloat("_GradientFalloff", .5f);
        _solid.SetFloat("_Cull", (float)CullMode.Back);
        _solid.SetFloat("_ZWrite", 1f);
        _solid.SetFloat("_DepthOffset", 0f);
        // Only the entrance and the end blend with what is behind. Keep depth for the limbs in both.
        _fade = new Material(_solid) { name = name + " fade", hideFlags = HideFlags.HideAndDontSave, renderQueue = FightDark.MonstersQueue };
        _fade.SetFloat("_Mode", 1f);
        _fade.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        _fade.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        // The line round every form: the same paint, but there is nothing on its pages.
        _black = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = name + " line", hideFlags = HideFlags.HideAndDontSave };
        var dots = new Color32[16];
        for (int i = 0; i < dots.Length; i++) dots[i] = new Color32(0, 0, 0, 255);
        _black.SetPixels32(dots);
        _black.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        (_line, _lineFade) = (Black(_solid), Black(_fade));

        Material Black(Material like)
        {
            var paint = new Material(like) { name = like.name + " line", hideFlags = HideFlags.HideAndDontSave, renderQueue = like.renderQueue };
            paint.SetTexture("_Base", _black);
            paint.SetTexture("_Ink", _black);
            return paint;
        }
    }

    /// <summary>The figure for one camera.</summary>
    /// <param name="scale">How large one of the mesh's units is.</param>
    /// <param name="tall">How high the figure stands in the arena.</param>
    /// <param name="lit">So much of all its light is left.</param>
    internal void Draw(Mesh mesh, Mesh contour, Vector3 feet, float scale, float tall, in HeroLight light, float lit, float seen, Camera camera, int layer)
    {
        var paint = seen < 1f ? _fade : _solid;
        if (paint == null || paint.shader == null || _colour == null || _ink == null) throw new InvalidOperationException("The boss's paint became unavailable");
        var middle = feet - Middle * scale;
        _tint.SetFloat(Opacity, seen);
        _tint.SetFloat(Brightness, 2f * Strength * lit - 1f);
        _tint.SetFloat(Ceiling, feet.y + 2.4f);
        Set(Key, light.Right, feet - middle, tall, lit);
        Set(Back, light.Left, feet - middle, tall, lit);
        var place = Matrix4x4.TRS(middle, Quaternion.identity, Vector3.one * scale);
        Graphics.DrawMesh(mesh, place, paint, layer, camera, 0, _tint, ShadowCastingMode.Off, receiveShadows: false);
        Graphics.DrawMesh(contour, place, seen < 1f ? _lineFade : _line, layer, camera, 0, _tint, ShadowCastingMode.Off, receiveShadows: false);
    }

    // As ActorLamps has them for DD2's own: beside the chest, and as much further away as the figure is taller.
    private void Set((int Colour, int Power, int From, int Far, int Falloff) lamp, in HeroLight.Lamp light, Vector3 feet, float tall, float lit)
    {
        float power = light.Strength, size = tall / 4f;
        _tint.SetFloat(lamp.Power, lit > 0f ? power / .8f : 0f);
        _tint.SetFloat(lamp.Falloff, 1f);
        _tint.SetFloat(lamp.Far, 169f * size * size);
        if (power <= 0f) return;
        _tint.SetColor(lamp.Colour, new Color(light.R / power, light.G / power, light.B / power, 1f).gamma);
        var way = new Vector3(light.X, light.Y, light.Z).normalized * 7f;
        _tint.SetVector(lamp.From, feet + new Vector3(way.x, 2.2f + way.y, way.z) * size);
    }

    /// <summary>The shader looks from the figure's middle to a corner, tips that by 20 degrees twice, and shades what faces that way. This is
    /// the place of the corners, seen from the middle, at which that way is the light's shadow side.</summary>
    internal static Vector3 Offset(Vector3 light)
    {
        const float tip = 20f * Mathf.Deg2Rad;
        float s = Mathf.Sin(tip), c = Mathf.Cos(tip);
        var to = -light;
        // The shader: q = (-s*up + c*z, x), y = c*up + s*z, x' = s*q + c*x, z' = c*q - s*x, with up = its z and z = minus its y. Backwards:
        float q = s * to.x + c * to.z, x = c * to.x - s * to.z;
        float up = -s * q + c * to.y, z = c * q + s * to.y;
        return new Vector3(x, -z, up) * Away;
    }

    private static Texture2D Upload(PaintedPicture picture, string name, bool linear)
    {
        var texture = new Texture2D(picture.Width, picture.Height, TextureFormat.BC7, picture.Mips, linear)
        {
            name = name, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4,
        };
        texture.LoadRawTextureData(picture.Blocks);
        texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        return texture;
    }

    internal static PaintedPicture Read(string file)
    {
        using var stream = new BufferedStream(File.OpenRead(file), 1 << 20);
        return PaintedPicture.Read(stream);
    }

    internal void Release()
    {
        foreach (var thing in new Object[] { _solid, _fade, _line, _lineFade, _colour, _ink, _black })
            if (thing != null) Object.Destroy(thing);
    }
}
