using System; // woven
using System.Collections.Generic; // woven
using System.IO; // woven
using System.Linq; // woven
using Newtonsoft.Json.Linq; // woven

namespace DarkestDungeon3.Core.Presentation;

public sealed class PaintedTown
{
    public const string Folder = "hamlet", Manifest = "town.json", Scene = "town.gltf", Prefix = "Town.";
    public const int MaxBytes = 65536;

    public readonly struct Box
    {
        public readonly HamletLayout.Point Min, Max;

        public Box(HamletLayout.Point min, HamletLayout.Point max)
        {
            Min = min;
            Max = max;
        }
    }

    public sealed class Turn
    {
        public string Part { get; internal set; }
        public HamletLayout.Point At { get; internal set; }
        public HamletLayout.Point Axis { get; internal set; }
        public float Seconds { get; internal set; }
        public float Degrees(double clock) => (float)(clock / (double)Seconds % 1.0 * 360.0);
    }

    public sealed class Flock
    {
        public HamletLayout.Point At { get; internal set; }
        public float Radius { get; internal set; }
        public float Seconds { get; internal set; }
        public float Size { get; internal set; }
        public int Count { get; internal set; }

        public (float X, float Y, float Z, float Heading, float Wings) Bird(double clock, int index)
        {
            double own = (double)index * 2.399963;
            double round = (double)Radius * (0.72 + 0.28 * Math.Sin(own * 3.1));
            double way = index % 3 != 2 ? 1 : (-1);
            double num = way * clock / ((double)Seconds * (0.86 + 0.09 * (double)(index % 4))) * Math.PI * 2.0 + own;
            double sway = Math.Sin(clock * 0.23 + own) * (double)Radius * 0.12;
            double x = Math.Cos(num) * (round + sway);
            double z = Math.Sin(num) * (round + sway) * 0.62;
            double y = Math.Sin(clock * 0.31 + own * 1.7) * (double)Radius * 0.1 + ((double)(index % 4) - 1.5)
                * (double)Radius * 0.07;
            double dx = (0.0 - Math.Sin(num)) * way;
            double dz = Math.Cos(num) * 0.62 * way;
            double beat = clock * (8.5 + (double)(index % 3)) + own;
            double glide = Math.Max(0.0, Math.Min(1.0, 0.5 + 1.6 * Math.Sin(clock * 0.57 + own * 2.3)));
            double wings = 34.0 * Math.Sin(beat) * glide + 9.0 * (1.0 - glide);
            return (X: At.X + (float)x, Y: At.Y + (float)y, Z: At.Z + (float)z,
                Heading: (float)(Math.Atan2(dx, dz) * 180.0 / Math.PI), Wings: (float)wings);
        }
    }

    public IReadOnlyDictionary<string, Box> Services { get; private set; }
    public IReadOnlyDictionary<string, HamletLayout.Point[]> Faces { get; private set; }
    public IReadOnlyList<HamletLayout.Point> Smoke { get; private set; }
    public (float R, float G, float B) SmokeColour { get; private set; }
    public IReadOnlyList<Turn> Turns { get; private set; }
    public IReadOnlyList<Flock> Birds { get; private set; }

    public static PaintedTown Load(string packs)
    {
        if (string.IsNullOrWhiteSpace(packs)) return null;
        string file = Path.Combine(packs, Folder, Manifest);
        long length = PackFiles.Length(file);
        if (length < 0) return null;
        if (length > MaxBytes) throw new InvalidDataException("Painted town manifest exceeds its size limit");
        return Parse(PackFiles.ReadAllText(file));
    }

    public static PaintedTown Parse(string json)
    {
        var doc = JObject.Parse(json, new JsonLoadSettings { DuplicatePropertyNameHandling =
            DuplicatePropertyNameHandling.Error });
        if ((int?)doc["version"] != 1) throw new InvalidDataException("Unknown painted town version");
        var services = new Dictionary<string, Box>(StringComparer.Ordinal);
        var faces = new Dictionary<string, HamletLayout.Point[]>(StringComparer.Ordinal);
        foreach (var site in HamletLayout.Sites)
        {
            if (!(doc["services"]?[site.Id] is JObject row))
                throw new InvalidDataException("The painted town misses " + site.Id);
            var box = new Box(Point(row["min"]), Point(row["max"]));
            if (!(box.Min.X < box.Max.X) || !(box.Min.Y < box.Max.Y) || !(box.Min.Z < box.Max.Z))
                throw new InvalidDataException("Empty painted service: " + site.Id);
            services.Add(site.Id, box);
            faces.Add(site.Id, Rows(row["faces"], 24).Select(Point).ToArray());
        }
        var smoke = doc["smokeColour"] != null ? Rows(doc["smokeColour"], 3).Select(n => Number(n, 0f, 1f)).ToArray()
            : new[] { 0.46f, 0.48f, 0.52f };
        if (smoke.Length != 3) throw new InvalidDataException("A colour of the painted town needs three numbers");
        return new PaintedTown { SmokeColour = (R: smoke[0], G: smoke[1], B: smoke[2]), Services = services, Faces = faces,
            Smoke = Rows(doc["smoke"], 40).Select(Point).ToArray(), Turns = ReadTurns(doc["turns"]),
            Birds = ReadBirds(doc["birds"]) };
    }

    internal static Turn[] ReadTurns(JToken list) => Rows(list, 8).Select(row => 
    {
        var turn = new Turn { Part = (string)row["part"], At = Point(row["at"]), Axis = Point(row["axis"]),
            Seconds = Number(row["seconds"], 0.5f, 3600f) };
        float num = turn.Axis.X * turn.Axis.X + turn.Axis.Y * turn.Axis.Y + turn.Axis.Z * turn.Axis.Z;
        if (!string.IsNullOrEmpty(turn.Part) && !(num < 0.5f)) return turn;
        throw new InvalidDataException("A turning part needs a name and an axis");
    }).ToArray();

    internal static Flock[] ReadBirds(JToken list) =>
        Rows(list, 8).Select(row => new Flock { At = Point(row["at"]), Radius = Number(row["radius"], 1f, 80f),
            Seconds = Number(row["seconds"], 2f, 600f), Size = Number(row["size"], 0.1f, 6f),
            Count = (int)Number(row["count"], 1f, 12f) }).ToArray();

    public static string Owner(string material)
    {
        if (material == null || !material.StartsWith(Prefix, StringComparison.Ordinal)) return null;
        int end = material.IndexOf('.', Prefix.Length);
        if (end > Prefix.Length) return material.Substring(Prefix.Length, end - Prefix.Length);
        return null;
    }

    internal static IEnumerable<JToken> Rows(JToken list, int most)
    {
        if (list == null) return Enumerable.Empty<JToken>();
        if (!(list is JArray rows) || rows.Count > most)
            throw new InvalidDataException("Too many entries in the painted town manifest");
        return rows;
    }

    internal static HamletLayout.Point Point(JToken token)
    {
        if (!(token is JArray { Count: 3 } p))
            throw new InvalidDataException("The painted town needs points of three numbers");
        return new HamletLayout.Point(Number(p[0], -2000f, 2000f), Number(p[1], -2000f, 2000f),
            Number(p[2], -2000f, 2000f));
    }

    internal static float Number(JToken token, float least, float most)
    {
        bool flag = token == null;
        if (!flag)
        {
            var type = token.Type;
            bool flag2 = (uint)(type - 6) <= 1u;
            flag = !flag2;
        }
        if (flag) throw new InvalidDataException("The painted town needs a number");
        float value = (float)token;
        if (!(value >= least) || !(value <= most))
            throw new InvalidDataException("A number of the painted town is out of range");
        return value;
    }
}
