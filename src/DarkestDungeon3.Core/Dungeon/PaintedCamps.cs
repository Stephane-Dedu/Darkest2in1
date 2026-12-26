using System.IO; // woven
using System.Linq; // woven
using DarkestDungeon3.Core.Expedition; // woven
using DarkestDungeon3.Core.Presentation; // woven
using Newtonsoft.Json.Linq; // woven

namespace DarkestDungeon3.Core.Dungeon;

public static class PaintedCamps
{
    public const string Folder = "camp", Manifest = "camps.json";

    public static ExpeditionViewPack.Scene Load(string packs, string region)
    {
        if (string.IsNullOrWhiteSpace(packs) || RegionalScenery.For(region) == null) return null;
        string folder = Path.GetFullPath(Path.Combine(packs, Folder));
        string manifest = Path.Combine(folder, Manifest);
        long length = PackFiles.Length(manifest);
        if (length < 0) return null;
        if (length > 32768) throw new InvalidDataException("Camp manifest exceeds its size limit");
        var scene = Parse(PackFiles.ReadAllText(manifest), region, folder);
        string light = Path.Combine(folder, "light.json");
        if (scene != null)
        {
            long num = PackFiles.Length(light);
            if (num > 0 && num <= 524288 && SceneLight.Parse(PackFiles.ReadAllText(light))
                .TryGetValue(Path.GetFileName(scene.File), out var known))
                scene.Light = known;
        }
        return scene;
    }

    public static ExpeditionViewPack.Scene Parse(string json, string region, string folder)
    {
        var doc = JObject.Parse(json, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        if ((int?)doc["version"] != 1 || !(doc["camps"] is JArray { Count: <= 32 } camps))
            throw new InvalidDataException("Camp manifest has the wrong version");
        var row = camps.OfType<JObject>().FirstOrDefault(camp => (string)camp["region"] == region);
        if (row == null) return null;
        string file = (string)row["file"];
        if (!ExpeditionViewPack.IsSceneFile(file)) throw new InvalidDataException("A camp needs a local glTF filename");
        float width = row["width"] is { Type: JTokenType.Integer or JTokenType.Float } wide ? (float)wide : 0;
        if (!(width >= 12 && width <= 30)) throw new InvalidDataException("Camp view width must be 12 to 30 units");
        return new ExpeditionViewPack.Scene(Path.Combine(folder, file), "camp", 0, 0, width, hall: false, painted: true);
    }

    public static bool Holds(ExpeditionState state)
    {
        if (state != null)
        {
            if (state.Camp == null)
            {
                if (state.InRoom && !state.Ended) return Attacked(state);
                return false;
            }
            return true;
        }
        return false;
    }

    public static bool Attacked(ExpeditionState state)
    {
        if (state != null && state.Camp == null)
        {
            var pendingEncounter = state.PendingEncounter;
            if (pendingEncounter == null || pendingEncounter.Type != CrawlEventType.Ambush
                || !(pendingEncounter.ContentId == Folder))
            {
                var fightCheckpoint = state.FightCheckpoint;
                if (fightCheckpoint == null) return false;
                return fightCheckpoint.Kind == FightKind.CampAmbush;
            }
            return true;
        }
        return false;
    }
}
