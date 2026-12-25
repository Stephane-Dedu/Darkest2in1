using System;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

internal sealed partial class ExpeditionViewStage
{
    private static SceneBytes RegionArt(string region, string name, string collection = "expedition")
    {
        if (region is not ("dd2_city" or "dd2_farm" or "dd2_forest" or "dd2_coast")) return null;
        var path = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location) ?? ".",
            "data", collection, region, name);
        if (!File.Exists(path)) return null;
        try { return ReadModel(path, collection is CrossingFolder or ApproachFolder); }
        catch (Exception e) { Plugin.Log.LogWarning($"[expedition3d] {name}: {e.Message}"); return null; }
    }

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

    private static SceneBytes ReadStage(string file)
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

    // The alpha ramps live in the mesh, so foreground props cut through each band
    // of haze and neither the heroes nor the HUD take on a fullscreen colour wash.
    private static void PaintVeil(Mesh mesh, Vector2[] uv)
    {
        if (uv == null) return;
        var colors = new Color32[uv.Length];
        for (int i = 0; i < uv.Length; i++)
            colors[i] = new Color(1, 1, 1, Mathf.Clamp01(uv[i].x));
        mesh.colors32 = colors;
    }

    private void PaintRelief(Mesh mesh, Vector3[] points, Transform node, bool floor)
    {
        mesh.RecalculateNormals();
        var normals = mesh.normals;
        var shades = new Color32[normals.Length];
        var key = new Vector3(-.57f, .74f, -.36f).normalized;
        var sky = _region switch
        {
            "dd2_city" => new Color(1f, .52f, .35f),
            "dd2_farm" => new Color(1f, .81f, .46f),
            "dd2_forest" => new Color(.56f, .91f, .98f),
            _ => new Color(.59f, 1f, .88f)
        };
        var lightSpace = Matrix4x4.Rotate(node.rotation);
        for (int i = 0; i < shades.Length; i++)
        {
            var n = lightSpace.MultiplyVector(normals[i]);
            var p = points[i];
            float lit = Vector3.Dot(n, key);
            float tone = lit > .56f ? 1f : lit > .06f ? .87f : .69f;
            float rim = Mathf.Clamp01(n.y * .6f + n.x * .58f + .2f);
            if (floor)
            {
                float patch = .5f + .5f * Mathf.Sin(p.x * 1.57f + Mathf.Sin(.7f * p.z) + 1.7f * Mathf.Sin(.54f * p.x));
                float path = Mathf.Clamp01(1 - Mathf.Abs(p.z - .6f) * .19f);
                tone *= .54f + .26f * path + .20f * patch;
                rim *= 1 - path;
            }
            Color shade = Color.Lerp(Color.white, sky, rim * .57f) * tone;
            shade.a = 1;
            shades[i] = shade;
        }
        mesh.colors32 = shades;
    }
}
