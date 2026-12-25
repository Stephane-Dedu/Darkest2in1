using DarkestDungeon3.Core.Dungeon;

namespace DarkestDungeon3.Core.Tests;

public class ExpeditionPassageTests
{
    [Fact]
    public void MapExitOrderUsesThePhysicalNeighbourEvenAfterReloadOrReordering()
    {
        var map = new DungeonMap();
        map.Rooms.Add(new Room { Id = 0, X = 8, Y = 8, CorridorIds = { 2, 1, 3, 0 } });
        (int X, int Y)[] exits = { (2, 8), (8, 2), (8, 14), (14, 8) };
        for (int i = 0; i < exits.Length; i++)
        {
            map.Rooms.Add(new Room { Id = i + 1, X = exits[i].X, Y = exits[i].Y, CorridorIds = { i } });
            map.Corridors.Add(new Corridor { Id = i, RoomA = i % 2 == 0 ? 0 : i + 1,
                RoomB = i % 2 == 0 ? i + 1 : 0 });
        }
        var room = map.Room(0);
        var anchors = Enumerable.Range(0, 4).Select(id => ExpeditionPassage.RoomAnchor(map, room, id)).ToArray();
        Assert.Equal(4, anchors.Distinct().Count());
        Assert.Equal(anchors.Min(), anchors[0]);
        Assert.Equal(anchors.Max(), anchors[3]);
        Assert.All(anchors, x => Assert.InRange(x, 200, 1720));
        room.CorridorIds.Reverse();
        for (int i = 0; i < 4; i++) Assert.Equal(anchors[i], ExpeditionPassage.RoomAnchor(map, room, i));
        Assert.True(ExpeditionPassage.RoomAnchor(map, map.Room(1), 0) > 960);
        Assert.True(ExpeditionPassage.RoomAnchor(map, map.Room(4), 3) < 960);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(5)]
    public void EnteringFromTheOppositeRoomReachesTheSamePhysicalLandmark(int tile)
    {
        const int count = 6;
        const string manifest = """
            {"version":1,"region":"dd2_city","corridors":[{"file":"hall.gltf","start":-12,"end":17,"width":19.2}],
             "rooms":[{"file":"room.gltf","role":"any","start":0,"width":19.2}]}
            """;
        var scene = ExpeditionViewPack.Parse(manifest, "dd2_city", ".").Hall(7, 0);
        float normal = scene.ViewX(tile, count, false, 0);
        float reversed = scene.ViewX(tile, count, true, 0);
        Assert.InRange(Math.Abs(ExpeditionPassage.SceneryX(normal, scene.Start, scene.End, true) - reversed), 0, .0001f);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(.2f)]
    [InlineData(.5f)]
    [InlineData(.8f)]
    [InlineData(1f)]
    public void ReciprocalSideUsesTheSameHingePose(float time)
    {
        var outbound = ExpeditionPassage.Pose(time, false);
        var incoming = ExpeditionPassage.Pose(1 - time, true);
        Assert.InRange(Math.Abs(outbound.HingeDegrees - incoming.HingeDegrees), 0, .0001);
        Assert.InRange(Math.Abs(outbound.Approach - incoming.Approach), 0, .0001);
    }

    [Fact]
    public void TheGateOpensBeforeTheCameraCrossesAndSettlesWithoutOvershooting()
    {
        Assert.Equal((0f, 0f), ExpeditionPassage.Pose(-1, false));
        var early = ExpeditionPassage.Pose(.15f, false);
        Assert.True(early.HingeDegrees < 0);
        Assert.Equal(0f, early.Approach);
        Assert.Equal((-84f, 1f), ExpeditionPassage.Pose(2, false));
        Assert.Equal((0f, 0f), ExpeditionPassage.Pose(2, true));
        float previous = 0;
        for (int i = 0; i <= 100; i++)
        {
            float camera = ExpeditionPassage.Pose(i / 100f, false).Approach;
            Assert.InRange(camera, previous, 1);
            previous = camera;
        }
    }
}

