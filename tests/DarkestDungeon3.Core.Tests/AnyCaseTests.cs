using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using FsCheck;
using FsCheck.Fluent;

namespace DarkestDungeon3.Core.Tests;

/// <summary>
/// Rules that hold in every case, tried on cases nobody thought of. FsCheck makes them up, and when one breaks a rule it
/// looks for the smallest that still does and names it in the message ("Falsifiable, after ... (Shrunk: ...)").
/// None of these needs a game installed.
/// </summary>
public class AnyCaseTests
{
    // A case is a seed and a handful of knobs. What is missing counts as 0, so a shorter list is a simpler case.
    private static int Knob(byte[] knobs, int at, int most) => at < knobs.Length ? knobs[at] % (most + 1) : 0;

    private static MapGenParams Quest(byte[] k)
    {
        IntRange Some(int at, int most) => new(Knob(k, at, most), Knob(k, at, most) + Knob(k, at + 1, 3));
        return new MapGenParams
        {
            Dungeon = "crypts", Size = "short", QuestType = Knob(k, 0, 1) == 1 ? "kill_boss" : "explore",
            GridWidth = 2 + Knob(k, 1, 6), GridHeight = 1 + Knob(k, 2, 6), BaseRooms = Knob(k, 3, 40), BaseCorridors = Knob(k, 4, 60),
            Spacing = Knob(k, 5, 7), Connectivity = Knob(k, 6, 10) / 10f, NudgeSpan = Some(7, 5),
            HallBattle = Some(9, 20), HallTrap = Some(11, 12), HallObstacle = Some(13, 12), HallCurio = Some(15, 20), HallHunger = Some(17, 6),
            TotalRoomBattles = Some(19, 12), RoomGuardedTreasure = Some(21, 6), RoomGuardedCurio = Some(23, 6), RoomTreasure = Some(25, 6), RoomCurio = Some(27, 6),
        };
    }

    [Fact]
    public void Any_dungeon_can_be_walked_from_end_to_end() => Prop.ForAll<int, byte[]>((seed, knobs) =>
    {
        var quest = Quest(knobs);
        var map = MapGenerator.Generate(quest, seed);

        Assert.True(map.Rooms.Count >= 2);
        Assert.DoesNotContain(-1, map.Distances(map.EntranceRoomId));
        Assert.Equal(RoomContent.Entrance, map.Room(map.EntranceRoomId).Content);

        // Nothing lies on anything else, and there is a hall between any two rooms.
        var squares = new HashSet<(int, int)>();
        foreach (var room in map.Rooms) Assert.True(squares.Add((room.X, room.Y)), $"two rooms at {room.X}, {room.Y}");
        foreach (var hall in map.Corridors)
        {
            Assert.NotEmpty(hall.Tiles);
            var (at, to) = (map.Room(hall.RoomA), map.Room(hall.RoomB));
            var (x, y) = (at.X, at.Y);
            foreach (var tile in hall.Tiles)
            {
                Assert.True(squares.Add((tile.X, tile.Y)), $"two things at {tile.X}, {tile.Y}");
                Assert.Equal(1, Math.Abs(tile.X - x) + Math.Abs(tile.Y - y));       // one step at a time
                (x, y) = (tile.X, tile.Y);
            }
            Assert.Equal(1, Math.Abs(to.X - x) + Math.Abs(to.Y - y));
        }
        if (quest.QuestType == "kill_boss")
        {
            Assert.NotEqual(map.EntranceRoomId, map.BossRoomId);
            Assert.Equal(RoomContent.Boss, map.Room(map.BossRoomId).Content);
        }
    }).QuickCheckThrowOnFailure();

    [Fact]
    public void A_saved_seed_gives_the_same_dungeon_again() => Prop.ForAll<int, byte[]>((seed, knobs) =>
    {
        static string Drawn(DungeonMap map) => string.Join(";", map.Rooms.Select(r => $"{r.X},{r.Y},{r.Content},{r.CurioId}"))
            + "|" + string.Join(";", map.AllTiles.Select(t => $"{t.X},{t.Y},{t.Content},{t.ContentId}"));
        Assert.Equal(Drawn(MapGenerator.Generate(Quest(knobs), seed)), Drawn(MapGenerator.Generate(Quest(knobs), seed)));
    }).QuickCheckThrowOnFailure();

    // ---- the private 3D figures ----

    private static byte[] Figure(int vertices = 3, int triangles = 1)
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        writer.Write("DD3P"u8);
        foreach (uint head in new[] { 1u, (uint)vertices, (uint)triangles, 13u }) writer.Write(head);
        for (int i = 0; i < vertices * 2; i++) writer.Write(.5f);
        for (int i = 0; i < triangles * 3; i++) writer.Write((ushort)(i % vertices));
        for (int pose = 0; pose < 13; pose++)
            for (int i = 0; i < vertices; i++)
                foreach (float f in new[] { pose * .05f * i, .3f * i, 0f }) writer.Write(f);
        return buffer.ToArray();
    }

    [Fact]
    public void A_damaged_figure_is_refused_and_never_crashes_a_fight() => Prop.ForAll<int, byte[], byte>((at, damage, cut) =>
    {
        var file = Figure();
        for (int i = 0; i < damage.Length; i++) file[(int)((uint)(at + i) % (uint)file.Length)] = damage[i];
        if (cut % 3 == 0) file = file.Take(file.Length * cut / 255).ToArray();
        try
        {
            var motion = BossMotion.Read(new MemoryStream(file));
            // What is let through can be drawn.
            Assert.All(motion.Indices, i => Assert.InRange(i, 0, motion.UV.Length / 2 - 1));
            Assert.All(motion.Poses, pose => Assert.All(pose, f => Assert.True(float.IsFinite(f))));
        }
        catch (InvalidDataException) { }                                            // the one way it may say no
    }).QuickCheckThrowOnFailure();

    private static readonly string[] Deeds = { "idle", "ready_melee", "ready_special", "melee", "special", "hurt", "dodge", "death", "something else" };

    [Fact]
    public void Whatever_happens_to_a_figure_it_holds_together_and_comes_home() => Prop.ForAll<byte[]>(orders =>
    {
        var life = new BossLife(BossMotion.Read(new MemoryStream(Figure(6, 2))), .3f);
        var places = new float[18];
        float now = 0f;
        void Play(float seconds)
        {
            for (float end = now + seconds; now < end; now += 1f / 30f)
            {
                life.Step(now);
                life.Shape(0, 6, places);
                Assert.All(places, f => Assert.True(float.IsFinite(f) && Math.Abs(f) < 12f, $"a corner at {f}, {now:0.00} s"));
            }
        }
        foreach (byte order in orders)
        {
            int what = order % 12;
            if (what < Deeds.Length) life.Act(Deeds[what], now);
            else if (what == 9) life.LetGo(now);
            else if (what == 10) life.Struck(now, order / 512f, order / 8f, order / 2000f);
            else life.Reset();
            Play(order / 255f);                                                     // the next may come before this one is over
        }
        // Its breath runs from the moment it comes to rest. A last deed makes sure that is now, also where it was at rest already.
        life.Act("hurt", now);
        Play(.1f);
        float rests = now;
        life.Act("idle", rests);
        Play(3f);
        var rest = new BossLife(BossMotion.Read(new MemoryStream(Figure(6, 2))), .3f);
        rest.Act("idle", rests);
        var home = new float[18];
        for (float t = rests; t < now; t += 1f / 30f) rest.Step(t);
        rest.Shape(0, 6, home);
        for (int i = 0; i < 18; i++) Assert.InRange(places[i] - home[i], -.08f, .08f);
    }).QuickCheckThrowOnFailure();
}
