using System; // woven
using System.Collections.Generic; // woven
using System.IO; // woven
using System.Linq; // woven
using Newtonsoft.Json.Linq; // woven

namespace DarkestDungeon3.Core.Presentation;

public sealed class PaintedEstate
{
    public const string Folder = "estate", Manifest = "estate.json", Scene = "estate.gltf";
    public const int MaxBytes = 65536;

    public static readonly IReadOnlyList<string> Locations = new[] { "crypts", "warrens", "weald", "cove",
        "darkestdungeon" };

    public sealed class Place
    {
        public string Location { get; internal set; }
        public View Lean { get; internal set; }
        public HamletLayout.Point Hub { get; internal set; }
        public float Reach { get; internal set; }
        public float LabelX { get; internal set; }
        public float LabelY { get; internal set; }
    }

    public sealed class Ember
    {
        public HamletLayout.Point At { get; internal set; }
        public float Width { get; internal set; }
        public float Height { get; internal set; }
        public int Count { get; internal set; }
    }

    public readonly struct View
    {
        public readonly HamletLayout.Point Eye, Look;

        public View(HamletLayout.Point eye, HamletLayout.Point look)
        {
            Eye = eye;
            Look = look;
        }
    }

    public float FieldOfView { get; private set; }
    public float Near { get; private set; }
    public float Far { get; private set; }
    public View Overview { get; private set; }
    public IReadOnlyDictionary<string, Place> Places { get; private set; }
    public IReadOnlyList<PaintedTown.Turn> Turns { get; private set; }
    public IReadOnlyList<PaintedTown.Flock> Birds { get; private set; }
    public IReadOnlyList<Ember> Embers { get; private set; }

    public static PaintedEstate Load(string packs)
    {
        if (string.IsNullOrWhiteSpace(packs)) return null;
        string file = Path.Combine(packs, Folder, Manifest);
        long length = PackFiles.Length(file);
        if (length < 0) return null;
        if (length > MaxBytes) throw new InvalidDataException("Painted estate manifest exceeds its size limit");
        return Parse(PackFiles.ReadAllText(file));
    }

    public static PaintedEstate Parse(string json)
    {
        var doc = JObject.Parse(json, new JsonLoadSettings { DuplicatePropertyNameHandling =
            DuplicatePropertyNameHandling.Error });
        if ((int?)doc["version"] != 1) throw new InvalidDataException("Unknown painted estate version");
        var places = new Dictionary<string, Place>(StringComparer.Ordinal);
        foreach (var location in Locations)
        {
            if (!(doc["places"]?[location] is JObject row))
                throw new InvalidDataException("The painted estate misses " + location);
            if (!(row["label"] is JArray { Count: 2 } label))
                throw new InvalidDataException("A region of the painted estate needs a place for its name");
            places.Add(location, new Place { Location = location, Lean = ReadView(row["lean"]),
                Hub = PaintedTown.Point(row["hub"]), Reach = PaintedTown.Number(row["reach"], 1f, 1000f),
                LabelX = PaintedTown.Number(label[0], 0f, 1920f), LabelY = PaintedTown.Number(label[1], 0f, 1080f) });
        }
        var estate = new PaintedEstate { FieldOfView = PaintedTown.Number(doc["fov"], 10f, 80f),
            Near = PaintedTown.Number(doc["near"], 0.1f, 200f), Far = PaintedTown.Number(doc["far"], 100f, 4000f),
            Overview = ReadView(doc["view"]), Places = places, Turns = PaintedTown.ReadTurns(doc["turns"]),
            Birds = PaintedTown.ReadBirds(doc["birds"]), Embers = PaintedTown.Rows(doc["embers"], 8)
            .Select(jToken => new Ember { At = PaintedTown.Point(jToken["at"]),
            Width = PaintedTown.Number(jToken["width"], 1f, 400f), Height = PaintedTown.Number(jToken["height"], 1f, 400f),
            Count = (int)PaintedTown.Number(jToken["count"], 1f, 200f) }).ToArray() };
        if (!(estate.Near < estate.Far)) throw new InvalidDataException("The painted estate has no depth");
        return estate;
    }

    private static View ReadView(JToken token)
    {
        if (!(token is JObject row))
            throw new InvalidDataException("The painted estate needs an eye and what it looks at");
        var view = new View(PaintedTown.Point(row["eye"]), PaintedTown.Point(row["look"]));
        if (!(view.Look.Z - view.Eye.Z > 10f))
            throw new InvalidDataException("The painted estate is seen from the Hamlet, looking up the valley");
        return view;
    }

    public static (float X, float Y, float Scale) Project(in View view, float fieldOfView, HamletLayout.Point point)
    {
        double fx = view.Look.X - view.Eye.X;
        double fy = view.Look.Y - view.Eye.Y;
        double fz = view.Look.Z - view.Eye.Z;
        double length = Math.Sqrt(fx * fx + fy * fy + fz * fz);
        fx /= length;
        fy /= length;
        fz /= length;
        double flat = Math.Sqrt(fx * fx + fz * fz);
        double sx = fz / flat;
        double sz = (0.0 - fx) / flat;
        double ux = fy * sz;
        double uy = fz * sx - fx * sz;
        double uz = (0.0 - fy) * sx;
        double x = point.X - view.Eye.X;
        double y = point.Y - view.Eye.Y;
        double z = point.Z - view.Eye.Z;
        double depth = Math.Max(0.001, x * fx + y * fy + z * fz);
        double scale = 540.0 / (depth * Math.Tan((double)fieldOfView * Math.PI / 360.0));
        return (X: (float)(960.0 + (x * sx + z * sz) * scale), Y: (float)(540.0 - (x * ux + y * uy + z * uz) * scale),
            Scale: (float)scale);
    }
}
