using System.Linq;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class MapRevealTests
{
    /// <summary>Room 0, a hall of four squares, room 1, a hall of four, room 2, and a secret room off the first hall.</summary>
    private static DungeonMap Map()
    {
        var map = new DungeonMap();
        for (int i = 0; i < 4; i++) map.Rooms.Add(new Room { Id = i });
        map.Rooms[3].IsSecret = true;
        map.Rooms[0].Visited = map.Rooms[0].Scouted = true;
        for (int h = 0; h < 2; h++)
        {
            var hall = new Corridor { Id = h, RoomA = h, RoomB = h + 1 };
            for (int i = 0; i < 4; i++) hall.Tiles.Add(new HallTile { Index = i });
            map.Corridors.Add(hall);
            map.Rooms[h].CorridorIds.Add(h);
            map.Rooms[h + 1].CorridorIds.Add(h);
        }
        map.Corridors[0].Tiles[2].SecretRoomId = 3;
        return map;
    }

    [Fact]
    public void ScoutingLightsTheNearestSquaresFirst()
    {
        var map = Map();
        var reveal = new MapReveal();
        Assert.False(reveal.Watch(map, map.Rooms[0], 10f));
        map.ScoutFrom(0, 4);
        Assert.True(reveal.Watch(map, map.Rooms[0], 10f));
        Assert.True(reveal.Busy);
        var hall = map.Corridors[0].Tiles;
        Assert.All(hall, tile => Assert.True(reveal.Dark(tile, 10.1f)));
        float Lit(object place) => Enumerable.Range(0, 400).Select(i => 10f + i * .01f).First(t => !reveal.Dark(place, t));
        for (int i = 1; i < hall.Count; i++) Assert.True(Lit(hall[i]) > Lit(hall[i - 1]));
        Assert.True(Lit(map.Rooms[1]) > Lit(hall[3]));
        Assert.True(reveal.Glow(hall[0], Lit(hall[0])) > .9f);
        Assert.Equal(0f, reveal.Glow(hall[0], Lit(hall[0]) + MapReveal.Flash));
    }

    [Fact]
    public void EveryLightIsHeardOnce()
    {
        var map = Map();
        var reveal = new MapReveal();
        reveal.Watch(map, map.Rooms[0], 0f);
        map.ScoutFrom(0, 4, revealSecrets: true);
        reveal.Watch(map, map.Rooms[0], 0f);
        int squares = 0, rooms = 0, secrets = 0;
        for (float t = 0f; t < 6f; t += .02f)
        {
            var lit = reveal.LitUp(t);
            if (lit.HasFlag(MapReveal.Found.Square)) squares++;
            if (lit.HasFlag(MapReveal.Found.Room)) rooms++;
            if (lit.HasFlag(MapReveal.Found.Secret)) secrets++;
        }
        Assert.Equal((4, 1, 1), (squares, rooms, secrets));
        Assert.False(reveal.Busy);
    }

    [Fact]
    public void AMapThatWasLoadedIsSimplyThere()
    {
        var map = Map();
        map.ScoutFrom(0, 12);
        var reveal = new MapReveal();
        Assert.False(reveal.Watch(map, map.Rooms[0], 0f));
        Assert.False(reveal.Busy);
        Assert.False(reveal.Dark(map.Rooms[2], 0f));
    }

    [Fact]
    public void TheSquaresThePartyWalksDoNotFlash()
    {
        var map = Map();
        var reveal = new MapReveal();
        reveal.Watch(map, map.Rooms[0], 0f);
        var tile = map.Corridors[0].Tiles[0];
        tile.Visited = tile.Scouted = true;
        Assert.False(reveal.Watch(map, tile, 1f));
    }

    [Fact]
    public void EvenAWholeMapIsLitSoon()
    {
        var map = new DungeonMap();
        for (int i = 0; i < 12; i++) map.Rooms.Add(new Room { Id = i });
        for (int h = 0; h < 11; h++)
        {
            var hall = new Corridor { Id = h, RoomA = h, RoomB = h + 1 };
            for (int i = 0; i < 6; i++) hall.Tiles.Add(new HallTile { Index = i });
            map.Corridors.Add(hall);
        }
        var reveal = new MapReveal();
        reveal.Watch(map, map.Rooms[0], 0f);
        foreach (var tile in map.AllTiles) tile.Scouted = true;
        foreach (var room in map.Rooms) room.Scouted = true;
        Assert.True(reveal.Watch(map, map.Rooms[0], 0f));
        Assert.False(reveal.Dark(map.Rooms[11], MapReveal.Wait + MapReveal.Longest + .01f));
        Assert.True(reveal.Dark(map.Rooms[11], MapReveal.Wait + MapReveal.Longest - .1f));
    }
}
