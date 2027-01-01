using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Expedition;

/// <summary>
/// When DD1's heroes have something to say (Darkest.exe; the names are those of its dialogue without "str_", see
/// <see cref="Dd1.HeroLines"/>). Most of it is said one time in four.
/// </summary>
public static class HeroTalk
{
    public const float Remark = .25f, OnTheWay = .05f;
    /// <summary>shared/rules.json: playerCritBarkChance.</summary>
    public const float Crit = .75f;

    private static readonly float[] StressMarks = { 50f, 75f, 90f };
    private const float WoundMark = .3f;

    /// <summary>What is said of a light that has fallen from one value to another, or null.</summary>
    public static string OfTheDark(float before, float after) =>
        before > 0f && after <= 0f ? "bark_torch_2" : before > 25f && after <= 25f ? "bark_torch_1" : before > 50f && after <= 50f ? "bark_torch_0" : null;

    /// <summary>The stress of a hero (DD1's points) has passed one of its marks.</summary>
    public static bool StressMounts(float before, float after) => StressMarks.Any(mark => before < mark && after > mark);

    /// <summary>A hero's life has fallen below three tenths of the whole.</summary>
    public static bool BadlyWounded(float before, float after) => before > WoundMark && after < WoundMark;

    /// <summary>What a hero says of a curio, by how it went (<see cref="CurioReport.Category"/>).</summary>
    public static string OfTheCurio(int category) => category switch { 0 => "bark_curiobad", 1 => "bark_curiomeh", _ => "bark_curiogood" };

    private static readonly string[] Feared = { "unholy_smite", "unholy_judgement", "unholy_curse", "obliterate_enraged", "light_fuse", "prophet_mark" };

    /// <summary>What the party cries at some of the bosses' skills, or null.</summary>
    /// <param name="skill">DD1's skill, also under the name it has in DD2 (<see cref="Dd1.Dd1SkillToDd2"/>).</param>
    public static string OfTheSkill(string skill) =>
        Feared.FirstOrDefault(s => skill != null && skill.EndsWith(s, StringComparison.Ordinal)) is { } feared ? "monster_attack_" + feared : null;

    // ---- round the fire ----

    /// <summary>How one of the party fares when the respite is over.</summary>
    public sealed class Camper
    {
        public string Hero;
        /// <summary>What is left of their life, 0 to 1, and their stress in DD1's points.</summary>
        public float Life, Stress;
        /// <summary>What their resolve broke to, or null.</summary>
        public string Affliction;
    }

    /// <summary>Something said round the fire, and what it does to everybody who hears it (an effect of DD1's, or null).</summary>
    public sealed class Remarked
    {
        public string Hero, Occasion, Trait, Effect;
    }

    private const float DarkWords = .5f;   // an afflicted hero's, not in the rules
    private const int Few = 3;

    /// <summary>
    /// What the party has to say between the respite and its sleep: each about themselves, one about them all, one about
    /// the pack. The afflicted dishearten everybody. Where little was said somebody is glad of the company.
    /// </summary>
    /// <param name="chance">shared/rules.json: masterBarkChance.</param>
    public static List<Remarked> RoundTheFire(IReadOnlyList<Camper> party, int firewood, int food, float chance, Rng rng)
    {
        var said = new List<Remarked>();
        if (party.Count == 0) return said;
        void Say(Camper who, string occasion, string trait = null, string effect = null) =>
            said.Add(new Remarked { Hero = who.Hero, Occasion = occasion, Trait = trait, Effect = effect });
        // Everybody has a word for it, but it is said once.
        bool Once(string occasion) => said.All(s => s.Occasion != occasion) && rng.Chance(chance);
        Camper Quietest() => party.OrderBy(c => said.Count(s => s.Hero == c.Hero)).First();

        foreach (var who in party)
        {
            if (who.Affliction != null && rng.Chance(DarkWords)) Say(who, "bark_stress_camp", who.Affliction, "BarkStress");
            if (who.Life < Remark && Once("bark_hp_selflow")) Say(who, "bark_hp_selflow", effect: "Stress 1");
            if (who.Life > .85f && Once("bark_hp_selfhigh")) Say(who, "bark_hp_selfhigh");
            if (who.Stress > 80f && who.Affliction == null && Once("bark_stress_selfhigh")) Say(who, "bark_stress_selfhigh", effect: "BarkStress");
            if (who.Stress < 20f && Once("bark_stress_selflow")) Say(who, "bark_stress_selflow");
        }

        var ofUs = OfTheParty(party.Average(c => c.Life), party.Average(c => c.Stress));
        if (ofUs.Count > 0 && rng.Chance(chance)) Say(Quietest(), rng.Pick(ofUs));
        if (firewood == 0 && rng.Chance(chance)) Say(Quietest(), "bark_firewood_low");
        if (firewood > 2 && rng.Chance(chance)) Say(Quietest(), "bark_firewood_high");
        if (food <= 6 && rng.Chance(chance)) Say(Quietest(), "bark_provisions_low");
        if (food > 10 && rng.Chance(chance)) Say(Quietest(), "bark_provisions_high");
        if (said.Count < Few) Say(Quietest(), "bark_companionship");
        return said;
    }

    /// <summary>DD1's own code mixes up the two lines about the party's stress; here they mean what they say.</summary>
    private static List<string> OfTheParty(float life, float stress)
    {
        int body = life > .75f ? 1 : life < .33f ? -1 : 0, mind = stress < 33f ? 1 : stress > 75f ? -1 : 0;
        if (body == mind && body != 0) return new List<string> { body > 0 ? "bark_party_great_condition" : "bark_party_poor_condition" };
        var of = new List<string>();
        if (body != 0) of.Add(body > 0 ? "bark_hp_partyhigh" : "bark_hp_partylow");
        if (mind != 0) of.Add(mind > 0 ? "bark_stress_partylow" : "bark_stress_partyhigh");
        return of;
    }
}
