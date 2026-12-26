using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class PageTurnTests
{
    private const float Frame = 1f / 60f;

    [Fact]
    public void ThePageChangesOnlyAfterBlackWasOnScreen()
    {
        var turn = new PageTurn();
        int changedAt = -1, blackFrames = 0;
        turn.To(() => changedAt = blackFrames);
        for (int i = 0; i < 60 && changedAt < 0; i++)
        {
            Assert.True(turn.Leaving);
            turn.Advance(Frame);
            if (turn.Dark >= 1f && changedAt < 0) blackFrames++;
        }
        Assert.InRange(changedAt, 1, 3);
        Assert.False(turn.Leaving);
        Assert.Equal(1f, turn.Dark);   // the new page starts in the dark
    }

    [Fact]
    public void TheNewPageBrightensAndStaysBright()
    {
        var turn = new PageTurn();
        turn.FromBlack();
        float before = turn.Dark;
        for (float t = 0; t < PageTurn.Brighten + Frame; t += Frame)
        {
            turn.Advance(Frame);
            Assert.True(turn.Dark <= before);
            before = turn.Dark;
        }
        Assert.Equal(0f, turn.Dark);
        turn.Advance(Frame);
        Assert.Equal(0f, turn.Dark);
    }

    /// <summary>A page whose first frame takes a second is still seen brightening instead of popping in.</summary>
    [Fact]
    public void ALongFrameCountsAsAShortOne()
    {
        var turn = new PageTurn();
        turn.FromBlack();
        turn.Advance(1f);
        Assert.InRange(turn.Dark, .9f, 1f);
    }

    [Fact]
    public void TheWholeTurnIsShort()
    {
        var turn = new PageTurn();
        bool changed = false;
        turn.To(() => changed = true);
        float t = 0;
        while ((!changed || turn.Dark > 0) && t < 5) { turn.Advance(Frame); t += Frame; }
        Assert.InRange(t, .4f, .75f);
    }

    [Fact]
    public void ASecondClickWhileLeavingDoesNothing()
    {
        var turn = new PageTurn();
        string went = "";
        turn.To(() => went += "first");
        turn.To(() => went += "second");
        turn.FromBlack();
        Assert.Equal(0f, turn.Dark);
        for (int i = 0; i < 60; i++) turn.Advance(Frame);
        Assert.Equal("first", went);
    }

    /// <summary>Embark can fail and leave the same page up: it brightens again.</summary>
    [Fact]
    public void AChangeMayAskForAnotherTurn()
    {
        var turn = new PageTurn();
        int turns = 0;
        turn.To(() => { turns++; turn.To(() => turns++); });
        for (int i = 0; i < 120; i++) turn.Advance(Frame);
        Assert.Equal(2, turns);
        Assert.Equal(0f, turn.Dark);
    }
}
