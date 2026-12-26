using System.Linq;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class HeroFormationTests
{
    [Fact]
    public void CampKeepsRanksOnTwoSidesOfTheFireWithDistinctPointerColumns()
    {
        for (int rank = 0; rank < 4; rank++)
        {
            float x = HeroFormation.X(rank, camping: true);
            Assert.Equal(rank < 2, HeroFormation.FacesLeft(rank, camping: true));
            Assert.True(System.Math.Abs(x - HeroFormation.FireX) >= 290);
            for (int other = rank + 1; other < 4; other++)
                Assert.True(System.Math.Abs(x - HeroFormation.X(other, true)) >= 160);
        }
    }

    [Fact]
    public void LeavingCampRestoresFrontToBackCorridorOrderAndFacing()
    {
        for (int rank = 0; rank < 4; rank++)
        {
            Assert.False(HeroFormation.FacesLeft(rank, camping: false));
            if (rank > 0) Assert.True(HeroFormation.X(rank - 1, false) > HeroFormation.X(rank, false));
        }
    }

    [Fact]
    public void OnTheRoadThePartyStandsWhereDd2sFightShowsIt()
    {
        // Measured in the owner's fight pictures: ranks 1 to 4 at 840, 648, 448 and 248 of 1920.
        Assert.Equal(new[] { 840f, 648f, 448f, 248f }, new[] { 0, 1, 2, 3 }.Select(rank => HeroFormation.X(rank, false)));
    }
}
