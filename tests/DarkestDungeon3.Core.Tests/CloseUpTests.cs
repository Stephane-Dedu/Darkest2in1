using System.Linq;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class CloseUpTests
{
    private static readonly CloseUp Affliction = new(virtue: false, letters: 42), Virtue = new(virtue: true, letters: 0);

    [Fact]
    public void It_begins_and_ends_as_the_road_was()
    {
        foreach (float t in new[] { 0f, Affliction.Ends, Affliction.Ends + 1f })
        {
            Assert.Equal(0f, Affliction.Near(t), 3);
            Assert.Equal(0f, Affliction.Dark(t), 3);
            Assert.Equal(0f, Affliction.Graded(t), 3);
            Assert.Equal(1f, Affliction.Coloured(t), 3);
            Assert.Equal(1f, Affliction.Page(t), 3);
            Assert.Equal(1f, Affliction.Torch(t), 3);
            Assert.Equal((0f, 0f), Affliction.Shudder(t));
            Assert.Equal(0f, Affliction.Verdict(t).Shown, 3);
            Assert.Equal(0f, Affliction.WordsShown(t), 3);
        }
    }

    [Fact]
    public void Dd1s_two_seconds_of_words_then_the_camera_is_there_at_once()
    {
        Assert.InRange(Affliction.Near(1.99f), 0.03f, 0.1f);
        Assert.Equal(1f, Affliction.Near(2.13f), 2);
        Assert.Equal(1f, Affliction.WordsShown(1f));
        Assert.Equal(0f, Affliction.WordsShown(2f));
        Assert.Equal(0f, Affliction.Verdict(1.99f).Shown);
        Assert.Equal(1f, Affliction.Verdict(2.2f).Shown);
        Assert.Equal(1f, Affliction.Page(1.9f));   // party and pack stay as long as the words
        Assert.Equal(0f, Affliction.Page(2.13f));
        Assert.Equal(0f, Affliction.Torch(1f));
        Assert.InRange(Affliction.Size(2.5f), 2f, 2.1f);
    }

    [Fact]
    public void No_measure_jumps_from_one_picture_to_the_next()
    {
        const float Step = 1f / 120f;
        for (float t = 0f; t < Affliction.Ends; t += Step)
        {
            Assert.InRange(System.Math.Abs(Affliction.Near(t + Step) - Affliction.Near(t)), 0f, 0.21f);
            Assert.InRange(System.Math.Abs(Affliction.Dark(t + Step) - Affliction.Dark(t)), 0f, 0.05f);
            Assert.InRange(System.Math.Abs(Affliction.Size(t + Step) - Affliction.Size(t)), 0f, 0.01f);
        }
    }

    [Fact]
    public void An_affliction_shakes_the_picture_three_times_as_hard()
    {
        float Hardest(CloseUp close) => Enumerable.Range(0, 200).Max(k => System.Math.Abs(close.Shudder(2f + k * .01f).X));
        Assert.InRange(Hardest(Affliction), 2.4f, 3f);
        Assert.InRange(Hardest(Virtue), 0.8f, 1f);
        Assert.Equal((0f, 0f), Affliction.Shudder(4.26f));
    }

    [Fact]
    public void The_hero_is_heard_out()
    {
        Assert.Equal((0, 0f), Affliction.Line(2.6f));
        Assert.Equal(1, Affliction.Line(CloseUp.LineAt).Letters);
        Assert.Equal(42, Affliction.Line(CloseUp.LineAt + 42 * .03f).Letters);
        Assert.InRange(Affliction.Leaves, CloseUp.LineAt + 3.5f, CloseUp.LineAt + 4.5f);
        Assert.Equal((0, 0f), Affliction.Line(Affliction.Leaves));
        Assert.Equal((0, 0f), Virtue.Line(3f));
        Assert.Equal(4.25f, Virtue.Leaves, 3);   // DD1's shudder is over
    }

    [Fact]
    public void A_click_goes_on_to_the_verdict_and_then_back()
    {
        float verdict = Affliction.Next(0.5f);
        Assert.InRange(verdict, 1.8f, 2f);
        Assert.Equal(2.1f, Affliction.Next(2.1f));   // nobody misses the verdict by clicking twice
        Assert.Equal(Affliction.Leaves, Affliction.Next(3f));
        Assert.Equal(Affliction.Leaves + .1f, Affliction.Next(Affliction.Leaves + .1f));
    }
}
