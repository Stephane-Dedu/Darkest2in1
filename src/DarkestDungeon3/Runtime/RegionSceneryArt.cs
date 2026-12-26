using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace DarkestDungeon3.Runtime;

/// <summary>One expedition's native scenery and optional private panoramas, loaded during embark and released on exit.</summary>
internal static class RegionSceneryArt
{
    private static readonly Dictionary<string, AsyncOperationHandle<Texture2D>> Handles = new();
    private static string _region;
    private static int _generation;
    private static bool _failed;
    private static bool _painted;
    private static float _readyAt = -1, _retryAt;
    private static readonly Dictionary<string, RoomTexture> Rooms = new();
    private static Task<RoomLoadSet> _roomLoading;
    private static Queue<RoomBytes> _roomPending;
    private static IReadOnlyList<string> _privateCandidates = Array.Empty<string>(), _privateVariants = Array.Empty<string>();
    private static IReadOnlyList<string> _corridorCandidates = Array.Empty<string>(), _corridorVariants = Array.Empty<string>();
    private static float _privateReadyAt = -1;
    private static SceneryEmitters _emitters;
    public static IReadOnlyList<ExpeditionMap3D.MapRect> FireBounds(string file) => _emitters?.For(file) ?? Array.Empty<ExpeditionMap3D.MapRect>();

    public static void Prepare(string region, bool painted = false)
    {
        var plan = RegionalScenery.For(region);
        if (plan == null)
        {
            if (_region != null) Clear();
            return;
        }
        if (_region == region && _painted == painted && (!_failed || Time.unscaledTime < _retryAt))
        {
            if (!UpdateRoomTextures()) CorridorDepthArt.Update();
            return;
        }
        Clear();
        _region = region;
        _painted = painted;
        int generation = _generation;
        string folder = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location) ?? ".", "data", "scenery");
        string privateFolder = Plugin.NativeRoomSceneryPath?.Value;
        CorridorDepthArt.Configure(privateFolder);
        if (!painted)
        {
            _roomLoading = Task.Run((Func<RoomLoadSet>)delegate 
            {
                IReadOnlyList<string> privateFiles = Array.Empty<string>(), corridorFiles = Array.Empty<string>();
                string error = null;
                SceneryEmitters emitters = null;
                try
                {
                    privateFiles = PrivateRoomScenery.Find(privateFolder, region);
                    corridorFiles = PrivateRoomScenery.FindCorridors(privateFolder, region);
                    if (!string.IsNullOrWhiteSpace(privateFolder))
                    {
                        string text = Path.Combine(privateFolder, "scenery-emitters.json");
                        if (File.Exists(text) && new FileInfo(text).Length <= 262144)
                            emitters = SceneryEmitters.Parse(File.ReadAllText(text));
                    }
                }
                catch (Exception ex2) { error = ex2.Message; }
                return new RoomLoadSet { PrivateFiles = privateFiles, CorridorFiles = corridorFiles, Error = error,
                    Emitters = emitters, Images = plan.RoomBackgrounds.Select(name => Read(folder, name))
                    .Concat(privateFiles.Concat(corridorFiles).Select(name => Read(privateFolder, name))).ToArray() };
                RoomBytes Read(string source, string fileName)
                {
                    var result = new RoomBytes { FileName = fileName };
                    try
                    {
                        string path = Path.Combine(source, fileName);
                        if (File.Exists(path))
                        {
                            if (new FileInfo(path).Length > 16777216) result.Error = "file exceeds 16 MB";
                            else
                            {
                                result.Data = File.ReadAllBytes(path);
                                if (!PrivateRoomScenery.ValidPng(result.Data, corridorFiles.Contains(fileName)))
                                {
                                    result.Data = null;
                                    result.Error = "invalid PNG header, dimensions or scene ratio";
                                }
                            }
                        }
                    }
                    catch (Exception ex3) { result.Error = ex3.Message; }
                    return result;
                }
            });
        }
        try
        {
            foreach (var key in plan.AssetKeys)
            {
                var handle = Addressables.LoadAssetAsync<Texture2D>(key);
                Handles.Add(key, handle);
                handle.Completed += loaded => 
                {
                    if (generation == _generation && (loaded.Status != AsyncOperationStatus.Succeeded
                        || loaded.Result == null))
                    {
                        _failed = true;
                        _retryAt = Time.unscaledTime + 10f;
                        Plugin.Log.LogWarning("[scenery] " + region + ": unavailable " + key
                            + "; retaining DD1 exploration art");
                    }
                };
            }
        }
        catch (Exception ex)
        {
            _failed = true;
            _retryAt = Time.unscaledTime + 10f;
            Plugin.Log.LogWarning("[scenery] " + region + ": " + ex.Message + "; retaining DD1 exploration art");
        }
    }

    private sealed class RoomBytes { public string FileName, Error; public byte[] Data; }
    private sealed class RoomTexture { public Texture2D Texture; public float ReadyAt; }
    private sealed class RoomLoadSet { public RoomBytes[] Images; public IReadOnlyList<string> PrivateFiles, CorridorFiles; public string Error; public SceneryEmitters Emitters; }

    public static float Alpha(string region)
    {
        if (_region != region || _failed || Handles.Count == 0 || Handles.Values.Any(handle =>
                !handle.IsValid() || !handle.IsDone || handle.Status != AsyncOperationStatus.Succeeded || handle.Result == null)) return 0;
        if (_readyAt < 0)
        {
            _readyAt = Time.unscaledTime;
            Plugin.Log.LogInfo($"[scenery] {region}: {Handles.Count} native textures ready");
        }
        return Mathf.SmoothStep(0, 1, Mathf.Clamp01((Time.unscaledTime - _readyAt) / 0.35f));
    }

    public static Texture2D Texture(string key) => Handles.TryGetValue(key, out var handle) && handle.IsValid()
        && handle.IsDone && handle.Status == AsyncOperationStatus.Succeeded ? handle.Result : null;

    // File IO runs off-thread; decode/upload at most one image per update on Unity's main thread during embark.
    private static bool UpdateRoomTextures()
    {
        if (_roomLoading != null && _roomLoading.IsCompleted)
        {
            var loaded = _roomLoading.GetAwaiter().GetResult();
            _roomPending = new Queue<RoomBytes>(loaded.Images);
            _privateCandidates = loaded.PrivateFiles;
            _corridorCandidates = loaded.CorridorFiles;
            _emitters = loaded.Emitters;
            if (loaded.Error != null) Plugin.Log.LogWarning($"[scenery] private room pack: {loaded.Error}; using distributed room scenes");
            _roomLoading = null;
        }
        if (_roomPending == null || _roomPending.Count == 0) return false;
        var image = _roomPending.Dequeue();
        if (image.Error != null) Plugin.Log.LogWarning($"[scenery] {image.FileName}: {image.Error}; retaining native region scene");
        Texture2D texture = null;
        try
        {
            if (image.Data == null) return false;
            texture = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false)
                { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            if (!texture.LoadImage(image.Data, markNonReadable: true) || texture.width > 4096 || texture.height > 2048)
                throw new InvalidDataException("invalid or oversized room image");
            Rooms.Add(image.FileName, new RoomTexture { Texture = texture, ReadyAt = Time.unscaledTime });
            Plugin.Log.LogInfo($"[scenery] {image.FileName}: private panorama ready ({texture.width}x{texture.height})");
        }
        catch (Exception e)
        {
            if (texture != null) UnityEngine.Object.Destroy(texture);
            Plugin.Log.LogWarning($"[scenery] {image.FileName}: {e.Message}; retaining native region scene");
        }
        finally
        {
            if (_roomPending.Count == 0)
            {
                // Adopt a completed set once; skipped/broken files cannot shift room choices on later frames.
                _privateVariants = _privateCandidates.Where(Rooms.ContainsKey).ToArray();
                _corridorVariants = _corridorCandidates.Where(Rooms.ContainsKey).ToArray();
                _privateReadyAt = Time.unscaledTime;
                if (_privateVariants.Count > 0)
                    Plugin.Log.LogInfo($"[scenery] {_region}: {_privateVariants.Count} private arena extension scenes ready");
                if (_corridorVariants.Count > 0)
                    Plugin.Log.LogInfo($"[scenery] {_region}: {_corridorVariants.Count} private corridor scenes ready");
            }
        }
        return true;
    }

    public static RoomSceneryChoice RoomChoice(RegionalScenery plan, int seed, int roomId) =>
        RoomChoice(plan, seed, new Room { Id = roomId });
    public static RoomSceneryChoice RoomChoice(RegionalScenery plan, int seed, Room room) =>
        PrivateRoomScenery.Choose(plan, seed, room, _region == plan.Region ? _privateVariants : Array.Empty<string>());
    public static IReadOnlyList<string> RoomSceneFiles(string region) => _region == region ? _privateVariants : Array.Empty<string>();
    public static bool PrivateRoom(string fileName) => fileName != null && _privateVariants.Contains(fileName);
    public static RoomSceneryChoice CorridorChoice(RegionalScenery plan, int seed, int corridorId) =>
        plan.CorridorBackground(seed, corridorId, _region == plan.Region ? _corridorVariants : Array.Empty<string>());
    public static Texture2D RoomTextureFor(string fileName) => fileName != null && Rooms.TryGetValue(fileName, out var image) ? image.Texture : null;
    public static Texture2D[] CorridorLayers(string fileName, out float blend) =>
        CorridorDepthArt.Request(fileName != null && _corridorVariants.Contains(fileName) ? fileName : null, out blend);
    public static float RoomAlpha(string fileName) => fileName != null && Rooms.TryGetValue(fileName, out var image)
        ? Mathf.SmoothStep(0, 1, Mathf.Clamp01((Time.unscaledTime - (PrivateRoom(fileName) || _corridorVariants.Contains(fileName)
            ? Mathf.Max(image.ReadyAt, _privateReadyAt) : image.ReadyAt)) / 0.35f)) : 0;

    public static void Clear()
    {
        CorridorDepthArt.Clear();
        _generation++;
        foreach (var handle in Handles.Values)
            if (handle.IsValid()) Addressables.Release(handle);
        Handles.Clear();
        foreach (var image in Rooms.Values) UnityEngine.Object.Destroy(image.Texture);
        Rooms.Clear();
        _emitters = null;
        _roomLoading = null;
        _roomPending = null;
        _privateCandidates = _privateVariants = Array.Empty<string>();
        _corridorCandidates = _corridorVariants = Array.Empty<string>();
        _privateReadyAt = -1;
        _region = null;
        _failed = (_painted = false);
        _readyAt = -1;
    }
}
