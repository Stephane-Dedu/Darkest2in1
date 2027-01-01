using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Presentation;

public sealed class PaintedEstate : IPaintedPlace
{
    public const string Folder = "estate", Manifest = "estate.json", Scene = "estate.gltf";
    public const int MaxBytes = 65536;

    public static readonly IReadOnlyList<string> Locations = new[] { "crypts", "warrens", "weald", "cove",
        "darkestdungeon" };

    public sealed class Place
    {
        public string Location { get; internal set; }
        public HamletLayout.Point Hub { get; internal set; }
        public float Reach { get; internal set; }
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
            places.Add(location, new Place { Location = location, Hub = PaintedTown.Point(row["hub"]),
                Reach = PaintedTown.Number(row["reach"], 1f, 1000f) });
        }
        var estate = new PaintedEstate { FieldOfView = PaintedTown.Number(doc["fov"], 10f, 80f),
            Near = PaintedTown.Number(doc["near"], 0.1f, 200f), Far = PaintedTown.Number(doc["far"], 100f, 4000f),
            Places = places, Turns = PaintedTown.ReadTurns(doc["turns"]),
            Birds = PaintedTown.ReadBirds(doc["birds"]), Embers = PaintedTown.Rows(doc["embers"], 8)
            .Select(jToken => new Ember { At = PaintedTown.Point(jToken["at"]),
            Width = PaintedTown.Number(jToken["width"], 1f, 400f), Height = PaintedTown.Number(jToken["height"], 1f, 400f),
            Count = (int)PaintedTown.Number(jToken["count"], 1f, 200f) }).ToArray() };
        if (!(estate.Near < estate.Far)) throw new InvalidDataException("The painted estate has no depth");
        return estate;
    }

    /// <summary>What belongs to a region is named after it: "Town.warrens-sails.3" are the sails of the Warrens.</summary>
    public string PlaceOf(string material)
    {
        string owner = PaintedTown.Owner(material);
        int dash = owner?.IndexOf('-') ?? -1;
        if (dash > 0) owner = owner.Substring(0, dash);
        return owner != null && Places.ContainsKey(owner) ? owner : null;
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
        double sz = (-fx) / flat;
        double ux = fy * sz;
        double uy = fz * sx - fx * sz;
        double uz = (-fy) * sx;
        double x = point.X - view.Eye.X;
        double y = point.Y - view.Eye.Y;
        double z = point.Z - view.Eye.Z;
        double depth = Math.Max(0.001, x * fx + y * fy + z * fz);
        double scale = 540.0 / (depth * Math.Tan((double)fieldOfView * Math.PI / 360.0));
        return (X: (float)(960.0 + (x * sx + z * sz) * scale), Y: (float)(540.0 - (x * ux + y * uy + z * uz) * scale),
            Scale: (float)scale);
    }
}
