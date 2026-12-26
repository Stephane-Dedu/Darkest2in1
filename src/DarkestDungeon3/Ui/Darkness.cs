using System;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>Soft shadows laid over a picture: a failing torch, the night round a campfire, the sunk edges of a loading
/// screen. Each is one small white picture whose alpha is the shape, tinted when drawn.</summary>
internal static class Darkness
{
    private const int Wide = 192, High = 72;
    private static readonly Rect Scene = new(0f, 0f, 1920f, 720f);
    private static Texture2D _torch, _night, _frame, _fromLeft;

    /// <summary>The dark closing in on the party as the torch burns down from 75.</summary>
    internal static void Torch(float light)
    {
        float dark = Mathf.Clamp01((75f - light) / 110f);
        if (dark <= 0f) return;
        _torch ??= Make("DD3 torch falloff",
            (x, y) => Step(0.3f, 1.12f, Mathf.Sqrt(Square((x - 0.44f) * 1.9f) + Square((y - 0.42f) * 1.15f))));
        float opacity = GUI.color.a;
        Gui.Fill(Scene, new Color(0f, 0f, 0f, dark * 0.42f * opacity));
        Lay(_torch, new Color(0f, 0f, 0f, Mathf.Min(1f, dark * 0.95f) * opacity));
    }

    /// <summary>The night round a camp: clear at the fire, near black at the edges, breathing with the flames.</summary>
    internal static void Campfire(float flicker)
    {
        _night ??= Make("DD3 camp night",
            (x, y) => 0.16f + 0.84f * Step(0.1f, 0.92f, Mathf.Sqrt(Square((x - 0.5f) * 1.55f) + Square((y - 0.86f) * 0.92f))));
        Lay(_night, new Color(0.012f, 0.008f, 0.02f, Mathf.Clamp01(1.86f - flicker) * GUI.color.a));
    }

    /// <summary>A picture's four edges sinking into the dark, as on DD1's loading screens. Tint it black.</summary>
    internal static Texture2D Edges => _frame ??= Make("DD3 picture edges", (x, y) =>
        1f - Step(0f, 0.24f, Mathf.Min(x, 1f - x)) * Step(0f, 0.36f, Mathf.Min(y, 1f - y)));

    /// <summary>Clear on its left side, full on its right.</summary>
    internal static Texture2D FromLeft => _fromLeft ??= Make("DD3 soft edge", (x, _) => Step(0f, 1f, x));

    private static void Lay(Texture2D picture, Color colour)
    {
        var old = GUI.color;
        GUI.color = colour;
        GUI.DrawTexture(Scene, picture);
        GUI.color = old;
    }

    /// <summary>Bake a shape; x and y run 0..1 from the top left. A little ordered grain hides the 8-bit steps.</summary>
    private static Texture2D Make(string name, Func<float, float, float> shape)
    {
        var pixels = new Color32[Wide * High];
        for (int y = 0; y < High; y++)
            for (int x = 0; x < Wide; x++)
            {
                float grain = ((x * 7 + y * 13) % 16 - 7.5f) / 16f / 255f;
                float alpha = Mathf.Clamp01(shape((x + 0.5f) / Wide, (y + 0.5f) / High) + grain);
                pixels[(High - 1 - y) * Wide + x] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(alpha * 255f + 0.5f));
            }
        var picture = new Texture2D(Wide, High, TextureFormat.RGBA32, mipChain: false)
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
