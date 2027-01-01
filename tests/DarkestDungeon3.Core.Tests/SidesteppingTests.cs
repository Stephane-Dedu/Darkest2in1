using DarkestDungeon3.Core.Presentation;

namespace DarkestDungeon3.Core.Tests;

/// <summary>Somebody whom a blow misses steps out of its line and comes home, foot after foot.</summary>
public class SidesteppingTests
{
    private const float Wide = .62f, Frame = 1f / 120f;
    private static readonly Sidestepping Man = new(Wide), Beast = new(Wide, walks: false);
    private static readonly (JointKind Kind, int Along)[] Joints =
    {
        (JointKind.Root, 0), (JointKind.Spine, 0), (JointKind.Neck, 0), (JointKind.Head, 0), (JointKind.Arm, 0), (JointKind.Arm, 2), (JointKind.Arm, 4), (JointKind.Loose, 1), (JointKind.Soft, 2),
    };

    [Fact]
    public void They_are_out_of_the_line_before_the_blade_is_there()
    {
        Assert.Equal(0f, Man.Hips(0f).Away);
        Assert.True(Man.Hips(BlowRules.Swing).Away > Wide * .9f);
        Assert.InRange(Man.Hips(BlowRules.SidestepEnds).Away, -.015f, .015f);
    }

    [Fact]
    public void The_near_foot_goes_first_and_comes_back_last()
    {
        foreach (bool ahead in new[] { true, false }) Assert.Equal((0f, 0f, 0f), Man.Foot(ahead, 0f, .2f));
        Assert.True(Man.Foot(true, .05f, 0f).Away > .2f);
        Assert.Equal(0f, Man.Foot(false, .05f, 0f).Away);
        var (near, other) = (Man.Foot(true, .2f, 0f), Man.Foot(false, .2f, 0f));
        Assert.Equal((1f, Wide), (near.Way, near.Away));                     // both are out there, and on the ground
        Assert.Equal((1f, Wide), (other.Way, other.Away));
        Assert.Equal(0f, near.Up + other.Up);
        Assert.True(Man.Foot(false, .42f, 0f).Away < Wide * .15f);
        Assert.Equal(Wide, Man.Foot(true, .42f, 0f).Away);
        foreach (bool ahead in new[] { true, false }) Assert.InRange(Man.Foot(ahead, .7f, 0f).Away, -.001f, .001f);
    }

    [Fact]
    public void One_foot_is_on_the_ground_but_for_the_leap()
    {
        for (float t = .12f; t < 2f; t += Frame) Assert.True(Math.Min(Man.Foot(true, t, 0f).Up, Man.Foot(false, t, 0f).Up) < .021f, $"{t:0.000}");
    }

    [Fact]
    public void Nothing_jumps_and_nothing_stands_still()
    {
        foreach (var body in new[] { Man, Beast })
            foreach (var (kind, along) in Joints)
            {
                float lean = 0f, turn = 0f, come = 0f;
                for (float t = Frame; t < 2.4f; t += Frame)
                {
                    float l = body.Leans(kind, along, 1f, t), r = body.Turns(kind, 1f, t), c = body.Comes(kind, along, t, 0f);
                    Assert.InRange(l - lean, -4.2f, 4.2f);
                    Assert.InRange(r - turn, -8f, 8f);
                    Assert.InRange(c - come, -.02f, .30f);
                    (lean, turn, come) = (l, r, c);
                }
            }
        // For as long as DD2 holds its one pose they sway.
        float least = float.MaxValue, most = float.MinValue;
        for (float t = .8f; t < 2f; t += Frame) { float l = Man.Leans(JointKind.Spine, 0, 1f, t); least = Math.Min(least, l); most = Math.Max(most, l); }
        Assert.InRange(most - least, 2f, 8f);
    }

    [Fact]
    public void The_eyes_stay_with_the_enemy()
    {
        float trunk = Man.Turns(JointKind.Root, 1f, .2f) + Man.Turns(JointKind.Spine, 1f, .2f), head = Man.Turns(JointKind.Head, 1f, .2f);
        Assert.InRange(trunk, 20f, 32f);
        Assert.InRange(trunk + head, 8f, 18f);
    }

    [Fact]
    public void A_beast_leaps_with_all_its_feet()
    {
        Assert.Equal(Beast.Foot(true, .05f, 0f), Beast.Foot(false, .05f, 0f));
        Assert.Equal(0f, Beast.Hips(.16f).Down);
    }

    [Theory]
    [InlineData("club_smack", BlowKind.Blunt)]
    [InlineData("crushing_blow", BlowKind.Blunt)]
    [InlineData("shield_bash", BlowKind.Blunt)]
    [InlineData("spear_thrust", BlowKind.Stab)]
    [InlineData("spider_bite", BlowKind.Stab)]
    [InlineData("crossbow_shot", BlowKind.Shot)]
    [InlineData("cannon_boom", BlowKind.Shot)]
    [InlineData("brawler_claw", BlowKind.Cut)]
    [InlineData("fish_cutlass", BlowKind.Cut)]
    [InlineData("accusation", BlowKind.Force)]
    [InlineData("putrefying_breath", BlowKind.Force)]
    [InlineData(null, BlowKind.Force)]
    public void A_monsters_blow_is_known_by_its_name(string skill, BlowKind kind) => Assert.Equal(kind, BlowRules.OfMonster(skill));
}
