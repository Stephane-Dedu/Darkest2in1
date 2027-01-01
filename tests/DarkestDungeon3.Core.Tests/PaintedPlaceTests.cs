using System.Linq;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class PaintedPlaceTests
{
    private static readonly IPaintedPlace Town = PaintedTown.Parse("{\"version\":1,\"services\":{"
        + string.Join(",", HamletLayout.Sites.Select(s => $"\"{s.Id}\":{{\"min\":[0,0,0],\"max\":[1,1,1]}}")) + "}}");

    private static readonly IPaintedPlace Valley = PaintedEstate.Parse("{\"version\":1,\"fov\":30,\"near\":5,\"far\":900,\"places\":{"
        + string.Join(",", PaintedEstate.Locations.Select(l => $"\"{l}\":{{\"hub\":[0,0,0],\"reach\":20}}")) + "}}");

    [Theory]
    [InlineData("Town.tavern.2", "tavern")]
    [InlineData("Town.tavern-sign.2", null)]        // a house answers for what bears its own name, and for nothing else
    [InlineData("Town.mill-sails.1", null)]
    [InlineData("Painted.4.cut", null)]
    [InlineData(null, null)]
    public void AHouseIsNamedOnItsPaint(string paint, string house) => Assert.Equal(house, Town.PlaceOf(paint));

    [Theory]
    [InlineData("Town.warrens.3", "warrens")]
    [InlineData("Town.warrens-sails.3", "warrens")] // the sails turn by themselves and belong to the region all the same
    [InlineData("Town.-sails.3", null)]
    [InlineData("Town.shore.1", null)]
    [InlineData("Painted.warrens.1", null)]
    [InlineData(null, null)]
    public void ARegionIsNamedOnItsPaint(string paint, string region) => Assert.Equal(region, Valley.PlaceOf(paint));
}
