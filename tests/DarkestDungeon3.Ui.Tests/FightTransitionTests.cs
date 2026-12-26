using DarkestDungeon3.Dd2;
using Xunit;

namespace DarkestDungeon3.Ui.Tests;

public class FightTransitionTests
{
    [Theory]
    [InlineData(15)]
    [InlineData(20)]
    [InlineData(30)]
    [InlineData(60)]
    public void AnOrdinaryLowFrameRateDoesNotDoubleTheReadyTransition(int fps)
    {
        float clock = 0f;
        for (int frame = 0; frame < fps; frame++) clock += FightTransition.FrameAdvance(1f / fps);
        Assert.InRange(clock, 0.999f, 1.001f);
        Assert.Equal(0f, FightTransition.CoverAtStart(clock));
    }

    [Theory]
    [InlineData(0.25f, 0.1f)]
    [InlineData(1f, 0.1f)]
    [InlineData(float.PositiveInfinity, 0.1f)]
    [InlineData(-1f, 0f)]
    [InlineData(float.NaN, 0f)]
    public void ALoadingHitchCannotSkipTheWholeMove(float delta, float expected)
    {
        Assert.Equal(expected, FightTransition.FrameAdvance(delta));
    }

    [Fact]
    public void TheSceneStaysWholeUntilHeroesHaveSettled()
    {
        // While DD2 loads and while the heroes glide, nothing of the fight shows through.
        Assert.Equal(1f, FightTransition.CoverAtStart(-0.6f));
        Assert.Equal(1f, FightTransition.CoverAtStart(0f));
        Assert.Equal(1f, FightTransition.CoverAtStart(FightTransition.Move - 0.01f));
        Assert.Equal(1f, FightTransition.MoveAtStart(FightTransition.Move), 4);
        Assert.Equal(0f, FightTransition.CoverAtStart(FightTransition.Move + FightTransition.Fade), 4);
    }

    [Fact]
    public void NothingMovesBeforeDd2IsReady()
    {
        Assert.Equal(0f, FightTransition.MoveAtStart(-0.4f));
        Assert.Equal(0f, FightTransition.MoveAtStart(0f));
        Assert.True(FightTransition.MoveAtStart(FightTransition.Move / 2) is > 0.4f and < 0.6f);
    }

    [Fact]
    public void HeroesTurnWhileDd2Loads()
    {
        Assert.Equal(0f, FightTransition.TurnAtStart(0f));
        Assert.Equal(1f, FightTransition.TurnAtStart(FightTransition.Turn), 4);
        Assert.Equal(1f, FightTransition.TurnAtStart(5f));
    }

    [Fact]
    public void TheReturnCoversTheFightBeforeAnythingMovesBack()
    {
        Assert.Equal(0f, FightTransition.CoverAtReturn(0f));
        Assert.Equal(1f, FightTransition.MoveAtReturn(FightTransition.ReturnFade / 2));   // still in the fight's layout
        Assert.Equal(1f, FightTransition.CoverAtReturn(FightTransition.ReturnFade), 4);
        Assert.Equal(0f, FightTransition.MoveAtReturn(FightTransition.ReturnFade + FightTransition.ReturnMove), 4);
        Assert.False(FightTransition.ReturnDone(FightTransition.ReturnFade + FightTransition.ReturnMove - 0.01f));
        Assert.True(FightTransition.ReturnDone(FightTransition.ReturnFade + FightTransition.ReturnMove));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.1f)]
    [InlineData(0.2f)]
    [InlineData(0.31f)]
    [InlineData(0.44f)]
    public void EveryStepOnlyGoesOneWay(float t)
    {
        const float dt = 0.01f;
        Assert.True(FightTransition.MoveAtStart(t + dt) >= FightTransition.MoveAtStart(t));
        Assert.True(FightTransition.CoverAtStart(t + dt) <= FightTransition.CoverAtStart(t));
        Assert.True(FightTransition.CoverAtReturn(t + dt) >= FightTransition.CoverAtReturn(t));
        Assert.True(FightTransition.MoveAtReturn(t + dt) <= FightTransition.MoveAtReturn(t));
    }
}
