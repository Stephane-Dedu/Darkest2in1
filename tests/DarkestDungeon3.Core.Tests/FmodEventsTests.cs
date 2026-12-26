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
        var events = FmodEvents.Load(Strings, new[] { Bank }, Recordings);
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
        Assert.Empty(FmodEvents.Load(Path.Combine(Path.GetTempPath(), "no such strings.bank"), new[] { Bank }, Recordings));
        Assert.Empty(FmodEvents.Load(Strings, new[] { Path.Combine(Path.GetTempPath(), "no such.bank") }, Recordings));
    }

    private static readonly string[] Banks = new[] { "general", "ui_dungeon", "ui_shared", "props_shared", "props_crypts", "props_weald", "props_warrens", "props_cove", "ui_town", "town", "title_screen", "ambience" }
        .Select(b => Install.PathOf("audio", "secondary_banks", b + ".bank")).ToArray();
    private static readonly Fsb5Index Sounds = Fsb5Index.Load(Banks);
    private static readonly System.Collections.Generic.Dictionary<string, FmodEvent> Events = FmodEvents.Load(Strings, Banks, Sounds);

    private static string[] Heard(string name, params (string, float)[] values) =>
        Events[name].Sounding(values).SelectMany(l => l.Samples).OrderBy(x => x).ToArray();

    [Fact]
    public void ACurioSoundsByWhatIsLaidOnItAndWhatCameOfIt()
    {
        const string altar = "/props/curios/altar_of_light";
        // 0 is bad, 1 neither, 2 good; item 0 is the bare hand.
        Assert.Equal(new[] { "prop_curio_altaroflight" }, Heard(altar, ("result_category", 1)));
        Assert.Equal(new[] { "prop_curio_altaroflight", "prop_gen_positive" }, Heard(altar, ("result_category", 2)));
        Assert.Equal(new[] { "prop_curio_use_holywater", "prop_gen_positive" }, Heard(altar, ("item_index", 1), ("result_category", 2)));
        Assert.Equal(new[] { "gen_map_campstart" }, Heard("/props/curios/shamblers_altar", ("item_index", 1), ("result_category", 1)));
        Assert.Equal(new[] { "prop_curio_shamblers_altar" }, Heard("/props/curios/shamblers_altar", ("result_category", 1)));
    }

    [Fact]
    public void AnEventHasLayersAtTheirOwnMoments()
    {
        var start = Events["/general/combat/start"];
        Assert.Equal("gen_combat_start", Assert.Single(start.Sounding()).Samples[0]);
        var surprised = start.Sounding(("start_condition", 1)).OrderBy(l => l.At).ToList();
        Assert.Equal(new[] { "gen_combat_start", "gen_combat_start_advantage" }, surprised.Select(l => l.Samples[0]));
        Assert.Equal(1.84, surprised[1].At, 2);
        Assert.Equal(2, Assert.Single(Events["/general/map/scout_room"].Layers).Samples.Count);     // either of two takes
        Assert.All(Events.Values, e => Assert.All(e.Samples, s => Assert.True(Sounds.Has(s), s)));
    }

    [Fact]
    public void OnlyWhatBelongsToAPlaceGoesRound()
    {
        // Nearly every sound may repeat without end if it is told to; only these are.
        foreach (string once in new[] { "/ui/town/button_click", "/general/map/camp_start", "/props/curios/altar_of_light", "/general/combat/start" })
            Assert.All(Events[once].Layers, l => Assert.False(l.Round, once));
        Assert.Contains(Events["/ambience/local/campfire"].Layers, l => l.Round);
        Assert.Contains(Events["/ambience/town/tavern"].Layers, l => l.Round);
    }

    [Fact]
    public void ARecordingCanBePlayedLowerThanItWasMade()
    {
        var embark = Events["/ui/town/embark_button"].Layers.OrderBy(l => l.Speed).ToList();
        Assert.Equal(new[] { "gen_title_startgame", "ui_town_button_embark" }, embark.Select(l => l.Samples[0]));
        Assert.Equal(new[] { .667, 1 }, embark.Select(l => System.Math.Round(l.Speed, 3)));   // seven semitones down
    }

    [Fact]
    public void AnEventIsAsLoudAsItsComposerSetIt()
    {
        static double Decibels(FmodEvent.Layer layer) => System.Math.Round(20 * System.Math.Log10(layer.Loudness), 1);
        Assert.Equal(-4, Decibels(Assert.Single(Events["/general/map/camp_start"].Layers)));
        Assert.Equal(0, Decibels(Assert.Single(Events["/general/map/torch_out"].Layers)));
        // Taking gold is the clink of the coins, and the sound of every taking, an event of its own, 3 dB up.
        var gold = Events["/ui/dungeon/loot_take_gold"].Layers.OrderBy(l => l.Loudness).ToList();
        Assert.Equal(new[] { "ui_dun_loot_take_gold", "ui_shr_button_mouse_over_alt" }, gold.Select(l => l.Samples[0]));
        Assert.Equal(new[] { -13d, -8d }, gold.Select(Decibels));
    }
}
