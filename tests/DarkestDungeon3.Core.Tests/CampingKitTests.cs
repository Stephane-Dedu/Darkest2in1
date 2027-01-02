using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>A hero may learn all the camping skills of the class, and takes four of them along.</summary>
public class CampingKitTests
{
    private static HeroRecord Knowing(params string[] skills) => new() { Id = "h", Name = "Dismas", CampingSkills = skills.ToList() };

    [Fact]
    public void WhoeverNeverChoseTakesTheFirstFour()
    {
        var hero = Knowing("a", "b", "c", "d", "e", "f");
        Assert.Equal(new[] { "a", "b", "c", "d" }, CampingKit.Brought(hero));
        Assert.Null(hero.CampingBrought);                                     // looking changes nothing
        Assert.Equal(SkillPick.Full, CampingKit.Click(hero, "f"));
        Assert.Equal(new[] { "a", "b", "c", "d" }, CampingKit.Brought(hero));
    }

    [Fact]
    public void AClickTurnsASkillOnOrOff()
    {
        var hero = Knowing("a", "b", "c", "d", "e", "f");
        Assert.Equal(SkillPick.TakenOut, CampingKit.Click(hero, "b"));
        Assert.Equal(new[] { "a", "c", "d" }, CampingKit.Brought(hero));      // nobody else takes the place by themselves
        Assert.Equal(SkillPick.Added, CampingKit.Click(hero, "f"));
        Assert.Equal(new[] { "a", "c", "d", "f" }, CampingKit.Brought(hero));
        Assert.Equal(SkillPick.NotLearned, CampingKit.Click(hero, "z"));
        foreach (string id in new[] { "a", "c", "d", "f" }) CampingKit.Click(hero, id);
        Assert.Empty(CampingKit.Brought(hero));                               // DD1 lets them set out with none
    }

    [Fact]
    public void WhatTheyLearnComesAlongWhereThereIsRoom()
    {
        var hero = Knowing("a", "b", "c");
        CampingKit.Learn(hero, "d");
        CampingKit.Learn(hero, "e");
        Assert.Equal(new[] { "a", "b", "c", "d", "e" }, hero.CampingSkills);
        Assert.Equal(new[] { "a", "b", "c", "d" }, CampingKit.Brought(hero));
    }

    [Fact]
    public void TheChoiceIsSavedAndTheExpeditionTakesIt()
    {
        var hero = Knowing("encourage", "first_aid", "pep_talk", "hobby", "gallows_humor");
        CampingKit.Click(hero, "hobby");
        CampingKit.Click(hero, "gallows_humor");
        var estate = new Estate { Roster = { hero } };
        hero = SaveFile.FromJson(new SaveFile { Estate = estate }.ToJson()).Estate.Roster[0];
        var wanted = new[] { "encourage", "first_aid", "pep_talk", "gallows_humor" };
        Assert.Equal(wanted, CampingKit.Brought(hero));

        // An estate from before the choice existed.
        string old = new SaveFile { Estate = new Estate { Roster = { Knowing("encourage", "first_aid") } } }.ToJson().Replace("\"CampingBrought\": null", "\"Gone\": null");
        Assert.DoesNotContain("CampingBrought", old);
        Assert.Equal(new[] { "encourage", "first_aid" }, CampingKit.Brought(SaveFile.FromJson(old).Estate.Roster[0]));
    }

    [Fact]
    public void Dd1sFirstTwoHeroesKnowTheirOwn()
    {
        var install = Dd1TestInstall.Find();
        var camping = CampingSkills.Load(install);
        var dismas = StartingSave.Load(install).Heroes.Single(h => h.Dd1Class == "highwayman");
        Assert.Equal(new[] { "bandits_sense", "clean_guns", "first_aid" }, dismas.CampingSkills.OrderBy(id => id));
        Assert.Equal(dismas.CampingSkills, camping.Starting("highwayman", new Rng(1), given: dismas.CampingSkills));
        // Another class's hero in their place keeps what both know, and learns their own.
        var stand = camping.Starting("man_at_arms", new Rng(1), given: new List<string> { "encourage", "stand_tall", "zealous_speech" });
        Assert.Equal(3, stand.Distinct().Count());
        Assert.Contains("encourage", stand);
        Assert.All(stand, id => Assert.Contains(id, camping.ForClass("man_at_arms")));
    }
}
