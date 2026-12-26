using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Presentation;

namespace DarkestDungeon3.Core.Tests;

public class SoundscapeTests
{
    private static readonly Fsb5Index Banks = Fsb5Index.Load(new[] { "music", "ambience" }
        .Select(bank => Dd1TestInstall.Find().PathOf("audio", "secondary_banks", bank + ".bank")));

    private static IReadOnlyList<string> Family(string name) => Banks.Has(name) ? new[] { name } : Banks.Names
        .Where(sample => sample.StartsWith(name + "_", StringComparison.OrdinalIgnoreCase) && char.IsDigit(sample[name.Length + 1]))
        .OrderBy(sample => sample, StringComparer.Ordinal).ToList();

    [Fact]
    public void EverySoundIsInDd1sBanks()
    {
        foreach (var place in Soundscape.All)
        {
            Assert.True(Banks.Has(place.Steady), place.Steady);
            Assert.True(place.Dark == null || Banks.Has(place.Dark), place.Dark);
            foreach (string family in place.Noises.Concat(place.DarkNoises)) Assert.True(Family(family).Count > 0, family);
        }
        foreach (var score in Score.All)
            foreach (string part in score.Parts.Append(score.Opening).Append(score.Ending).Where(part => part != null))
                Assert.True(Banks.Has(part), part);
    }

    [Fact]
    public void EveryDungeonHasItsOwnBattlesAndSharesTheExploringMusic()
    {
        string[] zones = { "crypts", "weald", "warrens", "cove", "darkestdungeon" };
        Assert.Equal(zones.Length, zones.Select(zone => Score.Battle(zone, true, false)).Distinct().Count());
        Assert.Equal(zones.Length * 2, zones.SelectMany(zone => new[] { Score.Battle(zone, false, false), Score.Battle(zone, false, true) }).Distinct().Count());
        Assert.StartsWith("Mournweald_LEVEL1", Score.Battle("weald", false, false).Parts[0]);
        Assert.Equal("mus_combat_weald_hallway", Score.Battle("weald", true, true).Parts[0]);
        Assert.Same(Score.Battle("crypts", true, false), Score.Battle("dd2_unknown", true, false));
        Assert.Equal(4, new[] { 100f, 75f, 50f, 25f }.Select(Score.Exploration).Distinct().Count());
        Assert.All(new[] { 100f, 60f, 30f, 0f }, light => Assert.StartsWith("Explore_Vaults", Score.Exploration(light).Parts[0]));
    }

    [Fact]
    public void APieceGoesRoundItsPartsAfterTheOpening()
    {
        var score = Score.Battle("cove", false, false);
        Assert.Equal("mus_combat_cove_lvl1_loop1", score.After(score.Opening));
        Assert.Equal("mus_combat_cove_lvl1_loop2", score.After(score.Parts[0]));
        Assert.Equal("mus_combat_cove_lvl1_loop1", score.After(score.Parts[1]));
        var single = Score.Battle("weald", true, false);
        Assert.Equal(single.Parts[0], single.After(single.Parts[0]));
    }

    [Fact]
    public void TheDarkRisesAsTheTorchBurnsDown()
    {
        Assert.Equal(0f, Soundscape.Darkness(100));
        Assert.Equal(0f, Soundscape.Darkness(70));
        Assert.Equal(1f, Soundscape.Darkness(0));
        float before = 0;
        for (int light = 69; light >= 0; light--)
        {
            float now = Soundscape.Darkness(light);
            Assert.True(now > before);
            before = now;
        }
    }

    private static List<(float At, DistantNoises.Noise Noise)> Listen(Soundscape place, float light, float seconds, int seed)
    {
        var noises = new DistantNoises(new Rng(seed));
        var heard = new List<(float, DistantNoises.Noise)>();
        for (float t = 0; t < seconds; t += 1 / 30f)
            if (noises.Next(place, Soundscape.Darkness(light), 1 / 30f, Family) is { } noise) heard.Add((t, noise));
        return heard;
    }

    [Theory, InlineData("crypts"), InlineData("weald"), InlineData("warrens"), InlineData("cove"), InlineData("darkestdungeon")]
    public void NoisesComeNowAndThenAndTurnDarkWithTheTorch(string zone)
    {
        var place = Soundscape.Dungeon(zone);
        var light = Listen(place, 100, 600, 3);
        var dark = Listen(place, 0, 600, 3);
        Assert.InRange(light.Count, 600 / place.Most - 1, 600 / place.Least + 1);
        Assert.True(dark.Count > light.Count);
        bool Dark(DistantNoises.Noise noise) => place.DarkNoises.Any(family => Family(family).Contains(noise.Sample));
        Assert.DoesNotContain(light, noise => Dark(noise.Noise));
        Assert.InRange(dark.Count(noise => Dark(noise.Noise)) / (float)dark.Count, .65f, .99f);
        for (int i = 1; i < light.Count; i++)
        {
            Assert.InRange(light[i].At - light[i - 1].At, place.Least - .05f, place.Most + .05f);
            Assert.NotEqual(light[i - 1].Noise.Sample, light[i].Noise.Sample);
        }
        Assert.Contains(light, noise => noise.Noise.Pan < -.3f);
        Assert.Contains(light, noise => noise.Noise.Pan > .3f);
        Assert.All(light, noise => Assert.InRange(noise.Noise.Clear, .4f, 1f));
    }

    [Fact]
    public void BuildingsHaveTheirOwnNoiseAndACampHearsTheDarkFarOff()
    {
        Assert.Null(Soundscape.House(null));
        Assert.Null(Soundscape.House(Buildings.StageCoach));
        Assert.Equal("amb_town_tavern", Soundscape.House(Buildings.Tavern).Steady);
        Assert.Empty(Listen(Soundscape.House(Buildings.Guild), 100, 120, 1));
        var tavern = Listen(Soundscape.House(Buildings.Tavern), 100, 120, 1);
        Assert.InRange(tavern.Count, 15, 60);
        var camp = Soundscape.Dungeon("weald", camping: true);
        Assert.Equal("amb_local_campfire", camp.Steady);
        var night = Listen(camp, 100, 600, 5);
        Assert.InRange(night.Count, 17, 45);
        Assert.All(night, noise => Assert.Contains("_dark", noise.Noise.Sample));
        // The whispers and the chants take turns.
        var abbey = Listen(Soundscape.House(Buildings.Abbey), 100, 600, 2);
        for (int i = 1; i < abbey.Count; i++) Assert.NotEqual(abbey[i - 1].Noise.Sample, abbey[i].Noise.Sample);
    }
}
