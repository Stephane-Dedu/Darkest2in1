using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Presentation;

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
        Assert.InRange(hit.X(Body) - calm.X(Body), .05f, .12f);         // and has not come back to where it stood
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

    // The rows of BossBend's tables: the floor, the breast and the head.
    private const int Floor = 0, Breast = 5, Head = 8;

    private static BossBend Blow(BlowKind kind, float until, int round = 1, bool let = false, float degrees = 10f)
    {
        var bend = new BossBend(0f);
        bend.Struck(0f, .05f, degrees, .07f, kind, round);
        for (float t = 0f; t <= until; t += 1f / 120f) bend.Step(t, 1f / 120f, let && t > 1f ? "idle" : "hurt", 0f, let && t > 1f);
        return bend;
    }

    // What a place does beside the throw that takes the whole of it.
    private static float Own(BlowKind kind, int row, float until) => Blow(kind, until).Across[row] - Blow(BlowKind.None, until).Across[row];

    [Theory]
    [InlineData(BlowKind.Cut)]
    [InlineData(BlowKind.Blunt)]
    [InlineData(BlowKind.Shot)]
    public void A_blow_takes_the_breast_first_and_the_head_whips_after_it(BlowKind kind)
    {
        Assert.InRange(Own(kind, Head, .06f), -.001f, .001f);                 // the weapon is still in the body
        Assert.True(Own(kind, Breast, .10f) > .04f);
        Assert.True(Own(kind, Head, .10f) < 0f);                              // it stays behind
        Assert.True(Own(kind, Head, .18f) > Own(kind, Breast, .18f) + .03f);  // and then goes past
        foreach (float t in new[] { .1f, .18f, .5f }) Assert.InRange(Own(kind, Floor, t), -.002f, .002f);
    }

    [Fact]
    public void Over_a_blade_in_the_belly_they_double_up()
    {
        Assert.True(Own(BlowKind.Stab, 4, .14f) > .05f);
        Assert.True(Own(BlowKind.Stab, Head, .18f) < -.05f);
    }

    [Fact]
    public void An_edge_takes_the_shoulders_along_and_leaves_the_feet()
    {
        var (there, other) = (Blow(BlowKind.Cut, .16f), Blow(BlowKind.Cut, .16f, round: -1));
        Assert.InRange(there.Turn[Head], .15f, .5f);
        Assert.Equal(-there.Turn[Head], other.Turn[Head], 4);
        Assert.Equal(0f, there.Turn[Floor]);
        Assert.True(Blow(BlowKind.Blunt, .16f).Turn[Head] < there.Turn[Head] * .5f);
        Assert.All(Blow(BlowKind.None, .16f).Turn, turn => Assert.Equal(0f, turn));
        foreach (var turn in Blow(BlowKind.Cut, .16f, degrees: 90f).Turn) Assert.InRange(turn, -.5f, .5f);      // however hard it is
        float across = 1f, up = 0f, deep = 0f;
        there.At(Head).Turn(ref across, ref up, ref deep);
        Assert.Equal(1f, across * across + up * up + deep * deep, 3);           // turned, and no longer for it
        Assert.InRange(-deep, .15f, .5f);
    }

    [Theory]
    [InlineData(BlowKind.Cut, 1.9f)]
    [InlineData(BlowKind.Blunt, 1.9f)]
    [InlineData(BlowKind.Stab, 1.9f)]
    [InlineData(BlowKind.Blunt, 3.3f)]
    public void Not_even_the_hardest_blow_draws_it_out(BlowKind kind, float tall)
    {
        // A critical blow that takes half of his life, as BossFigure hands it on.
        var (heights, degrees) = BlowRules.ThrowBoss(kind, .5f, crit: true, blocked: false, tall);
        var bend = new BossBend(0f);
        bend.Struck(0f, heights, degrees, .07f, kind);
        float most = 0f;
        for (float t = 0f; t <= 1.5f; t += 1f / 120f)
        {
            bend.Step(t, 1f / 120f, "hurt", 0f, false);
            most = Math.Max(most, Math.Abs(bend.At(Head).Across));
            // The breast, the neck and the head lie as far apart as ever, and what sits on them is as wide.
            for (int row = Breast; row < 10; row++)
            {
                var (low, high) = (bend.At(row), bend.At(row + 1));
                float apart = (float)Math.Sqrt(Math.Pow(high.Across - low.Across, 2) + Math.Pow(high.Rise - low.Rise, 2));
                Assert.InRange(apart / (BossBend.Tall / (BossBend.Heights - 1)), .97f, 1.03f);
            }
            Assert.InRange(bend.At(Floor).Rise, -1e-4f, 1e-4f);
        }
        Assert.InRange(most, .1f, .6f);           // of its own height
    }

    [Fact]
    public void A_blow_ends_where_it_began()
    {
        foreach (BlowKind kind in Enum.GetValues(typeof(BlowKind)))
        {
            var bend = Blow(kind, 3.6f, let: true);
            for (int row = 0; row < BossBend.Heights; row++)
            {
                Assert.InRange(bend.Across[row], -.02f, .02f);
                Assert.InRange(bend.Turn[row], -.002f, .002f);
            }
        }
    }
}
