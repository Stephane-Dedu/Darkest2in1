using System;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class EstateCameraTests
{
    private static float Apart(HamletLayout.Point a, HamletLayout.Point b) =>
        (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));

    private static void Step(EstateCamera eye, float seconds)
    {
        for (float t = 0; t < seconds - .001f; t += .02f) eye.Step(.02f);
    }

    [Fact]
    public void TheEyeLandsAtTheRegionItFliesTo()
    {
        var eye = new EstateCamera();
        eye.Fly(null);
        Assert.Equal(0, Apart(EstateViews.Valley.Eye, eye.View.Eye));

        eye.Fly("cove");
        Step(eye, .4f);
        Assert.InRange(eye.Near("cove"), .01f, .5f);
        Assert.InRange(Apart(EstateViews.Valley.Eye, eye.View.Eye), 1, 100);

        Step(eye, 3);
        Assert.Equal(0, Apart(EstateViews.Of("cove").Eye, eye.View.Eye), 3);
        Assert.Equal(0, Apart(EstateViews.Of("cove").Look, eye.View.Look), 3);
        Assert.Equal(1, eye.Near("cove"), 4);
        Assert.Equal(0, eye.Near("weald"));
    }

    [Fact]
    public void TurningOffOnTheWayGivesNoJolt()
    {
        var eye = new EstateCamera();
        eye.Fly(null);
        eye.Fly("crypts");
        Step(eye, .8f);
        var before = eye.View.Eye;
        eye.Step(.02f);
        var at = eye.View.Eye;
        float pace = Apart(before, at);

        eye.Fly("warrens");
        eye.Step(.02f);

        Assert.InRange(Apart(at, eye.View.Eye), pace * .8f, pace * 1.2f);
        Step(eye, 3);
        Assert.Equal(1, eye.Near("warrens"), 4);
        Assert.Equal(0, eye.Near("crypts"), 4);
    }

    [Fact]
    public void BetweenRegionsItRisesOverTheRoofs()
    {
        var eye = new EstateCamera();
        eye.Fly("warrens");
        eye.Fly("cove");
        float highest = 0;
        for (int i = 0; i < 100; i++) { eye.Step(.02f); highest = Math.Max(highest, eye.View.Eye.Y); }
        Assert.InRange(highest, Math.Max(EstateViews.Of("warrens").Eye.Y, EstateViews.Of("cove").Eye.Y) + 5, EstateViews.Valley.Eye.Y);
    }

    [Fact]
    public void OpeningTheMapComesDownFromFartherAway()
    {
        var eye = new EstateCamera();
        eye.Enter();
        Assert.True(eye.View.Eye.Z < EstateViews.Valley.Eye.Z);
        Assert.Null(eye.Location);
        eye.Settle();
        Assert.Equal(0, Apart(EstateViews.Valley.Eye, eye.View.Eye));
    }

    [Fact]
    public void EveryRegionHasItsCloseViewAndItsNeighbours()
    {
        Assert.Equal(CampaignRegions.Places.OrderBy(l => l), EstateViews.Round.OrderBy(l => l));
        Assert.Equal(QuestBoard.Town, Assert.Single(EstateViews.Round.Except(PaintedEstate.Locations)));       // the Hamlet lies behind the eye: nothing of it is painted
        foreach (string location in EstateViews.Round)
        {
            Assert.True(EstateViews.Of(location).Look.Z > EstateViews.Of(location).Eye.Z + 10);
            Assert.Equal(location, EstateViews.Beside(EstateViews.Beside(location, 1, _ => true), -1, _ => true));
            // The names stand clear of each other in the view of the whole valley.
            var (x, y, _) = PaintedEstate.Project(EstateViews.Valley, 30, EstateViews.Sign(location));
            foreach (string other in EstateViews.Round.Where(o => o != location))
            {
                var (ox, oy, _) = PaintedEstate.Project(EstateViews.Valley, 30, EstateViews.Sign(other));
                Assert.True(Math.Abs(x - ox) > 290 || Math.Abs(y - oy) > 140, location + " and " + other);
            }
        }
        Assert.Equal("cove", EstateViews.Beside("warrens", 1, l => l is "cove" or "weald"));
        Assert.Null(EstateViews.Beside("warrens", 1, l => l == "warrens"));
    }
}
