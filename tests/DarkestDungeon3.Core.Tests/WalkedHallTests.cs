using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using Newtonsoft.Json;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>DD1's hunger and what it puts into a corridor the party walks again.</summary>
public class WalkedHallTests
{
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Dd1TestInstall.Find());
    private static readonly CrawlContent Content = CrawlContent.Load(Dd1TestInstall.Find());

    private static readonly ReturnChance Never = new(0f), Always = new(1f);

    /// <summary>Two rooms and a corridor of these squares; nothing comes back into it but what a test asks for.</summary>
    private static (Crawl Crawl, ExpeditionState State, CrawlRules Rules) Hall(int seed, params HallTile[] tiles)
    {
        var rules = CrawlRules.FromDd1(Dd1.Rules);
        rules.StressChanceForward = rules.StressChanceBack = 0f;
        rules.ReturnBattle = rules.ReturnHunger = rules.ReturnTrap = Never;
        for (int i = 0; i < tiles.Length; i++) tiles[i].Index = i;
        var state = new ExpeditionState
        {
            Seed = seed, Party = { "a", "b" }, Started = true, RoomId = 0,
            Quest = new QuestOffer { Dungeon = "weald", Type = "cleanse", ScoutingEnabled = false },
            Map = new DungeonMap
            {
                Rooms = { new Room { Id = 0, Visited = true, CorridorIds = { 0 } }, new Room { Id = 1, CorridorIds = { 0 } } },
                Corridors = { new Corridor { Id = 0, RoomA = 0, RoomB = 1, Tiles = tiles.ToList() } },
            },
        };
        state.Pack.Add(Supply.Food, 40);
        return (new Crawl(state, rules, new FakeParty("a", "b"), Content), state, rules);
    }

    private static HallTile[] Walked(int count) => Enumerable.Range(0, count).Select(_ => new HallTile { Visited = true, Scouted = true }).ToArray();

    private static QuestWalk Quest(string zone, string size, string type, int seed)
    {
        int length = size == "short" ? 1 : size == "medium" ? 2 : 3;
        var state = new ExpeditionState
        {
            Quest = new QuestOffer { Dungeon = zone, Type = type, Length = length, Difficulty = 1, MapSeed = seed },
            Map = MapGenerator.Generate(Dd1.MapGen.Find(zone, size, type), seed, Dd1.Props(zone)), Seed = seed, Party = { "a", "b", "c", "d" },
        };
        state.Pack.Add(Supply.Food, 60);
        state.Pack.Add(Supply.Torch, 30);
        return new QuestWalk(new Crawl(state, CrawlRules.FromDd1(Dd1.Rules), new FakeParty("a", "b", "c", "d"), Content)).Play();
    }

    [Theory]
    [InlineData("short", .6, 1.6)]
    [InlineData("medium", 1.7, 3)]
    [InlineData("long", 2.5, 4.2)]
    public void APartyStopsForFoodAsOftenAsInDd1AndNeverInItsFirstTwoCorridors(string size, double fewest, double most)
    {
        var walks = new[] { "crypts", "warrens", "weald", "cove" }.SelectMany(zone => Enumerable.Range(0, 12).Select(seed => Quest(zone, size, "cleanse", seed))).ToList();
        Assert.All(walks, walk => Assert.All(walk.HungryInRoom, rooms => Assert.True(rooms >= 2)));
        Assert.InRange(walks.Average(walk => walk.Hungry), fewest, most);
    }

    [Fact]
    public void HungerWaitsUntilTheRestIsOver()
    {
        var hunger = new HallTile { Content = HallContent.Hunger };
        var (crawl, state, rules) = Hall(1, new HallTile(), hunger, new HallTile());
        Assert.Equal(rules.HungerRest, state.HungerRest);          // the party has just eaten at home
        crawl.Travel(1);
        Assert.DoesNotContain(crawl.Step(true), e => e.Type == CrawlEventType.Hunger);
        Assert.False(hunger.Resolved);                             // it waits on its square
        crawl.Step(true);
        crawl.EnterDoor(1);
        Assert.Equal(1, state.HungerRest);
        crawl.Travel(0);
        Assert.DoesNotContain(crawl.Step(true), e => e.Type == CrawlEventType.Hunger);
        crawl.Step(true);
        crawl.EnterDoor(0);
        Assert.Equal(0, state.HungerRest);
        crawl.Travel(1);
        Assert.Contains(crawl.Step(true), e => e.Type == CrawlEventType.Hunger);
        Assert.True(hunger.Resolved);
        Assert.Equal(rules.HungerRest, state.HungerRest);          // and the count starts again
    }

    [Fact]
    public void TurningBackDoesNotMakeThePartyHungrier()
    {
        var (crawl, state, rules) = Hall(1, new HallTile(), new HallTile());
        for (int i = 0; i < 5; i++)
        {
            crawl.Travel(1);
            crawl.EnterDoor(0);
        }
        Assert.Equal(rules.HungerRest, state.HungerRest);
    }

    [Fact]
    public void ACampAndAnOldSaveBothBeginWithARest()
    {
        var (crawl, state, rules) = Hall(1, new HallTile());
        state.HungerRest = 0;
        state.Pack.Add(Supply.Firewood, 1);
        crawl.MakeCamp();
        Assert.Equal(rules.HungerRest, state.HungerRest);
        Assert.Equal(rules.HungerRest, JsonConvert.DeserializeObject<ExpeditionState>("{}").HungerRest);
    }

    [Fact]
    public void NothingComesIntoACorridorOnTheFirstWalk()
    {
        var (crawl, state, rules) = Hall(3, new HallTile(), new HallTile(), new HallTile());
        rules.ReturnBattle = rules.ReturnHunger = rules.ReturnTrap = Always;
        crawl.Travel(1);
        Assert.All(state.Map.Corridor(0).Tiles, t => Assert.Equal(HallContent.Empty, t.Content));
    }

    [Fact]
    public void AWalkedCorridorIsFilledOnceHoweverLongItIs()
    {
        var (crawl, state, rules) = Hall(3, Walked(9));
        rules.ReturnBattle = rules.ReturnHunger = rules.ReturnTrap = Always;
        crawl.Travel(1);
        var tiles = state.Map.Corridor(0).Tiles;
        Assert.Single(tiles, t => t.Content == HallContent.Battle);
        Assert.Single(tiles, t => t.Content == HallContent.Hunger);
        Assert.Equal("poison_cloud", Assert.Single(tiles, t => t.Content == HallContent.Trap).ContentId);   // the Weald's own
        Assert.All(tiles.Where(t => t.Content != HallContent.Empty && t.Index > 0), t => Assert.False(t.Told));
    }

    [Fact]
    public void WhatComesBackIsNewsOnItsSquareAndNotOnTheMap()
    {
        bool fought = false, sprung = false;
        for (int seed = 0; seed < 20; seed++)
        {
            var (crawl, state, rules) = Hall(seed, Walked(4));
            rules.ReturnBattle = rules.ReturnTrap = Always;
            var events = new List<CrawlEvent>(crawl.Travel(1));
            for (int i = 0; i < 12 && state.TileIndex < 3; i++)
            {
                if (state.PendingEncounter != null)
                {
                    crawl.ResolveBattle();
                    crawl.DismissSpoils(crawl.LastSpoils);
                }
                events.AddRange(crawl.Step(true));
            }
            fought |= events.Any(e => e.Type == CrawlEventType.Ambush);
            sprung |= events.Any(e => e.Type == CrawlEventType.TrapSprung);
            Assert.DoesNotContain(events, e => e.Type is CrawlEventType.Battle or CrawlEventType.Trap);   // nobody could have seen it
            Assert.All(state.Map.Corridor(0).Tiles, t => Assert.False(t.Fresh));
        }
        Assert.True(fought && sprung);
    }

    [Fact]
    public void ANewTrapThatWasScoutedStopsTheParty()
    {
        var (crawl, _, _) = Hall(1, new HallTile { Visited = true },
            new HallTile { Visited = true, Scouted = true, Fresh = true, Content = HallContent.Trap, ContentId = "poison_cloud" });
        crawl.Travel(1);
        Assert.Contains(crawl.Step(true), e => e.Type == CrawlEventType.Trap);
        Assert.True(crawl.IsBlocked);
    }

    public static TheoryData<HallTile> Taken => new()
    {
        new HallTile { Visited = true, Content = HallContent.Curio, ContentId = "crate" },
        new HallTile { Visited = true, Content = HallContent.Curio, ContentId = "crate", Resolved = true },            // still stands there, open
        new HallTile { Visited = true, Content = HallContent.Curio, ContentId = "goal", IsQuestGoal = true, Resolved = true },
        new HallTile { Visited = true, Content = HallContent.Obstacle, ContentId = "rubble" },
        new HallTile { Visited = true, Scouted = true, Content = HallContent.Trap, ContentId = "poison_cloud" },
        new HallTile { Visited = true, Content = HallContent.Hunger },
        new HallTile { Visited = true, SecretRoomId = 1 },
        new HallTile { Scouted = true },                                                                              // the map says it is free
    };

    [Theory]
    [MemberData(nameof(Taken))]
    public void NothingIsLaidOnASquareThatHoldsSomething(HallTile taken)
    {
        string before = JsonConvert.SerializeObject(taken);
        var hall = new Corridor { Tiles = { taken, new HallTile { Visited = true, Resolved = true, Content = HallContent.Battle } } };
        var rules = CrawlRules.Defaults();
        rules.ReturnBattle = rules.ReturnHunger = rules.ReturnTrap = Always;
        for (int seed = 0; seed < 20; seed++) WalkedHall.Refill(new DungeonMap { Corridors = { hall } }, hall, rules, 100f, new Rng(seed), "spikes");
        Assert.Equal(before, JsonConvert.SerializeObject(taken));
        Assert.False(hall.Tiles[1].Resolved);
    }

    [Fact]
    public void TheSquaresBeforeTheDoorsStayFree()
    {
        var hall = new Corridor { Tiles = Enumerable.Range(0, 5).Select(i => new HallTile { Index = i, Visited = true }).ToList() };
        var rules = CrawlRules.Defaults();
        rules.ReturnBattle = rules.ReturnHunger = rules.ReturnTrap = Always;
        for (int seed = 0; seed < 50; seed++)
        {
            foreach (var t in hall.Tiles) (t.Content, t.Resolved, t.Fresh) = (HallContent.Empty, false, false);
            WalkedHall.Refill(new DungeonMap { Corridors = { hall }, Doors = true }, hall, rules, 100f, new Rng(seed), "spikes");
            Assert.Equal(HallContent.Empty, hall.Tiles[0].Content);
            Assert.Equal(HallContent.Empty, hall.Tiles[4].Content);
            Assert.Equal(3, hall.Tiles.Count(t => t.Content != HallContent.Empty));
        }
    }

    [Theory]
    [InlineData(100, .05, .075)]
    [InlineData(51, .05, .075)]
    [InlineData(50, .075, .1)]
    [InlineData(1, .075, .1)]
    [InlineData(0, .1, .125)]
    public void TheDarkBringsMoreBack(float light, float battle, float hunger)
    {
        var rules = CrawlRules.FromDd1(Dd1.Rules);
        Assert.Equal(battle, rules.ReturnBattle.At(light), 4);
        Assert.Equal(battle, rules.ReturnTrap.At(light), 4);
        Assert.Equal(hunger, rules.ReturnHunger.At(light), 4);
    }

    [Theory]
    [InlineData("crypts", "spikes")]
    [InlineData("dd2_city", "spikes")]
    [InlineData("dd2_farm", "blade_wheel")]
    [InlineData("dd2_forest", "poison_cloud")]
    [InlineData("dd2_coast", "lurker")]
    public void EveryRegionSetsItsOwnTrap(string region, string trap) => Assert.Equal(trap, Content.Traps.OfZone(region));
}
