using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;

namespace DarkestDungeon3.Core.Tests;

public class SceneStandsTests
{
    private static readonly ExpeditionViewPack Pack = ExpeditionViewPack.Parse("""
        {
          "version": 1, "region": "dd2_farm", "painted": 1,
          "corridors": [{"file":"hall-lane.gltf","start":-14,"end":14,"width":19.2}],
          "rooms": [
            {"file":"room-yard.gltf","role":"any","start":0,"width":19.2},
            {"file":"room-gate.gltf","role":"entrance","start":0,"width":19.2}
          ]
        }
        """, "dd2_farm", ".");

    private static readonly ScenePropIndex Props = ScenePropIndex.Parse("""
        {"version": 1, "props": {
          "crate": ["hall", -1.0, 1.0, 1.4, -0.7, 0.7], "dinner_cart": ["hall", -1.8, 1.7, 2.6, -1.0, 1.0],
          "skull_altar": ["room", -1.2, 1.2, 2.0, -0.8, 0.8], "unlocked_strongbox": ["hall", -0.9, 0.9, 1.0, -0.9, 0.9],
          "rubble-warrens": ["block", -1.6, 1.6, 2.0, -1.0, 1.0], "rubble-warrens-2": ["block", -1.5, 1.5, 2.2, -1.0, 1.0],
          "rubble-crypts": ["block", -1.6, 1.6, 1.8, -1.0, 1.0], "rubble-crypts-2": ["block", -1.7, 1.7, 1.8, -1.0, 1.0],
          "spikes": ["trap", -1.1, 1.1, 0.7, -0.5, 0.5]
        }}
        """);

    private static ExpeditionState Trip(params (HallContent Content, string Id)[] squares)
    {
        var map = new DungeonMap();
        map.Rooms.Add(new Room { Id = 0, Content = RoomContent.Entrance, CorridorIds = { 0 } });
        map.Rooms.Add(new Room { Id = 1, X = 1, Content = RoomContent.Curio, CurioId = "skull_altar", CorridorIds = { 0 } });
        var hall = new Corridor { Id = 0, RoomA = 0, RoomB = 1 };
        for (int i = 0; i < squares.Length; i++)
            hall.Tiles.Add(new HallTile { Index = i, Content = squares[i].Content, ContentId = squares[i].Id });
        map.Corridors.Add(hall);
        return new ExpeditionState
        {
            Map = map, Seed = 4, Quest = new QuestOffer { Dungeon = "dd2_farm" }, RoomId = -1, CorridorId = 0, HeadingRoomId = 1, TileIndex = 0,
        };
    }

    private static List<SceneStand> Here(ExpeditionState exp) => SceneStands.Here(exp, Pack.Cast(exp.Map, exp.Seed), Props, _ => null);
    private static List<SceneStand> Ahead(ExpeditionState exp) => SceneStands.Ahead(exp, Pack.Cast(exp.Map, exp.Seed), Props, _ => null);

    [Fact]
    public void AHallShowsAllThatIsInItFromTheFirstStep()
    {
        var exp = Trip((HallContent.Empty, null), (HallContent.Curio, "crate"), (HallContent.Battle, null),
            (HallContent.Obstacle, "rubble"), (HallContent.Trap, "spikes"), (HallContent.Curio, "dinner_cart"));
        var here = Here(exp);
        Assert.Equal(new[] { 1, 3, 5 }, here.Select(stand => stand.Spot));
        Assert.All(here, stand => Assert.False(stand.Used));
        Assert.StartsWith("rubble-warrens", here[1].Name);
        // They stand in the order they are met, whichever way the party walks.
        Assert.True(here[0].X < here[1].X && here[1].X < here[2].X);
        exp.HeadingRoomId = 0;
        var back = Here(exp);
        Assert.True(back[0].X > back[1].X && back[1].X > back[2].X);
        Assert.NotEqual(here[0].Mirrored, back[0].Mirrored);

        exp.Map.Corridor(0).Tiles[4].Scouted = true;
        Assert.Contains(Here(exp), stand => stand.Name == "spikes" && !stand.Used);
    }

    [Fact]
    public void TheOldRoadBeginsAtTheBrokenCoachAndEndsAtTheBrigandsGate()
    {
        var tangle = ExpeditionViewPack.Parse("""
            {
              "version": 1, "region": "dd2_forest", "painted": 1,
              "corridors": [{"file":"hall-path.gltf","start":-14,"end":14,"width":19.2}],
              "rooms": [
                {"file":"room-aqueduct.gltf","role":"any","start":0,"width":19.2},
                {"file":"room-checkpoint.gltf","role":"battle","start":0,"width":19.2},
                {"file":"room-hollow.gltf","role":"any","start":0,"width":19.2},
                {"file":"room-outpost.gltf","role":"entrance","start":0,"width":19.2}
              ]
            }
            """, "dd2_forest", ".");
        var props = ScenePropIndex.Parse("""
            {"version": 1, "props": {"old_road_coach": ["scenery", -4.2, 4.2, 4.6, -3.7, 3.7], "skull_altar": ["room", -1.2, 1.2, 2.0, -0.8, 0.8]}}
            """);
        var exp = Trip((HallContent.Empty, null));
        exp.Map.EntranceRoomId = exp.RoomId = 0;
        exp.CorridorId = -1;

        Assert.Equal("room-outpost.gltf", Path.GetFileName(tangle.Cast(exp).Room(0).Place.File));
        Assert.Empty(SceneStands.Here(exp, tangle.Cast(exp), props, _ => null));

        exp.Map = Trip((HallContent.Empty, null)).Map;
        exp.Map.EntranceRoomId = 0;
        exp.Quest.MapName = PlotMap.Opening;
        var cast = tangle.Cast(exp);
        Assert.Equal("room-aqueduct.gltf", Path.GetFileName(cast.Room(0).Place.File));
        Assert.Equal("room-checkpoint.gltf", Path.GetFileName(cast.Room(1).Place.File));
        var coach = Assert.Single(SceneStands.Here(exp, cast, props, _ => null));
        Assert.Equal((SceneStand.Scenery, false), (coach.Spot, coach.Used));
        // Behind the party's line with all of it, and on its left.
        Assert.True(coach.Z - 3.7f > 0 && coach.X < -4.2f);
        Assert.DoesNotContain(SceneStands.Ahead(exp, cast, props, _ => null), stand => stand.Used);
    }

    [Fact]
    public void WhatIsDoneWithStaysTheWayItWasLeft()
    {
        var exp = Trip((HallContent.Curio, "crate"), (HallContent.Obstacle, "rubble"), (HallContent.Trap, "spikes"), (HallContent.Trap, "spikes"));
        var tiles = exp.Map.Corridor(0).Tiles;
        int before = SceneStands.Mark(exp);
        foreach (var tile in tiles) tile.Resolved = true;
        tiles[3].Sprung = true;
        Assert.NotEqual(before, SceneStands.Mark(exp));
        // The disarmed trap lies there as it was, the one that struck does not.
        Assert.Equal(new[] { true, true, false, true }, Here(exp).Select(stand => stand.Used));
    }

    [Fact]
    public void WhatTheNextStepMayShowIsReadyBeforehand()
    {
        var exp = Trip((HallContent.Curio, "crate"), (HallContent.Trap, "spikes"), (HallContent.Curio, "dinner_cart"));
        exp.TileIndex = 2;
        var ahead = Ahead(exp);
        // The nearest first, then the trap about to spring, the room at the end, and what the curios turn into.
        Assert.Equal(new[] { "dinner_cart", "crate", "spikes used", "skull_altar", "dinner_cart used", "crate used" },
            ahead.Select(stand => stand.Name + (stand.Used ? " used" : "")));
        exp.RoomId = 1;
        exp.CorridorId = -1;
        Assert.True(exp.InRoom);
        Assert.Equal("skull_altar", Ahead(exp)[0].Name);
        // From the room the hall is walked the other way, so its things stand on the other side of their squares.
        var crate = Ahead(exp).Single(stand => stand.Name == "crate");
        Assert.True(crate.Mirrored != ahead.First(stand => stand.Name == "crate").Mirrored);
        Assert.Equal(Ahead(exp).Count, Ahead(exp).Distinct().Count());
    }

    [Fact]
    public void NothingWideReachesIntoTheFirstHero()
    {
        var exp = Trip((HallContent.Curio, "crate"), (HallContent.Curio, "dinner_cart"), (HallContent.Obstacle, "rubble"));
        var place = Here(exp)[0].Place;
        foreach (var stand in Here(exp))
        {
            Props.TryGet(stand.Name, out var size);
            float party = place.ViewX(stand.Spot, 3, false, 0f);
            float left = place.AnchorX + (stand.X + size.Left - party) * 1920f / place.Width;
            // What blocks the way begins at his shoulder, a curio beyond a broad one's shield.
            if (size.Kind == ScenePropIndex.Kind.Block) Assert.InRange(left, 900f, 960f);
            else Assert.InRange(left, 960f, 1060f);
            // And no curio stands in the way the heroes walk.
            if (size.Kind != ScenePropIndex.Kind.Block) Assert.True(stand.Z + size.Near > .2f);
        }
    }

    [Theory]
    [InlineData("rubble", "dd2_farm", 0, "rubble-warrens")]
    [InlineData("rubble", "warrens", 1, "rubble-warrens-2")]
    [InlineData("rubble", "dd2_city", 1, "rubble-crypts-2")]
    [InlineData("rubble", "weald", 2, "rubble-crypts")]
    [InlineData("town_rubble", "town", 0, "rubble-crypts-2")]
    [InlineData("ancestor_ghost", "darkestdungeon", 0, null)]
    public void EachRegionHasItsOwnWayOfBlockingTheRoad(string id, string region, int pick, string expected) =>
        Assert.Equal(expected, Props.Obstacle(id, region, pick));

    [Fact]
    public void ACurioWithoutAnObjectMayBorrowTheOneOfItsPicture()
    {
        Assert.Equal("unlocked_strongbox", Props.Curio("goal_strongbox", "unlocked_strongbox"));
        Assert.Null(Props.Curio("ancestors_knapsack", "chest"));
        Assert.Throws<InvalidDataException>(() => ScenePropIndex.Parse("""{"version":1,"props":{"../crate":["hall",-1,1,1,-1,1]}}"""));
        Assert.Throws<InvalidDataException>(() => ScenePropIndex.Parse("""{"version":1,"props":{"crate":["hall",-1,1,99,-1,1]}}"""));
    }
}
