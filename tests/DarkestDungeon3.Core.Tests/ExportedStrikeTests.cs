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
            Assert.False(VilhelmMoves.Ignites("blackflame", held.Time));
        }
        Assert.Contains(Enumerable.Range(0, 60), i => VilhelmMoves.Ignites("blackflame", move.Struck(i / 60f, 3f).Time));
        Assert.False(VilhelmMoves.Ignites("slash", 1f));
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
    public void TheDarkHandHoldsItsFlameStrikesTakesAndGoesHome()
    {
        var waits = DarkHandPose.Of("hand", false, 2f, 0);
        Assert.Equal((1f, 0f, 0f), (waits.Weight, waits.There, waits.Step));
        Assert.True(waits.Holds.Palm.Up > .5f && waits.Fire > .7f);          // the flame lies in his open palm
        Assert.Equal(waits.There, DarkHandPose.Of("hand", true, 0, 3f).There);
        var blow = DarkHandPose.Of("hand", true, .1f, 3f);
        Assert.Equal((1f, 0f, 1f), (blow.There, blow.Taken, blow.Fire));
        Assert.True(blow.Strikes.Wrist.Ahead > .9f && blow.Step > 1);
        Assert.Equal(1, DarkHandPose.Of("hand", true, 1.6f, 3f).Taken);      // the fist, before the arm goes home
        Assert.Equal(0, DarkHandPose.Of("ward", true, 1.6f, 3f).Taken);      // a shield takes nothing
        var home = DarkHandPose.Of("hand", true, 3f, 3f);
        Assert.Equal((0f, 0f, 0f, 0f), (home.Weight, home.Twist, home.Step, home.Fire));
        Assert.Equal(0, DarkHandPose.Of("slash", true, .1f, 3f).Weight);
        float before = 0;
        for (float t = 0; t < 3; t += 1 / 60f) { float step = DarkHandPose.Of("hand", true, t, 3f).Step; Assert.True(Math.Abs(step - before) < .5f); before = step; }
    }

    [Theory]
    [InlineData("hand")]
    [InlineData("ward")]
    public void ThePalmIsTurnedOnTheFoeAndNotTheBackOfTheHand(string skill)
    {
        var blow = DarkHandPose.Of(skill, true, .1f, 3f).Strikes;
        Assert.True(Dot(blow.Palm, (1, 0, 0)) > .8f);
        Assert.True(blow.Fingers.Up > .8f);
        Assert.True(Thumb(blow).Out < -.9f);   // a left hand whose palm looks at the foe has its thumb on his right, to the viewer
        Assert.InRange(blow.Curl, .1f, .6f);
    }

    [Fact]
    public void EveryReachIsOneAnArmCanMake()
    {
        foreach (string skill in new[] { "hand", "ward" })
            for (float t = 0; t < 3; t += .05f)
            {
                var at = DarkHandPose.Of(skill, true, t, 3f);
                foreach (var reach in new[] { at.Holds, at.Strikes, at.Takes })
                {
                    Assert.InRange(reach.Wrist.Length, .3f, 1f);
                    Assert.True(Math.Abs(Dot(reach.Fingers, reach.Palm)) < .1f);      // the palm stands square on the fingers
                    Assert.True(Thumb(reach).Length > .9f);
                    Assert.True(reach.Elbow.Up < 0);                                   // no elbow over the shoulder
                    Assert.InRange(reach.Curl, 0f, 1f);
                }
            }
    }

    [Fact]
    public void AClawBendsInTheMiddleAFistEverywhere()
    {
        var (knuckle, middle, tip) = HandReach.Bent(.35f);
        Assert.True(knuckle < 12 && middle > 30 && tip > 20);
        Assert.Equal((70f, 95f, 60f), HandReach.Bent(3f));
        Assert.Equal((0f, 0f, 0f), HandReach.Bent(-1f));
    }

    private static float Dot(HandReach.Way a, HandReach.Way b) => (a.Ahead * b.Ahead + a.Up * b.Up + a.Out * b.Out) / a.Length / b.Length;

    /// <summary>The thumb's side of a left hand: the fingers' way crossed with the palm's, as the game's axes lie.</summary>
    private static HandReach.Way Thumb(HandReach hand)
    {
        var (f, p) = (hand.Fingers, hand.Palm);
        float size = f.Length * p.Length;
        return new((f.Up * p.Out - f.Out * p.Up) / size, (f.Out * p.Ahead - f.Ahead * p.Out) / size, (f.Ahead * p.Up - f.Up * p.Ahead) / size);
    }

    [Fact]
    public void AMotionMayOpenInTheMiddleOfItsClip()
    {
        var hand = VilhelmMoves.Of("hand");
        Assert.Equal(hand.Opens, hand.Drawn(0).Time);
        Assert.Equal(hand.Opens + .1f, hand.Drawn(.1f).Time, 3);
        Assert.InRange(hand.Drawn(5).Time, hand.Loaded - .04f, hand.Loaded);
        Assert.Equal(hand.Blow, hand.Struck(0, 3).Time);
    }

    [Fact]
    public void MomentsOutOfOrderAreRefused() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExportedStrike("a", .3f, "a", .5f, .4f, .8f, 1f, 2f));
}
