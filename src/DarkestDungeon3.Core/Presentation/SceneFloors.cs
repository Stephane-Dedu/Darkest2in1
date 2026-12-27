using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// The art pack "floors": floors drawn anew for painted places. Each says which triangles of its place it replaces, and
/// before which of the place's parts its own parts are drawn (what is see-through is drawn in order, far things first).
/// </summary>
public sealed class SceneFloors
{
    public const string Folder = "floors";

    public sealed class Floor
    {
        /// <summary>For each part of the place that loses triangles: how many it must have, and [first, count] runs of those
        /// that go.</summary>
        internal readonly Dictionary<string, (int Triangles, (int First, int Count)[] Runs)> Without = new(StringComparer.Ordinal);
        internal int[] Before;
    }

    private readonly Dictionary<string, Floor> _floors = new(StringComparer.Ordinal);

    public int Count => _floors.Count;

    /// <summary>The pack beside the painted regions, or null when there is none.</summary>
    public static SceneFloors Load(string root)
    {
        string file = Path.Combine(root, Folder, "floors.json");
        return PackFiles.Exists(file) ? Parse(PackFiles.ReadAllText(file)) : null;
    }

    public static SceneFloors Parse(string json)
    {
        var all = JObject.Parse(json);
        if ((int?)all["version"] != 1 || all["floors"] is not JObject floors) throw new InvalidDataException("Not a list of floors");
        var index = new SceneFloors();
        foreach (var pair in floors)
        {
            if (pair.Value is not JObject one || one["of"] is not JObject of || one["without"] is not JObject without
                || one["before"] is not JArray before || Path.GetFileName(pair.Key) != pair.Key)
                throw new InvalidDataException("Bad floor: " + pair.Key);
            var floor = new Floor { Before = before.Select(b => (int)b).ToArray() };
            foreach (var part in without)
            {
                int triangles = (int)of[part.Key];
                var runs = ((JArray)part.Value).Select(r => (First: (int)r[0], Count: (int)r[1])).ToArray();
                int at = 0;
                foreach (var (first, count) in runs)
                {
                    if (first < at || count <= 0 || (long)first + count > triangles) throw new InvalidDataException("Bad floor: " + pair.Key);
                    at = first + count;
                }
                floor.Without.Add(part.Key, (triangles, runs));
            }
            index._floors.Add(pair.Key, floor);
        }
        return index;
    }

    /// <summary>The floor's name for a place's file: "dd2_farm" and "hall-lane.gltf" give "dd2_farm-hall-lane".</summary>
    public static string Name(string file) =>
        Path.GetFileName(Path.GetDirectoryName(file)) + "-" + Path.GetFileNameWithoutExtension(file);

    public bool TryGet(string name, out Floor floor) => _floors.TryGetValue(name, out floor);

    /// <summary>
    /// Lays the floor into the place. False, with the place as it was, when the floor was made for another edition of it.
    /// </summary>
    public static bool Lay(GltfModel place, GltfModel floor, Floor how)
    {
        if (how.Before.Length != floor.Primitives.Count || how.Before.Any(b => b < 0 || b > place.Primitives.Count)) return false;
        var losing = new List<(GltfModel.Primitive Part, (int First, int Count)[] Runs)>();
        foreach (var pair in how.Without)
        {
            var parts = place.Primitives.Where(p => p.Mesh == pair.Key).ToList();
            if (parts.Count != 1 || parts[0].Triangles.Length != pair.Value.Triangles * 3) return false;
            losing.Add((parts[0], pair.Value.Runs));
        }
        foreach (var (part, runs) in losing)
        {
            var kept = new int[part.Triangles.Length - runs.Sum(r => r.Count) * 3];
            int from = 0, to = 0;
            foreach (var (first, count) in runs)
            {
                Array.Copy(part.Triangles, from, kept, to, first * 3 - from);
                to += first * 3 - from;
                from = (first + count) * 3;
            }
            Array.Copy(part.Triangles, from, kept, to, part.Triangles.Length - from);
            part.Triangles = kept;
        }
        int node = place.Nodes.Count, material = place.Materials.Count;
        foreach (var n in floor.Nodes)
        {
            if (n.Parent >= 0) n.Parent += node;
            place.Nodes.Add(n);
        }
        place.Materials.AddRange(floor.Materials);
        foreach (var part in floor.Primitives)
        {
            part.Node += node;
            part.Material += material;
        }
        // From the last place in the order to the first, so that the earlier numbers stay true.
        foreach (var (part, before) in floor.Primitives.Zip(how.Before, (p, b) => (p, b)).Reverse().OrderByDescending(p => p.b).ToList())
            place.Primitives.Insert(before, part);
        place.Primitives.RemoveAll(p => p.Triangles.Length == 0);
        return true;
    }
}
