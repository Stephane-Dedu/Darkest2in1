using System;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// DD2 ends its menu's picture with a colour table, and the party's camera goes through that pass too. The painted
/// places are made for it: a picture no DD2 pass finishes (the scenery behind a fight, the road between two places, a
/// place without its party) would show teal skies and mustard fields. It gets DD2's own pass and table here.
/// </summary>
internal sealed class SceneColours : IDisposable
{
    private const string Pass = "Hidden/Red Hook/Post Processing/LUT";
    private const string Table = "Assets/Data/Rendering/LUTs/4K/LUT_MainMenu_4K.png";
    private static readonly int Picture = Shader.PropertyToID("_BlitTexture");
    private static readonly int Strength = Shader.PropertyToID("_Contribution");

    private AsyncOperationHandle<Texture2D> _load;
    private Material _paint;
    private Texture2D _table;
    private RenderTexture _raw;         // the picture before its colours: kept, for making one can hold a frame up
    private bool _asked, _off, _seen;

    /// <summary>The menu's table once it is here, else null.</summary>
    internal Texture MenuTable => _paint == null ? null : _table;

    /// <summary>The table is here, or never comes (the places then keep the colours of their files).</summary>
    internal bool Ready()
    {
        if (_off || _paint != null) return true;
        try
        {
            if (!_asked)
            {
                _asked = true;
                _load = NativeAssets.Load<Texture2D>(Table);
            }
            if (_load.IsValid() && !_load.IsDone) return false;
            var table = _load.IsValid() && _load.Status == AsyncOperationStatus.Succeeded ? _load.Result : null;
            var shader = Shader.Find(Pass);
            if (table == null || table.width != table.height * table.height) Off("no colour table");
            else if (shader == null || !shader.isSupported) Off("no colour pass");
            else
            {
                _table = table;
                _paint = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                _paint.SetFloat(Strength, 1f);
            }
        }
        catch (Exception e) { Off(e.Message); }
        return true;
    }

    /// <summary>Give a finished camera's picture DD2's colours, in place.</summary>
    internal void Finish(RenderTexture picture)
    {
        if (_paint == null || picture == null) return;
        using var _ = FrameTally.Time("DD2's colours laid on");
        var raw = Raw(picture);
        var active = RenderTexture.active;
        bool encodes = GL.sRGBWrite;
        // The pass reads its table from a global, which a fight points at its own arena's table.
        var other = Dd2Grading.Table;
        try
        {
            Graphics.CopyTexture(picture, raw);
            _paint.SetTexture(Picture, raw);
            Dd2Grading.Table = _table;
            Graphics.SetRenderTarget(picture);
            GL.sRGBWrite = picture.sRGB;
            if (_paint.SetPass(0)) Graphics.DrawProceduralNow(MeshTopology.Triangles, 3);
            if (_seen) return;
            _seen = true;
            var (before, after) = (Average(raw), Average(picture));
            if (after.maxColorComponent < before.maxColorComponent * 0.5f)
            {
                Graphics.CopyTexture(raw, picture);
                Off($"the pass turned {(Color32)before} into {(Color32)after}");
            }
            else Plugin.Log.LogInfo($"[expedition3d] DD2's colours on the scenery: {(Color32)before} becomes {(Color32)after}");
        }
        catch (Exception e) { Off(e.Message); }
        finally
        {
            Dd2Grading.Table = other;
            GL.sRGBWrite = encodes;
            RenderTexture.active = active;
        }
    }

    private RenderTexture Raw(RenderTexture picture)
    {
        if (_raw != null && _raw.IsCreated() && _raw.width == picture.width && _raw.height == picture.height && _raw.graphicsFormat == picture.graphicsFormat) return _raw;
        LetRawGo();
        var plain = picture.descriptor;
        plain.depthBufferBits = 0;
        _raw = new RenderTexture(plain) { name = "DD3 before its colours", hideFlags = HideFlags.HideAndDontSave };
        _raw.Create();
        return _raw;
    }

    private void LetRawGo()
    {
        if (_raw == null) return;
        _raw.Release();
        UnityEngine.Object.Destroy(_raw);
        _raw = null;
    }

    private static Color Average(Texture picture)
    {
        var small = RenderTexture.GetTemporary(16, 6, 0, RenderTextureFormat.ARGB32);
        var read = new Texture2D(16, 6, TextureFormat.RGBA32, mipChain: false);
        try
        {
            Graphics.Blit(picture, small);
            RenderTexture.active = small;
            read.ReadPixels(new Rect(0, 0, 16, 6), 0, 0);
            var sum = Color.clear;
            foreach (var pixel in read.GetPixels()) sum += pixel;
            return sum / (16 * 6);
        }
        finally
        {
            RenderTexture.ReleaseTemporary(small);
            UnityEngine.Object.Destroy(read);
        }
    }

    private void Off(string why)
    {
        _off = true;
        Release();
        Plugin.Log.LogWarning("[expedition3d] DD2's colours on the scenery: " + why + "; it keeps its files' colours");
    }

    private void Release()
    {
        if (_paint != null) UnityEngine.Object.Destroy(_paint);
        _paint = null;
        LetRawGo();
        _table = null;
        if (_load.IsValid()) Addressables.Release(_load);
        _load = default;
    }

    public void Dispose()
    {
        Release();
        _asked = false;
    }
}
