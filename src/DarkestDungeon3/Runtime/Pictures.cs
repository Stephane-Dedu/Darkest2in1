using System;
using System.Threading.Tasks;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;

namespace DarkestDungeon3.Runtime;

/// <summary>What was read and unpacked in the background goes to the graphics card. On Unity's own thread only.</summary>
internal static class Pictures
{
    /// <summary>A painted page with all its smaller sizes. What it was read into is let go of.</summary>
    internal static Texture2D Show(PaintedPicture picture, string name, bool linear = false, int aniso = 8, TextureWrapMode wrap = TextureWrapMode.Clamp, HideFlags flags = HideFlags.None)
    {
        using var _ = picture;
        var texture = new Texture2D(picture.Width, picture.Height, TextureFormat.BC7, picture.Mips, linear)
            { name = name, hideFlags = flags, wrapMode = wrap, filterMode = FilterMode.Trilinear, anisoLevel = aniso };
        return Fill(texture, picture.Blocks.Address, picture.Blocks.Length);
    }

    /// <summary>A picture of four bytes a point, the lowest line first.</summary>
    internal static Texture2D Show(IntPtr pixels, int width, int height, string name)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false)
            { name = name, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        return Fill(texture, pixels, width * height * 4);
    }

    /// <summary>Nobody wants it any more. It may still be on its way.</summary>
    internal static void Drop(Task<PaintedPicture> read) =>
        read?.ContinueWith(done => { if (done.Exception == null) done.Result.Dispose(); }, TaskScheduler.Default);

    private static Texture2D Fill(Texture2D texture, IntPtr from, int bytes)
    {
        using var _ = FrameTally.Time("pictures handed to the card");
        try
        {
            texture.LoadRawTextureData(from, bytes);
            texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return texture;
        }
        catch
        {
            UnityEngine.Object.Destroy(texture);
            throw;
        }
    }
}
