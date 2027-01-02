using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

/// <summary>A soft round light in the air of a place, added to all that is behind it: round an altar of the past, about a great fire, behind the
/// Ancestor's image. One picture and one square do for all of them.</summary>
internal sealed class Halo
{
    private Mesh _square;
    private Material _paint;
    private Texture2D _picture;
    private MaterialPropertyBlock _tint;

    /// <summary>A paint for a picture on black: what is bright in it is added to what lies behind.</summary>
    internal static Material PaintOf(Shader shader, Texture picture)
    {
        var paint = new Material(shader);
        paint.SetTexture("_BaseMap", picture);
        paint.SetFloat("_SrcBlend", (float)BlendMode.One);
        paint.SetFloat("_DstBlend", (float)BlendMode.One);
        paint.SetFloat("_ZWrite", 0f);
        paint.SetFloat("_Cull", (float)CullMode.Off);
        return paint;
    }

    internal void Shed(Shader shader, Color light, Matrix4x4 pose, Camera cam)
    {
        if (_square == null) Make(shader);
        _tint.SetColor("_BaseColor", light);
        Graphics.DrawMesh(_square, pose, _paint, ExpeditionViewStage.Layer, cam, 0, _tint, ShadowCastingMode.Off, receiveShadows: false, null,
            LightProbeUsage.Off, null);
    }

    private void Make(Shader shader)
    {
        const int Side = 64;
        var dots = new Color32[Side * Side];
        for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                float dx = (x + .5f) / Side * 2f - 1f, dy = (y + .5f) / Side * 2f - 1f;
                float light = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                byte v = (byte)(255f * light * light * (.45f + .55f * light));
                dots[y * Side + x] = new Color32(v, v, v, 255);
            }
        _picture = new Texture2D(Side, Side, TextureFormat.RGBA32, mipChain: false, linear: false)
        {
            name = "DD3 the altar's light", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
        };
        _picture.SetPixels32(dots);
        _picture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        _paint = PaintOf(shader, _picture);
        _paint.name = "DD3 the altar's light";
        _paint.renderQueue = ExpeditionViewStage.SeeThrough + ExpeditionViewStage.ExitsAfter - 2;
        _tint = new MaterialPropertyBlock();
        _square = new Mesh
        {
            name = "DD3 the altar's light",
            vertices = new[] { new Vector3(-.5f, -.5f, 0f), new Vector3(.5f, -.5f, 0f), new Vector3(-.5f, .5f, 0f), new Vector3(.5f, .5f, 0f) },
            uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
            triangles = new[] { 0, 2, 1, 1, 2, 3 },
        };
        _square.RecalculateBounds();
    }

    internal void Release()
    {
        foreach (var owned in new Object[] { _square, _paint, _picture }) if (owned != null) Object.Destroy(owned);
        _square = null;
        _paint = null;
        _picture = null;
    }
}
