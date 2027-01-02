using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Item;
using Assets.Code.Library;
using Assets.Code.Quirk;
using Assets.Code.Utils;
using DarkestDungeon3.Core;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd1;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// DD2's heroes, quirks and trinkets as the Hamlet sees them. DD1 quirks are matched to DD2 quirks by id when
/// both games have one, otherwise to a DD2 quirk of the same kind (positive / negative / disease), chosen
/// stably from the DD1 id so the same DD1 quirk always becomes the same DD2 quirk.
/// </summary>
internal sealed class Dd2Catalog : IHeroCatalog
{
    private readonly Dd1Lore _lore;
    private IReadOnlyList<string> _classes;
    private int _classAvailability;

    public Dd2Catalog(Dd1Lore lore) => _lore = lore;

    /// <summary>The stagecoach's classes, including each DLC hero once its owned DD2 resource is available.</summary>
    public IReadOnlyList<string> RecruitableClasses
    {
        get
        {
            bool crusader = ActorResources.Has(RecruitClasses.Crusader) == true;
            bool duelist = ActorResources.Has(RecruitClasses.Duelist) == true;
            bool abomination = ActorResources.Has(RecruitClasses.Abomination) == true;
            bool shieldbreaker = Dd1HeroClasses.Available(RecruitClasses.Shieldbreaker);
            int availability = (crusader ? 1 : 0) | (duelist ? 2 : 0) | (abomination ? 4 : 0) | (shieldbreaker ? 8 : 0);
            if (_classes == null || availability != _classAvailability)
            {
                _classes = RecruitClasses.For(crusader, shieldbreaker, duelist, abomination);
                _classAvailability = availability;
                Plugin.Log.LogInfo("[stagecoach] classes: " + string.Join(", ", _classes));
            }
            return _classes;
        }
    }

    public string RandomName(string classId, Rng rng) => _lore.RandomName(rng);

    // DD2's quirk and item libraries only exist inside a run; the Hamlet reads DD2's data tables instead.
    private static Core.Dd2Data.Dd2Tables _tables;
    public static Core.Dd2Data.Dd2Tables Tables => Runtime.Session.Current?.Dd2Data ?? (_tables ??= LoadTables());

    private static Core.Dd2Data.Dd2Tables LoadTables()
    {
        var t = Core.Dd2Data.Dd2Tables.Load(System.IO.Path.Combine(UnityEngine.Application.streamingAssetsPath, "Excel"));
        Plugin.Log.LogInfo($"[dd2] data tables: {t.Quirks.Count} quirks, {t.Trinkets.Count} trinkets");
        return t;
    }

    private static IEnumerable<Core.Dd2Data.Dd2Quirk> AllQuirks => Tables.Quirks.Values;

    /// <summary>DD2's QuirkDefinition (inside a run only), for putting a quirk on an actor.</summary>
    public static QuirkDefinition Definition(string id) =>
        id != null && SingletonMonoBehaviour<Library<string, QuirkDefinition>>.Instance is { } lib && lib.TryGetLibraryElement(id, out var q) ? q : null;

    public IReadOnlyList<string> StartingQuirks(string classId, Rng rng, int positives, int negatives)
    {
        // DD2's own starting pools (pos_start / neg_start), sorted so a seed always gives the same quirks.
        var pos = AllQuirks.Where(q => q.CanGenerate(classId) && q.IsPositive && !q.IsDisease && q.IsStarting).OrderBy(q => q.Id, StringComparer.Ordinal).ToList();
        var neg = AllQuirks.Where(q => q.CanGenerate(classId) && q.IsNegative && !q.IsDisease && q.IsStarting).OrderBy(q => q.Id, StringComparer.Ordinal).ToList();
        var result = new List<string>();
        void Draw(List<Core.Dd2Data.Dd2Quirk> from, int count)
        {
            for (; count > 0 && from.Count > 0; count--)
            {
                var quirk = rng.Pick(from);
                from.Remove(quirk);
                result.Add(quirk.Id);
            }
        }
        Draw(pos, positives);
        Draw(neg, negatives);
        return result;
    }

    /// <summary>The DD2 quirk standing in for a DD1 quirk: same id if DD2 has it, else one of the same kind.</summary>
    public string MapDd1Quirk(string dd1QuirkId) => MapDd1Quirk(dd1QuirkId, null);

    public string MapDd1Quirk(string dd1QuirkId, string classId)
    {
        if (dd1QuirkId == null) return null;
        if (Tables.Quirks.TryGetValue(dd1QuirkId, out var direct) && direct.CanGenerate(classId)) return dd1QuirkId;
        foreach (var guess in new[] { "quirk_" + dd1QuirkId, "quirk_" + dd1QuirkId + "_pos", "quirk_" + dd1QuirkId + "_neg" })
            if (Tables.Quirks.TryGetValue(guess, out var exact) && exact.CanGenerate(classId)) return guess;
        var (positive, disease) = _lore.Quirks.TryGetValue(dd1QuirkId, out var kind) ? kind : (false, false);
        var pool = AllQuirks.Where(q => q.CanGenerate(classId) && (disease ? q.IsDisease : positive ? q.IsPositive && !q.IsDisease : q.IsNegative && !q.IsDisease))
                            .OrderBy(q => q.Id, StringComparer.Ordinal).ToList();
        if (pool.Count == 0) return null;
        int h = 17;
        foreach (char c in dd1QuirkId) h = unchecked(h * 31 + c);
        return pool[(int)((uint)h % (uint)pool.Count)].Id;
    }

    public string QuirkFromQuest(bool positive, bool disease, string classId, IReadOnlyCollection<string> held, Rng rng) =>
        Core.Dd2Data.QuirkPool.Draw(AllQuirks, _lore.QuirkFoes, positive, disease, classId, held, rng);

    public QuirkDefinition QuirkFor(string dd1QuirkId, string classId = null) => Definition(MapDd1Quirk(dd1QuirkId, classId));

    public bool IsDisease(string quirkId) => quirkId != null && Tables.Quirks.TryGetValue(quirkId, out var q) && q.IsDisease;
    public bool IsPositive(string quirkId) => quirkId != null && Tables.Quirks.TryGetValue(quirkId, out var q) && q.IsPositive;

    /// <summary>A trinket of a DD1 rarity, from either game. Of DD1's own a piece that may be owned only so many times
    /// stays away once the estate has that many.</summary>
    public string RandomTrinket(string rarity, Rng rng, string forClass = null)
    {
        var own = Dd1Finds(rarity, forClass);
        var pool = Core.Dd2Data.TrinketPool.For(Tables.Trinkets.Values, rarity, forClass);
        if (own.Count > 0 && (pool.Count == 0 || Core.Dd2Data.TrinketPool.OnlyInDd1(rarity) || rng.Chance(Core.Dd2Data.TrinketPool.Dd1Share)))
            return Core.Expedition.FadedMemory.TrinketPrefix + rng.Pick(own).Id;
        return pool.Count > 0 ? rng.Pick(pool).Id : null;
    }

    private List<Core.Dd1.Dd1Trinket> Dd1Finds(string rarity, string forClass)
    {
        var session = Runtime.Session.Current;
        if (session?.MemoryTrinkets == null || session.Campaign?.HeroUpgrades == null) return new List<Core.Dd1.Dd1Trinket>();
        var classes = new HashSet<string>((forClass != null ? new[] { forClass } : RecruitableClasses).Select(session.Campaign.HeroUpgrades.Dd1Class));
        var owned = (session.Save?.Estate?.OwnedTrinkets(session.Save.Expedition?.Pack) ?? Enumerable.Empty<string>()).ToLookup(id => id);
        return session.MemoryTrinkets.Finds(rarity, session.Content.Buffs.Get, classes)
            .Where(t => t.Limit <= 0 || owned[Core.Expedition.FadedMemory.TrinketPrefix + t.Id].Count() < t.Limit).ToList();
    }

    /// <summary>DD2's own by DD1's scale: what lies about on its roads counts as uncommon.</summary>
    public string TrinketRarity(string trinketId) => Dd1TrinketData.Get(trinketId) is { } memory ? memory.Rarity
        : !Tables.Trinkets.TryGetValue(trinketId ?? "", out var t) ? "uncommon"
        : t.Rarity switch { "ancestral" => "ancestral", "epic" or "cultist" => "very_rare", "rare" => "rare", _ => "uncommon" };

    public bool TrinketFits(string trinketId, string classId) =>
        Dd1TrinketData.Get(trinketId) is { } memory ? memory.HeroClasses.Count == 0
            || memory.HeroClasses.Contains(Runtime.Session.Current.Campaign.HeroUpgrades.Dd1Class(classId))
            : trinketId == null || !Tables.Trinkets.TryGetValue(trinketId, out var t) || t.IsForHero(classId);

    public int TrinketEquipLimit(string trinketId) =>
        Tables.Trinkets.TryGetValue(trinketId, out var t) ? t.EquipLimit : 1;

    /// <summary>DD1 prices by rarity (the Nomad Wagon sells DD2 trinkets at DD1 prices).</summary>
    public int TrinketPrice(string trinketId)
    {
        if (Dd1TrinketData.Get(trinketId) is { } memory) return memory.Price;
        string dd2 = trinketId != null && Tables.Trinkets.TryGetValue(trinketId, out var t) ? t.Rarity : "common";
        string rarity = dd2 switch { "epic" => "very_rare", "ancestral" => "very_rare", "rare" => "rare", _ => "common" };
        return _lore.TrinketPriceByRarity.TryGetValue(rarity, out var p) ? p : 7500;
    }
}
