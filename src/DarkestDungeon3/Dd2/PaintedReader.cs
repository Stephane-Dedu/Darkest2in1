using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>Reads the painted places (<see cref="PaintedPacks"/>). It runs beside the game; <see cref="PaintedBuilder"/> makes Unity's objects of what comes out.</summary>
internal static class PaintedReader
{
    private const int MaxPictures = 20;
    private const long MaxUnpacked = 419430400L;

    /// <summary>All places of a region: the painted ones with their light, their camp and the rooms beyond the altars, or the earlier ones.</summary>
    internal static ExpeditionViewPack Catalog(string folder, string region, bool painted)
    {
        if (painted)
        {
            try
            {
                var pack = ExpeditionViewPack.LoadPainted(PaintedPacks.Root, region);
                if (pack != null)
                {
                    ReadLight(pack, region);
                    ReadCamp(pack, region);
                    ReadPasts(pack);
                    return pack;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("[expedition3d] " + region + " painted pack: " + ex.Message
                    + "; using the earlier scenery");
            }
        }
        return ExpeditionViewPack.Load(folder, region);
    }

    private static void ReadLight(ExpeditionViewPack pack, string region)
    {
        try
        {
            Plugin.Log.LogInfo($"[expedition3d] {region}: {pack.ReadLight(PaintedPacks.Root, region)} scenes light the party");
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("[expedition3d] " + region + " light: " + ex.Message + "; the party keeps its own light");
        }
    }

    private static void ReadCamp(ExpeditionViewPack pack, string region)
    {
        try
        {
            pack.Camp = PaintedCamps.Load(PaintedPacks.Root, region);
            if (pack.Camp != null) Plugin.Log.LogInfo("[expedition3d] " + region + ": a painted camp");
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("[expedition3d] " + region + " camp: " + ex.Message + "; the party camps in its room");
        }
    }

    private static void ReadPasts(ExpeditionViewPack pack)
    {
        try
        {
            pack.Pasts = PaintedPasts.Load(PaintedPacks.Root);
            if (pack.Pasts.Count > 0) Plugin.Log.LogInfo($"[expedition3d] {pack.Pasts.Count} rooms beyond the altars");
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("[expedition3d] the past: " + ex.Message + "; the old bosses come out into the dark round their altars");
        }
    }

    /// <summary>The region's gate with its signpost; without one its painted way posts; or null.</summary>
    internal static GateData Gates(string region)
    {
        try
        {
            var gate = PaintedGates.Load(PaintedPacks.Root, region);
            if (gate != null)
            {
                return WithSolids(new GateData { Gate = Place(gate.Gate), Post = gate.Post != null ? Place(gate.Post)
                    : null, Board = gate.Board != null ? Place(gate.Board) : null, Passing = gate.Passing != null
                    ? Place(gate.Passing) : null });
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("[expedition3d] " + region + " gate: " + ex.Message + "; using the way posts");
        }
        try
        {
            string folder = Path.Combine(PaintedPacks.Root, region);
            string road = Path.Combine(folder, "travel.gltf");
            return new GateData { Trail = Place(Path.Combine(folder, "entry.gltf")), Road = PackFiles.Exists(road)
                ? Place(road) : null };
        }
        catch (Exception ex2)
        {
            Plugin.Log.LogWarning("[expedition3d] " + region + " painted exits: " + ex2.Message
                + "; using the earlier ones");
            return null;
        }
    }

    internal static SceneBytes Place(string file)
    {
        var model = GltfModel.Load(file);
        LayFloor(model, file);
        KitReader.CheckStatic(model);
        var pictures = new Dictionary<string, SharedPaints.Page>(StringComparer.Ordinal);
        try { return Place(model, pictures); }
        catch
        {
            foreach (var page in pictures.Values) page.Release();
            throw;
        }
    }

    private static SceneBytes Place(GltfModel model, Dictionary<string, SharedPaints.Page> pictures)
    {
        long unpacked = 0L, own = 0L;
        foreach (var material in model.Materials)
        {
            string file = material.BaseColor;
            if (file == null || pictures.ContainsKey(file)) continue;
            if (PackFiles.Length(file) is < 0 or > 32L << 20 || pictures.Count >= MaxPictures)
                throw new InvalidDataException("Painted picture missing or over budget: " + Path.GetFileName(file));
            var page = pictures[file] = SharedPaints.Hold(file);
            if (page.Read(file)) own += page.Bytes;
            if ((unpacked += page.Bytes) > MaxUnpacked)
                throw new InvalidDataException("Painted scene exceeds its texture budget");
        }
        var shapes = new List<(Vector3[], Vector2[])>(model.Primitives.Count);
        foreach (var part in model.Primitives)
        {
            if (part.VertexCount == 0 || part.Triangles.Length == 0 || part.Uv == null || part.Node < 0 || part.Material < 0
                || part.Material >= model.Materials.Count)
                throw new InvalidDataException("A painted part needs geometry, paint and a node");
            var points = new Vector3[part.VertexCount];
            var uv = new Vector2[part.VertexCount];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = new Vector3(part.Positions[i * 3], part.Positions[i * 3 + 1], part.Positions[i * 3 + 2]);
                uv[i] = new Vector2(part.Uv[i * 2], part.Uv[i * 2 + 1]);
            }
            shapes.Add((points, uv));
        }
        return new SceneBytes { Model = model, Pictures = pictures, OwnBytes = own, Shapes = shapes, Textures = new Dictionary<string,
            byte[]>() };
    }

    private static readonly Lazy<SceneFloors> Floors = new(() =>
    {
        try { return SceneFloors.Load(PaintedPacks.Root); }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("[expedition3d] floors: " + ex.Message + "; the places keep their old ones");
            return null;
        }
    });

    /// <summary>Gives the place its floor drawn anew, when the pack "floors" has one for it. Runs on the reader thread.</summary>
    private static void LayFloor(GltfModel place, string file)
    {
        string name = SceneFloors.Name(file);
        if (Floors.Value?.TryGet(name, out var floor) != true) return;
        try
        {
            if (!SceneFloors.Lay(place, GltfModel.Load(Path.Combine(PaintedPacks.Root, SceneFloors.Folder, name + ".gltf")), floor))
                Plugin.Log.LogWarning("[expedition3d] " + name + ": the new floor is for another edition of the place");
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("[expedition3d] " + name + " floor: " + ex.Message + "; the place keeps its old one");
        }
    }

    /// <summary>What a shot can hit of it: everything that is not a cut-out.</summary>
    internal static SceneSolids SolidsOf(SceneBytes content) => content?.Model == null ? null : new SceneSolids(content.Model.Primitives
        .Where(part => part.Material >= 0 && !content.Model.Materials[part.Material].Blend).Select(part => (part.Positions, part.Triangles)));

    // Off the main thread, with the reading: a gate has tens of thousands of triangles.
    private static GateData WithSolids(GateData data)
    {
        data.GateSolids = SolidsOf(data.Gate);
        data.PostSolids = SolidsOf(data.Post);
        data.BoardSolids = data.Board?.Model.Primitives.Select(part => new SceneSolids(new[] { (part.Positions, part.Triangles) })).ToList();
        return data;
    }
}
