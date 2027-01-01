using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class ReelingTests
{
    private static readonly BlowKind[] Kinds = { BlowKind.Cut, BlowKind.Stab, BlowKind.Blunt, BlowKind.Shot, BlowKind.Thrown, BlowKind.Force };
    private static readonly JointKind[] Joints = { JointKind.Root, JointKind.Spine, JointKind.Neck, JointKind.Head, JointKind.Arm, JointKind.Loose, JointKind.Soft };

    private static IEnumerable<Reeling> Blows() => from kind in Kinds from share in new[] { 0f, .2f, .5f, 1f } from crit in new[] { false, true } select new Reeling(kind, share, crit, blocked: false);

    [Fact]
    public void SomeHeroesHaveANameBeforeEveryBone()
    {
        Assert.Equal("MAA_", Reeling.PrefixOf(new[] { "MAA_SHJntGrp", "MAA_TrajectorySHJnt", "MAA_ROOTSHJnt", "MAA_l_Arm_ElbowSHJnt" }));
        Assert.Equal("", Reeling.PrefixOf(new[] { "TrajectorySHJnt", "ROOTSHJnt" }));
        Assert.Equal("", Reeling.PrefixOf(new[] { "Pelvis" }));
        Assert.Equal(JointKind.Still, Reeling.JointOf("MAA_l_Arm_ElbowSHJnt").Kind);
        foreach (string bone in new[] { "ROOTSHJnt", "l_Arm_ElbowSHJnt", "Spine_01SHJnt", "Head_TopSHJnt", "r_Leg_KneeSHJnt" })
            Assert.Equal(Reeling.JointOf(bone), Reeling.JointOf("pd_" + bone, "pd_"));
    }

    [Theory]
    [InlineData("ROOTSHJnt", JointKind.Root, 0)]
    [InlineData("Spine_01SHJnt", JointKind.Spine, 0)]
    [InlineData("spline_TopSHJnt", JointKind.Spine, 0)]
    [InlineData("Neck_01_01SHJnt", JointKind.Neck, 0)]
    [InlineData("Head_TopSHJnt", JointKind.Head, 0)]
    [InlineData("Head_JawEndSHJnt", JointKind.Still, 0)]
    [InlineData("l_Arm_ShoulderSHJnt", JointKind.Arm, 1)]
    [InlineData("r_arm_WristSHJnt", JointKind.Arm, 3)]
    [InlineData("r_Prop_AuxSHJnt", JointKind.Arm, 4)]
    [InlineData("l_Arm_Lower_Curve1_AuxSHJnt", JointKind.Still, 0)]
    [InlineData("l_Leg_KneeSHJnt", JointKind.Leg, 0)]
    [InlineData("r_MidFrontLeg_WristSHJnt", JointKind.Leg, 0)]
    [InlineData("cloak_b_01_03SHJnt", JointKind.Loose, 2)]
    [InlineData("r_ear_01_01SHJnt", JointKind.Loose, 0)]
    [InlineData("tongue_01_04SHJnt", JointKind.Loose, 3)]
    [InlineData("l_Finger_02_02SHJnt", JointKind.Still, 0)]
    [InlineData("l_ShoulderArmor_AuxSHJnt", JointKind.Still, 0)]
    [InlineData("l_Shoulder_Twist_AuxSHJnt", JointKind.Still, 0)]
    [InlineData("growth_a_02_02SHJnt", JointKind.Loose, 1)]
    [InlineData("VFX_Blood_trail_01", JointKind.Still, 0)]
    [InlineData("", JointKind.Still, 0)]
    [InlineData(null, JointKind.Still, 0)]
    public void ABoneIsKnownByItsName(string? bone, JointKind kind, int along) => Assert.Equal((kind, along), Reeling.JointOf(bone));

    [Theory]
    [InlineData("growth_03_AuxSHJnt")]
    [InlineData("l_ShoulderCloth_AuxSHJnt")]
    [InlineData("BodyGrass_11_AuxSHJnt")]
    public void WhatGrowsOrHangsOnAHelperBoneIsSoft(string bone)
    {
        var (kind, number) = Reeling.JointOf(bone);
        Assert.Equal(JointKind.Soft, kind);
        Assert.InRange(number, 0, 3);
    }

    [Fact]
    public void ABodyIsAtRestBeforeAndADeadOneAfter()
    {
        foreach (var blow in Blows()) AtRest(blow, 0f);
        foreach (var kind in Kinds)
        {
            var kills = new Reeling(kind, .5f, crit: true, blocked: false, dies: true);
            AtRest(kills, 0f);
            AtRest(kills, kills.Ends);
            AtRest(kills, 3f);
        }
    }

    private static void AtRest(Reeling blow, float t)
    {
        foreach (var joint in Joints)
            for (int along = 0; along < 5; along++)
            {
                Assert.Equal(0f, blow.Leans(joint, along, 1f, t), 3);
                Assert.Equal(0f, blow.Turns(joint, 1f, t), 3);
            }
        Assert.Equal((0f, 0f), blow.Hips(t));
        foreach (bool hind in new[] { false, true }) Assert.Equal((t <= 0f ? 0f : 1f, 0f, 0f), blow.Foot(hind, t, .3f));
    }

    [Fact]
    public void NothingJumps()
    {
        const float frame = 1f / 240f, stands = .07f;
        foreach (var blow in Blows())
            for (float t = 0f; t < 2.4f; t += frame)
            {
                foreach (var joint in Joints)
                {
                    Assert.True(Math.Abs(blow.Leans(joint, 2, 1f, t + frame) - blow.Leans(joint, 2, 1f, t)) < 8f, $"{blow.Kind} {joint} at {t}");
                    Assert.True(Math.Abs(blow.Turns(joint, 1f, t + frame) - blow.Turns(joint, 1f, t)) < 8f, $"{blow.Kind} {joint} at {t}");
                    // the weapon may throw them at once; from then on every joint goes softly
                    if (t > .2f) Assert.True(Math.Abs(blow.Comes(joint, 2, t + frame, stands) - blow.Comes(joint, 2, t, stands)) < .02f, $"{blow.Kind} {joint} at {t}");
                }
                var (now, next) = (blow.Hips(t), blow.Hips(t + frame));
                Assert.InRange(next.Away - now.Away, -.04f, .04f);
                foreach (bool hind in new[] { false, true })
                {
                    var (foot, goes) = (blow.Foot(hind, t, .3f), blow.Foot(hind, t + frame, .3f));
                    Assert.True(foot.Up >= 0f && Math.Abs(goes.Up - foot.Up) < .02f && Math.Abs(goes.Way - foot.Way) < .1f, $"{blow.Kind} foot at {t}");
                }
            }
        Assert.Equal((0f, 1f), (Reeling.Rises(0f), Reeling.Rises(Reeling.Takes)));
    }

    private static float Peak(Func<float, float> of) => Enumerable.Range(0, 60).Select(i => i / 200f).OrderByDescending(of).First();

    [Fact]
    public void TheHeadComesAfterTheChestAndNodsFirst()
    {
        var blow = new Reeling(BlowKind.Blunt, .3f, crit: false, blocked: false);
        float Of(JointKind joint, int along, float t) => blow.Leans(joint, along, 1f, t);
        Assert.True(Peak(t => Of(JointKind.Head, 0, t)) > Peak(t => Of(JointKind.Spine, 0, t)) + .03f);
        Assert.True(Of(JointKind.Head, 0, .03f) < 0f);
        // hand after shoulder, the end of a cloak last
        Assert.True(Peak(t => Of(JointKind.Arm, 3, t)) > Peak(t => Of(JointKind.Arm, 1, t)));
        Assert.True(Peak(t => Of(JointKind.Loose, 3, t)) > Peak(t => Of(JointKind.Arm, 3, t)));
    }

    [Fact]
    public void AnEdgeTurnsAPointFoldsAClubBendsTheKnees()
    {
        var by = Kinds.ToDictionary(kind => kind, kind => new Reeling(kind, .3f, crit: false, blocked: false));
        float Leans(BlowKind kind) => by[kind].Leans(JointKind.Spine, 0, 1f, .06f);
        Assert.True(Leans(BlowKind.Stab) < 0f);
        Assert.All(Kinds.Where(kind => kind != BlowKind.Stab), kind => Assert.True(Leans(kind) > 0f));
        Assert.Equal(BlowKind.Cut, Kinds.OrderByDescending(kind => by[kind].Turns(JointKind.Spine, 1f, .06f)).First());
        Assert.Equal(BlowKind.Blunt, Kinds.OrderByDescending(kind => by[kind].Hips(.06f).Down).First());
        Assert.True(by[BlowKind.Stab].Hips(.06f).Away > 0f);      // the belly gives way, the head comes forward
    }

    [Fact]
    public void FeetStepToWhereDd2PutsThem()
    {
        var light = new Reeling(BlowKind.Cut, .2f, crit: false, blocked: false);
        Assert.False(light.Staggers);
        // one after the other, off the ground on the way, and then they stay
        Assert.True(light.Foot(true, .1f, .4f).Way > .8f && light.Foot(false, .1f, .4f).Way == 0f);
        Assert.True(light.Foot(true, .07f, .4f).Up > .05f && light.Foot(false, .16f, .4f).Up > .05f);
        for (float t = .3f; t < 2f; t += .02f) Assert.Equal((1f, 0f, 0f), light.Foot(true, t, .4f));
        // who hardly moves them does not lift them
        for (float t = 0f; t < 1f; t += .02f) Assert.Equal(0f, light.Foot(true, t, .02f).Up);
        // a beast on four legs and a dying man do not step
        foreach (var other in new[] { new Reeling(BlowKind.Blunt, 1f, true, false, walks: false), new Reeling(BlowKind.Blunt, 1f, true, false, dies: true) })
            for (float t = 0f; t < 1f; t += .02f) Assert.Equal((0f, 0f), (other.Foot(true, t, .4f).Away, other.Foot(true, t, .4f).Up));
    }

    [Fact]
    public void AHardBlowCostsAStepBack()
    {
        Assert.False(new Reeling(BlowKind.Blunt, 1f, crit: true, blocked: true).Staggers);
        Assert.False(new Reeling(BlowKind.Blunt, 1f, crit: true, blocked: false, walks: false).Staggers);
        Assert.False(new Reeling(BlowKind.Shot, 1f, crit: true, blocked: false).Staggers);
        var hard = new Reeling(BlowKind.Blunt, .5f, crit: true, blocked: false);
        Assert.True(hard.Staggers);
        Assert.True(hard.Foot(true, .12f, 0f).Away > .8f * hard.Step && hard.Foot(false, .10f, 0f).Away == 0f);
        Assert.Equal(hard.Step, hard.Foot(false, .4f, 0f).Away, 3);
        Assert.Equal((hard.Step, 0f), (hard.Foot(true, .4f, 0f).Away, hard.Foot(true, .4f, 0f).Up));
        Assert.InRange(hard.Step, .1f, .25f);
    }

    [Fact]
    public void LimbsComeIntoDd2sPoseLastAndALittleTooFar()
    {
        const float stands = .07f;
        var blow = new Reeling(BlowKind.Cut, .3f, crit: false, blocked: false);
        foreach (var joint in Joints.Append(JointKind.Still).Append(JointKind.Leg))
        {
            Assert.Equal(0f, blow.Comes(joint, 2, -.01f, stands));
            for (float t = 0f; t < 2f; t += .005f) Assert.InRange(blow.Comes(joint, 4, t, stands), 0f, 1.13f);
            Assert.True(blow.Comes(joint, 2, stands * .9f, stands) < .3f);     // the weapon is still in them
        }
        Assert.True(blow.Comes(JointKind.Arm, 3, .11f, stands) < blow.Comes(JointKind.Spine, 0, .11f, stands));
        Assert.True(blow.Comes(JointKind.Arm, 3, .27f, stands) > 1.05f);
    }

    [Fact]
    public void TheyGatherThemselvesAndNeverStandStill()
    {
        const float stands = .07f;
        var blow = new Reeling(BlowKind.Cut, .3f, crit: false, blocked: false);
        foreach (var joint in Joints.Append(JointKind.Still))
        {
            Assert.True(blow.Comes(joint, 0, .2f, stands) > .99f);
            Assert.InRange(blow.Comes(joint, 0, 1.1f, stands), .5f, .65f);
            Assert.Equal(1f, new Reeling(BlowKind.Cut, .3f, false, false, dies: true).Comes(joint, 0, 1.1f, stands), 3);
        }
        // towards the enemy first, and back
        Assert.True(blow.Leans(JointKind.Spine, 0, 1f, .6f) < -.5f && blow.Leans(JointKind.Spine, 0, 1f, 1.15f) > .5f);
        Assert.Equal(0f, new Reeling(BlowKind.Cut, .3f, false, false, dies: true).Leans(JointKind.Spine, 0, 1f, 1.15f), 3);
    }

    [Fact]
    public void ABlockTakesTheForceOutOfIt() =>
        Assert.True(new Reeling(BlowKind.Blunt, .3f, false, blocked: true).Force < .5f * new Reeling(BlowKind.Blunt, .3f, false, blocked: false).Force);
}
