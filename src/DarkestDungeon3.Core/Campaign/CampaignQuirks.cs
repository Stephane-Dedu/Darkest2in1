using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dd2Data;
using DarkestDungeon3.Core.Expedition;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>
/// DD1's quirks that DD2 has no counterpart for, and that only touch what goes by DD1's rules here: the Hamlet, curios, the camp, meals,
/// scouting and stress. They keep DD1's ids, names and effects. For DD1's other quirks, which change the numbers of a fight, one of
/// DD2's stands in.
/// </summary>
public sealed class CampaignQuirks
{
    public static readonly CampaignQuirks None = new();

    private readonly Dictionary<string, Dd1Quirk> _own = new(StringComparer.Ordinal);
    private HashSet<string> _minded = new();
    private Dd1Lore _lore = new();
    private Dd1Buffs _buffs;

    /// <param name="dd2">DD2's quirks by id.</param>
    /// <param name="minded">DD1's quirks that one of the Hamlet's activities asks about.</param>
    public static CampaignQuirks Of(Dd1Lore lore, Dd1Buffs buffs, IReadOnlyDictionary<string, Dd2Quirk> dd2, IEnumerable<string> minded)
    {
        var campaign = new CampaignQuirks { _lore = lore, _buffs = buffs, _minded = new HashSet<string>(minded, StringComparer.Ordinal) };
        foreach (var quirk in lore.Quirks.Values)
        {
            if (quirk.Disease || QuirkPool.SameIn(dd2, quirk.Id, q => q.HasExpeditionEffect) != null) continue;
            var works = quirk.Buffs.Select(buffs.Get).ToList();
            if (works.All(ByDd1) && (works.Count > 0 || quirk.CurioTag != null || campaign._minded.Contains(quirk.Id))) campaign._own[quirk.Id] = quirk;
        }
        return campaign;
    }

    /// <summary>Whether DD1's rules, and no number of DD2's, decide what a buff changes.</summary>
    private static bool ByDd1(Dd1Buff buff) => buff?.Stat switch
    {
        "stress_dmg_received_percent" or "stress_heal_received_percent" or "food_consumption_percent" or "scouting_chance"
            or "activity_side_effect_chance" or "upgrade_discount" => true,
        "hp_heal_percent" => buff.Rule == "in_camp",
        _ => false,
    };

    public IEnumerable<string> Ids => _own.Keys;
    public bool Has(string id) => id != null && _own.ContainsKey(id);
    public Dd1Quirk Get(string id) => id != null && _own.TryGetValue(id, out var quirk) ? quirk : null;

    /// <summary>A hero's quirks as they stand in a dungeon: DD2 tells which of its own they have, these are kept beside them.</summary>
    /// <param name="before">What they had a moment ago.</param>
    public List<string> Beside(IEnumerable<string> dd2s, IEnumerable<string> before) =>
        dd2s.Where(q => !Has(q)).Concat((before ?? Enumerable.Empty<string>()).Where(Has)).ToList();

    /// <summary>What a hero's quirks change among the things DD1's rules decide.</summary>
    public IEnumerable<Dd1Buff> Buffs(IEnumerable<string> quirks) => _own.Count == 0 || quirks == null ? Enumerable.Empty<Dd1Buff>()
        : quirks.Select(Get).Where(q => q != null).SelectMany(q => q.Buffs).Select(_buffs.Get).Where(b => b != null);

    /// <summary>What draws a hero with these quirks to curios. A quirk both games have (Bloodthirsty) does in DD1's halls what it did there.</summary>
    public IEnumerable<Urge> Urges(string heroId, IEnumerable<string> quirks) =>
        quirks.Select(q => Urge.Of(heroId, Dd1(q))).Where(u => u != null);

    private Dd1Quirk Dd1(string id) => _lore.Quirks.TryGetValue(id, out var own) || _lore.Quirks.TryGetValue(QuirkPool.Bare(id), out own) ? own : null;

    /// <summary>
    /// The turn of one of these when a hero gains a quirk by chance: as often as they come up among all DD1 has of that kind.
    /// Null is DD2's turn.
    /// </summary>
    /// <param name="held">The quirks the hero has. Nobody gets what contradicts one of them.</param>
    public string Draw(bool positive, IReadOnlyCollection<string> held, Rng rng)
    {
        var all = _lore.Quirks.Values.Where(q => !q.Disease && !q.OnlyGiven && q.Positive == positive).ToList();
        if (_own.Count == 0 || all.Count == 0 || rng.Next(all.Count) >= all.Count(q => Has(q.Id))) return null;
        var pool = all.Select(q => q.Id).Where(id => Has(id) && !held.Contains(id) && !held.Any(h => QuirkPool.Contradict(h, id, _lore.QuirkFoes)))
            .OrderBy(id => id, StringComparer.Ordinal).ToList();
        return pool.Count == 0 ? null : rng.Pick(pool);
    }

    public string Name(string id) => Has(id) ? _lore.Text("str_quirk_name_" + id) ?? id.Replace('_', ' ') : null;

    /// <summary>What the player is told of it: every effect, and DD1's line about whoever has it. What they will not do in the Hamlet the
    /// caller adds.</summary>
    public QuirkWords Words(string id)
    {
        if (Get(id) is not { } quirk) return null;
        var effects = Buffs(new[] { id }).Select(Dd1TrinketEffect.Adapt).Where(e => e is { Idle: false }).ToList();
        string lines = Joined(Dd1TrinketEffect.Lines(effects).Concat(Compulsion.Tell(Urge.Of(null, quirk)))), story = _lore.Text("str_quirk_description_" + id)?.Trim();
        // The odds at the gambling table would tell nobody anything: DD1's own line has to say it.
        if (lines == null && !_minded.Contains(id)) (lines, story) = (story, null);
        return QuirkWords.Told(lines, Joined(Dd1TrinketEffect.Notes(effects)), story);
    }

    private static string Joined(IEnumerable<string> lines) => string.Join("\n", lines) is { Length: > 0 } text ? text : null;

    /// <summary>Compulsions of a quirk that both games have: DD2's own text knows nothing of them.</summary>
    public IEnumerable<string> Compelled(string id) => Has(id) ? Enumerable.Empty<string>() : Compulsion.Tell(Urge.Of(null, Dd1(id)));
}
