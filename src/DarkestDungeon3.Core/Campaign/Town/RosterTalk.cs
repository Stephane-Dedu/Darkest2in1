using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Expedition;

namespace DarkestDungeon3.Core.Campaign.Town;

/// <summary>
/// What the heroes in the Hamlet's list have on their minds, and when they say it (Darkest.exe; the names are those of DD1's
/// dialogue without "str_", see <see cref="Dd1.HeroLines"/>). In the stagecoach every recruit has one word to say.
/// </summary>
public static class RosterTalk
{
    /// <summary>Seconds until somebody speaks once the list is there, and from one to the next.</summary>
    public const float FirstAfter = 15f, FirstBy = 25f, NextAfter = 20f, NextBy = 30f;
    /// <summary>Seconds until the first recruit speaks once the coach's page is open, and from one to the next.</summary>
    public const float Recruit = .5f, NextRecruit = 2.5f;
    public const string OfTheRecruit = "stagecoach_idle";
    private const float Calm = 25f, Strained = 75f;             // DD1's points of stress

    private static readonly Func<HeroRecord, string>[] Minds =
    {
        h => Stress(h) <= Calm ? "low_stress" : null,
        h => Stress(h) > Calm && Stress(h) < Strained ? "medium_stress" : null,
        h => Stress(h) >= Strained ? "high_stress" : null,
        h => h.Resolve?.TraitId,
        h => h.Activity?.Split('.').Last(),
    };

    private static float Stress(HeroRecord hero) => ResolveStress.Dd1(hero.Stress);

    /// <summary>Who could speak of what: one matter is drawn, the next ones follow in case nobody has words for it.</summary>
    /// <param name="seen">The heroes the list shows.</param>
    public static IEnumerable<(HeroRecord Hero, string Occasion)> Next(IReadOnlyList<HeroRecord> seen, Rng rng)
    {
        int first = rng.Next(Minds.Length);
        for (int i = 0; i < Minds.Length; i++)
        {
            var mind = Minds[(first + i) % Minds.Length];
            var those = seen.Where(h => !h.IsDead && h.MissingWeeks == 0 && mind(h) != null).ToList();
            if (those.Count == 0) continue;
            var hero = rng.Pick(those);
            yield return (hero, "roster_list_" + mind(hero) + "_bark");
        }
    }
}
