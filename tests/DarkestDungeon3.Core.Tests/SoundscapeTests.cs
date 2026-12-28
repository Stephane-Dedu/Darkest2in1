using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Presentation;

namespace DarkestDungeon3.Core.Tests;

public class SoundscapeTests
{
    private static readonly Fsb5Index Banks = Fsb5Index.Load(new[] { "music", "ambience", "general", "raid_screen" }
        .Select(bank => Dd1TestInstall.Find().PathOf("audio", "secondary_banks", bank + ".bank"))
        .Concat(new[] { "city", "farm", "forest", "coast" }.Select(region => Path.Combine(Dd2TestInstall.StreamingAssets(), "Audio", "biome_" + region + ".bank"))));

    private static IReadOnlyList<string> Family(string name) => Banks.Has(name) ? new[] { name } : Banks.Names
        .Where(sample => sample.StartsWith(name + "_", StringComparison.OrdinalIgnoreCase) && char.IsDigit(sample[name.Length + 1]))
        .OrderBy(sample => sample, StringComparer.Ordinal).ToList();

    [Fact]
    public void EverySoundIsInTheGamesBanks()
    {
        foreach (var place in Soundscape.All)
        {
            Assert.NotEmpty(place.Beds);
            Assert.All(place.Beds, bed => Assert.True(Banks.Has(bed.Sample), bed.Sample));
            foreach (var family in place.Noises.Concat(place.DarkNoises)) Assert.True(Family(family.Name).Count > 0, family.Name);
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
    public void TheShriekersPerchHasASoundAndAMusicOfItsOwn()
    {
        var perch = Soundscape.Dungeon(Soundscape.Perch, scene: "room-coven");
        Assert.Equal(new[] { "amb_perch_base", "amb_perch_dark" }, perch.Beds.Select(bed => bed.Sample));
        Assert.Same(perch, Soundscape.Dungeon(Soundscape.Perch));
        Assert.Contains("amb_local_campfire", Soundscape.Dungeon(Soundscape.Perch, camping: true).Beds.Select(bed => bed.Sample));
        // DD1 plays the fights of the Hamlet's streets there.
        Assert.Same(Score.Battle("town", false, true), Score.Battle(Soundscape.Perch, false, true));
        Assert.Same(Score.Battle("town", false, false), Score.Battle(Soundscape.Perch, true, false));
        Assert.StartsWith("TOWN-Combat-Level2", Score.Battle(Soundscape.Perch, false, true).Parts[0]);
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

    [Theory, InlineData("crypts"), InlineData("weald"), InlineData("warrens"), InlineData("cove"), InlineData("darkestdungeon"),
     InlineData("dd2_city"), InlineData("dd2_farm"), InlineData("dd2_forest"), InlineData("dd2_coast")]
    public void NoisesComeNowAndThenAndTurnDarkWithTheTorch(string zone)
    {
        var place = Soundscape.Dungeon(zone);
        var light = Listen(place, 100, 600, 3);
        var dark = Listen(place, 0, 600, 3);
        Assert.InRange(light.Count, 600 / place.Most - 1, 600 / place.Least + 1);
        Assert.True(dark.Count > light.Count);
        bool Dark(DistantNoises.Noise noise) => place.DarkNoises.Any(family => Family(family.Name).Contains(noise.Sample));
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
        Assert.Equal("amb_town_tavern", Assert.Single(Soundscape.House(Buildings.Tavern).Beds).Sample);
        Assert.Empty(Listen(Soundscape.House(Buildings.Guild), 100, 120, 1));
        var tavern = Listen(Soundscape.House(Buildings.Tavern), 100, 120, 1);
        Assert.InRange(tavern.Count, 15, 60);
        var camp = Soundscape.Dungeon("weald", camping: true);
        Assert.Equal("amb_local_campfire", Assert.Single(camp.Beds).Sample);
        var night = Listen(camp, 100, 600, 5);
        Assert.InRange(night.Count, 17, 45);
        Assert.All(night, noise => Assert.Contains("_dark", noise.Noise.Sample));
        // The whispers and the chants take turns.
        var abbey = Listen(Soundscape.House(Buildings.Abbey), 100, 600, 2);
        for (int i = 1; i < abbey.Count; i++) Assert.NotEqual(abbey[i - 1].Noise.Sample, abbey[i].Noise.Sample);
    }

    [Fact]
    public void ARegionSoundsLikeItselfAndEachOfItsPlacesLikeWhatStandsThere()
    {
        Assert.Equal(new[] { "dd2_city", "dd2_coast", "dd2_farm", "dd2_forest" }, Soundscape.RegionNames.OrderBy(name => name, StringComparer.Ordinal));
        foreach (string region in Soundscape.RegionNames)
        {
            var place = Soundscape.Dungeon(region);
            string own = "amb_" + region.Substring(4) + "_";
            Assert.All(place.Beds, bed => Assert.Contains(own, bed.Sample));
            Assert.All(place.Noises.Concat(place.DarkNoises), family => Assert.StartsWith(own, family.Name));
            // By a good torch nothing of the dark is heard; without one it is louder than the day.
            float Loud(Soundscape.Torch by, float light) => place.Beds.Where(bed => bed.By == by).Sum(bed => bed.Heard(Soundscape.Darkness(light)));
            Assert.True(Loud(Soundscape.Torch.Bright, 100) > 0f);
            Assert.Equal(0f, Loud(Soundscape.Torch.Low, 100) + Loud(Soundscape.Torch.Out, 100));
            Assert.Equal(0f, Loud(Soundscape.Torch.Out, 36), 3);
            Assert.True(Loud(Soundscape.Torch.Out, 0) > 0f);
            Assert.True(Loud(Soundscape.Torch.Bright, 0) < Loud(Soundscape.Torch.Bright, 100));
            var camp = Soundscape.Dungeon(region, camping: true);
            Assert.Equal("amb_local_campfire", Assert.Single(camp.Beds).Sample);
            Assert.All(Listen(camp, 100, 300, 5), noise => Assert.Contains(own, noise.Noise.Sample));
        }
        foreach (string name in Soundscape.SceneNames)
        {
            var parts = name.Split('/');
            var region = Soundscape.Dungeon(parts[0]);
            var here = Soundscape.Dungeon(parts[0], scene: parts[1]);
            Assert.NotSame(region, here);
            // Going from one hall to the next, what sounds everywhere plays on without a break.
            Assert.All(region.Beds, bed => Assert.Contains(here.Beds, other => ReferenceEquals(bed, other)));
            Assert.True(here.Beds.Count + here.Noises.Count > region.Beds.Count + region.Noises.Count, name);
        }
        Assert.Same(Soundscape.Dungeon("dd2_city"), Soundscape.Dungeon("dd2_city", scene: "room-pyre"));
        Assert.Same(Soundscape.Dungeon("crypts"), Soundscape.Dungeon(null));
        // A region without sounds of its own borrows its zone's.
        Assert.Same(Soundscape.Dungeon("warrens"), Soundscape.Dungeon("dd2_cave"));
    }

    [Fact]
    public void TheGroundSoundsLikeWhatIsUnderfoot()
    {
        Assert.Equal("stone", Soundscape.Ground(null));
        Assert.Equal("stone", Soundscape.Ground("crypts"));
        Assert.Equal("stone", Soundscape.Ground("dd2_city", "hall-street"));
        Assert.Equal("dirt", Soundscape.Ground("dd2_farm", "hall-lane"));
        Assert.Equal("stone", Soundscape.Ground("dd2_farm", "room-kitchen"));
        Assert.Equal("wet", Soundscape.Ground("dd2_coast", "hall-shore"));
        foreach (string region in Soundscape.RegionNames)
            foreach (string scene in Soundscape.SceneNames.Select(name => name.Split('/')[1]).Append(null))
                Assert.Equal(6, Family("gen_party_foot_" + Soundscape.Ground(region, scene)).Count);
    }

    [Fact]
    public void AFireIsHeardWhereItBurns()
    {
        var brazier = new[] { new FireSound.Fire(10, 5.7f, 2.4f) };
        float before = 0;
        for (float x = -10; x <= 10; x += 1)
        {
            var (loudness, side) = FireSound.Heard(brazier, x, 9.6f);
            Assert.True(loudness > before);
            Assert.True(x >= 10 ? Math.Abs(side) < .01f : side > 0f);
            before = loudness;
        }
        Assert.InRange(before, .4f, .7f);
        Assert.True(FireSound.Heard(brazier, 16, 9.6f).Pan < -.3f);
        // A candle is not heard, nothing is not heard, and a burning horizon is a murmur wherever one stands.
        Assert.Equal((0f, 0f), FireSound.Heard(new[] { new FireSound.Fire(0, 6, .4f) }, 0, 9.6f));
        Assert.Equal((0f, 0f), FireSound.Heard(Array.Empty<FireSound.Fire>(), 0, 9.6f));
        var streets = Enumerable.Range(0, 11).Select(i => new FireSound.Fire(-35 + 6 * i, 28, 5)).ToArray();
        Assert.InRange(FireSound.Heard(streets, -10, 9.6f).Loudness, .2f, .6f);
        Assert.InRange(FireSound.Heard(streets, 12, 9.6f).Loudness, .2f, .6f);
    }
}
