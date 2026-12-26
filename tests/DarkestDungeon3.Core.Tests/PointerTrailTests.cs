using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class PointerTrailTests
{
    private readonly PointerTrail _trail = new();
    private float _now;

    /// <summary>One picture with the mouse there: every button is a square of 40 on a line of places 50 apart.</summary>
    private bool Picture(float mouseX, params float[] buttons)
    {
        _now += 1f / 60f;
        foreach (float x in buttons)
            if (mouseX >= x && mouseX < x + 40f) _trail.Over(x, 0f, 40f, 40f);
        return _trail.CameOntoOne(mouseX, 5f, _now);
    }

    [Fact]
    public void AButtonIsHeardOnceWhenTheMouseComesOntoIt()
    {
        Assert.False(Picture(0f, 100f));
        Assert.True(Picture(110f, 100f));
        for (int i = 0; i < 20; i++) Assert.False(Picture(110f + i, 100f));
        Assert.False(Picture(0f, 100f));
        for (int i = 0; i < 5; i++) Assert.False(Picture(0f, 100f));
        Assert.True(Picture(110f, 100f));   // and again when it comes back
    }

    [Fact]
    public void AButtonThatComesUpUnderAMouseAtRestIsSilent()
    {
        Picture(110f);
        Assert.False(Picture(110f, 100f));
        Assert.False(Picture(112f, 100f));
    }

    [Fact]
    public void GoingFromASmallButtonBackToTheOneAroundItIsSilent()
    {
        bool Nested(float mouse)
        {
            _now += .1f;
            _trail.Over(0f, 0f, 300f, 100f);
            if (mouse is >= 100f and < 140f) _trail.Over(100f, 0f, 40f, 40f);
            return _trail.CameOntoOne(mouse, 5f, _now);
        }
        Assert.True(Nested(20f));
        Assert.True(Nested(110f));
        Assert.False(Nested(200f));
    }

    [Fact]
    public void ASweepOverAListIsHeardNowAndThenAndWhereItStops()
    {
        var rows = new[] { 0f, 50f, 100f, 150f, 200f, 250f, 300f, 350f, 400f, 450f };
        int heard = 0;
        for (int i = 0; i < rows.Length; i++)
            if (Picture(rows[i] + 5f, rows)) heard++;
        Assert.InRange(heard, 1, 3);
        int atRest = 0;
        for (int i = 0; i < 10; i++)
            if (Picture(455f, rows)) atRest++;
        Assert.InRange(atRest, 0, 1);
        Assert.InRange(heard + atRest, 2, 4);
    }

    [Fact]
    public void AButtonThatWalksAlongIsStillTheSame()
    {
        Assert.True(Picture(110f, 100f));
        for (int i = 1; i < 30; i++) Assert.False(Picture(110f + i * 6f, 100f + i * 6f));
    }

    [Fact]
    public void WhatTheMousePointsAtCanNameItself()
    {
        bool Pointing(float mouse, string place)
        {
            _now += .1f;
            if (place != null) _trail.Over(mouse - 6f, 0f, 12f, 12f, place);
            return _trail.CameOntoOne(mouse, 5f, _now);
        }
        Assert.True(Pointing(100f, "crypts"));
        Assert.False(Pointing(300f, "crypts"));
        Assert.True(Pointing(301f, "weald"));
        Assert.False(Pointing(600f, null));
    }
}
