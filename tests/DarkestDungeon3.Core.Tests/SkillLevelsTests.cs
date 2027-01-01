using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd2Data;
using Xunit;
using Xunit.Abstractions;

namespace DarkestDungeon3.Core.Tests;

/// <summary>DD1's five skill levels on DD2's own skills, read from the game's tables.</summary>
public class SkillLevelsTests
{
    private readonly ITestOutputHelper _out;
    public SkillLevelsTests(ITestOutputHelper output) => _out = output;

    private static readonly TrinketDescriptions Dd2 = TrinketDescriptions.Load(Dd2TestInstall.StreamingAssets(), includeHeroes: true);
    private static readonly HeroPathCatalog Paths = HeroPathCatalog.Load(Path.Combine(Dd2TestInstall.StreamingAssets(), "Excel"));

    private static List<string> HeroSkills() => Paths.Skills.Keys.Where(k => Paths.CanMaster(k) && !Regex.IsMatch(k, @"_p\d|_\d_")).ToList();

    [Fact]
    public void Every_step_adds_something_to_every_skill()
    {
        var skills = HeroSkills();
        Assert.InRange(skills.Count, 121, 200);   // eleven classes, and those of the add-ons
        foreach (string skill in skills)
        {
            var steps = new[] { (skill, 1), (skill + "_u", 1), (skill + "_u", 2), (skill + "_u", 3) }.Select(s => SkillLevels.Gains(Dd2.Facts(s.Item1), s.Item2)).ToList();
            _out.WriteLine($"{skill,-28} {string.Join(", ", steps[0].Words)}  |  {string.Join(", ", steps[3].Words)}");
            foreach (var step in steps)
            {
                Assert.NotEmpty(step.Words);
                Assert.True(step.Stats.Length > 0 || step.Effect != null, skill);
            }
            Assert.NotEqual(steps[1].Words, steps[2].Words);
            Assert.NotEqual(steps[2].Words, steps[3].Words);
        }
    }

    [Fact]
    public void A_step_betters_what_the_skill_does()
    {
        Assert.Equal(new[] { "+15% DMG", "+6% CRIT", "+30% Bleed Piercing", "+1 Bleed each turn" }, SkillLevels.Gains(Dd2.Facts("hwm_open_vein_u"), 3).Words);
        Assert.Equal(new[] { "+20% Healing Given" }, SkillLevels.Gains(Dd2.Facts("ves_divine_grace_u"), 2).Words);
        Assert.Equal(new[] { "+1 guard (20% chance)" }, SkillLevels.Gains(Dd2.Facts("maa_defender"), 1).Words);
        // DD2 lets nobody have more than three Guards or two Crits: the mastered skill hands out something there is room for.
        Assert.Equal(new[] { "+1 block plus (60% chance)" }, SkillLevels.Gains(Dd2.Facts("maa_defender_u"), 3).Words);
        Assert.Equal(new[] { "+1 crit (20% chance)" }, SkillLevels.Gains(Dd2.Facts("hwm_take_aim"), 1).Words);
        Assert.Equal(new[] { "+1 speed (20% chance)" }, SkillLevels.Gains(Dd2.Facts("hwm_take_aim_u"), 1).Words);
        Assert.Equal(new[] { "-10 Stress (60% chance)" }, SkillLevels.Gains(Dd2.Facts("jes_inspiring_tune_u"), 3).Words);
        Assert.Equal(new[] { "+10% DMG", "+4% CRIT", "+20% Stun Piercing" }, SkillLevels.Gains(Dd2.Facts("hwm_pistol_shot_u"), 2).Words);
        Assert.Empty(SkillLevels.Gains(Dd2.Facts("hwm_wicked_slice"), 0).Words);
        Assert.Equal("key_map,health_damage_dealt_percent,crit_chance,\nadd_stats,0.1,0.04,\n", SkillLevels.Gains(Dd2.Facts("hwm_wicked_slice_u"), 2).Stats);
    }

    /// <summary>The second level is two thirds of the way to DD2's mastery, and never beyond it.</summary>
    [Fact]
    public void The_second_level_goes_most_of_the_way_to_mastery()
    {
        Assert.Equal(new[] { "+15% DMG", "+2% CRIT" }, SkillLevels.Gains(Dd2.Facts("hwm_wicked_slice"), 1, null, Dd2.Facts("hwm_wicked_slice_u")).Words);
        Assert.Equal(new[] { "+20% Healing Given" }, SkillLevels.Gains(Dd2.Facts("ves_divine_grace"), 1, null, Dd2.Facts("ves_divine_grace_u")).Words);
        Assert.Equal(new[] { "+5% DMG", "+2% CRIT" }, SkillLevels.Gains(Dd2.Facts("hwm_wicked_slice_u"), 1).Words);
        var ahead = new List<float>();
        foreach (string skill in HeroSkills())
        {
            SkillFacts first = Dd2.Facts(skill), mastered = Dd2.Facts(skill + "_u");
            if (first.Might <= 0f) continue;
            float second = float.Parse(Regex.Match(SkillLevels.Gains(first, 1, null, mastered).Words.FirstOrDefault(word => word.EndsWith("DMG")) ?? "+0%", @"\d+").Value) / 100f;
            if (mastered.Might > first.Might) Assert.True(first.Might * (1f + second) < mastered.Might * 1.05f, skill);
            ahead.Add(first.Might * (1f + second) / (mastered.Might * 1.05f));
        }
        Assert.InRange(ahead.Average(), .84f, .92f);   // .78 with a mere step
    }

    [Fact]
    public void The_town_tells_the_mods_own_skills_too()
    {
        var dd2 = TrinketDescriptions.Load(Dd2TestInstall.StreamingAssets(), includeHeroes: true);
        Assert.Null(dd2.Facts(VilhelmKit.Skills[0].Id));
        VilhelmKit.Tell(dd2);
        foreach (var skill in VilhelmKit.Skills)
            foreach (string id in new[] { skill.Id, skill.Id + "_u" })
            {
                string words = dd2.SkillEffects(id, out _);
                _out.WriteLine($"{skill.Name}: {words?.Replace("\n", " / ")} | {string.Join(", ", SkillLevels.Gains(dd2.Facts(id), 1).Words)}");
                Assert.False(string.IsNullOrWhiteSpace(words));
                Assert.NotEmpty(SkillLevels.Gains(dd2.Facts(id), 1).Words);
            }
        Assert.Contains("+10% Burn Piercing", SkillLevels.Gains(dd2.Facts(VilhelmKit.Skills.Single(s => s.Key == "sweep").Id), 1).Words);
    }

    [Theory]
    [InlineData(1, true, 0)]
    [InlineData(2, true, 1)]
    [InlineData(3, true, 1)]
    [InlineData(5, true, 3)]
    [InlineData(3, false, 2)]
    [InlineData(5, false, 4)]
    public void The_third_level_is_dd2s_own(int level, bool mastery, int steps) => Assert.Equal(steps, SkillLevels.Steps(level, mastery));
}
