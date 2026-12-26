using DarkestDungeon3.Core.Dd2Data;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class OpenStunsTests
{
    [Theory]
    // the Crusader's Stunning Blow, plain and mastered
    [InlineData("target_effects,combo_add_1_stun,end_combo,\n", "target_effects,add_1_stun,\n")]
    [InlineData("target_effects,combo_add_1_stun,remove_all_strength,remove_all_crit,end_combo,\n",
        "target_effects,add_1_stun,remove_all_strength,remove_all_crit,\n")]
    // the Plague Doctor's Disorienting Blast: the daze gives way to the stun
    [InlineData("target_effects,move_shuffle,add_1_daze,add_1_weak,end_combo,remove_all_guard,\ntarget_apply_limit_effects,combo_add_1_stun,\ntarget_apply_limit,1,\n",
        "target_effects,move_shuffle,add_1_weak,remove_all_guard,\ntarget_apply_limit_effects,add_1_stun,\ntarget_apply_limit,1,\n")]
    // the Highwayman's Pistol Shot dazes, mastered it stuns
    [InlineData("target_effects,combo_add_1_daze,end_combo,\n", "target_effects,add_1_daze,\n")]
    // the Duelist's boot stuns in the one stance and still marks in the other
    [InlineData("target_effects,move_knockback_2,combo_add_1_stun_if_performer_defensive,prime_combo_if_performer_aggressive,end_combo_if_performer_defensive,\n",
        "target_effects,move_knockback_2,add_1_stun_if_performer_defensive,prime_combo_if_performer_aggressive,\n")]
    // hidden parts of a tooltip stay hidden
    [InlineData("target_effects,add_1_weak_hidden,combo_add_1_stun_hidden,end_combo,\n", "target_effects,add_1_weak_hidden,add_1_stun_hidden,\n")]
    public void AHeroesStunNoLongerAsksForACombo(string native, string open) => Assert.Equal(open, OpenStuns.Rewrite(native));

    [Fact]
    public void WhatFeedsOnAComboStillEndsIt() => Assert.Equal("target_effects,add_1_stun,combo_add_2_blind,end_combo,\n",
        OpenStuns.Rewrite("target_effects,combo_add_1_stun,combo_add_2_blind,end_combo,\n"));

    [Theory]
    [InlineData("target_effects,add_1_weak,end_combo,\n")]
    [InlineData("target_effects,combo_add_2_blind,end_combo,\n")]
    [InlineData("target_effects,combo_add_1_riposte,\n")]
    [InlineData("")]
    [InlineData(null)]
    public void OtherSkillsStayAsTheyAre(string native) => Assert.Same(native, OpenStuns.Rewrite(native));
}
