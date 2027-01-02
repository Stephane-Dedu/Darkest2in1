using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>The coach's "Experienced Recruits": what DD1's three steps bring, and when.</summary>
public class ExperiencedRecruitTests
{
    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Install);
    private static readonly Buildings B = Buildings.Load(Install);
    private static readonly CampingSkills Camping = CampingSkills.Load(Install);
    private static readonly FakeCatalog Catalog = new();

    private const string Tree = "stage_coach.upgraded_recruits:";

    private static Hamlet NewHamlet(int seed, string steps)
    {
        var h = new Hamlet(Hamlet.NewEstate(seed, Dd1, B, Catalog, Camping), Dd1, B, Catalog, Camping);
        foreach (char step in steps) h.Estate.Upgrades.Add(Tree + step);
        return h;
    }

    // Two skills every hero of the class starts with, and three the Guild teaches.
    private static IReadOnlyList<KeyValuePair<string, bool>> Skills(string classId) =>
        new[] { ("x_first", true), ("x_second", true), ("x_third", false), ("x_fourth", false), ("x_fifth", false) }
            .Select(s => new KeyValuePair<string, bool>(s.Item1, s.Item2)).ToList();

    private static HeroRecord Arrival(Hamlet h, int level) =>
        h.MakeHero("highwayman", h.Estate.NextRng(), B.ExperiencedRecruits(h.Estate).FirstOrDefault(s => s.Level == level));

    [Theory]
    [InlineData(1, 1, 2, 0, 5, 1)]
    [InlineData(2, 2, 3, 1, 5, 2)]
    [InlineData(3, 3, 4, 2, 6, 3)]
    public void TheyComeWithWhatTheirResolveAllows(int level, int steel, int training, int more, int camping, int quirks)
    {
        var h = NewHamlet(5, "abc");
        var hero = Arrival(h, level);
        h.Estate.Recruits.Add(hero);
        Assert.Equal((level, steel, steel), (hero.ResolveLevel, hero.WeaponRank, hero.ArmorRank));
        Assert.Equal((Dd1.HeroResolveThresholds[level], (float)level), (hero.ResolveXp, Dd1.LevelOf(hero)));    // they stand at the beginning of their level
        Assert.Equal(camping, hero.CampingSkills.Distinct().Count());
        Assert.InRange(hero.Quirks.Count(Catalog.IsPositive), 1, quirks);      // the fake catalogue draws the same one twice now and then
        Assert.InRange(hero.Quirks.Count(q => !Catalog.IsPositive(q)), 1, quirks);

        // DD2 has not loaded the class: nothing is written down, and nothing is lost by it.
        h.WriteDownTraining(_ => null);
        Assert.Empty(hero.SkillRanks);
        hero = SaveFile.FromJson(new SaveFile { Estate = h.Estate }.ToJson()).Estate.Recruits.Last();
        h.Estate.Recruits[h.Estate.Recruits.Count - 1] = hero;

        h.WriteDownTraining(Skills);
        Assert.Equal(more, hero.LearnedSkills.Count);
        foreach (string known in new[] { "x_first", "x_second" }.Concat(hero.LearnedSkills)) Assert.Equal(training, SkillLevels.Of(hero, known, known: true));
        Assert.Equal(2 + more, hero.SkillRanks.Count);
        Assert.Equal(training >= SkillLevels.Mastered ? 2 + more : 0, hero.MasteredSkills.Count);
        // The next level is the Guild's to sell, and asks for more resolve than they have.
        Assert.Equal(training + 1, SkillLevels.Of(hero, "x_first", true) + 1);
        Assert.True(h.NextSkillLevel(hero, "x_first", true).Resolve > level);
        Assert.True(h.NextEquipment(hero, Hamlet.Weapon).Resolve > level);

        string before = new SaveFile { Estate = h.Estate }.ToJson();
        h.WriteDownTraining(Skills);
        Assert.Equal(before, new SaveFile { Estate = h.Estate }.ToJson());      // once is enough
    }

    [Fact]
    public void ANewcomerComesWithNothing()
    {
        var h = NewHamlet(5, "abc");
        var hero = h.MakeHero("highwayman", h.Estate.NextRng());
        h.Estate.Recruits.Add(hero);
        h.WriteDownTraining(Skills);
        Assert.Equal((0, 0, 0, 0), (hero.ResolveLevel, hero.WeaponRank, hero.ArmorRank, hero.SkillRanks.Count + hero.LearnedSkills.Count + hero.MasteredSkills.Count));
        Assert.Equal(4, hero.CampingSkills.Count);
    }

    [Fact]
    public void TheCoachBringsThemAsOftenAsDd1Does()
    {
        var h = NewHamlet(11, "abc");
        var seats = new int[4];
        for (int week = 0; week < 2000; week++)
        {
            h.RefreshWeek();
            foreach (var r in h.Estate.Recruits.Where(r => !r.FromGraveyard)) seats[r.ResolveLevel]++;
        }
        float all = seats.Sum();
        Assert.InRange(seats[3] / all, .05f, .075f);                    // .0625
        Assert.InRange(seats[2] / all, .1f, .135f);                     // .125 of the rest
        Assert.InRange(seats[1] / all, .13f, .175f);                    // .1875 of what then remains
        // Without the upgrade nobody has been out before.
        h.Estate.Upgrades.RemoveWhere(u => u.StartsWith(Tree));
        h.RefreshWeek();
        Assert.All(h.Estate.Recruits, r => Assert.Equal(0, r.ResolveLevel));
    }

    [Theory]
    [InlineData("abc", 3, 1)]
    [InlineData("abc", 4, 2)]
    [InlineData("abc", 6, 3)]
    [InlineData("abc", 2, 0)]      // nobody is sent for after the fall of a beginner
    [InlineData("a", 5, 0)]        // nor without the upgrade for it
    public void AfterTheFallOfASeasonedHeroTheNextCoachBringsOne(string steps, int fallen, int level)
    {
        var h = NewHamlet(21, steps);
        h.Estate.Recruits = Enumerable.Range(0, 3).Select(_ => h.MakeHero("vestal", h.Estate.NextRng())).ToList();
        h.Estate.Recruits[0].FromGraveyard = true;                      // the event's own offer stays what it is
        string dead = h.Estate.Recruits[0].Id;
        h.SendForTheExperienced(new[] { 0, fallen });
        Assert.Equal(dead, h.Estate.Recruits[0].Id);
        Assert.Equal(new[] { 0, level, 0 }, h.Estate.Recruits.Select(r => r.ResolveLevel));
        Assert.All(h.Estate.Recruits, r => Assert.Equal("vestal", r.ClassId));
        // One is enough, also when a coach already brings them by chance.
        h.SendForTheExperienced(new[] { fallen });
        Assert.Equal(new[] { 0, level, 0 }, h.Estate.Recruits.Select(r => r.ResolveLevel));
    }
}
