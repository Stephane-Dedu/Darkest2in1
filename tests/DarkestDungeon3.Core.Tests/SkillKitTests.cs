using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class SkillKitTests
{
    private static readonly string[] Class = { "a", "b", "c", "d", "e" };

    private static SkillPick Click(HeroRecord hero, string skill, bool known = true, bool always = false) =>
        SkillKit.Click(hero, skill, known, always, hero.EquippedSkills.Count > 0 ? hero.EquippedSkills : Class, kit => kit.Take(5));

    [Theory]
    [InlineData("abm_manacles", true, true)]       // DD2 gives him this one
    [InlineData("abm_transform", false, true)]
    [InlineData("abm_revert", false, true)]        // who can change can change back
    [InlineData("abm_rake", false, true)]
    [InlineData("abm_maul", false, false)]
    [InlineData("lep_hew", false, false)]
    public void TheAbominationKnowsHisOtherShapeFromTheStart(string skill, bool inDd2, bool known) =>
        Assert.Equal(known, SkillKit.FromTheStart(skill, inDd2));

    [Fact]
    public void AClickTakesASkillOutAndAnotherBringsItBack()
    {
        var hero = new HeroRecord();
        Assert.Equal(SkillPick.TakenOut, Click(hero, "b"));
        Assert.Equal(new[] { "a", "c", "d", "e" }, hero.EquippedSkills);
        Assert.Equal(SkillPick.Added, Click(hero, "f"));
        Assert.Equal(new[] { "a", "c", "d", "e", "f" }, hero.EquippedSkills);
        Click(hero, "a");
        Assert.Equal(SkillPick.Added, Click(hero, "b"));
        Assert.Equal(new[] { "c", "d", "e", "f", "b" }, hero.EquippedSkills);
    }

    [Fact]
    public void AFullKitTakesNoSixthSkill()
    {
        var hero = new HeroRecord();
        Assert.Equal(SkillPick.Full, Click(hero, "f"));
        Assert.Empty(hero.EquippedSkills);   // still the class's own five
        hero.EquippedSkills.AddRange(new[] { "f", "b", "c", "d", "e" });
        Assert.Equal(SkillPick.Full, Click(hero, "a"));
        Assert.Equal(new[] { "f", "b", "c", "d", "e" }, hero.EquippedSkills);
    }

    [Fact]
    public void TheLastSkillStays()
    {
        var hero = new HeroRecord { EquippedSkills = { "a", "b" } };
        Assert.Equal(SkillPick.TakenOut, Click(hero, "a"));
        Assert.Equal(SkillPick.LastOne, Click(hero, "b"));
        Assert.Equal(new[] { "b" }, hero.EquippedSkills);
    }

    [Theory]
    [InlineData(false, false, SkillPick.NotLearned)]
    [InlineData(true, true, SkillPick.AlwaysThere)]
    public void WhatCannotBeChosenChangesNothing(bool known, bool always, SkillPick expected)
    {
        var hero = new HeroRecord { EquippedSkills = new List<string> { "a" } };
        Assert.Equal(expected, Click(hero, "z", known, always));
        Assert.Equal(new[] { "a" }, hero.EquippedSkills);
    }
}
