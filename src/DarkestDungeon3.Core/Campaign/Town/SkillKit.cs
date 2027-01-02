using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Campaign.Town;

/// <summary>What became of a click on one of a hero's skills.</summary>
public enum SkillPick { Added, TakenOut, NotLearned, AlwaysThere, Full, LastOne }

/// <summary>Which of their skills a hero brings. As in DD1 a click on a skill adds it, and another takes it out.</summary>
public static class SkillKit
{
    /// <param name="chosen">What the hero brings now. A hero who was never given a choice of their own has the class's.</param>
    /// <param name="fits">Those of a list that DD2 has room for.</param>
    public static SkillPick Click(HeroRecord hero, string skillId, bool known, bool alwaysThere, IEnumerable<string> chosen,
        Func<IReadOnlyList<string>, IEnumerable<string>> fits)
    {
        if (!known) return SkillPick.NotLearned;
        if (alwaysThere) return SkillPick.AlwaysThere;
        var kit = chosen.ToList();
        bool had = kit.Remove(skillId);
        if (had && kit.Count == 0) return SkillPick.LastOne;
        if (!had)
        {
            kit.Add(skillId);
            if (!fits(kit).Contains(skillId)) return SkillPick.Full;
        }
        hero.EquippedSkills.Clear();
        hero.EquippedSkills.AddRange(kit);
        return had ? SkillPick.TakenOut : SkillPick.Added;
    }
}

/// <summary>Which of their camping skills a hero takes along. DD1 lets four be active at a time, and a click turns one on or off.</summary>
public static class CampingKit
{
    public const int Room = 4;

    /// <summary>Whoever was never given a choice takes the first ones they learned.</summary>
    public static List<string> Brought(HeroRecord hero) =>
        (hero.CampingBrought ?? hero.CampingSkills).Where(hero.CampingSkills.Contains).Distinct().Take(Room).ToList();

    public static SkillPick Click(HeroRecord hero, string skillId)
    {
        if (!hero.CampingSkills.Contains(skillId)) return SkillPick.NotLearned;
        var kit = Brought(hero);
        bool had = kit.Remove(skillId);
        if (!had && kit.Count >= Room) return SkillPick.Full;
        if (!had) kit.Add(skillId);
        hero.CampingBrought = kit;
        return had ? SkillPick.TakenOut : SkillPick.Added;
    }

    /// <summary>A skill just learned comes along where there is room for it.</summary>
    public static void Learn(HeroRecord hero, string skillId)
    {
        var kit = Brought(hero);
        hero.CampingSkills.Add(skillId);
        if (kit.Count < Room) kit.Add(skillId);
        hero.CampingBrought = kit;
    }
}
