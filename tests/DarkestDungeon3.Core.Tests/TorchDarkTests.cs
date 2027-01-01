using System;
using System.Linq;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class TorchDarkTests
{
    private const float Row = 520f;   // the heroes' chests
    private static readonly float[] Ranks = Enumerable.Range(0, 4).Select(rank => HeroFormation.X(rank, camping: false)).ToArray();

    [Fact]
    public void Every_step_of_the_torch_is_seen()
    {
        float[] lights = { 100f, 75f, 50f, 25f, 0f };
        foreach (var (more, less) in lights.Zip(lights.Skip(1)))
            foreach (var (x, y) in new[] { (TorchDark.X, TorchDark.Y), (300f, 300f), (1650f, Row) })
                Assert.True(TorchDark.At(more).Left(x, y) - TorchDark.At(less).Left(x, y) > 0.05f, $"{more} to {less} at {x}, {y}");
    }

    [Fact]
    public void A_full_torch_leaves_the_party_and_the_curio_as_they_are()
    {
        var dark = TorchDark.At(100f);
        Assert.All(Ranks.Append(1040f), x => Assert.InRange(dark.Left(x, Row), 0.92f, 1f));
        Assert.InRange(dark.Left(0f, 0f), 0.6f, 0.8f);   // the scene still has its edges
    }

    [Fact]
    public void In_the_pitch_black_the_heroes_and_their_enemies_can_still_be_told_apart()
    {
        var dark = TorchDark.At(0f);
        Assert.All(Ranks.Append(1100f).Append(1600f), x => Assert.InRange(dark.Left(x, Row), 0.22f, 0.5f));
        Assert.InRange(dark.Left(0f, 0f), 0f, 0.02f);
    }

    [Theory]
    [InlineData(100f)]
    [InlineData(30f)]
    public void The_flame_breathes_gently(float light)
    {
        var steps = Enumerable.Range(0, 200).Select(i => TorchDark.At(light, i * .05f).Left(200f, Row)).ToArray();
        Assert.InRange(steps.Max() - steps.Min(), 0.002f, 0.05f);
    }

    [Fact]
    public void A_dead_torch_does_not_flicker() =>
        Assert.Equal(TorchDark.At(0f, 1f).ReachX, TorchDark.At(0f, 7.3f).ReachX);

    [Fact]
    public void A_fights_scene_is_darkened_like_the_road()
    {
        // The road's page mixes finished colours, the fight's camera light: a grey of .5 must end the same in both.
        var dark = TorchDark.At(25f);
        foreach (float x in new[] { 960f, 500f, 100f })
        {
            double road = 0.5 * dark.Left(x, Row), fight = Math.Pow(Math.Pow(0.5, 2.2) * (1 - dark.VeilOnScene(x, Row)) * (1 - dark.VeilOnFigures(x, Row)), 1 / 2.2);
            Assert.Equal(road, fight, 4);
        }
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(12f)]
    [InlineData(61f)]
    [InlineData(100f)]
    public void Many_points_at_once_come_to_the_same_dark(float light)
    {
        float[] x = new float[60 * 60], y = new float[x.Length], figures = new float[x.Length], scene = new float[x.Length];
        for (int i = 0; i < x.Length; i++) (x[i], y[i]) = (-480f + i % 60 * 48.8f, -270f + i / 60 * 27.4f);
        for (float time = 0f; time < 2f; time += .07f)
        {
            var dark = TorchDark.At(light, time);
            dark.Veils(x, y, figures, scene);
            for (int i = 0; i < x.Length; i++) Assert.True(figures[i] == dark.VeilOnFigures(x[i], y[i]) && scene[i] == dark.VeilOnScene(x[i], y[i]), $"{x[i]}, {y[i]}");
        }
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(44f)]
    public void The_last_rank_stands_out_from_the_wall(float light)
    {
        var dark = TorchDark.At(light);
        const float last = 1700f;
        double figure = Math.Pow(1 - dark.VeilOnFigures(last, Row), 1 / 2.2), wall = dark.Left(last, Row);
        Assert.InRange(figure, TorchDark.FiguresKeep, .8);
        Assert.True(figure > 1.25 * wall, $"{figure} before {wall}");
        // by a good torch nothing changes
        Assert.InRange(TorchDark.At(100f).OnFigures(960f, 430f), .999f, 1f);
    }
}
