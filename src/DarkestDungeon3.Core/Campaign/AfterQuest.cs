using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Expedition;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>
/// What a quest leaves on those who come home (DD1's shared/rules.json): a good and a bad quirk, the bad one likelier and
/// the good one less likely the more they bear, now and then a disease, and old bad habits that set for good. A party that
/// turned back before it had seen or done anything is spared all of it.
/// </summary>
public sealed class AfterQuest
{
    /// <summary>A chance without stress, and at DD1's 100.</summary>
    public readonly struct Odds
    {
        public readonly float Calm, Strained;
        public Odds(float calm, float strained) { Calm = calm; Strained = strained; }
        public float At(float stress) => Calm + (Strained - Calm) * Math.Max(0f, Math.Min(1f, stress));
    }

    public Odds GoodWon = new(.5f, .4f), BadWon = new(.3f, .5f), GoodLost = new(.4f, .25f), BadLost = new(.4f, .7f);

    /// <summary>After how many quests a bad quirk may set, and how often it does.</summary>
    public int SetsAfter = 2;
    public float SetChance = .25f;

    /// <summary>From which resolve level on heroes fall ill, the chance without any resistance, the least chance, and what
    /// a resistance of 1 takes off.</summary>
    public int IllFrom = 2;
    public float Ill = .32f, IllLeast = .05f, IllLess = .33f;

    /// <summary>DD1's town_progression goals: any one of them, and the quest has counted.</summary>
    public int Rooms = 3, Battles = 2;

    public static AfterQuest FromDd1(JObject rules, QuestGoals goals)
    {
        var after = new AfterQuest();
        if (goals != null)
        {
            if (goals.Goals.TryGetValue("town_progression_explore", out var rooms) && rooms.Amount > 0) after.Rooms = rooms.Amount;
            if (goals.Goals.TryGetValue("town_progression_battle", out var battles) && battles.Amount > 0) after.Battles = battles.Amount;
        }
        if (rules == null) return after;
        float Number(string key, float otherwise) => (float?)rules[key] ?? otherwise;
        Odds Of(string kind, string end, Odds otherwise) =>
            new(Number(kind + "Stress0" + end, otherwise.Calm), Number(kind + "Stress100" + end, otherwise.Strained));
        after.GoodWon = Of("pos", "Success", after.GoodWon);
        after.BadWon = Of("neg", "Success", after.BadWon);
        after.GoodLost = Of("pos", "Failure", after.GoodLost);
        after.BadLost = Of("neg", "Failure", after.BadLost);
        after.SetsAfter = (int)Number("quirk_negative_locked_after_turn_count", after.SetsAfter);
        after.SetChance = Number("quirk_chance_to_lock_negative", after.SetChance);
        after.IllFrom = (int)Number("disease_after_quest_min_resolve_level", after.IllFrom);
        after.Ill = Number("disease_max_chance", after.Ill);
        after.IllLeast = Number("disease_after_quest_min_chance", after.IllLeast);
        after.IllLess = Number("disease_hero_disease_resist_weight", after.IllLess);
        return after;
    }

    /// <summary>Whether the quest counts: it was won, or the party explored, fought, broke or nearly died.</summary>
    public bool Counts(ExpeditionState quest, bool won, IReadOnlyCollection<HeroOutcome> outcomes) =>
        won || quest.BattlesWon >= Battles || (quest.Map?.Rooms.Count(r => r.Visited) ?? 0) >= Rooms
        || outcomes.Any(o => o.Died || o.Resolve is { TraitId: not null, Virtuous: false });

    /// <summary>One more quest with their quirks. Returns the bad ones that have set by it.</summary>
    public List<string> Grow(HeroRecord hero, IHeroCatalog catalog, int mostSet, Rng rng)
    {
        var set = new List<string>();
        foreach (string gone in hero.QuirkAges.Keys.Where(q => !hero.Quirks.Contains(q)).ToList()) hero.QuirkAges.Remove(gone);
        foreach (string quirk in hero.Quirks) hero.QuirkAges[quirk] = (hero.QuirkAges.TryGetValue(quirk, out int age) ? age : 0) + 1;
        bool Bad(string quirk) => !catalog.IsPositive(quirk) && !catalog.IsDisease(quirk);
        foreach (string quirk in hero.Quirks)
        {
            if (hero.LockedQuirks.Count(Bad) >= mostSet) break;
            if (!Bad(quirk) || hero.LockedQuirks.Contains(quirk) || hero.QuirkAges[quirk] < SetsAfter || !rng.Chance(SetChance)) continue;
            hero.LockedQuirks.Add(quirk);
            set.Add(quirk);
        }
        return set;
    }

    /// <summary>What a hero brings home: at most a bad quirk, a good one and a disease, none they have already.</summary>
    /// <param name="level">Their resolve level before this quest taught them anything.</param>
    public List<string> Gains(HeroRecord hero, HeroOutcome outcome, bool won, int level, IHeroCatalog catalog, Rng rng)
    {
        var gains = new List<string>();
        float stress = outcome.Stress / ResolveStress.Break;
        bool good = rng.Chance((won ? GoodWon : GoodLost).At(stress)), bad = rng.Chance((won ? BadWon : BadLost).At(stress));
        if (bad) Draw(positive: false, disease: false);
        if (good) Draw(positive: true, disease: false);
        if (level >= IllFrom && rng.Chance(Math.Max(IllLeast, Ill - outcome.DiseaseResistance * IllLess))) Draw(positive: false, disease: true);
        return gains;

        void Draw(bool positive, bool disease)
        {
            if (catalog.QuirkFromQuest(positive, disease, hero.ClassId, hero.Quirks.Concat(gains).ToList(), rng) is { } quirk) gains.Add(quirk);
        }
    }
}
