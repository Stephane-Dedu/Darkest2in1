using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Presentation;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Dungeon;

/// <summary>
/// The places behind the altars of the past (the pack "past"): for each of DD1's old bosses the room of DD1's that is his, made anew.
/// The altar opens into it when it is touched. A boss without one is met where his altar stands.
/// </summary>
public static class PaintedPasts
{
    public const string Folder = "past", Manifest = "pasts.json";
    private static readonly IReadOnlyDictionary<string, ExpeditionViewPack.Scene> None = new Dictionary<string, ExpeditionViewPack.Scene>();

    /// <summary>By the boss's key in zones.json. Empty when the pack is not there.</summary>
    public static IReadOnlyDictionary<string, ExpeditionViewPack.Scene> Load(string packs)
    {
        if (string.IsNullOrWhiteSpace(packs)) return None;
        string folder = Path.GetFullPath(Path.Combine(packs, Folder)), manifest = Path.Combine(folder, Manifest);
        long length = PackFiles.Length(manifest);
        if (length < 0) return None;
        if (length > 32768) throw new InvalidDataException("The manifest of the past exceeds its size limit");
        var places = Parse(PackFiles.ReadAllText(manifest), folder);
        string light = Path.Combine(folder, "light.json");
        long lit = PackFiles.Length(light);
        if (lit is <= 0 or > 524288) return places;
        var known = SceneLight.Parse(PackFiles.ReadAllText(light));
        foreach (var place in places.Values)
            if (known.TryGetValue(Path.GetFileName(place.File), out var falls)) place.Light = falls;
        return places;
    }

    public static IReadOnlyDictionary<string, ExpeditionViewPack.Scene> Parse(string json, string folder)
    {
        var doc = JObject.Parse(json, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        if ((int?)doc["version"] != 1 || doc["pasts"] is not JArray { Count: <= 32 } pasts)
            throw new InvalidDataException("The manifest of the past has the wrong version");
        var found = new Dictionary<string, ExpeditionViewPack.Scene>(StringComparer.Ordinal);
        foreach (var row in pasts.OfType<JObject>())
        {
            string boss = (string)row["boss"], file = (string)row["file"];
            if (string.IsNullOrWhiteSpace(boss) || found.ContainsKey(boss)) throw new InvalidDataException("A place of the past needs a boss of its own");
            if (!ExpeditionViewPack.IsSceneFile(file)) throw new InvalidDataException("A place of the past needs a local glTF filename");
            float width = row["width"] is { Type: JTokenType.Integer or JTokenType.Float } wide ? (float)wide : 0;
            if (!(width >= 12 && width <= 30)) throw new InvalidDataException("The view of a place of the past must be 12 to 30 units wide");
            found.Add(boss, new ExpeditionViewPack.Scene(Path.Combine(folder, file), "room", 0, 0, width, hall: false, painted: true));
        }
        return found;
    }
}
