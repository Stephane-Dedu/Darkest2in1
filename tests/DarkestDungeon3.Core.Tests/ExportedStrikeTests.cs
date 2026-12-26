using System;
using System.Linq;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class ExportedStrikeTests
{
    private static readonly ExportedStrike Slash = VilhelmMoves.Of("slash");

    [Fact]
    public void WhileTheTargetIsChosenTheSwordIsDrawnBackAndNeverStrikes()
    {
        Assert.Equal(0f, Slash.Drawn(0f).Time);
        for (float t = 0; t < 20f; t += .05f)
            Assert.InRange(Slash.Drawn(t).Time, 0f, Slash.Loaded);
        Assert.True(Slash.Loaded < Slash.From, "the stance ends before the blow begins");
        Assert.InRange(Slash.Drawn(5f).Time, Slash.Loaded - .04f, Slash.Loaded);
    }

    [Theory]
    [InlineData("slash")]
    [InlineData("sweep")]
    [InlineData("advance")]
    [InlineData("blackflame")]
    public void TheBlowLandsWithDd2s(string skill)
    {
        var move = VilhelmMoves.Of(skill);
        // DD2 strikes on the action's first picture; an eighth of a second later the eye would see two events
        Assert.InRange(move.Lag, 0f, .12f);
        Assert.Equal(move.Blow, move.Struck(move.Lag, 3f).Time, 3);
    }

    [Theory]
    [InlineData("slash", 3.07f)]
    [InlineData("slash", 2f)]
    [InlineData("sweep", 4f)]
    [InlineData("advance", 3.02f)]
    [InlineData("blackflame", 3.15f)]
    public void ItRunsForwardWithoutAJumpAndIsHomeWhenDd2IsDone(string skill, float total)
    {
        var move = VilhelmMoves.Of(skill);
        float last = move.Struck(0f, total).Time;
        for (float t = 1 / 60f; t <= total; t += 1 / 60f)
        {
            float now = move.Struck(t, total).Time;
            Assert.InRange(now - last, 0f, .03f);
            last = now;
        }
        Assert.Equal(move.End, move.Struck(total, total).Time, 2);
    }

    [Fact]
    public void ALongerSkillOnlyLengthensTheLowGuard()
    {
        // the blow and the way home take the time they were made to take
        Assert.Equal(Slash.Struck(.2f, 3f).Time, Slash.Struck(.2f, 5f).Time, 4);
        Assert.Equal(Slash.Struck(3f - .5f, 3f).Time, Slash.Struck(5f - .5f, 5f).Time, 3);
    }

    [Fact]
    public void ASkillCutShortStillBeginsWithTheBlow()
    {
        Assert.Equal(Slash.Blow, Slash.Struck(Slash.Lag, .5f).Time, 3);
        Assert.InRange(Slash.Struck(.5f, .5f).Time, Slash.Rest, Slash.End);
    }

    [Fact]
    public void TheFlameLeapsUpWithTheSwordNotWhileChoosing()
    {
        var move = VilhelmMoves.Of("blackflame");
        for (float t = 0; t < 10f; t += .1f)
        {
            var held = move.Drawn(t);
            Assert.False(VilhelmMoves.Ignites(held.Clip, held.Time));
        }
        Assert.Contains(Enumerable.Range(0, 60), i => VilhelmMoves.Ignites(move.Clip, move.Struck(i / 60f, 3f).Time));
        Assert.False(VilhelmMoves.Ignites(Slash.Clip, 1f));
    }

    [Fact]
    public void EverySwordSkillHasItsMotion()
    {
        foreach (var skill in VilhelmKit.Skills.Where(s => s.Key != "heal")) Assert.NotNull(VilhelmMoves.Of(skill.Key));
        Assert.Null(VilhelmMoves.Of("heal"));   // he kneels for it: three clips of their own
        Assert.Null(VilhelmMoves.Of(null));
        Assert.Equal(VilhelmMoves.Clips.Count(), VilhelmMoves.Clips.Distinct().Count());
    }

    [Fact]
    public void MomentsOutOfOrderAreRefused() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExportedStrike("a", .3f, "a", .5f, .4f, .8f, 1f, 2f));
}
