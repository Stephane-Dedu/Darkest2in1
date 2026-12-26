using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Dd1;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>DD1's sound events as its own banks describe them.</summary>
public class FmodEventsTests
{
    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly string Bank = Install.PathOf("audio", "secondary_banks", "voiceover.bank");
    private static readonly Fsb5Index Recordings = Fsb5Index.Load(new[] { Bank });
    private static string Strings => Install.PathOf("audio", "master_banks", "master_bank.strings.bank");

    [Fact]
    public void AnEventKnowsItsRecordingAndWhereItsTextTurns()
    {
        var events = FmodEvents.Load(Strings, Bank, Recordings);
        Assert.True(events.Count > 390, events.Count.ToString());
        Assert.All(events.Values, e => Assert.All(e.Samples, s => Assert.True(Recordings.Has(s), s)));

        var trap = events["/vo/bad/trap_01"];
        Assert.Equal("vo_narr_bad_trap_01", Assert.Single(trap.Samples));
        Assert.Empty(trap.Marks);

        // Two takes of one line: DD1 plays either.
        Assert.Equal(new[] { "vo_narr_bad_death_04", "vo_narr_bad_death_04_alt" }, events["/vo/bad/death_04"].Samples.OrderBy(s => s));

        var story = events["/vo/load/cove_01"];
        Assert.Equal("vo_narr_load_cove_01", Assert.Single(story.Samples));
        Assert.Equal(new[] { 11.76f, 20f }, story.Marks.Select(m => (float)System.Math.Round(m, 2)));
    }

    [Fact]
    public void WithoutItsBanksThereIsNothingToSay()
    {
        Assert.Empty(FmodEvents.Load(Path.Combine(Path.GetTempPath(), "no such strings.bank"), Bank, Recordings));
        Assert.Empty(FmodEvents.Load(Strings, Path.Combine(Path.GetTempPath(), "no such.bank"), Recordings));
    }
}
