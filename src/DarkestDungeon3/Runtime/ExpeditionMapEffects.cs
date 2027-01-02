using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DarkestDungeon3.Core.Presentation;
using HarmonyLib;
using UnityEngine;

namespace DarkestDungeon3.Runtime;

/// <summary>DD2's mist, smoke, fire, sparks and gas for the road and the quest map. Read and unpacked beside the game, handed to the graphics card
/// one at a time, and let go of once no page has asked for them for some frames.</summary>
internal static class ExpeditionMapEffects
{
    private const long LargestManifest = 256 * 1024, LargestPicture = 8 * 1024 * 1024;

    private sealed class Found
    {
        public ExpeditionMapVfx Pack;
        public readonly Dictionary<string, string> Files = new(StringComparer.Ordinal);      // where each of the clips' pictures lies
        public string Error;
    }

    private static readonly Dictionary<string, Texture2D> Images = new(StringComparer.Ordinal);
    private static readonly PictureReader Reader = new(workers: 1, Pictures.Show, Arrived);
    private static Task<Found> _looking;
    private static Found _found;
    private static string _folder;
    private static int _usedFrame = -1, _handedFrame = -1;
    private static bool _started;

    internal static int TextureCount => Images.Count;
    internal static int ReadyCount => _found?.Pack?.Clips.Values.Count(clip => Images.ContainsKey(clip.File)) ?? 0;

    /// <summary>Every frame in which they are wanted, or soon will be.</summary>
    public static void Prepare()
    {
        string folder = Plugin.ExpeditionArtPath?.Value;
        if (_folder != folder) { Clear(); _folder = folder; }
        _usedFrame = Time.frameCount;
        if (!_started)
        {
            _started = true;
            _looking = Task.Run(() => Look(folder));
        }
        if (_looking?.IsCompleted == true)
        {
            _found = _looking.GetAwaiter().GetResult();
            _looking = null;
            if (_found.Error != null) Plugin.Log.LogWarning("[expedition vfx] " + _found.Error);
            foreach (string path in _found.Files.Keys) Reader.Ask(path, LargestPicture);
        }
        if (_handedFrame == Time.frameCount) return;
        _handedFrame = Time.frameCount;
        Reader.Tick(1);
    }

    private static void Arrived(string path, Texture2D texture, string error)
    {
        if (texture == null) { Plugin.Log.LogWarning($"[expedition vfx] {Path.GetFileName(path)}: {error}; skipping effect"); return; }
        // It was on its way when the page closed, or when the folder was changed.
        if (_found == null || !_found.Files.TryGetValue(path, out string file) || Images.ContainsKey(file)) { UnityEngine.Object.Destroy(texture); return; }
        Images.Add(file, texture);
        if (Images.Count == _found.Files.Count) Plugin.Log.LogInfo($"[expedition vfx] {ReadyCount} of {_found.Pack.Clips.Count} effects ready");
    }

    public static bool TryGet(string id, out ExpeditionMapVfx.Clip clip, out Texture2D texture)
    {
        clip = null; texture = null;
        return _found?.Pack != null && _found.Pack.Clips.TryGetValue(id, out clip) && Images.TryGetValue(clip.File, out texture);
    }

    public static void ReleaseUnused()
    {
        if (_started && Time.frameCount - _usedFrame > 3) Clear();
    }

    public static void Clear()
    {
        foreach (var texture in Images.Values) if (texture != null) UnityEngine.Object.Destroy(texture);
        Images.Clear();
        _looking = null; _found = null; _folder = null;
        _started = false; _handedFrame = -1;
    }

    private static Found Look(string folder)
    {
        var found = new Found();
        try
        {
            if (string.IsNullOrWhiteSpace(folder)) return found;
            string root = Path.Combine(folder, "vfx"), manifest = Path.Combine(root, "vfx-manifest.json");
            if (!File.Exists(manifest)) return found;
            if (new FileInfo(manifest).Length > LargestManifest) throw new InvalidDataException("manifest exceeds 256 KB");
            found.Pack = ExpeditionMapVfx.Parse(File.ReadAllText(manifest)) ?? throw new InvalidDataException("no valid native effect clips");
            foreach (string file in found.Pack.Clips.Values.Select(clip => clip.File).Distinct())
            {
                string path = Path.Combine(root, file);
                if (File.Exists(path) && new FileInfo(path).Length <= LargestPicture && Fits(path)) found.Files.Add(path, file);
            }
        }
        catch (Exception e) { found.Error = e.Message; }
        return found;
    }

    /// <summary>A picture of a sane size with a transparent ground, told from its first bytes.</summary>
    private static bool Fits(string path)
    {
        var head = new byte[64];
        using (var file = File.OpenRead(path)) _ = file.Read(head, 0, head.Length);
        return PngImage.Head(head) is (>= 16 and <= 2048, >= 16 and <= 2048, 8, PngImage.RgbAndClear);
    }
}

[HarmonyPatch(typeof(Driver), "Update")]
internal static class ExpeditionMapEffectsLifetime
{
    private static void Postfix() => ExpeditionMapEffects.ReleaseUnused();
}
