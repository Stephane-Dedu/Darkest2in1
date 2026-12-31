using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Tests;

public class SceneCastTests
{
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Dd1TestInstall.Find());

    private static ExpeditionViewPack Pack() => ExpeditionViewPack.Parse("""
        {
          "version": 1, "region": "dd2_farm", "painted": 1,
          "corridors": [
            {"file":"hall-lane.gltf","start":-14,"end":14,"width":19.2},
            {"file":"hall-shambles.gltf","start":-14,"end":14,"width":19.2}
          ],
          "rooms": [
            {"file":"room-yard.gltf","role":"any","start":0,"width":19.2},
            {"file":"room-kitchen.gltf","role":"any","start":0,"width":19.2},
            {"file":"room-feast.gltf","role":"battle","start":0,"width":19.2},
            {"file":"room-barricade.gltf","role":"battle","start":0,"width":19.2},
            {"file":"room-table.gltf","role":"lair","start":0,"width":19.2},
            {"file":"room-den.gltf","role":"lair","start":0,"width":19.2},
            {"file":"room-gate.gltf","role":"entrance","start":0,"width":19.2}
          ]
        }
        """, "dd2_farm", ".");

    private static string Name(SceneCast.Look look) =>
        Path.GetFileNameWithoutExtension(look.Place.File) + (look.Turned ? " turned" : "");

    /// <summary>Rooms in a row behind the entrance, each hall held from the nearer room unless told otherwise.</summary>
    private static DungeonMap Row(int rooms, bool backwards = false, RoomContent content = RoomContent.Empty)
    {
        var map = new DungeonMap();
        for (int i = 0; i < rooms; i++)
            map.Rooms.Add(new Room { Id = i, X = i, Content = i == 0 ? RoomContent.Entrance : content });
        for (int i = 0; i + 1 < rooms; i++)
        {
            map.Corridors.Add(new Corridor { Id = i, RoomA = backwards ? i + 1 : i, RoomB = backwards ? i : i + 1 });
            map.Room(i).CorridorIds.Add(i);
            map.Room(i + 1).CorridorIds.Add(i);
        }
        return map;
    }

    public static TheoryData<string, string, string> Quests => new()
    {
        { "crypts", "short", "explore" }, { "warrens", "medium", "cleanse" }, { "weald", "long", "explore" },
        { "cove", "medium", "gather" }, { "crypts", "medium", "kill_boss" },
    };

    [Theory, MemberData(nameof(Quests))]
    public void NoRoomLooksLikeTheOneBehindTheNextDoor(string zone, string size, string type)
    {
        for (int seed = 0; seed < 40; seed++)
        {
            var map = MapGenerator.Generate(Dd1.MapGen.Find(zone, size, type), seed, Dd1.Props(zone));
            var cast = Pack().Cast(map, seed);
            foreach (var hall in map.Corridors)
            {
                if (cast.Room(hall.RoomA).Place != cast.Room(hall.RoomB).Place) continue;
                // Only where the rooms around already show every place there is.
                var around = map.Neighbours(hall.RoomA).Concat(map.Neighbours(hall.RoomB));
                Assert.True(around.Select(id => cast.Room(id).Place).Distinct().Count() >= 4, $"seed {seed}, hall {hall.Id}");
            }
            var rooms = map.Rooms.Where(room => room.Content != RoomContent.Entrance).ToList();
            Assert.True(rooms.Select(room => Name(cast.Room(room.Id))).Distinct().Count() >= Math.Min(rooms.Count, 6));
        }
    }

    [Fact]
    public void TheSameMapIsAlwaysDealtTheSameWay()
    {
        DungeonMap Map() => MapGenerator.Generate(Dd1.MapGen.Find("weald", "medium", "explore"), 7, Dd1.Props("weald"));
        string[] Dealt(DungeonMap map, int seed)
        {
            var cast = Pack().Cast(map, seed);
            return map.Rooms.Select(room => Name(cast.Room(room.Id)))
                .Concat(map.Corridors.Select(hall => Name(cast.Hall(hall.Id)))).ToArray();
        }
        Assert.Equal(Dealt(Map(), 7), Dealt(Map(), 7));
        Assert.Contains(Enumerable.Range(8, 10), seed => !Dealt(Map(), 7).SequenceEqual(Dealt(Map(), seed)));

        var pack = Pack();
        var map = Map();
        var cast = pack.Cast(map, 7);
        foreach (var room in map.Rooms) room.Visited = room.Cleared = room.CurioTaken = true;
        Assert.Same(cast, pack.Cast(map, 7));
        Assert.NotSame(cast, pack.Cast(Map(), 7));
    }

    [Fact]
    public void RoomsKeepThePlacesMadeForThemWhileThereAreEnough()
    {
        for (int seed = 0; seed < 20; seed++)
        {
            Assert.All(new[] { 1, 2 }, id => Assert.Equal("battle", Pack().Cast(Row(3, content: RoomContent.Battle), seed).Room(id).Place.Role));
            Assert.All(new[] { 1, 2 }, id => Assert.Equal("any", Pack().Cast(Row(3), seed).Room(id).Place.Role));
        }
        var entrance = Pack().Cast(Row(3), 4).Room(0);
        Assert.Equal("room-gate", Name(entrance));
    }

    [Fact]
    public void TheBossesLairIsSeenNowhereElse()
    {
        int lairs = 0;
        for (int seed = 0; seed < 40; seed++)
        {
            var map = MapGenerator.Generate(Dd1.MapGen.Find("crypts", "medium", "kill_boss"), seed, Dd1.Props("crypts"));
            var boss = map.Rooms.SingleOrDefault(room => room.Content == RoomContent.Boss);
            if (boss == null) continue;
            lairs++;
            var cast = Pack().Cast(map, seed);
            Assert.Equal("battle", cast.Room(boss.Id).Place.Role);
            Assert.All(map.Neighbours(boss.Id), id => Assert.NotSame(cast.Room(boss.Id).Place, cast.Room(id).Place));
            Assert.True(map.Rooms.Count(room => cast.Room(room.Id).Place == cast.Room(boss.Id).Place) == 1, $"seed {seed}");
        }
        Assert.True(lairs > 0);
    }

    private static JToken Zones() =>
        JObject.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "zones.json")))["zones"]!;

    [Theory, MemberData(nameof(Quests))]
    public void ALairIsShownToNobodyWhoDoesNotComeForItsMaster(string zone, string size, string type)
    {
        for (int seed = 0; seed < 40; seed++)
        {
            var map = MapGenerator.Generate(Dd1.MapGen.Find(zone, size, type), seed, Dd1.Props(zone));
            foreach (string? guest in new[] { null, "room-feast" })
            {
                var cast = Pack().Cast(map, seed, lair: guest);
                Assert.All(map.Rooms, room => Assert.NotEqual("lair", cast.Room(room.Id).Place.Role));
            }
        }
    }

    [Fact]
    public void EveryBossOfARegionWaitsInAPlaceOfItsOwn()
    {
        foreach (string region in new[] { "dd2_city", "dd2_farm", "dd2_forest", "dd2_coast" })
        {
            var places = Zones()[region]!["lairs"]!.Select(lair => (string?)lair["place"]).ToList();
            Assert.Equal(4, places.Count);
            Assert.All(places, place => Assert.NotNull(place));
            Assert.Equal(4, places.Distinct().Count());
        }
    }

    [Fact]
    public void ABossWithAPlaceOfItsOwnWaitsThereAndThePartyHasNotSeenItBefore()
    {
        foreach (var (key, place) in new[] { ("harvest_child", "room-table"), ("meat_hook", "room-den") })
        {
            // As zones.json has it.
            var boss = Assert.Single(Zones()["dd2_farm"]!["lairs"]!, lair => (string?)lair["boss"] == key);
            Assert.Equal(place, (string?)boss["place"]);
            for (int seed = 0; seed < 20; seed++)
            {
                var map = MapGenerator.Generate(Dd1.MapGen.Find("warrens", "medium", "kill_boss"), seed, Dd1.Props("warrens"));
                var cast = Pack().Cast(map, seed, lair: place);
                Assert.Equal(place, Name(cast.Room(map.BossRoomId)));
                Assert.Equal(1, map.Rooms.Count(room => cast.Room(room.Id).Place == cast.Room(map.BossRoomId).Place));
                // A place this region does not have (another pack): any made for a fight.
                Assert.Equal("battle", Pack().Cast(map, seed, lair: "room-moon").Room(map.BossRoomId).Place.Role);
            }
        }
    }

    /// <summary>The places for a fight or for anything that the regions had before their bosses got lairs. A player's packs may still be those.</summary>
    private static readonly Dictionary<string, string[]> Older = new()
    {
        ["dd2_city"] = new[] { "room-library", "room-gallows", "room-court", "room-pyre" },
        ["dd2_farm"] = new[] { "room-yard", "room-kitchen", "room-feast", "room-barricade" },
        ["dd2_forest"] = new[] { "room-aqueduct", "room-hollow", "room-coven", "room-checkpoint" },
        ["dd2_coast"] = new[] { "room-strand", "room-loft", "room-stones", "room-garden" },
    };

    [Fact]
    public void InAPackWithoutLairsABossWaitsWhereHeDidBefore()
    {
        ZoneEncounters.Load(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "zones.json"));
        foreach (var (region, places) in Older)
        {
            string rooms = string.Join(",", places.Select((place, i) => $$"""{"file":"{{place}}.gltf","role":"{{(i < 2 ? "any" : "battle")}}","start":0,"width":19.2}"""));
            string older = $$"""{"version":1,"region":"{{region}}","painted":1,"corridors":[{"file":"hall-a.gltf","start":-14,"end":14,"width":19.2}],"rooms":[{{rooms}}]}""";
            foreach (var boss in ZoneBase.BossesOf(region))
            {
                string waits = places.Contains(boss.Place) ? boss.Place : boss.OldPlace;
                Assert.Contains(waits, places);
                for (int seed = 0; seed < 10; seed++)
                {
                    string zone = ZoneBase.Of(region);
                    var exp = new ExpeditionState
                    {
                        Map = MapGenerator.Generate(Dd1.MapGen.Find(zone, "medium", "kill_boss"), seed, Dd1.Props(zone)), Seed = seed,
                        Quest = new QuestOffer { Dungeon = region, Type = "kill_boss", IsPlot = true, PlotId = boss.QuestId(region, boss.Tiers[0]), BossId = boss.Key },
                    };
                    Assert.Equal(waits, Name(ExpeditionViewPack.Parse(older, region, ".").Cast(exp).Room(exp.Map.BossRoomId)));
                    // As soon as the pack has the lair, he waits there.
                    string newer = older.Replace("\"rooms\":[", "\"rooms\":[{\"file\":\"" + boss.Place + ".gltf\",\"role\":\"lair\",\"start\":0,\"width\":19.2},");
                    if (!places.Contains(boss.Place))
                        Assert.Equal(boss.Place, Name(ExpeditionViewPack.Parse(newer, region, ".").Cast(exp).Room(exp.Map.BossRoomId)));
                }
            }
        }
    }

    [Fact]
    public void HallsTakeTurnsAndLookTheSameWhicheverWayTheMapHoldsThem()
    {
        for (int seed = 0; seed < 20; seed++)
        {
            var map = Row(8);
            var cast = Pack().Cast(map, seed);
            for (int i = 0; i + 1 < map.Corridors.Count; i++) Assert.NotSame(cast.Hall(i).Place, cast.Hall(i + 1).Place);
            Assert.Equal(4, map.Corridors.Select(hall => Name(cast.Hall(hall.Id))).Distinct().Count());

            // Going out, a hall held the other way round is walked from room B, which turns it once more.
            var back = Pack().Cast(Row(8, backwards: true), seed);
            foreach (var hall in map.Corridors)
            {
                Assert.Equal(cast.Hall(hall.Id).Place.File, back.Hall(hall.Id).Place.File);
                Assert.NotEqual(cast.Hall(hall.Id).Turned, back.Hall(hall.Id).Turned);
            }
        }
    }

    [Fact]
    public void ASecretRoomDiffersFromTheRoomsAtBothEndsOfItsHall()
    {
        for (int seed = 0; seed < 20; seed++)
        {
            var map = Row(3);
            map.Rooms.Add(new Room { Id = 3, IsSecret = true, Content = RoomContent.Treasure });
            map.Corridor(1).Tiles.Add(new HallTile { SecretRoomId = 3 });
            var cast = Pack().Cast(map, seed);
            Assert.NotNull(cast.Room(3).Place);
            Assert.NotSame(cast.Room(1).Place, cast.Room(3).Place);
            Assert.NotSame(cast.Room(2).Place, cast.Room(3).Place);
        }
    }
}
