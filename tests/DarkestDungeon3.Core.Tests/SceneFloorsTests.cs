using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class SceneFloorsTests
{
    private const string One = "{\"version\":1,\"floors\":{\"dd2_farm-hall-lane\":{\"of\":{\"Painted.Baked.1\":5},"
        + "\"without\":{\"Painted.Baked.1\":[[0,1],[2,2]]},\"before\":[0,2]}}}";

    private static GltfModel.Primitive Part(string name, int triangles, int first = 0) => new()
    {
        Mesh = name, Material = 0, Node = 0, Positions = new float[9], Uv = new float[6],
        Triangles = Enumerable.Range(first, triangles * 3).ToArray(),
    };

    private static GltfModel Model(params GltfModel.Primitive[] parts)
    {
        var model = new GltfModel();
        model.Nodes.Add(new GltfModel.Node { Name = "a" });
        model.Materials.Add(new GltfModel.MaterialInfo { Name = parts[0].Mesh });
        model.Primitives.AddRange(parts);
        return model;
    }

    [Fact]
    public void TheOldFloorGoesAndTheNewPartsComeInAtTheirPlace()
    {
        var place = Model(Part("Painted.Firmament", 2), Part("Painted.Baked.1", 5, 100), Part("Painted.Mist", 2));
        var floor = Model(Part("Painted.Floor", 3), Part("Painted.Floor.cut.0", 4));
        Assert.True(SceneFloors.Parse(One).TryGet(SceneFloors.Name(Path.Combine("art", "dd2_farm", "hall-lane.gltf")), out var how));

        Assert.True(SceneFloors.Lay(place, floor, how));

        Assert.Equal(new[] { "Painted.Floor", "Painted.Firmament", "Painted.Baked.1", "Painted.Floor.cut.0", "Painted.Mist" },
            place.Primitives.Select(p => p.Mesh));
        Assert.Equal(new[] { 103, 104, 105, 112, 113, 114 }, place.Primitives.Single(p => p.Mesh == "Painted.Baked.1").Triangles);
        var laid = place.Primitives.Single(p => p.Mesh == "Painted.Floor");
        Assert.Equal((1, 1), (laid.Material, laid.Node));
        Assert.Equal("Painted.Floor", place.Materials[laid.Material].Name);
    }

    [Fact]
    public void AnotherEditionOfThePlaceKeepsItsOldFloor()
    {
        var place = Model(Part("Painted.Firmament", 2), Part("Painted.Baked.1", 6));
        Assert.True(SceneFloors.Parse(One).TryGet("dd2_farm-hall-lane", out var how));

        Assert.False(SceneFloors.Lay(place, Model(Part("Painted.Floor", 3), Part("Painted.Floor.cut.0", 4)), how));

        Assert.Equal(2, place.Primitives.Count);
        Assert.Equal(18, place.Primitives[1].Triangles.Length);
    }

    [Theory]
    [InlineData("{\"version\":2,\"floors\":{}}")]
    [InlineData("{\"version\":1,\"floors\":{\"a\":{\"of\":{\"b\":5},\"without\":{\"b\":[[3,3]]},\"before\":[]}}}")]
    [InlineData("{\"version\":1,\"floors\":{\"a\":{\"of\":{\"b\":5},\"without\":{\"b\":[[2,2],[3,1]]},\"before\":[]}}}")]
    [InlineData("{\"version\":1,\"floors\":{\"../a\":{\"of\":{},\"without\":{},\"before\":[]}}}")]
    public void ABrokenListIsRefused(string json) => Assert.Throws<InvalidDataException>(() => SceneFloors.Parse(json));
}
