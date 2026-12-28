using System.Linq;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class BlowRulesTests
{
    [Theory]
    [InlineData("hwm_wicked_slice", BlowKind.Cut)]
    [InlineData("hwm_wicked_slice_u", BlowKind.Cut)]
    [InlineData("hwm_pistol_shot_p2", BlowKind.Shot)]
    [InlineData("hwm_pistol_shot_p2_u", BlowKind.Shot)]
    [InlineData("hwm_take_aim", BlowKind.None)]
    [InlineData("hwm_move", BlowKind.None)]
    [InlineData("pd_noxious_blast_u", BlowKind.None)]
    [InlineData("", BlowKind.None)]
    [InlineData(null, BlowKind.None)]
    public void EverySkillOfTheHeroStrikesInItsOwnWay(string skill, BlowKind kind) => Assert.Equal(kind, BlowRules.KindOf(skill));

    [Fact]
    public void ABallFliesForAFewFrames()
    {
        Assert.InRange(BlowRules.Flies(.5f), .049f, .051f);
        Assert.InRange(BlowRules.Flies(3f), .08f, .095f);
        Assert.InRange(BlowRules.Flies(30f), .119f, .121f);
    }

    [Fact]
    public void ABodyIsThrownAndComesHome()
    {
        Assert.Equal(0f, BlowRules.Thrown(-1f));
        Assert.Equal(0f, BlowRules.Thrown(0f));
        Assert.Equal(0f, BlowRules.Thrown(5f));
        var path = Enumerable.Range(0, 60).Select(i => BlowRules.Thrown(i / 120f)).ToList();
        Assert.InRange(path.Max(), .95f, 1f);
        Assert.InRange(path.Min(), -.35f, 0f);
        Assert.True(path.IndexOf(path.Max()) <= 6);            // at once
        for (int i = 1; i < path.Count; i++) Assert.True(System.Math.Abs(path[i] - path[i - 1]) < .35f);
    }

    [Fact]
    public void AHeavierBlowThrowsFartherAndAShieldTakesMostOfIt()
    {
        var light = BlowRules.Throw(BlowKind.Cut, .05f, crit: false, blocked: false);
        var heavy = BlowRules.Throw(BlowKind.Cut, .5f, crit: false, blocked: false);
        var crit = BlowRules.Throw(BlowKind.Cut, .5f, crit: true, blocked: false);
        var blocked = BlowRules.Throw(BlowKind.Cut, .5f, crit: false, blocked: true);
        Assert.True(light.Units < heavy.Units && heavy.Units < crit.Units && blocked.Units < light.Units * 1.4f);
        Assert.InRange(crit.Units, .2f, .45f);
        Assert.Equal((0f, 0f), BlowRules.Throw(BlowKind.None, 1f, true, false));
        Assert.True(BlowRules.Stands(BlowKind.Cut, crit: true, kill: false) > BlowRules.Stands(BlowKind.Cut, crit: false, kill: false));
        Assert.True(BlowRules.Stands(BlowKind.Cut, crit: true, kill: true) < .15f);     // a breath, not a pause
    }

    [Fact]
    public void ABladeRestsInTheBodyAndGoesThrough()
    {
        const float arrives = .06f, stands = .07f;
        float At(float clock) => BlowRules.Strikes(BlowKind.Cut, clock, arrives, stands, lands: true);
        Assert.Equal(0f, At(0f));
        Assert.True(At(.03f) < At(.06f) / 2f);                              // it speeds up
        Assert.Equal(At(.0601f), At(.129f));                                // and stands still in the body
        Assert.InRange(At(.129f), .7f, .9f);
        Assert.Equal(1f, At(.3f));
        Assert.Equal(.4f, BlowRules.Strikes(BlowKind.Cut, .1f, arrives, stands, lands: true, meets: .4f));
        Assert.Equal(1f, BlowRules.Strikes(BlowKind.Cut, .3f, arrives, stands, lands: true, meets: .4f));
        Assert.Equal(0f, BlowRules.Steps(0f, arrives, stands));
        Assert.Equal(1f, BlowRules.Steps(.1f, arrives, stands));                // the step holds as long as the blade does
        Assert.Equal(0f, BlowRules.Steps(.6f, arrives, stands));
        Assert.Equal(1f, BlowRules.Strikes(BlowKind.Cut, .0601f, arrives, stands, lands: false));   // nobody there: nothing stops it
        Assert.Equal(1f, BlowRules.Strikes(BlowKind.Shot, BlowRules.Levels, 1f, stands, lands: true));   // a pistol is on its target when it fires
    }

    [Fact]
    public void WhoeverIsStruckStandsUntouchedUntilThen()
    {
        Assert.Equal(0f, BlowRules.Gives(-.01f, .07f));
        Assert.Equal(BlowRules.Gives(.001f, .07f), BlowRules.Gives(.069f, .07f));
        Assert.InRange(BlowRules.Gives(.03f, .07f), .05f, .3f);
        Assert.Equal(1f, BlowRules.Gives(.2f, .07f));
        Assert.Equal(0f, BlowRules.Shudders(-.1f, .07f));
        Assert.Equal(0f, BlowRules.Shudders(.08f, .07f));
        Assert.Contains(Enumerable.Range(1, 6), i => System.Math.Abs(BlowRules.Shudders(i * .01f, .07f)) > .4f);
    }

    [Fact]
    public void WhoeverIsMissedStepsAsideAndComesBack()
    {
        Assert.Equal(0f, BlowRules.Sidesteps(-.01f));
        Assert.True(BlowRules.Sidesteps(.04f) > .7f);                           // gone before the ball is there
        Assert.Equal(1f, BlowRules.Sidesteps(.2f));
        Assert.InRange(BlowRules.Sidesteps(.45f), .1f, .9f);
        Assert.Equal(0f, BlowRules.Sidesteps(BlowRules.SidestepEnds));
        Assert.True(BlowRules.Sidestep(1.9f) > BlowRules.Sidestep(4f) && BlowRules.Sidestep(9f) > .15f);
    }

    [Fact]
    public void WhatStaysTellsWhatStruck()
    {
        Assert.Equal(new[] { MarkKind.Cut }, BlowRules.Marks(BlowKind.Cut, burns: false, blights: false));
        Assert.Equal(new[] { MarkKind.Burn, MarkKind.Hole }, BlowRules.Marks(BlowKind.Shot, burns: true, blights: false));
        Assert.Equal(new[] { MarkKind.Blight, MarkKind.Stab }, BlowRules.Marks(BlowKind.Stab, burns: false, blights: true));
        Assert.Empty(BlowRules.Marks(BlowKind.None, burns: true, blights: true));
        Assert.True(BlowRules.Size(MarkKind.Cut, .5f, crit: true).Long > BlowRules.Size(MarkKind.Cut, .05f, crit: false).Long);
        Assert.Equal(5, BlowRules.Load("hwm_grapeshot_blast_u").Balls);
        Assert.Equal(1, BlowRules.Load("hwm_pistol_shot").Balls);
    }
}
