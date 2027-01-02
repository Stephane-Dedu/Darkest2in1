using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd1;

namespace DarkestDungeon3.Core.Expedition;

/// <summary>What happened when a hero touched a curio.</summary>
public sealed class CurioReport
{
    /// <summary>The part of <see cref="Loot"/> the pack had no room for (still on DD1's loot scroll).</summary>
    public List<LootDrop> LeftBehind = new();
    public string CurioId, HeroId, ItemUsed;
    public string OutcomeType;
    public string Text;
    public List<LootDrop> Loot = new();
    /// <summary>DD1's names of the effects it had, and what the player has to do about a wound.</summary>
    public List<string> Effects = new(), Wounds = new();
    /// <summary>The buffs somebody carries from it to the end of the quest.</summary>
    public List<string> Buffs = new();
    /// <summary>What it did to the party's light.</summary>
    public float Light;
    public string QuirkGained, Purged;
    public bool Scouted;
    /// <summary>What made them do it, when nobody had asked them to, and what they kept of it for themselves.</summary>
    public Urge Urge;
    public List<LootDrop> Kept = new();
    /// <summary>The set fight it called up (a <c>named:</c> row of DD1's encounter tables), else null: the Shambler's Altar.</summary>
    public string Summoned;
    /// <summary>Which of the curio's items was laid on it, counted from 1 as DD1's table lists them. 0 is the bare hand.</summary>
    public int ItemNumber;
    /// <summary>DD1 calls the effect it had a good or a bad one; null when it had none, or one that is neither.</summary>
    public bool? EffectIsGood;

    /// <summary>What came of it as DD1's sounds sort it ("result_category"): 0 bad, 1 neither, 2 good.</summary>
    public int Category(Func<string, bool> goodQuirk) => OutcomeType switch
    {
        "Loot" or "Scouting" or "Purge" => 2,
        "Disease" or "Summon" => 0,
        "Quirk" when QuirkGained != null => goodQuirk(QuirkGained) ? 2 : 0,
        "Effect" when EffectIsGood is { } good => good ? 2 : 0,
        _ => 1,
    };

    /// <summary>JSON restores shared loot objects as copies. Rebind waiting drops to their display entries without
    /// changing counts or producing rewards; identical entries are matched only once.</summary>
    internal void RestoreLootLinks()
    {
        var matched = new HashSet<LootDrop>();
        for (int i = 0; i < LeftBehind.Count; i++)
        {
            var waiting = LeftBehind[i];
            if (Loot.Contains(waiting)) { matched.Add(waiting); continue; }
            var display = Loot.FirstOrDefault(d => !matched.Contains(d)
                && d.Type == waiting.Type && d.Id == waiting.Id && d.Amount == waiting.Amount);
            if (display == null) continue;
            LeftBehind[i] = display;
            matched.Add(display);
        }
    }
}

/// <summary>DD1 curio resolution: pick an outcome by weight (or the item interaction), then apply it.</summary>
public sealed class CurioResolver
{
    /// <summary>DD1's words where its table names no quirk or disease: any good one, any bad one, any disease, and in the Crimson
    /// Court perhaps its curse.</summary>
    public const string AnyGood = "positive", AnyBad = "negative", AnyDisease = "random", Curse = "curio_curse";
    /// <summary>How often that curse takes hold.</summary>
    public const float CurseChance = .3f;

    /// <summary>Which quirk or disease such a word means for a hero who has these already, or null for none.</summary>
    /// <param name="word">What DD1's table says: one of the words above, or the id of a quirk or disease.</param>
    public static string Meant(string word, IHeroCatalog catalog, string classId, IReadOnlyCollection<string> held, Rng rng) => word switch
    {
        AnyGood => catalog.QuirkFromQuest(positive: true, disease: false, classId, held, rng),
        AnyBad => catalog.QuirkFromQuest(positive: false, disease: false, classId, held, rng),
        AnyDisease => catalog.QuirkFromQuest(positive: false, disease: true, classId, held, rng),
        Curse => rng.Chance(CurseChance) ? catalog.QuirkFromQuest(positive: false, disease: true, classId, held, rng) : null,
        _ => catalog.MapDd1Quirk(word, classId),
    };

    /// <summary>DD1 heroes have ~20-40 HP; effects with absolute numbers become fractions of a typical 30.</summary>
    public const float TypicalDd1Hp = 30f;

    private readonly CurioLibrary _curios;
    private readonly EffectLibrary _effects;
    private readonly LootTables _loot;
    private readonly Dictionary<string, LootTables> _contentLoot;

    public CurioResolver(CurioLibrary curios, EffectLibrary effects, LootTables loot)
    {
        _curios = curios;
        _effects = effects;
        _loot = loot;
    }

    /// <summary>Explicit content views, validated before an interaction can consume supplies or RNG.</summary>
    public CurioResolver(CurioLibrary curios, EffectLibrary effects, LootTables loot,
                         IReadOnlyDictionary<string, LootTables> contentLoot) : this(curios, effects, loot)
    {
        if (contentLoot == null) throw new ArgumentNullException(nameof(contentLoot));
        _contentLoot = new Dictionary<string, LootTables>(StringComparer.Ordinal);
        foreach (string id in curios.Curios.Keys)
        {
            string source = curios.ContentSourceOf(id);
            if (source == null) throw new InvalidOperationException($"Curio {id} has no content ownership metadata");
            if (source == "base" || _contentLoot.ContainsKey(source)) continue;
            if (!contentLoot.TryGetValue(source, out var scoped) || scoped == null)
                throw new InvalidOperationException($"Curio loot content is unavailable: {source}");
            _contentLoot.Add(source, scoped);
        }
    }

    private LootTables LootFor(string curioId)
    {
        if (_contentLoot == null) return _loot;
        string source = _curios.ContentSourceOf(curioId);
        if (source == "base") return _loot;
        if (source != null && _contentLoot.TryGetValue(source, out var scoped)) return scoped;
        throw new InvalidOperationException($"Curio {curioId} has no validated loot content");
    }
    public string SpriteOf(string curioId) => _curios.SpriteOf(curioId);
    public string WordsOf(string curioId) => _curios.WordsOf(curioId);
    public string SoundOf(string curioId) => _curios.SoundOf(curioId);

    /// <summary>A click on it is all it takes: a sack, a crate. DD1 asks nothing about those.</summary>
    public bool OpensAtOnce(string curioId) => _curios.Get(curioId) is { Full: false };

    /// <summary>It can be given something out of the pack.</summary>
    public bool TakesItems(string curioId) => _curios.Get(curioId) is { Full: true };

    /// <summary>Items that do something special on this curio (e.g. a skeleton key on a locked strongbox).</summary>
    public IEnumerable<string> UsefulItems(string curioId) => _curios.Get(curioId)?.Items.Select(i => i.Item) ?? Enumerable.Empty<string>();

    /// <summary>What an item does to it, by DD1's name of the sign that reminds the player (<see cref="CurioLessons"/>). Null: nothing.</summary>
    public string SignOf(string curioId, string item) => _curios.Get(curioId)?.Items.FirstOrDefault(i => i.Item == item)?.Sign;

    /// <summary>The set fights (<c>named:</c> rows) this curio can call up, by hand or with an item: the Shambler's Altar.</summary>
    public IEnumerable<string> Summons(string curioId) => _curios.Get(curioId) is not { } def ? Enumerable.Empty<string>()
        : def.Outcomes.Concat(def.Items.Select(i => i.Outcome)).Where(o => o?.Type == "Summon")
            .SelectMany(o => o.Results.Select(r => r.Name)).Distinct();

    /// <summary>A chest or anything else DD1 tags as treasure.</summary>
    public bool IsTreasure(string curioId) => TagsOf(curioId).Contains("Treasure");

    /// <summary>What DD1 calls it: "Body", "Worship", and nearly always "All".</summary>
    public IReadOnlyCollection<string> TagsOf(string curioId) => _curios.Get(curioId)?.Tags is { } tags ? tags : Array.Empty<string>();

    /// <param name="moreDraws">In the dark a treasure is richer: the chance (0 to 1) of each draw to bring another.</param>
    public CurioReport Resolve(string curioId, string heroId, string itemId, ExpeditionState state, IParty party, Rng rng,
                               float moreDraws = 0f)
    {
        var report = new CurioReport { CurioId = curioId, HeroId = heroId };
        var def = _curios.Get(curioId);
        if (def == null)
        {
            report.OutcomeType = "Nothing";
            report.Text = "There is nothing of interest here.";
            return report;
        }

        var loot = LootFor(curioId);
        CurioOutcome outcome;
        var interaction = itemId == null ? null : def.Items.FirstOrDefault(i => i.Item == itemId);
        if (interaction != null && state.Pack.TryUse(itemId))
        {
            report.ItemUsed = itemId;
            report.ItemNumber = def.Items.IndexOf(interaction) + 1;
            outcome = interaction.Outcome;
        }
        else
        {
            outcome = PickWeighted(def.Outcomes, o => o.Weight, rng);
        }

        report.OutcomeType = outcome?.Type ?? "Nothing";
        report.Text = outcome?.Text;
        if (outcome == null) return report;

        int difficulty = state.Quest?.Difficulty ?? 1;
        string zone = Core.Dungeon.ZoneBase.Of(state.Quest?.Dungeon) ?? "";
        switch (outcome.Type)
        {
            case "Loot":
                // Every listed table is drawn; the weight column is the number of draws.
                if (!IsTreasure(curioId)) moreDraws = 0f;
                foreach (var r in outcome.Results)
                {
                    int draws = Math.Max(1, (int)r.Weight);
                    for (int i = moreDraws > 0f ? draws : 0; i > 0; i--) if (rng.Chance(moreDraws)) draws++;
                    report.Loot.AddRange(loot.Roll(r.Name, draws, difficulty, zone, rng));
                }
                break;
            case "Effect":
                var effect = PickWeighted(outcome.Results, r => r.Weight, rng);
                if (effect != null) ApplyCurioEffect(curioId, effect.Name, heroId, party, rng, report, state);
                break;
            case "Quirk":
            case "Disease":
                var quirk = PickWeighted(outcome.Results, r => r.Weight, rng);
                if (quirk != null) report.QuirkGained = party.AddDd1Quirk(heroId, quirk.Name, rng);
                break;
            case "Purge":
                report.Purged = party.PurgeNegative(heroId);
                break;
            case "Scouting":
                foreach (var room in state.Map.QuestRooms) room.Scouted = true;
                foreach (var tile in state.Map.AllTiles)
                {
                    tile.Scouted = true;
                    if (tile.SecretRoomId >= 0 && tile.SecretDoorAlwaysAccessible)
                        state.Map.Room(tile.SecretRoomId).Scouted = true;
                }
                report.Scouted = true;
                break;
            case "Summon":
                report.Summoned = PickWeighted(outcome.Results, r => r.Weight, rng)?.Name;
                break;
        }
        return report;
    }

    private void ApplyCurioEffect(string curioId, string effectName, string heroId, IParty party,
                                  Rng rng, CurioReport report, ExpeditionState state)
    {
        var e = _effects.Get(effectName);
        if (report != null) report.EffectIsGood = e?.Str("curio_result_type") switch { "positive" => true, "negative" => false, _ => null };
        string target = e?.Str("target");
        bool contentHealing = _contentLoot != null && _curios.ContentSourceOf(curioId) != "base"
            && (target == "performer" || target == "performer_group")
            && (e.Float("heal_percent") > 0 || e.Float("healstress") > 0);
        if (!contentHealing) { ApplyEffect(effectName, heroId, party, rng, report, state); return; }

        report?.Effects.Add(effectName);
        var targets = target == "performer_group" ? party.Alive.ToArray() : new[] { heroId };
        foreach (string recipient in targets)
            ApplyEffectToHero(e, effectName, recipient, party, rng, report, state, percentageHealing: true);
    }

    /// <summary>Apply a DD1 effect out of combat: stress, stress relief, healing, and damage over time.</summary>
    public void ApplyEffect(string effectName, string heroId, IParty party, Rng rng, CurioReport report = null, ExpeditionState state = null)
    {
        var e = _effects.Get(effectName);
        report?.Effects.Add(effectName);
        if (e == null) return;
        ApplyEffectToHero(e, effectName, heroId, party, rng, report, state, percentageHealing: false);
    }

    private static void ApplyEffectToHero(DarkestRecord e, string effectName, string heroId, IParty party,
                                          Rng rng, CurioReport report, ExpeditionState state, bool percentageHealing)
    {
        if (report != null && e.Str("target") == "global")
        {
            report.Light += e.Float("torch_increase") - e.Float("torch_decrease");
            return;
        }
        if ((party as IResolveParty)?.Allows(heroId,"effect:"+effectName)==false) return;

        float stress = e.Float("stress");
        if (stress > 0) AddDd1Stress(party, heroId, stress, rng, effectName);
        float relief = e.Float("healstress");
        if (relief > 0) AddDd1Stress(party, heroId, -relief, rng, effectName);

        float heal = e.Float("heal");
        if (heal > 0) party.Heal(heroId, heal / TypicalDd1Hp);
        float percent = percentageHealing ? e.Float("heal_percent") : 0;
        if (percent > 0) party.Heal(heroId, percent);

        if (state != null && e.Int("cure") > 0) state.TravelEffects.RemoveAll(wound => wound.HeroId == heroId);
        if (state != null) GiveBuffs(e, heroId, party, rng, report, state);

        // Keep the treatment window. Effects tick on later movement, never on resolution or resume.
        foreach (var (field, kind) in new[] { ("dotPoison", "blight"), ("dotBleed", "bleed") })
        {
            float dot = e.Float(field);
            if (dot <= 0 || state == null) continue;
            float resistance = (party as ITravelResistance)?.Resistance(heroId, kind) ?? 0f;
            if (!rng.Chance(Math.Max(0f, e.Float("chance", fallback: 1f) - resistance))) continue;
            state.TravelEffects.Add(new TravelEffect { HeroId = heroId, Kind = kind,
                DamageFraction = dot / TypicalDd1Hp, TurnsLeft = Math.Max(1, e.Int("duration", fallback: 1)) });
            report?.Wounds.Add(kind == "bleed" ? "Bleeding. Use a bandage before travelling." : "Blighted. Use antivenom before travelling.");
        }
    }

    /// <summary>DD1: what a curio leaves on a hero stays to the end of the quest, a camp does not end it. A curse may be
    /// resisted, as in a fight.</summary>
    private static void GiveBuffs(DarkestRecord e, string heroId, IParty party, Rng rng, CurioReport report, ExpeditionState state)
    {
        var buffs = Dd1Buffs.OfEffect(e).ToList();
        if (buffs.Count == 0) return;
        if (e.Str("curio_result_type") == "negative" && e.Str("target") == "target"
            && !rng.Chance(Math.Max(0f, e.Float("chance", fallback: 1f) - ((party as ITravelResistance)?.Resistance(heroId, "debuff") ?? 0f)))) return;
        if (!state.PendingBuffs.TryGetValue(heroId, out var carried)) state.PendingBuffs[heroId] = carried = new List<string>();
        foreach (string id in buffs)
        {
            if (!carried.Contains(id)) carried.Add(id);
            if (report != null && !report.Buffs.Contains(id)) report.Buffs.Add(id);
        }
    }

    private static void AddDd1Stress(IParty party, string heroId, float dd1, Rng rng, string cause)
    {
        if (dd1 != 0) party.AddStress(heroId,ResolveStress.Units(dd1),cause);
    }

    private static T PickWeighted<T>(IList<T> items, Func<T, float> weight, Rng rng) where T : class
    {
        float total = items.Sum(weight);
        if (total <= 0) return items.FirstOrDefault();
        double roll = rng.NextDouble() * total;
        foreach (var item in items)
        {
            roll -= weight(item);
            if (roll < 0) return item;
        }
        return items.LastOrDefault();
    }
}
