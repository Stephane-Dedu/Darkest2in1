using System;
using System.IO;
using System.Threading.Tasks;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// The colours of a close-up. DD1 lays a red table over an affliction and a golden one over a virtue
/// (colours/*_colour_grade.png). The heroes' pictures end in DD2's own table, so that one is led through DD1's, and the
/// step between the two is mixed as the camera goes in.
/// </summary>
internal sealed class CloseColours : IDisposable
{
    internal enum Grade { Affliction, Virtue }

    private const int Steps = 16;   // more could not be told apart in a tenth of a second
    private Task<byte[][]> _making;
    private byte[] _plain, _mixed;
    private Texture2D _table;
    private int _shown = -1;
    private bool _off;

    /// <summary>Read DD2's table once it is there and lead it through DD1's on another thread.</summary>
    internal void Prepare(Texture native)
    {
        if (_off || _making != null || native == null || Session.Current?.Dd1 is not { } dd1) return;
        try
        {
            _plain = Read(native);
            var plain = _plain;
            _making = Task.Run(() => new[] { Lead(plain, dd1.PathOf("colours", "affliction_colour_grade.png")),
                Lead(plain, dd1.PathOf("colours", "virtue_colour_grade.png")) });
            _mixed = new byte[plain.Length];
            _table = new Texture2D(native.width, native.height, TextureFormat.RGBA32, mipChain: false, linear: true)
            {
                name = "DD3 close-up colours", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
        }
        catch (Exception e) { Off(e.Message); }
    }

    /// <summary>The table for this moment, or null while the plain one will do.</summary>
    internal Texture Between(Grade grade, float coloured, float graded)
    {
        if (_off || _making is not { IsCompleted: true }) return null;
        int left = Mathf.RoundToInt(coloured * Steps), over = Mathf.RoundToInt(graded * Steps);
        if (left == Steps && over == 0) return null;
        int step = ((int)grade * (Steps + 1) + over) * (Steps + 1) + left;
        if (step == _shown) return _table;
        try
        {
            ColourGrade.Blend(_plain, _making.GetAwaiter().GetResult()[(int)grade], (float)left / Steps, (float)over / Steps, _mixed);
            _table.LoadRawTextureData(_mixed);
            _table.Apply(updateMipmaps: false);
            _shown = step;
            return _table;
        }
        catch (Exception e)
        {
            Off(e.Message);
            return null;
        }
    }

    private static byte[] Lead(byte[] plain, string file)
    {
        var picture = PngImage.Decode(File.ReadAllBytes(file), topDown: true);
        return new ColourGrade(picture.Rgba, picture.Width, picture.Height).After(plain);
    }

    private static byte[] Read(Texture table)
    {
        var copy = RenderTexture.GetTemporary(table.width, table.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        var read = new Texture2D(table.width, table.height, TextureFormat.RGBA32, mipChain: false, linear: true);
        var active = RenderTexture.active;
        try
        {
            Graphics.Blit(table, copy);
            RenderTexture.active = copy;
            read.ReadPixels(new Rect(0f, 0f, table.width, table.height), 0, 0);
            return read.GetRawTextureData();
        }
        finally
        {
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(copy);
            UnityEngine.Object.Destroy(read);
        }
    }

    private void Off(string why)
    {
        _off = true;
        Plugin.Log.LogWarning("[close-up] its colours: " + why + "; the place only grows dark");
    }

    public void Dispose()
    {
        if (_table != null) UnityEngine.Object.Destroy(_table);
        _table = null;
        _making = null;
        _shown = -1;
    }
}
