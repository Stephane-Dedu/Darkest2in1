using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public sealed class FrameTimesTests
{
    [Fact]
    public void SaysHowLongAnActivitysFramesTook()
    {
        var times = new FrameTimes();
        for (int i = 0; i < 198; i++) times.Add(16.6, 9.6, 0);
        times.Add(40.1, 0, 1);
        times.Add(612, 0, 2);
        times.Spent("our pages", 200);
        times.Spent("our pages", 200);
        times.Spent("a crumb", 1);

        Assert.Equal(200, times.Frames);
        Assert.Equal(16.75, times.Under(.5));
        Assert.Equal(16.75, times.Under(.99));
        Assert.Equal(40.25, times.Under(.995));
        Assert.Equal(612, times.Under(1));
        Assert.Equal("Hamlet: 200 frames, 19.7 ms each (51 a second), 9.5 of it waiting for the screen; one in a hundred over 17, worst 612; 3 memory clean-ups\n"
            + "    our pages 2.0", times.Tell("Hamlet"));
        times.Slow("Update");
        times.Slow("LateUpdate");
        times.Slow("Update");
        Assert.EndsWith("    our pages 2.0\n    3 frames over 16 ms, most of each in Update 2, LateUpdate 1", times.Tell("Hamlet"));
    }

    [Fact]
    public void KeepsTheLastSessionsNewestLast()
    {
        string file = null;
        for (int i = 1; i <= 4; i++) file = SpeedLog.With(file, "session " + i, new[] { "Hamlet: " + i, "    parts" }, 3);
        Assert.Equal("== session 2\nHamlet: 2\n    parts\n\n== session 3\nHamlet: 3\n    parts\n\n== session 4\nHamlet: 4\n    parts\n", file);
        // Windows' line ends and a file someone wrote into.
        Assert.Equal("== a\nx\n\n== b\ny\n", SpeedLog.With("note\r\n== a\r\nx\r\n\r\n", "b", new[] { "y" }, 10));
    }
}
