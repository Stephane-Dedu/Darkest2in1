using System;
using System.IO;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class ColourGradeTests
{
    /// <summary>A table that leaves every colour as it is, but for the change.</summary>
    private static ColourGrade Table(Func<int, int, int, (int R, int G, int B)> change)
    {
        var rgba = new byte[16 * 256 * 4];
        for (int b = 0; b < 16; b++)
            for (int g = 0; g < 16; g++)
                for (int r = 0; r < 16; r++)
                {
                    var (x, y, z) = change(r * 17, g * 17, b * 17);
                    int at = ((b * 16 + g) * 16 + r) * 4;
                    (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]) = ((byte)x, (byte)y, (byte)z, 255);
                }
        return new ColourGrade(rgba, 16, 256);
    }

    [Fact]
    public void Red_goes_right_green_down_blue_from_slice_to_slice()
    {
        var same = Table((r, g, b) => (r, g, b));
        foreach (var (r, g, b) in new[] { (0, 0, 0), (255, 255, 255), (200, 30, 90), (7, 131, 250) })
            Assert.Equal(((byte)r, (byte)g, (byte)b), same.Of(r, g, b));
        var turned = Table((r, g, b) => (b, r, g));
        Assert.Equal(((byte)90, (byte)200, (byte)30), turned.Of(200, 30, 90));
    }

    [Fact]
    public void A_table_is_led_through_it()
    {
        var made = Table((r, g, b) => (255 - r, g, b)).After(new byte[] { 10, 20, 30, 255, 10, 20, 30, 7, 200, 1, 2, 255 });
        Assert.Equal(new byte[] { 245, 20, 30, 255, 245, 20, 30, 7, 55, 1, 2, 255 }, made);
    }

    [Fact]
    public void Between_two_tables_there_is_every_step()
    {
        byte[] plain = { 200, 100, 0, 255 }, grade = { 0, 0, 200, 255 }, into = new byte[4];
        ColourGrade.Blend(plain, grade, 1f, 0f, into);
        Assert.Equal(plain, into);
        ColourGrade.Blend(plain, grade, 1f, 1f, into);
        Assert.Equal(grade, into);
        ColourGrade.Blend(plain, grade, 0f, 0f, into);
        Assert.Equal(into[0], into[1]);   // grey
        Assert.Equal(into[1], into[2]);
        ColourGrade.Blend(plain, grade, 1f, .5f, into);
        Assert.Equal(new byte[] { 100, 50, 100, 255 }, into);
    }

    [Theory]
    [InlineData("affliction")]
    [InlineData("virtue")]
    public void Dd1s_own_tables_keep_the_order_of_light(string name)
    {
        var dd1 = Dd1TestInstall.Find();
        var picture = PngImage.Decode(File.ReadAllBytes(dd1.PathOf("colours", name + "_colour_grade.png")), topDown: true);
        var grade = new ColourGrade(picture.Rgba, picture.Width, picture.Height);
        int before = -1;
        for (int grey = 0; grey <= 255; grey += 15)
        {
            var (r, g, b) = grade.Of(grey, grey, grey);
            Assert.True(r + g + b >= before, $"{name} at {grey}");
            Assert.True(r >= g && g >= b - 1, $"{name} at {grey}: {r}, {g}, {b}");   // both are warm
            before = r + g + b;
        }
    }
}
