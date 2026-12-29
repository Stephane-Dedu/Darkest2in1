using DarkestDungeon3.Core.Dd1;

namespace DarkestDungeon3.Core.Tests;

/// <summary>How a boss mesh moves: when its blow is there, that it never jumps, and that it comes home.</summary>
public class BossLifeTests
{
    private const float Frame = 1f / 120f;
    private const int Foot = 0, Body = 1, Hand = 2;

    // A foot that stands still, a body, and a hand that goes far. In every pose x tells which pose it is.
    private static BossMotion Mesh()
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        writer.Write("DD3P"u8);
        foreach (uint head in new[] { 1u, 3u, 1u, 13u }) writer.Write(head);
        for (int i = 0; i < 6; i++) writer.Write(.5f);
        foreach (ushort index in new ushort[] { 0, 1, 2 }) writer.Write(index);
        for (int pose = 0; pose < 13; pose++)
            foreach (float f in new[] { 0f, 0f, 0f, pose * .02f, .6f, 0f, pose * .1f, .6f, 0f }) writer.Write(f);
        buffer.Position = 0;
        return BossMotion.Read(buffer);
    }

    private sealed class Film
    {
        public readonly BossLife Life = new(Mesh());
        public readonly float[] At = new float[9];
        public float Now, Fastest;

        public Film Play(float seconds)
        {
            for (float end = Now + seconds; Now < end; Now += Frame)
            {
                float before = At[Hand * 3];
                Life.Step(Now);
                Life.Shape(0, 3, At);
                if (Now > 0f) Fastest = Math.Max(Fastest, Math.Abs(At[Hand * 3] - before));
            }
            return this;
        }

        public Film Do(string action) { Life.Act(action, Now); return this; }
        public float X(int corner) => At[corner * 3];
    }

    [Fact]
    public void A_blow_is_there_with_the_camera_and_waits_until_it_leaves()
    {
        var film = new Film().Do("ready_melee").Play(1f);
        Assert.InRange(film.X(Body), .032f, .05f);             // drawn back, pose 2
        film.Do("melee").Play(.13f);
        Assert.InRange(film.X(Hand), .36f, .46f);              // in the body, pose 4
        film.Play(1.2f);
        Assert.InRange(film.X(Hand), .44f, .54f);              // through it, pose 5, for as long as nobody lets go
        film.Life.LetGo(film.Now);
        film.Play(BossLife.Returns);
        Assert.InRange(film.X(Hand), -.06f, .06f);
    }

    [Fact]
    public void Letting_go_too_early_does_not_cut_the_blow_short()
    {
        var film = new Film().Do("melee");
        film.Life.LetGo(film.Now);
        film.Play(.3f);
        Assert.InRange(film.X(Hand), .38f, .56f);
        film.Play(1.2f);
        Assert.InRange(film.X(Hand), -.06f, .06f);
    }

    [Fact]
    public void The_hand_comes_after_the_body()
    {
        var film = new Film().Do("ready_special").Play(.12f);
        Assert.True(film.X(Hand) / .1f < film.X(Body) / .02f - .3f);
    }

    [Fact]
    public void Nothing_jumps_when_one_movement_breaks_off_another()
    {
        var film = new Film().Play(.7f);
        foreach (var action in new[] { "ready_melee", "hurt", "ready_special", "idle", "dodge", "hurt", "idle", "ready_melee" })
        {
            film.Do(action);
            film.Fastest = 0f;
            film.Play(.07f);
            // At a jump the hand would cross up to a whole unit in one frame.
            Assert.True(film.Fastest < .2f, $"{action}: {film.Fastest}");
        }
    }

    [Fact]
    public void Whoever_is_struck_is_thrown_away_from_the_heroes_and_stays_bent()
    {
        Film Hit(bool thrown)
        {
            var film = new Film().Play(.5f).Do("hurt");
            if (thrown) film.Life.Struck(film.Now, .1f, 10f, .07f);
            return film;
        }
        var (hit, calm) = (Hit(true).Play(.05f), Hit(false).Play(.05f));
        Assert.InRange(hit.X(Body) - calm.X(Body), -.01f, .01f);        // the weapon is still in it
        hit.Play(.08f); calm.Play(.08f);
        Assert.True(hit.X(Body) - calm.X(Body) > .08f);
        Assert.True(hit.X(Foot) - calm.X(Foot) < hit.X(Body) - calm.X(Body));
        hit.Play(1f); calm.Play(1f);
        Assert.InRange(hit.X(Body) - calm.X(Body), .02f, .08f);
        hit.Life.LetGo(hit.Now);
        hit.Play(1.5f);
        Assert.InRange(hit.X(Body), -.02f, .03f);
    }

    [Fact]
    public void The_fallen_stay_down_and_the_reset_ones_stand()
    {
        var film = new Film().Do("death").Play(1.7f);
        Assert.InRange(film.X(Hand), 1.19f, 1.21f);
        film.Play(3f);
        Assert.InRange(film.X(Hand), 1.19f, 1.21f);
        film.Life.Reset();
        film.Play(.02f);
        Assert.InRange(film.X(Hand), -.03f, .03f);
    }

    [Fact]
    public void Breathing_never_leaves_the_rest_far_behind_and_an_unknown_action_is_rest()
    {
        var film = new Film().Do("no such thing");
        for (int i = 0; i < 40; i++)
        {
            film.Play(.5f);
            Assert.InRange(film.X(Hand), -.05f, .25f);
        }
    }

    [Fact]
    public void A_frame_makes_no_garbage()
    {
        var film = new Film();
        var actions = new[] { "idle", "ready_melee", "melee", "hurt", "special", "death" };
        foreach (var action in actions) { film.Do(action); film.Life.Struck(film.Now, .1f, 5f, .05f); film.Play(.2f); }
        long before = GC.GetAllocatedBytesForCurrentThread();
        foreach (var action in actions) film.Do(action).Play(.5f);
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 512);
    }
}
