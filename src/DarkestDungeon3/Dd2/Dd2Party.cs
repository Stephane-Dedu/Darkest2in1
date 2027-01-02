using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Source;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// The crawl's view of the party, backed by real DD2 actors and persistent DD1 resolve conditions,
/// so out-of-combat effects land with the same rules as in a fight.
/// </summary>
internal sealed class Dd2Party : IParty, ITravelResistance, IResolveParty
{
    private readonly Dictionary<string, uint> _guids;     // hero id → actor guid, rank order
    private readonly Dd2Catalog _catalog;

    public Dd2Party(Dictionary<string, uint> guids, Dd2Catalog catalog)
    {
        _guids = guids;
        _catalog = catalog;
    }

    public uint Guid(string heroId) => _guids.TryGetValue(heroId, out var g) ? g : 0u;
    public bool Allows(string heroId,string reaction) => reaction.StartsWith("effect:")
        ? !Dd1Stress.RefusesEffect(Dd2Api.Actor(Guid(heroId)),reaction.Substring(7))
        : !Dd1Stress.Refuses(Dd2Api.Actor(Guid(heroId)),reaction);

    /// <summary>Every hero's DD2 actor id.</summary>
    public IEnumerable<uint> Guids => _guids.Values;

    public IReadOnlyList<string> Alive =>
        _guids.Where(kv => !Dd2Api.IsDead(kv.Value)).Select(kv => kv.Key).ToList();

    public float HpFraction(string heroId) => Dd2Api.HpFraction(Dd2Api.Actor(Guid(heroId)));

    public float Resistance(string heroId, string kind) =>
        (Dd2Api.Actor(Guid(heroId))?.ActorData.GetDataContainerSum<ActorDataStats>()
            .StatContainer.GetStatTotal(ActorStatType.RESISTANCE, kind) ?? 0f)
            + Bonus(heroId, "resistance", kind == "blight" ? "poison" : kind);

    private static float Bonus(string heroId, string stat, string sub = "") =>
        (Driver.Instance?.Crawl?.Bonus(heroId, stat, sub)).GetValueOrDefault();

    public void Damage(string heroId, float maxHpFraction, string cause)
    {
        var a = Dd2Api.Actor(Guid(heroId));
        if (a == null || maxHpFraction <= 0) return;
        a.ApplyHealthDamage(maxHpFraction * a.CurrentHpMax, isCrit: false, isRiposte: false, a, DeathType.EFFECT,
                            SourceType.DRIVING, cause, hasDisplayed: false);
        if (cause is "bleed" or "blight" && Talk.Chance(HeroTalk.Remark)) Talk.Say(heroId, cause == "bleed" ? "bark_bleeddot" : "bark_poisondot");
    }

    public void Heal(string heroId, float maxHpFraction)
    {
        var a = Dd2Api.Actor(Guid(heroId));
        if (a == null || maxHpFraction <= 0) return;
        a.ApplyHealthHeal(maxHpFraction * a.CurrentHpMax, isCrit: false, SourceType.DRIVING, hasDisplayed: false);
    }

    public void AddStress(string heroId, float points, string cause)
    {
        var a = Dd2Api.Actor(Guid(heroId));
        if (a == null || points == 0) return;
        if (points > 0) points = Math.Max(0, points * (1 + Bonus(heroId, "stress_dmg_received_percent")));
        if (points > 0) a.ApplyStressDamage(points, canResist: true, SourceType.DRIVING, cause, 0u);
        else if (points < 0) a.ApplyStressHeal(-points, SourceType.DRIVING);
    }

    /// <summary>The hero's quirks as the expedition keeps them: DD2's, which their actor has too, and those of DD1's it knows nothing of.</summary>
    private static List<string> Held(string heroId)
    {
        var driver = Driver.Instance;
        driver?.CapturePartyState();
        if (driver?.Expedition?.PartyStates.TryGetValue(heroId, out var state) != true) return null;
        return state.Outcome.Quirks ??= Runtime.Session.Current.Save.Estate.Hero(heroId)?.Quirks.ToList() ?? new List<string>();
    }

    public string AddDd1Quirk(string heroId, string dd1QuirkId, Core.Rng rng)
    {
        var session = Runtime.Session.Current;
        var actor = Dd2Api.Actor(Guid(heroId));
        if (actor == null || session?.Save.Estate.Hero(heroId) is not { } hero || Held(heroId) is not { } held) return null;
        string quirk = CurioResolver.Meant(dd1QuirkId, _catalog, hero.ClassId, held, rng);
        // DD1's limits (5 positive, 5 negative, 3 diseases): over the cap the new quirk replaces an unlocked one of
        // its kind, or isn't gained if they're all locked.
        // Seeded from the hero and their quirks, not the clock: a gain replayed after a reload replaces the same quirk.
        var dice = new Core.Rng(Core.Campaign.QuirkLimits.ReplacementSeed(heroId, quirk, held));
        var (gained, replaced) = session.Campaign.QuirkLimits.Gain(held, hero.LockedQuirks, quirk, _catalog.IsPositive, _catalog.IsDisease, dice);
        if (!gained || !session.Campaign.Quirks.Has(quirk) && !Learn(actor, quirk, dd1QuirkId)) return null;
        if (replaced != null)
        {
            Forget(actor, replaced);
            held.Remove(replaced);
            Plugin.Log.LogInfo($"[quirks] {heroId}: {quirk} replaces {replaced} (DD1 quirk limit)");
        }
        held.Add(quirk);
        return quirk;
    }

    public string PurgeNegative(string heroId) => Lose(heroId, q => !_catalog.IsPositive(q) || _catalog.IsDisease(q));

    public string CureDisease(string heroId) => Lose(heroId, _catalog.IsDisease);

    /// <summary>One of those goes, and the same one after a reload.</summary>
    private string Lose(string heroId, Func<string, bool> which)
    {
        var actor = Dd2Api.Actor(Guid(heroId));
        if (actor == null || Held(heroId) is not { } held) return null;
        var pool = held.Where(which).OrderBy(q => q, StringComparer.Ordinal).ToList();
        if (pool.Count == 0) return null;
        string gone = new Core.Rng(Core.Campaign.QuirkLimits.ReplacementSeed(heroId, "purge", held)).Pick(pool);
        Forget(actor, gone);
        held.Remove(gone);
        return gone;
    }

    /// <summary>One of DD2's quirks for the actor. False: DD2 doesn't know it.</summary>
    private static bool Learn(ActorInstance actor, string quirk, string cause)
    {
        if (actor.QuirkContainer == null || Dd2Catalog.Definition(quirk) is not { } definition) return false;
        actor.QuirkContainer.Add(definition, SourceType.DRIVING, cause, 0u);
        return true;
    }

    private static void Forget(ActorInstance actor, string quirk)
    {
        if (actor.QuirkContainer?.GetInstances().FirstOrDefault(i => i.Definition.m_Id == quirk) is { } instance)
            actor.QuirkContainer.Remove(instance, SourceType.DRIVING, "dd3", 0u);
    }
}
