using System;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>Soft shadows laid over a picture: a failing torch, the night round a campfire, the sunk edges of a loading
/// screen. Each is one small white picture whose alpha is the shape, tinted when drawn.</summary>
internal static class Darkness
{
    private const int Wide = 192, High = 72;
    private static readonly Rect Scene = new(0f, 0f, 1920f, 720f);
    private const float Hem = 1.04f;   // the falloff's picture goes a little past the light's reach
    private static Texture2D _torch, _night, _frame, _fromLeft;
    private static float _light = -1f, _looked;

    /// <summary>The dark closing in on the party as the torch burns down.</summary>
    /// <param name="top">How far down the scene stands.</param>
    internal static void Torch(float light, float top = 0f)
    {
        if (Event.current.type != EventType.Repaint) return;
        var dark = Now(light);
        var old = GUI.color;
        var scene = new Rect(Scene.x, Scene.y + top, Scene.width, Scene.height);
        Gui.Fill(scene, new Color(0f, 0f, 0f, 1f - dark.Middle));
        GUI.color = new Color(0f, 0f, 0f, (1f - dark.Far) * old.a);
        GUI.DrawTextureWithTexCoords(scene, Falloff, Window(dark, scene));
        GUI.color = old;
    }

    /// <summary>The same dark while the camera goes in on a hero: it leaves the torch and closes round them.</summary>
    /// <param name="near">How near the camera is, 0 to 1.</param>
    /// <param name="page">Where the scene's picture lies.</param>
    /// <param name="night">How dark the far edges are once it is there.</param>
    internal static void Around(float light, float near, Rect page, float night = .8f)
    {
        if (Event.current.type != EventType.Repaint) return;
        var dark = Now(light);
        var old = GUI.color;
        Gui.Fill(page, new Color(0f, 0f, 0f, (1f - dark.Middle) * (1f - near)));
        float x = Mathf.Lerp(TorchDark.X, CloseUp.ChestX, near), y = Mathf.Lerp(TorchDark.Y, CloseUp.ChestY, near);
        float wide = 2f * Hem * Mathf.Lerp(dark.ReachX, 1080f, near), high = 2f * Hem * Mathf.Lerp(dark.ReachY, 760f, near);
        GUI.color = new Color(0f, 0f, 0f, Mathf.Lerp(1f - dark.Far, night, near) * old.a);
        GUI.DrawTextureWithTexCoords(page, Falloff, new Rect(0.5f + (page.x - x) / wide, 0.5f + (y - page.yMax) / high, page.width / wide,
            page.height / high));
        GUI.color = old;
    }

    /// <summary>The dark as the eye has followed the light: it closes and opens with the torch's fuse, on the road and in a
    /// fight alike.</summary>
    internal static TorchDark Now(float light)
    {
        float now = Time.unscaledTime, passed = now - _looked;
        _looked = now;
        _light = _light < 0f || passed > 0.5f ? light : Mathf.MoveTowards(_light, light, Pace(light - _light) * passed);
        return TorchDark.At(_light, now);
    }

    /// <summary>How fast the light on screen follows the real one.</summary>
    internal static float Pace(float gap) => Mathf.Max(7f, Mathf.Abs(gap) * 2.5f);

    /// <summary>The far dark's shape, clear in the middle and full from the light's reach on.</summary>
    private static Texture2D Falloff => _torch ??= Make("DD3 torch falloff", 160, 160,
        (x, y) => TorchDark.Shape(2f * Hem * Mathf.Sqrt(Square(x - 0.5f) + Square(y - 0.5f))));

    /// <summary>The part of <see cref="Falloff"/> that lies over a part of the page.</summary>
    private static Rect Window(in TorchDark dark, Rect page)
    {
        float wide = 2f * Hem * dark.ReachX, high = 2f * Hem * dark.ReachY;
        return new Rect(0.5f + (page.x - TorchDark.X) / wide, 0.5f + (TorchDark.Y - page.yMax) / high, page.width / wide, page.height / high);
    }

    /// <summary>The night round a camp: clear at the fire, near black at the edges, breathing with the flames.</summary>
    internal static void Campfire(float flicker)
    {
        _night ??= Make("DD3 camp night", Wide, High,
            (x, y) => 0.16f + 0.84f * Step(0.1f, 0.92f, Mathf.Sqrt(Square((x - 0.5f) * 1.55f) + Square((y - 0.86f) * 0.92f))));
        Lay(_night, new Color(0.012f, 0.008f, 0.02f, Mathf.Clamp01(1.86f - flicker) * GUI.color.a));
    }

    /// <summary>A picture's four edges sinking into the dark, as on DD1's loading screens. Tint it black.</summary>
    internal static Texture2D Edges => _frame ??= Make("DD3 picture edges", Wide, High, (x, y) =>
        1f - Step(0f, 0.24f, Mathf.Min(x, 1f - x)) * Step(0f, 0.36f, Mathf.Min(y, 1f - y)));

    /// <summary>Clear on its left side, full on its right.</summary>
    internal static Texture2D FromLeft => _fromLeft ??= Make("DD3 soft edge", Wide, High, (x, _) => Step(0f, 1f, x));

    private static void Lay(Texture2D picture, Color colour)
    {
        var old = GUI.color;
        GUI.color = colour;
        GUI.DrawTexture(Scene, picture);
        GUI.color = old;
    }

    /// <summary>Bake a shape; x and y run 0..1 from the top left. A little ordered grain hides the 8-bit steps.</summary>
    private static Texture2D Make(string name, int wide, int high, Func<float, float, float> shape)
    {
        var pixels = new Color32[wide * high];
        for (int y = 0; y < high; y++)
            for (int x = 0; x < wide; x++)
            {
                float grain = ((x * 7 + y * 13) % 16 - 7.5f) / 16f / 255f;
                float alpha = Mathf.Clamp01(shape((x + 0.5f) / wide, (y + 0.5f) / high) + grain);
                pixels[(high - 1 - y) * wide + x] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(alpha * 255f + 0.5f));
            }
        var picture = new Texture2D(wide, high, TextureFormat.RGBA32, mipChain: false)
        {
            name = name, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
        };
        picture.SetPixels32(pixels);
        picture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        return picture;
    }

    private static float Square(float x) => x * x;

    private static float Step(float from, float to, float x)
    {
        x = Mathf.Clamp01((x - from) / (to - from));
        return x * x * (3f - 2f * x);
    }
}
