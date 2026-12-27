using System.Linq;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class AcademyHouseTests
{
    private static PaintedTown Town() => PaintedTown.Parse("{\"version\":1,\"services\":{"
        + string.Join(",", HamletLayout.Sites.Select(s => $"\"{s.Id}\":{{\"min\":[0,0,0],\"max\":[1,1,1]}}")) + "}}");

    // A part of `triangles` small ones that all look at the camera, one after the other along x, at the given height and depth.
    private static GltfModel.Primitive Part(int material, int triangles, float x, float y, float z) => new()
    {
        Mesh = "town", Material = material, Node = 0,
        Positions = Enumerable.Range(0, triangles).SelectMany(i => new[] { x + i * .002f, y, z, x + i * .002f, y + .5f, z, x + i * .002f + .5f, y, z }).ToArray(),
        Uv = Enumerable.Range(0, triangles * 3).SelectMany(i => new[] { i, i + .5f }).ToArray(),
        Triangles = Enumerable.Range(0, triangles * 3).ToArray(),
    };

    private static GltfModel Model(params (string Paint, GltfModel.Primitive Part)[] parts)
    {
        var model = new GltfModel();
        model.Nodes.Add(new GltfModel.Node { Name = "town" });
        foreach (var (paint, part) in parts)
        {
            part.Material = model.Materials.Count;
            model.Materials.Add(new GltfModel.MaterialInfo { Name = paint, BaseColor = paint + ".dd3t" });
            model.Primitives.Add(part);
        }
        return model;
    }

    private static GltfModel.Primitive Joined(GltfModel.Primitive a, GltfModel.Primitive b) => new()
    {
        Mesh = a.Mesh, Material = a.Material, Node = a.Node, Positions = a.Positions.Concat(b.Positions).ToArray(),
        Uv = a.Uv.Concat(b.Uv).ToArray(), Triangles = a.Triangles.Concat(b.Triangles.Select(t => t + a.VertexCount)).ToArray(),
    };

    [Fact]
    public void TheCottageIsTakenOutOfTheSceneryAndBecomesABuilding()
    {
        var town = Town();
        // The cottage and a wall elsewhere share a part; the yard's stones and the grass beside the door stay scenery.
        var model = Model(("Painted.2", Joined(Part(0, 10, 0, 20, 10), Part(0, 2500, -22, 20, 60))),
            ("Painted.3", Part(0, 40, -20, 16.7f, 60)), ("Painted.4.cut", Part(0, 30, -20, 18, 60)), ("Town.tavern.2", Part(0, 5, -20, 18, 60)));

        Assert.True(AcademyHouse.Build(town, model));

        Assert.Equal(new[] { "Painted.2", "Town.academy.2", "Painted.3", "Painted.4.cut", "Town.tavern.2" },
            model.Primitives.Select(p => model.Materials[p.Material].Name));
        Assert.Equal(new[] { 10, 2500, 40, 30, 5 }, model.Primitives.Select(p => p.Triangles.Length / 3));
        var house = model.Primitives[1];
        Assert.Equal(7500, house.VertexCount);
        Assert.Equal((-22f, 20f, 60f), (house.Positions[0], house.Positions[1], house.Positions[2]));
        Assert.Equal((0f, .5f), (house.Uv[0], house.Uv[1]));
        Assert.Equal("Painted.2.dd3t", model.Materials[house.Material].BaseColor);
        Assert.Equal(HamletLayout.Sites.Count + 1, town.Services.Count);
        Assert.Equal(Buildings.Academy, PaintedTown.Owner(model.Materials[house.Material].Name));
        Assert.NotEmpty(town.Faces[Buildings.Academy]);
        Assert.All(town.Faces[Buildings.Academy], f => Assert.InRange(f.Y, 20, 20.5f));
    }

    [Fact]
    public void WithoutTheCottageTheTownStaysAsItWas()
    {
        var town = Town();
        var model = Model(("Painted.2", Part(0, 300, -22, 20, 60)));

        Assert.False(AcademyHouse.Build(town, model));

        Assert.Equal(300, Assert.Single(model.Primitives).Triangles.Length / 3);
        Assert.False(town.Services.ContainsKey(Buildings.Academy));
    }
}
