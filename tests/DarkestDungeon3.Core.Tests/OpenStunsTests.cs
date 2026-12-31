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

    // The owner's word: Blinding Gas stuns, as in DD1, where it may be thrown three times in a fight. DD2's blindness stays.
    [Theory]
    [InlineData("pd_blinding_gas", "target_effects,add_1_blind,\ntarget_apply_limit_effects,prime_combo_25pct,\ntarget_apply_limit,1,\n",
        "target_effects,add_1_stun,add_1_blind,\ntarget_apply_limit_effects,prime_combo_25pct,\ntarget_apply_limit,1,\n")]
    [InlineData("pd_blinding_gas_u", "target_effects,add_1_blind,add_1_daze,\n", "target_effects,add_1_stun,add_1_blind,\n")]
    public void BlindingGasStunsAsInDd1(string skill, string native, string open)
    {
        Assert.Equal(open, OpenStuns.Rewrite("ActorDataEffects", skill, native));
        Assert.Equal(open, OpenStuns.Rewrite("ActorDataEffects", skill, open));
        Assert.Equal("m_IsFriendly,False,\nm_Limit,3,\nm_Cooldown,1,\n", OpenStuns.Rewrite("ActorDataSkill", skill, "m_IsFriendly,False,\nm_Cooldown,1,\n"));
    }

    [Theory]
    [InlineData("ActorDataEffects", "gr_shadow_fade", "target_effects,add_1_blind,\n")]
    [InlineData("ActorDataSkill", "pd_noxious_blast", "m_IsFriendly,False,\nm_Cooldown,1,\n")]
    [InlineData("ActorDataStats", "pd_blinding_gas", "key_map,crit_chance,\nadd_stats,0.05,\n")]
    public void OnlyThatSkillLearnsToStun(string type, string skill, string native) => Assert.Same(native, OpenStuns.Rewrite(type, skill, native));

    [Fact]
    public void TheGuildSaysThatBlindingGasStuns()
    {
        var data = TrinketDescriptions.Load(Dd2TestInstall.StreamingAssets(), includeHeroes: true);
        foreach (string id in new[] { "pd_blinding_gas", "pd_blinding_gas_u" })
        {
            string words = data.SkillEffects(id, out bool complete);
            Assert.True(complete);
            Assert.Contains("Uses 3", words);
            Assert.Contains("Stun", words);
            Assert.Contains("Blind", words);
            Assert.DoesNotContain("Daze", words);
        }
    }
}
