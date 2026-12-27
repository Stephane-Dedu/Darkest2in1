using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>Who holds the fights in DD2's regions: groups of DD1's monsters, and in one place of three the region's own.</summary>
public class RegionFightTests
{
    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Install);
    private static readonly CrawlContent Content = CrawlContent.Load(Install);

    private static Crawl InRooms(string region, int difficulty, int seed, int rooms) => new(new ExpeditionState
    {
        Seed = seed, Party = { "a" }, Quest = new QuestOffer { Dungeon = region, Type = "explore", Difficulty = difficulty },
        Map = new DungeonMap { Rooms = Enumerable.Range(0, rooms).Select(i => new Room { Id = i, Content = RoomContent.Battle }).ToList() },
    }, CrawlRules.FromDd1(Dd1.Rules), new FakeParty("a"), Content);

    [Theory]
    [InlineData("dd2_city", 1)]
    [InlineData("dd2_farm", 3)]
    [InlineData("dd2_forest", 5)]
    [InlineData("dd2_coast", 1)]
    public void TwoFightsInThreeAreDd1sAndNoGroupComesTwiceInARow(string region, int difficulty)
    {
        var known = Content.Battles.Everyone(region, difficulty);
        Assert.InRange(known.Count, 8, 40);
        foreach (int seed in new[] { 0, 5, -2147483648, 2147483647 })
        {
            var crawl = InRooms(region, difficulty, seed, 30);
            var met = new List<List<string>>();
            for (int room = 0; room < 30; room++)
            {
                crawl.State.RoomId = room;
                var group = crawl.GroupInDd2sRegion("room", _ => true);
                Assert.Same(group, crawl.GroupInDd2sRegion("room", _ => true));   // they wait for a party that fled
                met.Add(group);
                crawl.ResolveBattle();
                Assert.NotEmpty(crawl.LastSpoils.Dd1Monsters);
                if (group != null) Assert.Equal(group, crawl.LastSpoils.Dd1Monsters);
            }
            Assert.Equal(20, met.Count(g => g != null));
            Assert.All(met.Where(g => g != null).SelectMany(g => g), m => Assert.Contains(m, known));
            var groups = met.Where(g => g != null).Select(g => string.Join(" ", g)).ToList();
            Assert.DoesNotContain(groups.Zip(groups.Skip(1)), pair => pair.First == pair.Second);
        }
    }

    [Fact]
    public void WhereDd2HasNoBodyForThemItsOwnMonstersStand()
    {
        var crawl = InRooms("dd2_city", 1, 1, 6);
        crawl.State.RoomId = 0;
        Assert.Null(crawl.GroupInDd2sRegion("room", _ => false));
        crawl.State.RoomId = 1;
        Assert.DoesNotContain("skeleton_common_A", crawl.GroupInDd2sRegion("room", g => !g.Contains("skeleton_common_A")));
    }
}
