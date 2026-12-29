using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;

namespace DarkestDungeon3.Core.Tests;

/// <summary>The Darkest Dungeon's four quests: places, air and sounds of their own, DD1's one zone for everything else.</summary>
public class DarkestPartsTests
{
    private static QuestOffer Quest(string plot) => new() { Dungeon = QuestBoard.DarkestDungeon, PlotId = plot, IsPlot = plot != null };

    [Theory]
    [InlineData("plot_darkest_dungeon_1", "darkestdungeon_1")]
    [InlineData("plot_darkest_dungeon_2", "darkestdungeon_2")]
    [InlineData("plot_darkest_dungeon_3", "darkestdungeon_3")]
    [InlineData("plot_darkest_dungeon_4", "darkestdungeon_4")]
    [InlineData(Confessions.Added, "darkestdungeon_2")]
    [InlineData("plot_darkest_dungeon_9", "darkestdungeon_1")]
    [InlineData(null, "darkestdungeon_1")]
    public void EachQuestLeadsThroughItsOwnPart(string plot, string places)
    {
        Assert.Equal(places, RegionalScenery.Of(Quest(plot)));
        Assert.Equal(QuestBoard.DarkestDungeon, ZoneBase.Of(places));
    }

    [Fact]
    public void EveryOtherQuestStaysInItsRegion()
    {
        Assert.Null(RegionalScenery.Of(null));
        Assert.Equal("dd2_farm", RegionalScenery.Of(new QuestOffer { Dungeon = "dd2_farm", PlotId = "region_dd2_farm_boss_1" }));
        Assert.Equal("crypts", RegionalScenery.Of(new QuestOffer { Dungeon = "crypts" }));
        Assert.Equal("cove", ZoneBase.Of("dd2_coast"));
        Assert.Equal("darkestdungeon", ZoneBase.Of("darkestdungeon"));
        Assert.Equal("darkestdungeon_5", ZoneBase.Of("darkestdungeon_5"));
    }

    [Fact]
    public void ThePartsHavePaintedPlacesOnly()
    {
        Assert.Equal(4, ZoneBase.DarkestParts.Count);
        Assert.All(ZoneBase.DarkestParts, part => Assert.True(RegionalScenery.For(part).PaintedOnly));
        Assert.All(CampaignRegions.Primary, region => Assert.False(RegionalScenery.For(region).PaintedOnly));
        Assert.Null(RegionalScenery.For("darkestdungeon"));        // DD1's own paintings, where the painted pack is missing
    }

    [Fact]
    public void EveryPartHasItsOwnAirAndSound()
    {
        var air = new List<DungeonAtmosphere.Particle>();
        foreach (string part in ZoneBase.DarkestParts)
        {
            DungeonAtmosphere.Fill(air, part, 5, 3f, 80f);
            Assert.True(air.Count > 20, part);
            Assert.All(air, particle => Assert.InRange(particle.Alpha, 0f, 1f));
        }
        Assert.Equal(4, ZoneBase.DarkestParts.Select(part => Soundscape.Dungeon(part)).Distinct().Count());
        Assert.Same(Soundscape.Dungeon("darkestdungeon"), Soundscape.Dungeon("darkestdungeon_1"));
        Assert.Contains("amb_dun_darkest_3_base", Soundscape.Dungeon("darkestdungeon_3").Beds.Select(bed => bed.Sample));
        Assert.Contains("amb_local_campfire", Soundscape.Dungeon("darkestdungeon_2", camping: true).Beds.Select(bed => bed.Sample));
        Assert.Equal("mud", Soundscape.Ground("darkestdungeon_3"));
        Assert.Equal("stone", Soundscape.Ground("darkestdungeon_1"));
    }
}
