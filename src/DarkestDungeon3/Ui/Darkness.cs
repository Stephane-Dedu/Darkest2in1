using System; // woven
using UnityEngine; // woven

namespace DarkestDungeon3.Ui;

internal static class Darkness
{
    private const int Wide = 192, High = 72;
    private static Texture2D _edges, _night;

    internal static void Torch(float light)
    {
        float dark = Mathf.Clamp01((75f - light) / 110f);
        if (dark <= 0f) return;
        if (_edges == null)
        {
            _edges = Make("DD3 torch falloff",
                (x, y) => Step(0.3f, 1.12f, Mathf.Sqrt(Square((x - 0.44f) * 1.9f) + Square((y - 0.42f) * 1.15f))));
        }
        float opacity = GUI.color.a;
        Gui.Fill(new Rect(0f, 0f, 1920f, 720f), new Color(0f, 0f, 0f, dark * 0.42f * opacity));
        Lay(_edges, new Color(0f, 0f, 0f, Mathf.Min(1f, dark * 0.95f) * opacity));
    }

    internal static void Campfire(float flicker)
    {
        if (_night == null)
        {
            _night = Make("DD3 camp night",
                (x, y) => 0.16f + 0.84f * Step(0.1f, 0.92f,
                Mathf.Sqrt(Square((x - 0.5f) * 1.55f) + Square((y - 0.86f) * 0.92f))));
        }
        Lay(_night, new Color(0.012f, 0.008f, 0.02f, Mathf.Clamp01(0.86f - 0.1f * (flicker - 1f) * 10f) * GUI.color.a));
    }

    private static void Lay(Texture2D picture, Color colour)
    {
        var color = GUI.color;
        GUI.color = colour;
        GUI.DrawTexture(new Rect(0f, 0f, 1920f, 720f), picture);
        GUI.color = color;
    }

    private static Texture2D Make(string name, Func<float, float, float> dark)
    {
        var pixels = new Color32[13824];
        for (int y = 0; y < High; y++)
        {
            for (int x = 0; x < Wide; x++)
            {
                float grain = ((float)((x * 7 + y * 13) % 16) - 7.5f) / 16f / 255f;
                pixels[(71 - y) * Wide + x] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue,
                    (byte)(Mathf.Clamp01(dark(((float)x + 0.5f) / 192f, ((float)y + 0.5f) / 72f) + grain) * 255f + 0.5f));
            }
        }
        var texture2D = new Texture2D(Wide, High, TextureFormat.RGBA32, mipChain: false);
        texture2D.name = name;
        texture2D.hideFlags = HideFlags.HideAndDontSave;
        texture2D.wrapMode = TextureWrapMode.Clamp;
        texture2D.filterMode = FilterMode.Bilinear;
        texture2D.SetPixels32(pixels);
        texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        return texture2D;
    }

    private static float Square(float x) => x * x;

    private static float Step(float from, float to, float x)
    {
        x = Mathf.Clamp01((x - from) / (to - from));
        return x * x * (3f - 2f * x);
    }
}
