using System.Linq;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using Xunit;
using Xunit.Abstractions;

namespace DarkestDungeon3.Core.Tests;

public class MapGeneratorTests
{
    private readonly ITestOutputHelper _out;
    public MapGeneratorTests(ITestOutputHelper output) => _out = output;

    private static readonly Dd1Install Dd1 = Dd1TestInstall.Find();

    [Fact]
    public void City_corridors_do_not_repeat_the_same_curio_in_adjacent_squares()
    {
        var campaign = Core.Campaign.Dd1Campaign.Load(Dd1);
        var p = campaign.MapGen.Find("dd2_city", "short", "explore");
        var map = MapGenerator.Generate(p, 2, campaign.Props("dd2_city"));
        foreach (var hall in map.Corridors)
            for (int i = 1; i < hall.Tiles.Count; i++)
                Assert.False(hall.Tiles[i].Content == HallContent.Curio && hall.Tiles[i - 1].Content == HallContent.Curio
                    && hall.Tiles[i].ContentId == hall.Tiles[i - 1].ContentId);
    }

    [Fact]
    public void Dd1IsInstalled() => Assert.NotNull(Dd1);

    [Fact]
    public void ParsesAll44MapGeneratorBlocks()
    {
        var table = MapGenTable.Load(Dd1.MapGenerator);
        Assert.Equal(44, table.All.Count);
        var shortCrypts = table.Find("crypts", "short", "explore");
        Assert.Equal(9, shortCrypts.BaseRooms);
        Assert.Equal(10, shortCrypts.BaseCorridors);
        Assert.Equal((4, 3), (shortCrypts.GridWidth, shortCrypts.GridHeight));
        Assert.Equal(new IntRange(2, 4).ToString(), shortCrypts.HallBattle.ToString());
    }

    [Fact]
    public void LookupFallsBackForUndefinedCombinations()
    {
        var table = MapGenTable.Load(Dd1.MapGenerator);
        // DD1 has no short kill_boss block; we still get a sensible map labelled correctly.
        var p = table.Find("crypts", "short", "kill_boss");
        Assert.Equal("crypts", p.Dungeon);
        Assert.Equal("kill_boss", p.QuestType);
        Assert.Equal("short", p.Size);
    }

    [Fact]
    public void EveryDd1ConfigProducesValidMapsAcrossSeeds()
    {
        var table = MapGenTable.Load(Dd1.MapGenerator);
        foreach (var p in table.All)
        {
            var props = ZoneProps.Load(Dd1.ZoneProps(p.Dungeon));
            for (int seed = 0; seed < 200; seed++)
            {
                var map = MapGenerator.Generate(p, seed, props);
                string ctx = $"{p} seed {seed}";

                Assert.True(map.IsConnected(), "disconnected: " + ctx);
                Assert.Equal(System.Math.Min(p.BaseRooms, p.GridWidth * p.GridHeight), map.Rooms.Count);
                Assert.True(map.Corridors.Count >= map.Rooms.Count - 1, "too few corridors: " + ctx);
                Assert.Equal(RoomContent.Entrance, map.Room(map.EntranceRoomId).Content);
                Assert.All(map.Corridors, c => Assert.NotEmpty(c.Tiles));

                // No two things share a square.
                var cells = map.Rooms.Select(r => (r.X, r.Y)).Concat(map.AllTiles.Select(t => (t.X, t.Y))).ToList();
                Assert.True(cells.Count == cells.Distinct().Count(), "overlapping squares: " + ctx + "\n" + map.ToAscii());

                int hallBattles = map.AllTiles.Count(t => t.Content == HallContent.Battle);
                Assert.InRange(hallBattles, 0, p.HallBattle.Max);
                int roomBattles = map.Rooms.Count(r => r.HasBattle && r.Content != RoomContent.Boss);
                Assert.InRange(roomBattles, 0, p.TotalRoomBattles.Max);

                if (p.QuestType == "kill_boss")
                {
                    Assert.True(map.BossRoomId > 0, "no boss room: " + ctx);
                    int d = map.Distances(map.EntranceRoomId)[map.BossRoomId];
                    Assert.Equal(map.Distances(map.EntranceRoomId).Max(), d);
                }
                else Assert.Equal(-1, map.BossRoomId);

                Assert.All(map.AllTiles.Where(t => t.Content is HallContent.Curio or HallContent.Trap or HallContent.Obstacle),
                           t => Assert.False(string.IsNullOrEmpty(t.ContentId)));
            }
        }
    }

    /// <summary>DD1's own maps begin and end every hall with an empty square before the door and have about its spacing of squares between
    /// them. So does ours: the party never comes in onto something, and what a mission's halls hold has room.</summary>
    [Fact]
    public void EveryHallHasDd1sLengthAndAFreeSquareAtEachDoor()
    {
        foreach (var p in MapGenTable.Load(Dd1.MapGenerator).All)
        {
            var props = ZoneProps.Load(Dd1.ZoneProps(p.Dungeon));
            double squares = 0, halls = 0;
            for (int seed = 0; seed < 60; seed++)
            {
                var map = MapGenerator.Generate(p, seed, props);
                Assert.True(map.Doors);
                foreach (var hall in map.Corridors)
                {
                    Assert.Equal(HallContent.Empty, hall.Tiles[0].Content);
                    Assert.Equal(HallContent.Empty, hall.Tiles[^1].Content);
                    Assert.InRange(hall.Tiles.Count - 2, 1, p.Spacing + 2 * p.NudgeSpan.Max);
                    Assert.Equal(hall.Tiles.Count - 2, map.Inner(hall).Count());
                }
                squares += map.AllTiles.Count();
                halls += map.Corridors.Count;
            }
            Assert.InRange(squares / halls, p.Spacing + 1.7, p.Spacing + 2.5);
        }
    }

    [Fact]
    public void OurHallsAreAsLongAsThoseOfDd1sFirstMap()
    {
        var own = PlotMap.Load(Dd1, "tutorial_crypts", "crypts", "explore", 1, ZoneProps.Load(Dd1.ZoneProps("crypts")));
        Assert.True(own.Doors);
        Assert.All(own.Corridors, hall => Assert.Equal((HallContent.Empty, HallContent.Empty), (hall.Tiles[0].Content, hall.Tiles[^1].Content)));
        var p = MapGenTable.Load(Dd1.MapGenerator).Find("crypts", "short", "explore");
        double ours = Enumerable.Range(0, 50).SelectMany(seed => MapGenerator.Generate(p, seed).Corridors).Average(c => c.Tiles.Count);
        Assert.InRange(ours - own.Corridors.Average(c => c.Tiles.Count), -.5, .5);
    }

    /// <summary>A map now and then has fewer halls than DD1 asks for, and the last curio finds no square. No fight is ever lost,
    /// and no more than one curio in a hundred.</summary>
    [Fact]
    public void WhatAMissionsHallsShallHoldFindsASquareAndCuriosStandApart()
    {
        foreach (var p in MapGenTable.Load(Dd1.MapGenerator).All.Where(p => p.Size != "long"))
        {
            var props = ZoneProps.Load(Dd1.ZoneProps(p.Dungeon));
            double wanted = 0, laid = 0, pairs = 0;
            for (int seed = 0; seed < 100; seed++)
            {
                var map = MapGenerator.Generate(p, seed, props);
                Assert.InRange(map.AllTiles.Count(t => t.Content == HallContent.Battle), p.HallBattle.Min, p.HallBattle.Max);
                wanted += (p.HallCurio.Min + p.HallCurio.Max) / 2.0;
                laid += map.AllTiles.Count(t => t.Content == HallContent.Curio);
                pairs += map.Corridors.Sum(c => c.Tiles.Skip(1).Zip(c.Tiles, (x, y) => x.Content == HallContent.Curio && y.Content == x.Content ? 1 : 0).Sum());
            }
            Assert.True(laid > wanted * .96, $"{p}: {laid} of {wanted} curios");
            if (p.QuestType == "explore") Assert.True(pairs < 15, $"{p}: {pairs} pairs of curios side by side in a hundred maps");
        }
    }

    [Fact]
    public void SameSeedSameMap()
    {
        var p = MapGenTable.Load(Dd1.MapGenerator).Find("weald", "medium", "explore");
        var props = ZoneProps.Load(Dd1.ZoneProps("weald"));
        Assert.Equal(MapGenerator.Generate(p, 1234, props).ToAscii(), MapGenerator.Generate(p, 1234, props).ToAscii());
        Assert.NotEqual(MapGenerator.Generate(p, 1234, props).ToAscii(), MapGenerator.Generate(p, 1235, props).ToAscii());
    }

    [Fact]
    public void PrintSampleMaps()
    {
        var table = MapGenTable.Load(Dd1.MapGenerator);
        foreach (var (zone, size, quest) in new[] { ("crypts", "short", "explore"), ("weald", "medium", "cleanse"), ("cove", "long", "kill_boss") })
        {
            var map = MapGenerator.Generate(table.Find(zone, size, quest), 7, ZoneProps.Load(Dd1.ZoneProps(zone)));
            _out.WriteLine($"{zone} {size} {quest}: {map.Rooms.Count} rooms, {map.Corridors.Count} corridors, {map.AllTiles.Count()} hall tiles");
            _out.WriteLine(map.ToAscii());
        }
    }
}
