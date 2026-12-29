using System.Numerics;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Tests;

public class ExpeditionViewPackTests
{
    [Fact]
    public void SteadyCameraReusesItsCompletedTextureAndMovementRequestsNewFrames()
    {
        var view = new ExpeditionViewFrames();
        var expedition = new ExpeditionState { RoomId = -1, CorridorId = 5 };
        Assert.True(view.Request(expedition, 1.2f, 0));
        Assert.False(view.CanPresent(expedition));
        Assert.True(view.Request(expedition, 1.2f, 0));
        view.Complete();
        for (int idle = 0; idle < 300; idle++)
        {
            Assert.False(view.Request(expedition, 1.2f, 0));
            Assert.True(view.CanPresent(expedition));
        }
        Assert.True(view.Request(expedition, 2f, 0));
        Assert.True(view.CanPresent(expedition));
        view.Complete();
        Assert.True(view.Request(expedition, 2f, .5f));
        view.Complete();
        Assert.True(view.Request(expedition, 2f, 0));
    }

    [Fact]
    public void ReusedModelCannotShowThePreviousRoomOrExpeditionsFrame()
    {
        var view = new ExpeditionViewFrames();
        var first = new ExpeditionState { RoomId = -1, CorridorId = 5 };
        view.Request(first, 0, 0);
        view.Complete();
        first.RoomId = 5;
        Assert.False(view.Tracks(first));
        Assert.False(view.CanPresent(first));
        Assert.True(view.Request(first, 0, 0));
        view.Complete();
        var second = new ExpeditionState { RoomId = 5 };
        Assert.False(view.CanPresent(second));
        Assert.True(view.Request(second, 0, 0));
        Assert.False(view.CanPresent(second));
        view.Complete();
        Assert.True(view.CanPresent(second));
        view.Clear();
        Assert.False(view.CanPresent(second));
        Assert.True(view.Request(second, 0, 0));
    }

    /// <summary>A walking party's own picture shows the place. The one without the party stays as it was, lays the
    /// page's marks where the party's picture has them, and never serves a fight before it is drawn again.</summary>
    [Fact]
    public void APictureLeftBehindIsNeverFrozenForAFight()
    {
        const int count = 6;
        var scene = Pack().Halls[1];
        var view = new ExpeditionViewFrames();
        var exp = new ExpeditionState { RoomId = -1, CorridorId = 4, TileIndex = 2 };
        float settled = scene.ViewX(2, count, false, 0);
        view.Request(exp, scene.ViewX(1, count, false, 0), 0);
        view.Complete();
        Assert.False(view.Behind);

        Assert.True(view.Request(exp, settled, 0));
        view.CompleteElsewhere();
        Assert.True(view.Behind);
        Assert.True(view.CanPresent(exp));
        Assert.True(view.TryGetCompletedCamera(exp, out float x, out _));
        Assert.Equal(settled, x);
        Assert.False(view.Request(exp, settled, 0));
        Assert.False(view.ShowsSettledView(exp, scene, count, false, 0));

        view.Complete();
        Assert.False(view.Behind);
        Assert.True(view.ShowsSettledView(exp, scene, count, false, 0));
        view.CompleteElsewhere();
        view.Clear();
        Assert.False(view.Behind);
    }

    private static JObject Manifest(string region) => JObject.Parse($$"""
        {
          "version": 1, "region": "{{region}}",
          "corridors": [
            {"file":"archive-a.gltf","start":-13,"end":13,"width":19.2},
            {"file":"archive-b.gltf","start":-11,"end":11,"width":19.2}
          ],
          "rooms": [
            {"file":"vault.gltf","role":"battle","start":0,"width":20},
            {"file":"arrival.gltf","role":"entrance","start":-2,"width":22},
            {"file":"chamber.gltf","role":"any","start":0,"width":20}
          ]
        }
        """);

    private static ExpeditionViewPack Pack(string region = "dd2_city") =>
        ExpeditionViewPack.Parse(Manifest(region).ToString(), region, "private-art");

    private static ExpeditionViewPack.Scene Shown(ExpeditionViewPack pack, Room room, int seed = 59601)
    {
        room.Id = 0;
        return pack.Cast(new DungeonMap { Rooms = { room } }, seed).Room(0).Place;
    }

    [Fact]
    public void SamePackContractWorksForFourRegionsAndRoomRoleSurvivesRevisits()
    {
        foreach (string region in CampaignRegions.Primary)
        {
            var pack = Pack(region);
            var room = new Room { Content = RoomContent.GuardedCurio };
            var arrival = Shown(pack, room);
            Assert.Equal("vault.gltf", Path.GetFileName(arrival.File));
            room.Visited = room.Cleared = room.CurioTaken = true;
            Assert.Same(arrival, Shown(pack, room));
            Assert.Same(arrival, Shown(pack, new Room { Content = RoomContent.Boss }));
            Assert.Equal("arrival.gltf", Path.GetFileName(Shown(pack, new Room { Content = RoomContent.Entrance }).File));
            Assert.Equal("chamber.gltf", Path.GetFileName(Shown(pack, new Room { IsSecret = true }).File));
        }
    }

    [Fact]
    public void CorridorCameraTravelsSmoothlyAndReversesWithoutReselectingTheMesh()
    {
        var pack = Pack();
        var hall = pack.Halls[0];
        for (int tile = 0; tile < 6; tile++)
        {
            Assert.Equal(hall.ViewX(tile, 6, false, 0), hall.ViewX(5 - tile, 6, true, 0));
            Assert.True(hall.ViewX(tile, 6, false, -200) > hall.ViewX(tile, 6, false, 0));
            Assert.True(hall.ViewX(tile, 6, false, 200) < hall.ViewX(tile, 6, false, 0));
        }
        Assert.Equal(hall.ViewX(2, 6, false, 0), hall.ViewX(2, 6, false, float.NaN));
        Assert.Equal(0, Shown(pack, new Room()).ViewX(4, 6, true, 8000));
    }

    [Fact]
    public void AHallWithoutAnEndStandsBehindItselfAsOftenAsItsSquaresNeed()
    {
        var manifest = Manifest("darkestdungeon_4");
        var row = manifest["corridors"]![0]!;
        (row["start"], row["end"], row["every"], row["sky"]) = (-14, 14, 5, new JArray(6, 9.5, 17, 2, 1.5));
        var pack = ExpeditionViewPack.Parse(manifest.ToString(), "darkestdungeon_4", "private-art");
        var hall = pack.Halls.Single(h => h.Every > 0f);
        Assert.Equal((5, 1, 1), (hall.Times(28), hall.Times(6), pack.Halls.Single(h => h.Every == 0f).Times(28)));
        // Five metres a square, from one end to the other and back, and always whole pieces, so that nothing jumps when they turn round.
        Assert.Equal(5f, hall.ViewX(9, 28, false, 0f) - hall.ViewX(8, 28, false, 0f), 3);
        Assert.Equal((-14f, 126f), (hall.ViewX(0, 28, false, 360f), hall.ViewX(27, 28, false, -360f)));
        Assert.Equal(hall.ViewX(4, 28, false, 0f), hall.ViewX(23, 28, true, 0f), 3);
        // What hangs in the sky comes to the middle and grows.
        var sky = hall.Sky.Value;
        Assert.Equal((17f, 1f), sky.After(0f));
        Assert.Equal((2f, 1.5f), sky.After(1f));
        Assert.Equal((2f, 1.5f), sky.After(3f));
        Assert.Null(pack.Halls.Single(h => h.Every == 0f).Sky);

        row["every"] = 40;
        Assert.Throws<InvalidDataException>(() => ExpeditionViewPack.Parse(manifest.ToString(), "darkestdungeon_4", "private-art"));
        (row["every"], row["sky"]) = (5, new JArray(6, 9.5));
        Assert.Throws<InvalidDataException>(() => ExpeditionViewPack.Parse(manifest.ToString(), "darkestdungeon_4", "private-art"));
    }

    [Fact]
    public void CorridorGaitUsesThePresentedFloorScaleAndRebasesWhenTheViewChanges()
    {
        const int seed = 91, corridor = 4, heading = 3, count = 6;
        const int paintedWidth = 4096, paintedHeight = 768;
        var manifest = Manifest("dd2_city");
        foreach (var entry in (JArray)manifest["corridors"]!)
        {
            entry["start"] = -14;
            entry["end"] = 14;
        }
        var pack = ExpeditionViewPack.Parse(manifest.ToString(), "dd2_city", "private-art");
        var scene = pack.Halls[1];
        var motion = new CorridorSceneMotion();
        float Painted(int tile) => CorridorSceneMotion.Camera(paintedWidth, paintedHeight, tile, count, false, 0);
        float Travel3D(int tile, float slide = 0) => scene.TravelPixels(tile, count, false, slide);

        Assert.Equal(0, motion.Sample(seed, corridor, heading, "paint.png", paintedWidth, paintedHeight, Painted(1)));
        Assert.InRange(motion.Sample(seed, corridor, heading, "paint.png", paintedWidth, paintedHeight, Painted(2)), 371.1f, 371.3f);
        double travelBeforeSwitch = motion.Travel;
        Assert.Equal(0, motion.Sample(seed, corridor, heading, scene.File, 0, 0, Travel3D(2)));
        Assert.Equal(travelBeforeSwitch, motion.Travel);
        Assert.InRange(motion.Sample(seed, corridor, heading, scene.File, 0, 0, Travel3D(3, 360)), 233.2f, 233.4f);
        Assert.InRange(motion.Sample(seed, corridor, heading, scene.File, 0, 0, Travel3D(3)), 233.2f, 233.4f);
        Assert.Equal(0, motion.Sample(seed, corridor, heading, scene.File, 0, 0, Travel3D(3)));
        Assert.InRange(motion.Sample(seed, corridor, heading, scene.File, 0, 0, Travel3D(2)), -466.8f, -466.5f);
        Assert.Equal(Travel3D(3), scene.TravelPixels(2, count, true, 0));
        Assert.Equal(0, motion.Sample(seed, corridor, heading, "paint.png", paintedWidth, paintedHeight, Painted(2)));
        Assert.Equal(0, Shown(pack, new Room()).TravelPixels(3, count, false, 720));
    }

    [Fact]
    public void HallAnchorsUseRenderedCameraUntilTheNextFrameCompletes()
    {
        const int count = 6;
        var scene = Pack().Halls[1];
        var view = new ExpeditionViewFrames();
        var exp = new ExpeditionState { RoomId = -1, CorridorId = 4 };
        float start = scene.ViewX(1, count, false, 0);
        float next = scene.ViewX(2, count, false, 0);
        float step = scene.TravelPixels(2, count, false, 0) - scene.TravelPixels(1, count, false, 0);

        Assert.True(view.Request(exp, start, 0));
        Assert.False(view.TryGetCompletedCamera(exp, out _, out _));
        view.Complete();
        Assert.True(view.Request(exp, next, 0));
        Assert.True(view.TryGetCompletedCamera(exp, out float x, out float focus));
        var previous = new ExpeditionViewPack.FloorFrame(scene, count, false, x, focus);
        view.Complete();
        Assert.True(view.TryGetCompletedCamera(exp, out x, out focus));
        var current = new ExpeditionViewPack.FloorFrame(scene, count, false, x, focus);

        Assert.Equal(1040 + step, previous.Project(1040, 2).X, 2);
        Assert.Equal(1040, current.Project(1040, 2).X, 2);
        Assert.Equal(step, previous.Door(true).X - current.Door(true).X, 2);
        Assert.Equal(step, previous.Door(false).X - current.Door(false).X, 2);
        var reverse = new ExpeditionViewPack.FloorFrame(scene, count, true, next, 0);
        Assert.Equal(current.Project(1040, 2).X, reverse.Project(1040, 3).X, 2);
        Assert.Equal(current.Door(true).X, reverse.Door(true).X, 2);
        Assert.Equal(current.Door(false).X, reverse.Door(false).X, 2);

        exp.CorridorId++;
        Assert.False(view.TryGetCompletedCamera(exp, out _, out _));
    }

    [Fact]
    public void HallFightWaitsForTheEncounterSquaresSettledFrame()
    {
        const int count = 6;
        var scene = Pack().Halls[1];
        var view = new ExpeditionViewFrames();
        var exp = new ExpeditionState { RoomId = -1, CorridorId = 4, TileIndex = 1 };
        view.Request(exp, scene.ViewX(1, count, false, 0), 0);
        view.Complete();
        Assert.True(view.ShowsSettledView(exp, scene, count, false, 0));

        // The party steps onto a fight square: the hall is the same, so the old frame still presents.
        exp.TileIndex = 2;
        Assert.True(view.CanPresent(exp));
        Assert.False(view.ShowsSettledView(exp, scene, count, false, 0));
        float midStep = CorridorSceneMotion.Slide(.1f, 1, 0);
        view.Request(exp, scene.ViewX(2, count, false, midStep), 0);
        view.Complete();
        Assert.False(view.ShowsSettledView(exp, scene, count, false, 0));
        float settled = CorridorSceneMotion.Slide(float.MaxValue, 1, 0);
        view.Request(exp, scene.ViewX(2, count, false, settled), 0);
        view.Complete();
        Assert.True(view.ShowsSettledView(exp, scene, count, false, settled));

        // A held walk keeps its carry after the fight, so the settled frame keeps it too.
        float carry = CorridorSceneMotion.Slide(float.MaxValue, 1, -.4f);
        Assert.False(view.ShowsSettledView(exp, scene, count, false, carry));
        view.Request(exp, scene.ViewX(2, count, false, carry), 0);
        view.Complete();
        Assert.True(view.ShowsSettledView(exp, scene, count, false, carry));

        // An inspection lens is never a fight backdrop; rooms have one fixed camera.
        view.Request(exp, scene.ViewX(2, count, false, carry), .5f);
        view.Complete();
        Assert.False(view.ShowsSettledView(exp, scene, count, false, carry));
        var room = new ExpeditionState { RoomId = 3, CorridorId = -1 };
        Assert.False(view.ShowsSettledView(room, scene, count, false, 0));
        view.Request(room, 0, 0);
        view.Complete();
        Assert.True(view.ShowsSettledView(room, scene, count, false, 123));
    }

    [Fact]
    public void HallProjectionKeepsDoorEndpointsAndAppliesInspectionPerspective()
    {
        const int count = 6;
        var scene = Pack().Halls[1];
        float farX = scene.ViewX(count - 1, count, false, 0);
        float reverseFarX = scene.ViewX(0, count, true, 0);
        var neutral = new ExpeditionViewPack.FloorFrame(scene, count, false, farX, 0);
        var reverseEnd = new ExpeditionViewPack.FloorFrame(scene, count, true, reverseFarX, 0);
        Assert.Equal(1680, neutral.Door(true).X, 2);
        Assert.Equal(1680, reverseEnd.Door(true).X, 2);
        var departure = new ExpeditionViewPack.FloorFrame(scene, count, false, scene.Start, 0);
        float firstHalfStep = scene.TravelPixels(0, count, false, 0);
        Assert.Equal(240 + firstHalfStep, departure.Door(false).X, 2);

        var inspected = new ExpeditionViewPack.FloorFrame(scene, count, false, farX, 1);
        Assert.Equal((600f, 0f), inspected.Project(600, count - 1));
        Assert.True(inspected.Project(1040, count - 1).X > neutral.Project(1040, count - 1).X);
        Assert.True(inspected.Door(true).X > neutral.Door(true).X);
        Assert.InRange(inspected.Door(true).FloorOffset, 9f, 10f);
        Assert.Equal(0, neutral.Door(true).FloorOffset);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(.5f)]
    [InlineData(1f)]
    public void FloorOffsetsMatchTheCameraBasisForNearAndFarAnchors(float focus)
    {
        const int count = 6, currentTile = 2;
        const float origin = CorridorSceneryLayout.Anchor;
        var scene = Pack().Halls[1];
        float cameraX = scene.ViewX(currentTile, count, false, 190);
        var frame = new ExpeditionViewPack.FloorFrame(scene, count, false, cameraX, focus);
        var offset = ExpeditionViewPack.EyeOffset(focus);
        var eye = new Vector3(offset.X, offset.Y, offset.Z);
        Vector3 forward = Vector3.Normalize(-eye);
        Vector3 right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, forward));
        Vector3 up = Vector3.Cross(forward, right);
        float pixelsPerUnit = CorridorSceneryLayout.ViewWidth / scene.Width;

        foreach (var (tile, anchor) in new[] { (0, 240f), (2, 1040f), (5, 1680f) })
        {
            float groundX = scene.ViewX(tile, count, false, 0) + (anchor - origin) / pixelsPerUnit;
            Vector3 fromEye = new Vector3(groundX - cameraX, 0, 0) - eye;
            float scale = pixelsPerUnit * eye.Length() / Vector3.Dot(fromEye, forward);
            var projected = frame.Project(anchor, tile);
            Assert.Equal(origin + Vector3.Dot(fromEye, right) * scale, projected.X, 2);
            Assert.Equal(-Vector3.Dot(fromEye, up) * scale, projected.FloorOffset, 2);
        }
    }

    [Fact]
    public void RoomCurioUsesRoomAnchorAndWaitsForTheInspectionFrameToComplete()
    {
        foreach (string region in CampaignRegions.Primary)
        {
            var manifest = Manifest(region);
            manifest["rooms"]![0]!["start"] = 7.5f;
            var pack = ExpeditionViewPack.Parse(manifest.ToString(), region, "private-art");
            var scene = Shown(pack, new Room { Content = RoomContent.GuardedCurio });
            var exp = new ExpeditionState { RoomId = 2 };
            var frames = new ExpeditionViewFrames();
            Assert.Equal(960f, scene.AnchorX);
            Assert.Equal(7.5f, scene.Start);

            Assert.True(frames.Request(exp, scene.Start, 0));
            Assert.False(frames.TryGetCompletedCamera(exp, out _, out _));
            frames.Complete();
            Assert.True(frames.Request(exp, scene.Start, 1));
            Assert.True(frames.TryGetCompletedCamera(exp, out float x, out float focus));
            var neutral = new ExpeditionViewPack.FloorFrame(scene, 0, false, x, focus);
            Assert.Equal((1040f, 0f), neutral.Project(1040));

            frames.Complete();
            Assert.True(frames.TryGetCompletedCamera(exp, out x, out focus));
            var inspected = new ExpeditionViewPack.FloorFrame(scene, 0, false, x, focus);
            Assert.Equal((scene.AnchorX, 0f), inspected.Project(scene.AnchorX));
            var curio = inspected.Project(1040);
            Assert.InRange(curio.X, 1040.05f, 1040.11f);
            Assert.InRange(curio.FloorOffset, .67f, .70f);

            exp.RoomId = 3;
            Assert.False(frames.TryGetCompletedCamera(exp, out _, out _));
        }
    }

    [Fact]
    public void SceneReadsSkipIntermediateRequestsDuringRapidTravel()
    {
        var pack = Pack();
        var first = pack.Halls[0];
        var passedRoom = Shown(pack, new Room());
        var latest = pack.Halls[1];
        var readFirst = new TaskCompletionSource<string>();
        var readLatest = new TaskCompletionSource<string>();
        var started = new List<ExpeditionViewPack.Scene>();
        var loader = new ExpeditionSceneRead<string>(scene =>
        {
            started.Add(scene);
            return scene == first ? readFirst.Task : readLatest.Task;
        });

        loader.Request(first);
        Assert.False(loader.TryTake(out _));
        for (int i = 0; i < 20; i++)
        {
            loader.Request(i % 2 == 0 ? passedRoom : latest);
            Assert.False(loader.TryTake(out _));
        }
        Assert.Equal(new[] { first }, started);

        readFirst.SetResult("expired hall");
        Assert.False(loader.TryTake(out _));
        Assert.Equal(new[] { first, latest }, started);
        readLatest.SetResult("current hall");
        Assert.True(loader.TryTake(out var content));
        Assert.Equal("current hall", content);
        Assert.False(loader.TryTake(out _));
    }

    [Fact]
    public void ResetDropsTheOldReadAndReloadsTheSameFileFromTheNewCatalog()
    {
        var expired = Pack().Halls[0];
        var current = Pack().Halls[0];
        Assert.Equal(expired.File, current.File);
        var oldRead = new TaskCompletionSource<string>();
        int calls = 0;
        var loader = new ExpeditionSceneRead<string>(scene =>
        {
            calls++;
            return scene == expired ? oldRead.Task : Task.FromResult<string>(null!);
        });

        loader.Request(expired);
        Assert.False(loader.TryTake(out _));
        loader.Request(null);
        Assert.False(loader.TryTake(out _));
        oldRead.SetException(new IOException("catalog no longer available"));
        Assert.False(loader.TryTake(out _));
        Assert.Equal(1, calls);

        loader.Request(current);
        Assert.False(loader.TryTake(out _));
        Assert.True(loader.TryTake(out var content));
        Assert.Null(content);
        Assert.False(loader.TryTake(out _));
        Assert.Equal(2, calls);
    }

    [Fact]
    public void StationaryShroudUsesOnlyTwelveWaterFramesPerSecond()
    {
        var frames = new ExpeditionViewFrames();
        var exp = new ExpeditionState { RoomId = -1, CorridorId = 4 };
        int redraws = 0;
        for (int i = 0; i < 120; i++)
        {
            if (!frames.Request(exp, 2.5f, .4f, ExpeditionWater.Frame(i / 120d))) continue;
            redraws++;
            frames.Complete();
        }
        Assert.Equal(12, redraws);
        Assert.True(frames.TryGetCompletedCamera(exp, out float x, out float focus));
        Assert.Equal(2.5f, x);
        Assert.Equal(.4f, focus);
        Assert.True(frames.Request(exp, 3.5f, .4f, ExpeditionWater.Frame(.95)));
    }

    [Fact]
    public void ShorelineMotionLoopsWithoutJumpingAndOnlyTargetsTheBakedSeaMaterial()
    {
        var sea = new GltfModel.MaterialInfo { Name = "shroud-water-bake", BaseColor = "sea.png" };
        Assert.True(ExpeditionWater.IsAnimated("dd2_coast", sea));
        Assert.False(ExpeditionWater.IsAnimated("dd2_city", sea));
        sea.Mask = true;
        Assert.False(ExpeditionWater.IsAnimated("dd2_coast", sea));
        sea.Mask = false;
        sea.Name = "shoreline-planks";
        Assert.False(ExpeditionWater.IsAnimated("dd2_coast", sea));

        Assert.Equal(0, ExpeditionWater.Frame(double.NaN));
        Assert.Equal(0, ExpeditionWater.Frame(30));
        Assert.Equal(ExpeditionWater.Frame(2.5), ExpeditionWater.Frame(32.5));
        var end = ExpeditionWater.Offset(ExpeditionWater.Frame(29.999));
        var start = ExpeditionWater.Offset(ExpeditionWater.Frame(30));
        Assert.InRange(Math.Abs(end.U - start.U), .001f, .002f);
        Assert.InRange(Math.Abs(end.V - start.V), 0f, .00001f);
        var quarter = ExpeditionWater.Offset(ExpeditionWater.Frame(7.5));
        Assert.InRange(quarter.U, .109f, .111f);
        Assert.InRange(quarter.V, .033f, .035f);
    }

    [Fact]
    public void MissingPrivatePackAndMissingRoleLeaveTheExistingBackdropEligible()
    {
        Assert.Null(ExpeditionViewPack.Load(null, "dd2_city"));
        Assert.Null(ExpeditionViewPack.Load("unused", "crypts"));
        var manifest = Manifest("dd2_city");
        ((JArray)manifest["rooms"]!).RemoveAt(2);
        var pack = ExpeditionViewPack.Parse(manifest.ToString(), "dd2_city", "private-art");
        Assert.Equal("vault.gltf", Path.GetFileName(Shown(pack, new Room { Content = RoomContent.Treasure }).File));
        ((JArray)manifest["rooms"]!).RemoveAt(0);
        pack = ExpeditionViewPack.Parse(manifest.ToString(), "dd2_city", "private-art");
        Assert.Null(Shown(pack, new Room { Content = RoomContent.Treasure }));
    }

    [Theory]
    [InlineData("file", "hall.obj")]
    [InlineData("start", "NaN")]
    [InlineData("width", "large")]
    public void RejectsInvalidSceneInputs(string key, string value)
    {
        var doc = Manifest("dd2_farm");
        doc["corridors"]![0]![key] = value;
        Assert.Throws<InvalidDataException>(() => ExpeditionViewPack.Parse(doc.ToString(), "dd2_farm", "private-art"));
        Assert.Throws<InvalidDataException>(() => ExpeditionViewPack.Parse(Manifest("dd2_city").ToString(), "dd2_farm", "private-art"));
    }
}
