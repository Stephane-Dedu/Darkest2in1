using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class BlowRulesTests
{
    [Theory]
    [InlineData("hwm_wicked_slice", BlowKind.Cut)]
    [InlineData("hwm_wicked_slice_u", BlowKind.Cut)]
    [InlineData("hwm_pistol_shot_p2", BlowKind.Shot)]
    [InlineData("hwm_pistol_shot_p2_u", BlowKind.Shot)]
    [InlineData("hwm_take_aim", BlowKind.None)]
    [InlineData("hwm_move", BlowKind.None)]
    [InlineData("pd_noxious_blast_u", BlowKind.Thrown)]
    [InlineData("pd_battlefield_medicine", BlowKind.None)]
    [InlineData("gr_lunge_p3_u", BlowKind.Stab)]
    [InlineData("maa_bellow_p1", BlowKind.Force)]
    [InlineData("bh_uppercut_u", BlowKind.Blunt)]
    [InlineData("", BlowKind.None)]
    [InlineData(null, BlowKind.None)]
    public void EverySkillOfTheHeroStrikesInItsOwnWay(string skill, BlowKind kind) => Assert.Equal(kind, BlowRules.KindOf(skill));

    [Fact]
    public void ABallFliesForAFewFrames()
    {
        Assert.InRange(BlowRules.Flies(.5f), .049f, .051f);
        Assert.InRange(BlowRules.Flies(3f), .08f, .095f);
        Assert.InRange(BlowRules.Flies(30f), .119f, .121f);
        // A hand throws less hard than a pistol does.
        Assert.True(BlowRules.Flies(3f, BlowKind.Thrown) > BlowRules.Flies(3f));
        Assert.InRange(BlowRules.Flies(30f, BlowKind.Thrown), .139f, .141f);
    }

    private static readonly string[] Heroes = { "hwm", "gr", "pd", "maa", "hel", "lep", "occ", "run", "jes", "ves", "flg", "cru", "dul", "abm", "bh" };

    [Fact]
    public void EveryHeroStrikesAndEveryBlowIsSomebodys()
    {
        var by = BlowRules.All.ToLookup(entry => entry.Key.Substring(0, entry.Key.IndexOf('_')));
        Assert.Equal(Heroes.OrderBy(hero => hero), by.Select(group => group.Key).OrderBy(hero => hero));
        foreach (var hero in by) Assert.True(hero.Count() >= 5, hero.Key);
        Assert.All(BlowRules.All, entry => Assert.NotEqual(BlowKind.None, entry.Value.Kind));
        // The same on every path, and mastered.
        Assert.All(BlowRules.All, entry => Assert.Equal(entry.Value.Kind, BlowRules.KindOf(entry.Key + "_p2_u")));
    }

    [Fact]
    public void ABorrowedGestureIsSeenAsItsOwners()
    {
        Assert.Equal(BlowKind.Cut, BlowRules.KindOf(VilhelmKit.Skills.Single(skill => skill.Key == "slash").Id));
        Assert.Equal(BlowKind.None, BlowRules.KindOf(VilhelmKit.Skills.Single(skill => skill.Key == "heal").Id));
        // The Hellion's hack is hers to look at, but what she holds is a spear.
        Assert.Equal(BlowKind.Stab, BlowRules.KindOf(Dd1SkillToDd2.GeneratedId("hel_wicked_hack", "shieldbreaker", "pierce")));
        Assert.Equal(BlowKind.None, BlowRules.KindOf(Dd1SkillToDd2.GeneratedId("hel_adrenaline_rush", "shieldbreaker", "serpent_sway")));
    }

    [Fact]
    public void WhatFliesHasAPicture()
    {
        foreach (var entry in BlowRules.All)
        {
            var blow = entry.Value;
            Assert.Equal(BlowRules.Flies(blow.Kind), blow.Flies != null);
            Assert.True(blow.Count >= 1 && (blow.Count == 1 || blow.Apart > 0f), entry.Key);
            if (blow.Flies == null) continue;
            Assert.True(File.Exists(Path.Combine(System.AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "blows", blow.Flies + ".png")), blow.Flies);
            if (blow.Flies == "ball") continue;
            var (size, length, turns, _) = BlowRules.Looks(blow.Flies);
            Assert.InRange(size, .04f, .5f);
            Assert.True(length > 0f != turns > 0f, blow.Flies);      // it points the way it goes, or turns over and over
        }
    }

    [Theory]
    [InlineData("msh_highwayman_wpn_blade_rogue", true)]
    [InlineData("msh_grave_robber_wpn_pickaxe", true)]
    [InlineData("msh_bounty_hunter_wpn_hook", true)]
    [InlineData("msh_abomination_human_wpn_shackles_fiend", true)]
    [InlineData("msh_highwayman_wpn_pistol", false)]        // it is no club
    [InlineData("msh_runaway_wpn_molotovs", false)]
    [InlineData("msh_jester_wpn_lute", false)]
    [InlineData("msh_leper_body", false)]
    [InlineData(null, false)]
    public void AWeaponIsToldByItsName(string mesh, bool weapon) => Assert.Equal(weapon, BlowRules.IsWeapon(mesh));

    [Theory]
    [InlineData("l_Arm_WristSHJnt", true, true)]
    [InlineData("MAA_l_Finger_01_02SHJnt", true, true)]
    [InlineData("l_Hand_02_01SHJnt", true, true)]
    [InlineData("r_Leg_AnkleSHJnt", true, false)]
    [InlineData("r_Leg_BallSHJnt", true, false)]
    [InlineData("Spine_01SHJnt", false, false)]
    [InlineData(null, false, false)]
    public void AFistAndAFootAreToldByTheirBones(string bone, bool limb, bool hand)
    {
        Assert.Equal(limb, BlowRules.IsLimb(bone));
        Assert.Equal(hand, BlowRules.IsLimb(bone, hands: true));
    }

    [Fact]
    public void ABodyIsThrownAndComesHome()
    {
        Assert.Equal(0f, BlowRules.Thrown(-1f));
        Assert.Equal(0f, BlowRules.Thrown(0f));
        Assert.Equal(0f, BlowRules.Thrown(5f));
        var path = Enumerable.Range(0, 60).Select(i => BlowRules.Thrown(i / 120f)).ToList();
        Assert.InRange(path.Max(), .95f, 1f);
        Assert.InRange(path.Min(), -.35f, 0f);
        Assert.True(path.IndexOf(path.Max()) <= 6);            // at once
        for (int i = 1; i < path.Count; i++) Assert.True(System.Math.Abs(path[i] - path[i - 1]) < .35f);
    }

    [Fact]
    public void AHeavierBlowThrowsFartherAndAShieldTakesMostOfIt()
    {
        var light = BlowRules.Throw(BlowKind.Cut, .05f, crit: false, blocked: false);
        var heavy = BlowRules.Throw(BlowKind.Cut, .5f, crit: false, blocked: false);
        var crit = BlowRules.Throw(BlowKind.Cut, .5f, crit: true, blocked: false);
        var blocked = BlowRules.Throw(BlowKind.Cut, .5f, crit: false, blocked: true);
        Assert.True(light.Units < heavy.Units && heavy.Units < crit.Units && blocked.Units < light.Units * 1.4f);
        Assert.InRange(crit.Units, .2f, .45f);
        Assert.Equal((0f, 0f), BlowRules.Throw(BlowKind.None, 1f, true, false));
        Assert.True(BlowRules.Stands(BlowKind.Cut, crit: true, kill: false) > BlowRules.Stands(BlowKind.Cut, crit: false, kill: false));
        Assert.True(BlowRules.Stands(BlowKind.Cut, crit: true, kill: true) < .15f);     // a breath, not a pause
    }

    [Fact]
    public void ABossIsSeenToTakeABlowThatIsATenthOfHisLife()
    {
        const float tall = 2.85f;
        var hit = BlowRules.ThrowBoss(BlowKind.Cut, .1f, crit: false, blocked: false, tall);
        Assert.InRange(hit.Heights * tall, .2f, .3f);          // as far as a hand is long, in a picture four men wide
        Assert.InRange(hit.Degrees, 4f, 7f);
        var crit = BlowRules.ThrowBoss(BlowKind.Cut, .2f, crit: true, blocked: false, tall);
        Assert.True(crit.Heights > hit.Heights * 1.4f && crit.Degrees > hit.Degrees * 1.4f);
        foreach (BlowKind kind in System.Enum.GetValues(typeof(BlowKind)))
        {
            var hardest = BlowRules.ThrowBoss(kind, 1f, crit: true, blocked: false, tall);
            Assert.True(hardest.Heights <= .2f && hardest.Degrees <= 12f);      // he is thrown, not thrown over
            Assert.True(BlowRules.ThrowBoss(kind, .1f, false, blocked: true, tall).Heights <= BlowRules.ThrowBoss(kind, .1f, false, blocked: false, tall).Heights);
        }
    }

    [Fact]
    public void ABladeRestsInTheBodyAndGoesThrough()
    {
        const float arrives = .06f, stands = .07f;
        float At(float clock) => BlowRules.Strikes(BlowKind.Cut, clock, arrives, stands, lands: true);
        Assert.Equal(0f, At(0f));
        Assert.True(At(.03f) < At(.06f) / 2f);                              // it speeds up
        Assert.Equal(At(.0601f), At(.129f));                                // and stands still in the body
        Assert.InRange(At(.129f), .7f, .9f);
        Assert.Equal(1f, At(.3f));
        Assert.Equal(.4f, BlowRules.Strikes(BlowKind.Cut, .1f, arrives, stands, lands: true, meets: .4f));
        Assert.Equal(1f, BlowRules.Strikes(BlowKind.Cut, .3f, arrives, stands, lands: true, meets: .4f));
        Assert.Equal(0f, BlowRules.Steps(0f, arrives, stands));
        Assert.Equal(1f, BlowRules.Steps(.1f, arrives, stands));                // the step holds as long as the blade does
        Assert.Equal(0f, BlowRules.Steps(.6f, arrives, stands));
        Assert.Equal(1f, BlowRules.Strikes(BlowKind.Cut, .0601f, arrives, stands, lands: false));   // nobody there: nothing stops it
        Assert.Equal(1f, BlowRules.Strikes(BlowKind.Shot, BlowRules.Levels, 1f, stands, lands: true));   // a pistol is on its target when it fires
    }

    [Fact]
    public void WhoeverIsStruckStandsUntouchedUntilThen()
    {
        Assert.Equal(0f, BlowRules.Gives(-.01f, .07f));
        Assert.Equal(BlowRules.Gives(.001f, .07f), BlowRules.Gives(.069f, .07f));
        Assert.InRange(BlowRules.Gives(.03f, .07f), .05f, .3f);
        Assert.Equal(1f, BlowRules.Gives(.2f, .07f));
        Assert.Equal(0f, BlowRules.Shudders(-.1f, .07f));
        Assert.Equal(0f, BlowRules.Shudders(.08f, .07f));
        Assert.Contains(Enumerable.Range(1, 6), i => System.Math.Abs(BlowRules.Shudders(i * .01f, .07f)) > .4f);
    }

    [Fact]
    public void WhoeverIsMissedStepsAsideAndComesBack()
    {
        Assert.Equal(0f, BlowRules.Sidesteps(-.01f));
        Assert.True(BlowRules.Sidesteps(.04f) > .7f);                           // gone before the ball is there
        Assert.Equal(1f, BlowRules.Sidesteps(.2f));
        Assert.InRange(BlowRules.Sidesteps(.45f), .1f, .9f);
        Assert.Equal(0f, BlowRules.Sidesteps(BlowRules.SidestepEnds));
        Assert.True(BlowRules.Sidestep(1.9f) > BlowRules.Sidestep(4f) && BlowRules.Sidestep(9f) > .15f);
    }

    [Fact]
    public void WhatStaysTellsWhatStruck()
    {
        Assert.Equal(new[] { MarkKind.Cut }, BlowRules.Marks(new Blow(BlowKind.Cut), burns: false, blights: false));
        Assert.Equal(new[] { MarkKind.Burn, MarkKind.Hole }, BlowRules.Marks(new Blow(BlowKind.Shot, "ball"), burns: true, blights: false));
        Assert.Equal(new[] { MarkKind.Blight, MarkKind.Stab }, BlowRules.Marks(new Blow(BlowKind.Stab), burns: false, blights: true));
        Assert.Empty(BlowRules.Marks(default, burns: true, blights: true));
        // A grenade leaves its poison and no hole; light burns once, whoever else adds fire; and what takes no life leaves no wound.
        Assert.Equal(new[] { MarkKind.Blight }, BlowRules.Marks(BlowRules.Of("pd_plague_grenade"), burns: false, blights: true));
        Assert.Equal(new[] { MarkKind.Burn }, BlowRules.Marks(BlowRules.Of("ves_judgement"), burns: true, blights: false));
        Assert.Equal(new[] { MarkKind.Bruise }, BlowRules.Marks(BlowRules.Of("occ_daemons_pull"), burns: false, blights: false));
        Assert.Equal(new[] { MarkKind.Cut }, BlowRules.Marks(BlowRules.Of("bh_hurlbat"), burns: false, blights: false));
        Assert.Empty(BlowRules.Marks(BlowRules.Of("maa_rampart"), burns: false, blights: false, hurts: false));
        Assert.True(BlowRules.Size(MarkKind.Cut, .5f, crit: true).Long > BlowRules.Size(MarkKind.Cut, .05f, crit: false).Long);
        Assert.Equal(5, BlowRules.Of("hwm_grapeshot_blast_u").Count);
        Assert.Equal(1, BlowRules.Of("hwm_pistol_shot").Count);
    }
}
