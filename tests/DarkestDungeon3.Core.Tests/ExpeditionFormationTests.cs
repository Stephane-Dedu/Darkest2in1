using DarkestDungeon3.Core.Campaign;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class ExpeditionFormationTests
{
    private static ExpeditionFormation Of(params string[] places)
    {
        var party = new ExpeditionFormation();
        for (int i = 0; i < places.Length; i++) if (places[i] != null) party.Drop(places[i], i);
        return party;
    }

    private static string[] Ranks(ExpeditionFormation party) => new[] { party[0], party[1], party[2], party[3] };

    [Theory]
    [InlineData(0, 3)]
    [InlineData(3, 0)]
    [InlineData(1, 2)]
    public void DroppingASelectedHeroSwapsOnlyTheTwoRanks(int from, int to)
    {
        var expected = new[] { "front", "second", "third", "back" };
        var party = Of(expected);
        string moved = expected[from];
        (expected[from], expected[to]) = (expected[to], expected[from]);
        Assert.True(party.Drop(moved, to));
        Assert.Equal(expected, Ranks(party));
        Assert.Equal(4, party.Heroes.Distinct().Count());
    }

    [Fact]
    public void ANewRosterHeroReplacesAnOccupiedRankInAFullParty()
    {
        var party = Of("a", "b", "c", "d");
        Assert.True(party.Drop("e", 2));
        Assert.Equal(new[] { "a", "b", "e", "d" }, Ranks(party));
    }

    /// <summary>The visible row runs back to front, so a player fills it from the left with rank 4 first.</summary>
    [Fact]
    public void FillingThePartyFromTheLeftKeepsEveryHero()
    {
        var party = new ExpeditionFormation();
        for (int rank = 3; rank >= 0; rank--) Assert.True(party.Drop("rank " + (rank + 1), rank));
        Assert.Equal(new[] { "rank 1", "rank 2", "rank 3", "rank 4" }, Ranks(party));
    }

    [Fact]
    public void AHeroStaysWhereTheyWerePutAndThePartyClosesRanksWhenItSetsOut()
    {
        var party = Of("a");
        Assert.True(party.Drop("b", 3));
        Assert.Equal(new[] { "a", null, null, "b" }, Ranks(party));
        Assert.Equal(new[] { "a", "b" }, party.Heroes);
        Assert.Equal(2, party.Count);
        Assert.True(party.Drop("a", 2));   // onto an empty place: moves, leaving the old one empty
        Assert.Equal(new[] { null, null, "a", "b" }, Ranks(party));
    }

    [Fact]
    public void AClickedHeroTakesTheFirstFreePlaceFromTheFront()
    {
        var party = Of("a", null, "c");
        Assert.True(party.Add("b"));
        Assert.False(party.Add("b"));
        Assert.True(party.Add("d"));
        Assert.False(party.Add("e"));
        Assert.Equal(new[] { "a", "b", "c", "d" }, Ranks(party));
    }

    [Fact]
    public void LeavingEmptiesOnlyThatPlace()
    {
        var party = Of("a", "b", "c", "d");
        Assert.True(party.Remove("b"));
        Assert.False(party.Remove("b"));
        Assert.False(party.Contains("b"));
        Assert.Equal(new[] { "a", null, "c", "d" }, Ranks(party));
        party.RemoveAll(id => id is "a" or "d");
        Assert.Equal(new[] { null, null, "c", null }, Ranks(party));
        party.Clear();
        Assert.Equal(0, party.Count);
    }

    [Theory]
    [InlineData(-1, "new")]
    [InlineData(4, "new")]
    [InlineData(0, null)]
    [InlineData(0, "")]
    public void InvalidDropsPreserveTheFormation(int rank, string id)
    {
        var party = Of("a", "b");
        Assert.False(party.Drop(id, rank));
        Assert.Equal(new[] { "a", "b", null, null }, Ranks(party));
    }
}
