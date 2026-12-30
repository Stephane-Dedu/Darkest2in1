using System;
using System.Linq;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class HandsOnTests
{
    private static HandsOn After(HandsOn.Outcome result, float at = HandsOn.In)
    {
        var shot = new HandsOn();
        shot.Turns(result, at);
        return shot;
    }

    [Fact]
    public void It_stays_until_the_deed_is_done()
    {
        var shot = new HandsOn();
        Assert.Equal(1f, shot.Near(30f));
        Assert.Equal(0f, shot.Page(30f));
        Assert.True(shot.Ends > 1000f);
        Assert.Equal(2f, shot.Next(2f));   // a click cannot skip what has not happened
    }

    // DD1 takes 1.1 s, 2.1 s where it hurts and 1.9 s for a trap, and .3 s to go back. The owner: "far too long".
    [Theory]
    [InlineData(HandsOn.Outcome.Well, .45f)]
    [InlineData(HandsOn.Outcome.Idle, .45f)]
    [InlineData(HandsOn.Outcome.Badly, .9f)]
    [InlineData(HandsOn.Outcome.Sprung, .9f)]
    public void It_is_soon_over(HandsOn.Outcome result, float leaves)
    {
        var shot = After(result);
        Assert.Equal(leaves, shot.Leaves, 3);
        Assert.Equal(leaves + .15f, shot.Ends, 3);
        Assert.InRange(shot.Cheers, HandsOn.In, shot.Leaves - .3f);      // a glad hero is seen to be glad
        Assert.Equal((0f, 1f, 0f), (shot.Near(0f), shot.Page(0f), shot.Dark(0f)));
        Assert.Equal((1f, 0f), (shot.Near(leaves - .01f), shot.Page(leaves - .01f)));
        Assert.Equal((0f, 1f, 0f), (shot.Near(shot.Ends), shot.Page(shot.Ends), shot.Dark(shot.Ends)));
    }

    [Fact]
    public void Rubble_rattles_until_it_gives_way()
    {
        var shot = new HandsOn(labour: 1f);
        Assert.Equal(1.1f, shot.Opens, 3);
        Assert.Equal(0f, shot.Swell(HandsOn.In));
        Assert.True(Enumerable.Range(0, 40).Any(i => Math.Abs(shot.Swell(.7f + i * .01f)) > .01f));
        shot.Turns(HandsOn.Outcome.Idle, 1.1f);
        Assert.InRange(shot.Leaves, 1.3f, 1.4f);
        Assert.True(Enumerable.Range(0, 20).Any(i => Math.Abs(shot.Shudder(1.12f + i * .01f).X) > 2f));
        Assert.Equal((0f, 0f), shot.Shudder(1.05f));
        Assert.Equal((0f, 0f), shot.Shudder(shot.Leaves));
    }

    [Fact]
    public void Only_what_harms_somebody_shakes_the_picture()
    {
        float Most(HandsOn shot, float from, float to) => Enumerable.Range(0, 200)
            .Max(i => Math.Abs(shot.Shudder(from + (to - from) * i / 200f).X));
        Assert.Equal(0f, Most(After(HandsOn.Outcome.Well), 0f, 2f));
        var bad = After(HandsOn.Outcome.Badly);
        Assert.Equal(0f, Most(bad, 0f, bad.Tells));
        Assert.InRange(Most(bad, bad.Tells, bad.Tells + .3f), 2.5f, 4f);
        Assert.InRange(Most(bad, bad.Leaves - .05f, bad.Leaves), 0f, .5f);
        var trap = After(HandsOn.Outcome.Sprung);
        Assert.InRange(Most(trap, HandsOn.In, .4f), 5f, 7f);
    }

    [Fact]
    public void A_trap_that_goes_off_in_somebodys_hands_begins_there()
    {
        var shot = new HandsOn();
        float before = shot.Size(.5f);
        shot.Turns(HandsOn.Outcome.Sprung, .5f);
        Assert.Equal(.5f + .8f, shot.Leaves, 3);
        Assert.InRange(shot.Size(.5f), before - .1f, 2.01f);
        Assert.InRange(shot.Size(.7f), 2f, 2.1f);
    }

    [Fact]
    public void A_click_goes_on_to_what_came_of_it_and_then_back()
    {
        var bad = After(HandsOn.Outcome.Badly);
        Assert.Equal(bad.Tells, bad.Next(.4f));
        Assert.Equal(bad.Leaves, bad.Next(bad.Tells));
        Assert.Equal(bad.Leaves + .1f, bad.Next(bad.Leaves + .1f));
        Assert.Equal(After(HandsOn.Outcome.Well).Leaves, After(HandsOn.Outcome.Well).Next(.4f));
    }

    [Fact]
    public void Hero_and_thing_share_the_picture_and_the_others_wait_behind()
    {
        // a chest before the first hero of a hall: 1.4 wide, 1.2 high
        var shot = HandsOn.Beside(1040f, -.7f, .7f, 1.2f);
        Assert.InRange(shot.Hero, 860f, 960f);
        Assert.InRange(shot.Middle, shot.Hero, 1040f);
        Assert.Equal(1.7f, shot.Size);
        Assert.True(shot.At(0f) < shot.At(1f) && shot.At(1f) == shot.Hero);
        float[] places = { 840f, 648f, 448f };
        float last = shot.At(0f);
        for (int i = 0; i < places.Length; i++)
        {
            float x = shot.Behind(places[i], i);
            Assert.True(x <= places[i] && last - x >= 150f);
            last = x;
        }
        // what is wide or high needs more room
        Assert.InRange(HandsOn.Beside(1300f, -4f, 4f, 3f).Size, 1.2f, 1.6f);
        const float High = 5.5f;
        float tall = HandsOn.Beside(1300f, -1f, 1f, High).Size;
        Assert.InRange((High - CloseUp.Chest) * 100f * tall, 300f, CloseUp.ChestY + HandsOn.Lower);
        var caught = HandsOn.Caught(1040f);
        Assert.Equal((1040f, 2f), (caught.Middle, caught.Size));
    }
}
