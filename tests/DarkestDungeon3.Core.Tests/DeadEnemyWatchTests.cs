using DarkestDungeon3.Core.Expedition;
using Xunit;
using Step = DarkestDungeon3.Core.Expedition.DeadEnemyWatch.Step;

namespace DarkestDungeon3.Core.Tests;

public class DeadEnemyWatchTests
{
    private readonly DeadEnemyWatch _watch = new();

    private Step See(float clock, bool living = false, bool leaving = false, bool silent = false) =>
        _watch.See(7, living, leaving, awaitingOrder: true, silent, clock);

    [Fact]
    public void WhoeverFallsAsUsualIsLeftAlone()
    {
        Assert.Equal(Step.None, See(0f, living: true));
        Assert.Equal(Step.None, See(1f));
        Assert.Equal(Step.None, See(DeadEnemyWatch.Patience));
        Assert.Equal(Step.TakeOff, See(1f + DeadEnemyWatch.Patience));
        Assert.Equal(Step.None, See(1.2f + DeadEnemyWatch.Patience));      // once
    }

    [Fact]
    public void ADeathNobodyShowsIsNotWaitedForAsLong()
    {
        Assert.Equal(Step.None, See(0f, silent: true));
        Assert.Equal(Step.None, See(DeadEnemyWatch.Silence - .1f, silent: true));
        Assert.Equal(Step.TakeOff, See(DeadEnemyWatch.Silence, silent: true));
    }

    [Fact]
    public void AfterATestHasStruckThemAllDownNobodyWaits()
    {
        _watch.AtOnce = true;
        Assert.Equal(Step.None, See(0f, living: true));
        Assert.Equal(Step.TakeOff, See(.1f));

        _watch.Reset();                                                     // the next fight is an ordinary one
        Assert.Equal(Step.None, See(.2f));
    }
}
