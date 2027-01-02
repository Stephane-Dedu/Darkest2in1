using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;

namespace DarkestDungeon3.Core.Tests;

/// <summary>What a curio leaves on a hero to the end of the quest, what it does to the light, and what DD1 says of it.</summary>
public class CurioGiftTests
{
    private const string Hero = "hero";
    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly CrawlContent Content = CrawlContent.Load(Install);
    private static readonly CurioLibrary Library = CurioLibrary.Load(Install);

    private sealed class Stubborn : IParty, ITravelResistance
    {
        private readonly FakeParty _party = new(Hero);
        public float Resists;
        public float Resistance(string heroId, string kind) => kind == "debuff" ? Resists : 0f;
        public IReadOnlyList<string> Alive => _party.Alive;
        public float HpFraction(string heroId) => _party.HpFraction(heroId);
        public void Damage(string heroId, float f, string cause) => _party.Damage(heroId, f, cause);
        public void Heal(string heroId, float f) => _party.Heal(heroId, f);
        public void AddStress(string heroId, float points, string cause) => _party.AddStress(heroId, points, cause);
        public string AddDd1Quirk(string heroId, string quirk, Rng rng) => _party.AddDd1Quirk(heroId, quirk, rng);
        public string PurgeNegative(string heroId) => _party.PurgeNegative(heroId);
        public string CureDisease(string heroId) => _party.CureDisease(heroId);
    }

    /// <summary>DD1 opens these as soon as they are clicked; about everything else it asks, and takes an item.</summary>
    [Fact]
    public void SacksCratesAndPacksAskNothing()
    {
        foreach (string plain in new[] { "sack", "crate", "discarded_pack", "sconce" })
        {
            Assert.True(Content.Curios.OpensAtOnce(plain), plain);
            Assert.False(Content.Curios.TakesItems(plain), plain);
            Assert.Empty(Content.Curios.UsefulItems(plain));
        }
        foreach (string full in new[] { "unlocked_strongbox", "heirloom_chest", "troubling_effigy" })
        {
            Assert.False(Content.Curios.OpensAtOnce(full), full);
            Assert.True(Content.Curios.TakesItems(full), full);
        }
        Assert.All(Library.Curios.Values.Where(c => c.Items.Count > 0), c => Assert.True(c.Full, c.Id));
        Assert.False(Content.Curios.OpensAtOnce("altar_of_the_past"));   // one of our own: its page asks
        Assert.False(Content.Curios.TakesItems("altar_of_the_past"));
    }

    private static (CurioReport Report, ExpeditionState State) Touch(string curio, string item, int seed = 1, IParty party = null, ExpeditionState state = null)
    {
        state ??= new ExpeditionState { Map = new DungeonMap(), Quest = new QuestOffer { Difficulty = 1, Dungeon = "crypts" } };
        if (item != null) state.Pack.Add(item, 1);
        return (Content.Curios.Resolve(curio, Hero, item, state, party ?? new FakeParty(Hero), new Rng(seed)), state);
    }

    private static List<(string Sub, float Amount)> Carried(ExpeditionState state) => state.PendingBuffs.TryGetValue(Hero, out var ids)
        ? ids.Select(id => Content.Buffs.Get(id)).Select(b => (b.Sub, b.Amount)).ToList() : new();

    private static CurioReport First(string curio, string outcome) =>
        Enumerable.Range(1, 200).Select(seed => Touch(curio, null, seed).Report).First(r => r.OutcomeType == outcome);

    [Fact]
    public void An_altar_blesses_for_the_whole_quest()
    {
        var (report, state) = Touch("altar_of_light", Supply.HolyWater);   // DD1's "Curio Damage BuffStrong"
        Assert.Equal(new[] { ("damage_low", .3f), ("damage_high", .3f) }, Carried(state));
        Assert.Equal(2, report.Buffs.Count);
        var buff = Content.Buffs.Get(report.Buffs[0]);
        Assert.Equal((0, true, "always"), (buff.Battles, buff.InDungeon, buff.Rule));
        Assert.Equal("+30% DMG", Dd1TrinketEffect.Adapt(buff).Text);
        // the same blessing twice is one, a weaker one beside it counts as well
        Touch("altar_of_light", Supply.HolyWater, state: state);
        Assert.Equal(2, Carried(state).Count);
    }

    [Fact]
    public void A_saved_expedition_still_knows_what_it_carries()
    {
        var (report, _) = Touch("altar_of_light", Supply.HolyWater);
        var fresh = Dd1Buffs.Load(Install);
        Assert.All(report.Buffs, id => Assert.Equal(.3f, fresh.Get(id).Amount));
        Assert.Null(fresh.Get("quest/nonsense"));
        Assert.Null(fresh.Get("quest/combat_stat_add/speed_rating:x"));
    }

    [Fact]
    public void Every_bonus_and_curse_of_DD1s_curios_arrives()
    {
        var names = Library.Curios.Values.SelectMany(c => c.Outcomes.Concat(c.Items.Select(i => i.Outcome)))
            .Where(o => o?.Type == "Effect").SelectMany(o => o.Results).Select(r => r.Name).Distinct();
        var lost = names.Select(n => (Name: n, Effect: Content.Effects.Get(n)))
            .Where(e => e.Effect != null && (e.Effect.Has("combat_stat_buff") || e.Effect.Has("buff_ids")) && !Dd1Buffs.OfEffect(e.Effect).Any());
        Assert.Empty(lost);
        var strange = names.SelectMany(n => Dd1Buffs.OfEffect(Content.Effects.Get(n))).Where(id => Content.Buffs.Get(id) == null);
        Assert.Empty(strange);
    }

    [Fact]
    public void A_curse_can_be_resisted_and_a_blessing_never_is()
    {
        int Cursed(float resists) => Enumerable.Range(1, 60).Count(seed => Touch("fish_idol", null, seed, new Stubborn { Resists = resists }).State.PendingBuffs.Count > 0);
        Assert.True(Cursed(0f) > 5);
        Assert.Equal(0, Cursed(1.2f));
        Assert.NotEmpty(Carried(Touch("altar_of_light", Supply.HolyWater, party: new Stubborn { Resists = 2f }).State));
    }

    [Fact]
    public void Some_change_the_light_and_a_fountain_cures()
    {
        Assert.Equal(100f, Touch("alchemy_table", Supply.Torch).Report.Light);
        Assert.Contains(Enumerable.Range(1, 200), seed => Touch("stack_of_books", null, seed).Report.Light == -25f);
        var state = new ExpeditionState { Map = new DungeonMap(), Quest = new QuestOffer { Difficulty = 1, Dungeon = "crypts" } };
        state.TravelEffects.Add(new TravelEffect { HeroId = Hero, Kind = "bleed", DamageFraction = .1f, TurnsLeft = 3 });
        state.TravelEffects.Add(new TravelEffect { HeroId = "another", Kind = "bleed", DamageFraction = .1f, TurnsLeft = 3 });
        Touch("holy_fountain", Supply.HolyWater, state: state);
        Assert.Equal("another", Assert.Single(state.TravelEffects).HeroId);
    }

    // ---- DD1's words ----

    private static readonly Dictionary<string, string> Words = Read();

    private static Dictionary<string, string> Read()
    {
        var words = new Dictionary<string, string>();
        string all = File.ReadAllText(Install.PathOf("localization", "curios.string_table.xml"));
        all = all.Substring(all.IndexOf("<language id=\"english\">"));
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(all.Substring(0, all.IndexOf("</language>")),
            "<entry id=\"([^\"]+)\"><!\\[CDATA\\[(.*?)\\]\\]>")) words[m.Groups[1].Value] = m.Groups[2].Value;
        return words;
    }

    private static string Told(CurioReport report) => CurioTelling.Keys(report, report.CurioId).Select(k => Words.TryGetValue(k, out var w) ? w : null)
        .FirstOrDefault(w => w != null);

    [Fact]
    public void DD1_has_words_for_nearly_every_outcome()
    {
        Assert.Equal("A terrifying presence is felt nearby!", Told(First("eldritch_altar", "Effect")));
        Assert.Equal("The altar's purpose is purely decorative.", Told(First("eldritch_altar", "Nothing")));
        Assert.Equal("You have curried favor from the gods!", Told(Touch("altar_of_light", Supply.HolyWater).Report));
        Assert.Equal("The pack has a map inside!", Told(First("discarded_pack", "Scouting")));
        var silent = new List<string>();
        foreach (var curio in Library.Curios.Values)
        {
            foreach (var o in curio.Outcomes.Where(o => o.Weight > 0))
                if (Told(new CurioReport { CurioId = curio.Id, OutcomeType = o.Type, Purged = "x" }) == null) silent.Add(curio.Id + " " + o.Type);
            foreach (var i in curio.Items)
                if (Told(new CurioReport { CurioId = curio.Id, OutcomeType = i.Outcome.Type, Purged = "x", ItemUsed = i.Item,
                        Summoned = i.Outcome.Type == "Summon" ? i.Outcome.Results[0].Name : null }) == null) silent.Add(curio.Id + " " + i.Item);
        }
        Assert.True(silent.Count <= 8, string.Join(", ", silent));
    }

    [Fact]
    public void The_effect_and_the_object_of_a_quest_have_words_of_their_own()
    {
        Assert.Equal("This coral is soothing to the mind.", Told(new CurioReport { CurioId = "eerie_coral", OutcomeType = "Effect", Effects = { "eerie_coral_healstress" } }));
        Assert.Equal("The altar has been purified!", Told(new CurioReport { CurioId = "corrupted_altar", OutcomeType = "Quest", ItemUsed = "quest_item+holy_water" }));
        Assert.Equal("A Holy Relic - the object of the search!", Told(new CurioReport { CurioId = "reliquary", OutcomeType = "Quest" }));
        Assert.Equal("No negative quirks to remove.", Told(new CurioReport { CurioId = "eldritch_altar", OutcomeType = "Purge" }));
        Assert.Empty(CurioTelling.Keys(new CurioReport { CurioId = "corrupted_altar", OutcomeType = "NeedsItem" }, "corrupted_altar"));
    }
}
