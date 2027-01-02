using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>Reads the scenes made of DD2's own rooms and roads (the kit): those of the scene pack, and what data/expedition* adds to them. It runs beside
/// the game; <see cref="KitBuilder"/> makes Unity's objects of what comes out.</summary>
internal static class KitReader
{
    private const string CrossingFolder = "expedition-crossings", ApproachFolder = "expedition-approaches";
    private static readonly string Data = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location) ?? ".", "data");

    /// <summary>What stands between two places of the region: its road, its trail, or a door with its leaves. Null when it has nothing.</summary>
    /// <param name="folder">The scene pack's folder.</param>
    internal static GateData Gates(string folder, string region)
    {
        string own = Path.Combine(folder, "Expedition3D", region);
        if (HasRoad(region))
        {
            var bothWays = RegionArt(region, "travel.gltf", ApproachFolder);
            if (bothWays != null) bothWays.TwoWay = true;
            var crossing = new GateData
            {
                Trail = RegionArt(region, "entry.gltf", CrossingFolder), Road = bothWays ?? RegionArt(region, "travel.gltf", CrossingFolder),
                Horizon = RegionArt(region, "skyline.gltf", ApproachFolder) ?? RegionArt(region, "skyline.gltf", CrossingFolder),
            };
            if (crossing.Trail != null && crossing.Road != null && crossing.Horizon != null) return crossing;
        }
        var gate = new GateData { Trail = RegionArt(region, "trail.gltf", "expedition-trails") };
        if (gate.Trail != null) return gate;
        gate.Threshold = RegionArt(region, "threshold.gltf", "expedition-detail");
        if (gate.Threshold == null)
        {
            string leaf = Path.Combine(own, "passage", "leaf.gltf"), frame = Path.Combine(own, "passage", "frame.gltf");
            if (!File.Exists(leaf) || !File.Exists(frame)) return null;
            gate.Frame = ReadModel(frame, native: false);
            gate.Leaf = ReadModel(leaf, native: false);
        }
        gate.Lanterns = RegionArt(region, "lanterns.gltf");
        string horizon = Path.Combine(own, "horizon.gltf");
        if (File.Exists(horizon)) gate.Horizon = ReadModel(horizon, native: false);
        return gate;
    }

    private static bool HasRoad(string region)
    {
        if (region is not ("dd2_city" or "dd2_farm" or "dd2_forest" or "dd2_coast")) return false;
        string folder = Path.Combine(Data, CrossingFolder, region);
        return File.Exists(Path.Combine(folder, "travel.gltf")) &&
            File.Exists(Path.Combine(folder, "entry.gltf")) && File.Exists(Path.Combine(folder, "skyline.gltf"));
    }

    private static SceneBytes RegionArt(string region, string name, string collection = "expedition")
    {
        if (region is not ("dd2_city" or "dd2_farm" or "dd2_forest" or "dd2_coast")) return null;
        var path = Path.Combine(Data, collection, region, name);
        if (!File.Exists(path)) return null;
        try { return ReadModel(path, collection is CrossingFolder or ApproachFolder); }
        catch (Exception e) { Plugin.Log.LogWarning($"[expedition3d] {name}: {e.Message}"); return null; }
    }

    private static SceneBytes ReadModel(string file, bool native)
    {
        var model = GltfModel.Load(file);
        CheckStatic(model);
        var textures = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        long total = 0;
        foreach (var material in model.Materials)
        {
            if (material.BaseColor == null || textures.ContainsKey(material.BaseColor)) continue;
            var info = new FileInfo(material.BaseColor);
            if (!info.Exists || info.Length > PrivateRoomScenery.MaxFileBytes || (total += info.Length) > 64 * 1024 * 1024)
                throw new InvalidDataException("3D texture missing or over budget");
            var bytes = File.ReadAllBytes(info.FullName);
            if (!TextureHeader(bytes)) throw new InvalidDataException("Expected a PNG texture no larger than 4096 pixels per side");
            textures.Add(material.BaseColor, bytes);
        }
        var scene = new SceneBytes { Model = model, Textures = textures };
        scene.Native = native;
        if (!native) ReadHd(scene);
        return scene;
    }

    /// <summary>A place is nothing but shapes, and not too many of them.</summary>
    internal static void CheckStatic(GltfModel model)
    {
        if (model.Joints.Length != 0 || model.Animations.Count > 0 || model.Nodes.Count > 768 || model.Primitives.Count == 0
            || model.Primitives.Count > 768 || ((IEnumerable<GltfModel.Primitive>)model.Primitives)
            .Sum((Func<GltfModel.Primitive, long>)(part => part.VertexCount)) > 600000)
            throw new InvalidDataException("3D expedition scene exceeds the static mesh budget");
        foreach (var node in model.Nodes)
        {
            int count = 0;
            for (int parent = node.Parent; parent >= 0; parent = model.Nodes[parent].Parent)
            {
                if (parent >= model.Nodes.Count || ++count > 64)
                    throw new InvalidDataException("Invalid 3D scene hierarchy");
            }
        }
    }

    // Run on the scene reader thread. Keep the original kit and its safety limits intact.
    private static void ReadHd(SceneBytes scene)
    {
        var folders = new[] { Path.Combine(Data, "expedition-detail"), Path.Combine(Data, "expedition-hd") }
            .Where(Directory.Exists).ToArray();
        if (folders.Length == 0) return;
        long packed = 0, pixels = 0;
        using var sha = System.Security.Cryptography.SHA256.Create();
        foreach (var pair in scene.Textures)
        {
            if (!Path.GetFileName(pair.Key).StartsWith("paint-", StringComparison.Ordinal)) continue;
            var src = pair.Value;
            string key = BitConverter.ToString(sha.ComputeHash(src)).Replace("-", "").ToLowerInvariant();
            foreach (var folder in folders)
            try
            {
                var file = new FileInfo(Path.Combine(folder, key + ".png"));
                if (!file.Exists || file.Length < 33 || file.Length > 40L << 20 || packed + file.Length > 256L << 20) continue;
                var bytes = File.ReadAllBytes(file.FullName);
                var (w, h, _, _) = PngImage.Head(bytes);
                var old = PngImage.Head(src);
                if (!TextureHeader(bytes, 8192) || (long)w*h > 4096L*4096 ||
                    pixels + (long)w*h > 240000000 ||
                    !(w == 2*old.Width && h == 2*old.Height || w == 4*old.Width && h == 4*old.Height)) continue;
                scene.Hd.Add(src, bytes);
                packed += bytes.Length;
                pixels += (long)w*h;
                if (Path.GetFileName(folder) == "expedition-detail") scene.DetailCount++;
                break;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Plugin.Log.LogWarning($"[expedition3d] HD {key}: {e.Message}");
            }
        }
    }

    private static bool TextureHeader(byte[] bytes, int limit = 4096) => PngImage.Head(bytes) is (> 0 and var width, var height, _, _) && width <= limit && height <= limit;

    private static void GroundLibraryPiers(float[] positions, int[] triangles)
    {
        const int first = 4930, second = 7298, end = 9666;
        Vector3 Point(int i) => new(positions[i * 3], positions[i * 3 + 1], positions[i * 3 + 2]);
        if (positions.Length != 3 * end ||
            (Point(first) - new Vector3(7.194558f, 1.628212f, 32.356598f)).sqrMagnitude > 1e-8f ||
            (Point(second) - new Vector3(11.819554f, 1.852062f, 23.639397f)).sqrMagnitude > 1e-8f) return;
        // Never pull faces across a changed batch boundary.
        int Group(int vertex) => vertex < first ? 0 : vertex < second ? 1 : 2;
        for (int i = 0; i < triangles.Length; i += 3)
            if (Group(triangles[i]) != Group(triangles[i + 1]) || Group(triangles[i]) != Group(triangles[i + 2])) return;

        void Seat(int from, int to, Vector3 foot, float scale, Vector3 anchor)
        {
            for (int i = from; i < to; i++)
            {
                var point = anchor + scale * (Point(i) - foot);
                positions[i * 3] = point.x;
                positions[i * 3 + 1] = point.y;
                positions[i * 3 + 2] = point.z;
            }
        }
        Seat(first, second, new Vector3(4.994614f, .4498354f, 31.463623f), .79f, new Vector3(3.55f, -.045f, 15.2f));
        Seat(second, end, new Vector3(9.619611f, .6736854f, 22.74642f), .83f, new Vector3(8.79f, -.045f, 18.83f));
    }

    private static void LiftTangleDrape(float[] positions, int[] triangles)
    {
        // This batch contains three swags. The two sides of the nearest one
        // hang in front of the party. Keep both faces together on the same line.
        const int end = 32;
        if (positions.Length != 86 * 3 || triangles.Length != 252) return;
        for (int i = 0; i < end; i++)
            if (Math.Abs(positions[3 * i + 2] + 1.9473f) > .0012f) return;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            bool near = triangles[i] < end;
            if ((triangles[i + 1] < end) != near || (triangles[i + 2] < end) != near) return;
        }
        for (int i = 0; i < end; i++) positions[3 * i + 1] += 1.25f;
    }

    /// <summary>A room or hall of a region, with what is put right about it: its ground, its far bank, what hangs or stands in the wrong place.</summary>
    internal static SceneBytes Place(string file)
    {
        bool original = HasRoad(Path.GetFileName(Path.GetDirectoryName(file)));
        var scene = ReadModel(file, original);
        // Only replace the leading ground quad in the exported regional kit. The same
        // primitive can also contain pilings, dunes or plants sharing its old paint.
        var baseMesh = scene.Model.Primitives[0];
        var p = baseMesh.Positions;
        if (baseMesh.VertexCount < 4 || baseMesh.Triangles.Length < 6 ||
            Math.Abs(p[0] + 50) > .01f || Math.Abs(p[3] - 50) > .01f || Math.Abs(p[2] + 19) > .01f ||
            Math.Abs(p[1] + .028f) > .001f || p[8] < 5 || p[8] != p[11] ||
            baseMesh.Triangles.Take(6).Any(i => i < 0 || i > 3)) return scene;
        string region = Path.GetFileName(scene.Model.Directory);
        if (original)
        {
            if (region == "dd2_coast" && Path.GetFileName(file) is "room-entrance.gltf" or "room-any.gltf" &&
                scene.Model.Materials[baseMesh.Material].Name == "tex-6696292981701331135-2048x2048")
            {
                scene.Landing = RegionArt(region, "landing.gltf", ApproachFolder);
                if (scene.Landing != null)
                {
                    // The pier sits at the party's original contact height. Lower
                    // only the sand plane, never the dunes in this same batch.
                    for (int i = 0; i < 4; i++) p[3 * i + 1] = -.135f;
                    // Same atlas, original coast_road_sand_02_darker_02_combat tint.
                    foreach (var material in scene.Model.Materials)
                    {
                        // This kit carries sand in multiple batches, including
                        // the sloping bank immediately behind the actor line.
                        float tint = material.Name switch
                        {
                            "tex-6696292981701331135-2048x2048" => .632f,
                            "tex-6967209202573672728-2048x2048" => .617f,
                            "tex-5341474243226840867-2048x2048" => .840f,
                            "tex-3003379463215283837-2048x2048" => .532f,
                            _ => 0
                        };
                        if (tint == 0) continue;
                        var sand = material.BaseColorFactor;
                        // Cool ambient skylight below the dock, without the
                        // white directional light of the original battle arena.
                        sand[0] = tint * .42f;
                        sand[1] = tint * .61f;
                        sand[2] = tint * .67f;
                    }
                }
            }
            // The two distant Sprawl library piers share a batch with five bookcases.
            // Seat the original meshes on the visible cobbles, retaining their UVs and shading.
            if (region == "dd2_city" && Path.GetFileName(file) == "room-any.gltf")
                foreach (var part in scene.Model.Primitives)
                    if (part.VertexCount == 9666 && part.Triangles.Length == 22419 &&
                        scene.Model.Materials[part.Material].Name == "tex--2158387008464772128-2048x2048")
                        GroundLibraryPiers(part.Positions, part.Triangles);

            if (region == "dd2_forest" && Path.GetFileName(file) == "room-any.gltf")
                foreach (var part in scene.Model.Primitives)
                    if (part.VertexCount == 86 && scene.Model.Materials[part.Material].Name == "tex-6520756337011862635-1024x1024")
                        LiftTangleDrape(part.Positions, part.Triangles);

            // These two hanging pieces were parented to the cropped edges
            // of the Tangle arena. Attach them at the side of this frame.
            if (region == "dd2_forest" && Path.GetFileName(file) == "room-entrance.gltf")
                foreach (var part in scene.Model.Primitives)
                {
                    float shift = (part.VertexCount, scene.Model.Materials[part.Material].Name) switch
                    {
                        (4583, "tex-4673124427847508625-2048x2048") => -6.75f,
                        (537, "tex--8504318162859820100-2048x1024") => 6.72f,
                        _ => 0
                    };
                    if (shift == 0) continue;
                    for (int i = 0; i < part.Positions.Length; i += 3)
                        part.Positions[i] += shift;
                }
            return scene;
        }
        var landscape = RegionArt(region, "landscape.gltf");
        var road = landscape?.Model.Primitives.FirstOrDefault(part =>
            landscape.Model.Materials[part.Material].Name == "Strata");
        if (road == null) return scene;
        if (Path.GetFileName(file) == "room-entrance.gltf")
        {
            // Keep the foreground out of the arch and the path of the dolly.
            // Move only the known intact batches, never the underlying export.
            foreach (var part in scene.Model.Primitives)
            {
                var key = (region, part.VertexCount, scene.Model.Materials[part.Material].Name);
                var offset = key switch
                {
                    ("dd2_forest", 4583, "tex-4673124427847508625-2048x2048") => Vector3.up * 2.8f,
                    ("dd2_forest", 537, "tex--8504318162859820100-2048x1024") => Vector3.up * 1.68f,
                    ("dd2_city", 42, "tex-2832917798141369927-1024x1024") => Vector3.forward * 3f,
                    _ => Vector3.zero
                };
                if (offset == Vector3.zero) continue;
                for (int i = 0; i < part.Positions.Length; i += 3)
                {
                    part.Positions[i + 1] += offset.y;
                    part.Positions[i + 2] += offset.z;
                }
            }
        }
        if (region == "dd2_coast")
        {
            // The beach, pier and hall have different waterlines. Keep the playable
            // strip fixed and carry only the far bank out to the water plane.
            float scale = (p[8] - 2) / 5;
            for (int i = 2; i < road.Positions.Length; i += 3)
                if (road.Positions[i] > 2) road.Positions[i] = 2 + (road.Positions[i] - 2) * scale;
            // Sandbars can be batched with the floor or exported separately.
            if (p[8] > 10)
            {
                var slate = landscape.Model.Materials[road.Material].BaseColor;
                foreach (var ridge in scene.Model.Primitives)
                {
                    var dune = scene.Model.Materials[ridge.Material];
                    if (dune.Name is not ("tex-6696292981701331135-2048x2048" or "tex-6967209202573672728-2048x2048" or
                        "tex-5341474243226840867-2048x2048" or "tex-3003379463215283837-2048x2048" or "Strata") ||
                        dune.BaseColor == null || ridge.Uv == null || slate == null) continue;
                    scene.Textures[dune.BaseColor] = landscape.Textures[slate];
                    dune.Name = "Strata";
                    dune.BaseColorFactor = new[] { .77f, .97f, 1f, 1f };
                    var pos = ridge.Positions;
                    for (int i = 0; i < ridge.VertexCount; i++)
                    {
                        ridge.Uv[2*i] = pos[3*i] / 6f;
                        ridge.Uv[2*i+1] = (pos[3*i+2] + pos[3*i+1]) / 8f;
                    }
                }
            }
        }
        if (baseMesh.Triangles.Length == 6) scene.Model.Primitives.RemoveAt(0);
        else baseMesh.Triangles = baseMesh.Triangles.Skip(6).ToArray();
        scene.Landscape = landscape;
        return scene;
    }
}
