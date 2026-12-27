using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign.Town;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// The Academy's house in the painted town. The town was painted before there was an Academy, so the thatched cottage above
/// the Sanitarium becomes its house: it is taken out of the scenery when the town is read, and is a building from then on.
/// </summary>
public static class AcademyHouse
{
    // Where the cottage stands; the yard round it is lower than Yard.
    private static readonly PaintedTown.Box Plot = new(new(-25.6f, 16.6f, 58f), new(-12.2f, 26.2f, 66.9f));
    private const float Yard = 17.25f;
    // A cottage has this many triangles. Fewer or more: the town was painted anew and something else stands here.
    private const int Least = 2000, Most = 5000;
    private const int FaceCount = 8;

    /// <summary>
    /// Gives the cottage's triangles parts of their own, named after the Academy, and the town a new service.
    /// False, with the town as it was, when the cottage isn't there.
    /// </summary>
    public static bool Build(PaintedTown town, GltfModel model)
    {
        if (town.Services.ContainsKey(Buildings.Academy)) return true;
        var found = new List<(GltfModel.Primitive Part, bool[] Taken, int Count)>();
        foreach (var part in model.Primitives)
        {
            if (!IsScenery(model.Materials[part.Material].Name)) continue;
            var taken = new bool[part.Triangles.Length / 3];
            int count = 0;
            for (int i = 0; i < taken.Length; i++)
                if (taken[i] = OnPlot(part, i)) count++;
            if (count > 0) found.Add((part, taken, count));
        }
        int all = found.Sum(f => f.Count);
        if (all < Least || all > Most) return false;
        var faces = new List<(float Size, HamletLayout.Point At)>();
        foreach (var (part, taken, count) in found)
        {
            var house = Split(part, taken, count);
            house.Material = model.Materials.Count;
            model.Materials.Add(Own(model.Materials[part.Material]));
            model.Primitives.Insert(model.Primitives.IndexOf(part) + 1, house);
            for (int i = 0; i < count; i++) faces.Add(Face(house, i));
        }
        model.Primitives.RemoveAll(p => p.Triangles.Length == 0);
        town.Add(Buildings.Academy, Plot, faces.Where(f => f.Size > 0).OrderByDescending(f => f.Size).Take(FaceCount).Select(f => f.At).ToArray());
        return true;
    }

    // "Painted.3": what is baked and stands still. Grass and leaves are cut out of their pictures ("Painted.3.cut") and stay.
    private static bool IsScenery(string material) =>
        material.StartsWith("Painted.", StringComparison.Ordinal) && material.Skip("Painted.".Length).All(char.IsDigit);

    private static bool OnPlot(GltfModel.Primitive part, int triangle)
    {
        float top = float.MinValue;
        for (int k = 0; k < 3; k++)
        {
            var p = Corner(part, triangle, k);
            if (p.X < Plot.Min.X || p.X > Plot.Max.X || p.Y < Plot.Min.Y || p.Y > Plot.Max.Y || p.Z < Plot.Min.Z || p.Z > Plot.Max.Z) return false;
            top = Math.Max(top, p.Y);
        }
        return top > Yard;
    }

    private static HamletLayout.Point Corner(GltfModel.Primitive part, int triangle, int corner)
    {
        int at = part.Triangles[triangle * 3 + corner] * 3;
        return new HamletLayout.Point(part.Positions[at], part.Positions[at + 1], part.Positions[at + 2]);
    }

    private static GltfModel.Primitive Split(GltfModel.Primitive part, bool[] taken, int count)
    {
        var kept = new int[part.Triangles.Length - count * 3];
        var own = new int[count * 3];
        var number = new Dictionary<int, int>();
        int stays = 0, goes = 0;
        for (int i = 0; i < part.Triangles.Length; i++)
        {
            int point = part.Triangles[i];
            if (!taken[i / 3]) { kept[stays++] = point; continue; }
            if (!number.TryGetValue(point, out int mine)) number.Add(point, mine = number.Count);
            own[goes++] = mine;
        }
        var house = new GltfModel.Primitive { Mesh = part.Mesh, Node = part.Node, Triangles = own,
            Positions = new float[number.Count * 3], Uv = part.Uv == null ? null : new float[number.Count * 2] };
        foreach (var pair in number)
        {
            Array.Copy(part.Positions, pair.Key * 3, house.Positions, pair.Value * 3, 3);
            if (part.Uv != null) Array.Copy(part.Uv, pair.Key * 2, house.Uv, pair.Value * 2, 2);
        }
        part.Triangles = kept;
        return house;
    }

    private static GltfModel.MaterialInfo Own(GltfModel.MaterialInfo paint) => new()
    {
        Name = PaintedTown.Prefix + Buildings.Academy + paint.Name.Substring("Painted".Length), BaseColor = paint.BaseColor,
        Emissive = paint.Emissive, Normal = paint.Normal, Mask = paint.Mask, DoubleSided = paint.DoubleSided, Cutoff = paint.Cutoff,
        BaseColorFactor = paint.BaseColorFactor, EmissiveFactor = paint.EmissiveFactor, Blend = paint.Blend,
    };

    // A triangle's middle, and how large it looks from the town's camera; nothing when it looks away.
    private static (float Size, HamletLayout.Point At) Face(GltfModel.Primitive part, int triangle)
    {
        HamletLayout.Point a = Corner(part, triangle, 0), b = Corner(part, triangle, 1), c = Corner(part, triangle, 2);
        var middle = new HamletLayout.Point((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3, (a.Z + b.Z + c.Z) / 3);
        float ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
        float nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
        var look = HamletLayout.CameraTarget;
        var from = HamletLayout.CameraOffset;
        return (nx * (look.X + from.X - middle.X) + ny * (look.Y + from.Y - middle.Y) + nz * (look.Z + from.Z - middle.Z), middle);
    }
}
