using System.Collections.Generic;

namespace DarkestDungeon3.Core.Campaign.Town;

/// <summary>
/// One step of the coach's "Experienced Recruits" (stage_coach.building.json, upgraded_recruits_upgrades): a hero who has been out
/// before. Their steel and the skills they know are what their resolve allows (the Unity port: every level whose
/// prerequisite_resolve_level they have reached), which is why DD1 asks for the smith's and the Guild's upgrades first.
/// </summary>
public sealed class ExperiencedRecruit
{
    public int Level;
    /// <summary>How often a seat of the week's coach brings one.</summary>
    public float Chance;
    /// <summary>What they have beyond a newcomer.</summary>
    public int Positives, Negatives, CombatSkills, CampingSkills;
    /// <summary>A hero of one of these levels fell on the last quest: the next coach brings one of these for certain.</summary>
    public IReadOnlyList<int> AfterTheFallOf = new List<int>();
}
