using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Presentation;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Dungeon;

public sealed class PaintedGates
{
    public const string Folder = "gates", Manifest = "gates.json";
    /// <summary>The signpost stands before the gate's own pillar, seen from the middle of the gate.</summary>
    public const float SignX = -4.4f, SignZ = 1f, BoardZ = SignZ - .16f, BoardWidth = 2.05f, BoardHeight = 0.56f;
    private const float TopBoard = 3.42f, BoardStep = 0.68f;
    public static float BoardY(int index) => TopBoard - BoardStep * (float)index;
    public static float BoardTilt(int index) => (index % 4) switch { 0 => 1.6f, 1 => -2.1f, 2 => 1.1f, _ => -1.3f };
    public string Gate { get; private set; }
    public string Post { get; private set; }
    public string Board { get; private set; }
    public string Passing { get; private set; }

    public static PaintedGates Load(string packs, string region)
    {
        if (string.IsNullOrWhiteSpace(packs) || RegionalScenery.For(region) == null) return null;
        string folder = Path.GetFullPath(Path.Combine(packs, Folder));
        string manifest = Path.Combine(folder, Manifest);
        long length = PackFiles.Length(manifest);
        if (length < 0) return null;
        if (length > 32768) throw new InvalidDataException("Gate manifest exceeds its size limit");
        return Parse(PackFiles.ReadAllText(manifest), region, folder);
    }

    public static PaintedGates Parse(string json, string region, string folder)
    {
        var doc = JObject.Parse(json, new JsonLoadSettings { DuplicatePropertyNameHandling =
            DuplicatePropertyNameHandling.Error });
        if ((int?)doc["version"] != 1 || !(doc[Folder] is JArray { Count: <= 32 } gates))
            throw new InvalidDataException("Gate manifest has the wrong version");
        var row = gates.OfType<JObject>().FirstOrDefault(gate => (string)gate["region"] == region);
        if (row == null) return null;
        var found = new PaintedGates { Gate = File("gate", needed: true), Post = File("post", needed: false),
            Board = File("board", needed: false), Passing = File("passing", needed: false) };
        if (found.Post == null || found.Board == null)
        {
            string post = (found.Board = null);
            found.Post = post;
        }
        return found;
        string File(string key, bool needed)
        {
            string file = (string)row[key];
            if (file == null && !needed) return null;
            if (!ExpeditionViewPack.IsSceneFile(file))
                throw new InvalidDataException("A gate needs a local glTF filename");
            return Path.Combine(folder, file);
        }
    }
}
