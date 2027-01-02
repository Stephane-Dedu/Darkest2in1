using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>The camping skills that DD1's expansions bring: the Runaway's own four, and two of the Shieldbreaker's that ask DD2 for something.</summary>
public sealed class RunawayCampTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "dd1-" + Guid.NewGuid().ToString("N"));

    public RunawayCampTests()
    {
        Put("scripts/map_generator.darkest", "");
        Directory.CreateDirectory(Path.Combine(_root, "dungeons"));
        Put("raid/camping/default.camping_skills.json", Skills(
            Skill("encourage", 2, 1, "arbalest,vestal,leper,jester", ("individual", "stress_heal_amount", "", 15)),
            Skill("field_dressing", 2, 1, "arbalest", ("individual", "remove_bleeding", "", 0)),
            Skill("triage", 3, 1, "arbalest", ("party_other", "health_heal_max_health_percent", "", .2f)),
            Skill("restring_crossbow", 3, 1, "arbalest", ("self", "buff", "speedy", 2)),
            Skill("marching_plan", 3, 1, "arbalest", ("party_other", "buff", "speedy", 2)),
            Skill("way_of_serpent", 3, 1, "shieldbreaker", ("party_other", "buff", "through", .15f)),
            Skill("way_of_sway", 2, 1, "shieldbreaker", ("individual", "buff", "hidden", 1))));
        Put("shared/buffs/base.buffs.json", Buffs(Buff("speedy", "combat_stat_add", "speed_rating", 2),
            Buff("through", "ignore_protection", "", .2f), Buff("hidden", "tag_blocked", "", 1)));
    }

    private void Expansion()
    {
        const string hers = "dlc/4964110_fires_edge/features/runaway/";
        Put(hers + "raid/camping/runaway.camping_skills.json", Skills(
            Skill("encourage", 2, 1, "runaway", ("individual", "stress_heal_amount", "", 15)),
            Skill("kindle", 4, 1, "runaway", ("self", "loot", "RW_KINDLE_ASH", 1), ("self", "reduce_ambush_chance", "", 1)),
            Skill("cauterize", 3, 1, "runaway", ("individual", "remove_disease", "", 0)),
            Skill("play_with_fire", 2, 1, "runaway", ("individual", "buff", "on_fire", 0), ("individual", "buff", "careless", .1f)),
            Skill("pickpocket", 1, 3, "runaway", ("self", "loot", "KEYONLY", 1))));
        Put(hers + "shared/buffs/runaway.buffs.json", Buffs(Buff("on_fire", "tag_blocked", "", 0, "Burn On Hit"), Buff("careless", "damage_received_percent", "", .1f)));
        Put(hers + "effects/runaway.effects.darkest", "effect: .name \"Burn On Hit\" .target \"target\" .chance 100% .dotBurn 3 .on_hit true\n");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private void Put(string file, string text)
    {
        string path = Path.Combine(_root, file.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static string Number(float n) => n.ToString(System.Globalization.CultureInfo.InvariantCulture);
    private static string Skills(params string[] skills) =>
        "{\"configuration\":{\"class_specific_number_of_classes_threshold\":4},\"skills\":[" + string.Join(",", skills) + "]}";
    private static string Skill(string id, int cost, int uses, string classes, params (string Whom, string Type, string Sub, float Amount)[] effects) =>
        $"{{\"id\":\"{id}\",\"cost\":{cost},\"use_limit\":{uses},\"hero_classes\":[{string.Join(",", classes.Split(',').Select(c => $"\"{c}\""))}],\"effects\":["
        + string.Join(",", effects.Select(e => $"{{\"selection\":\"{e.Whom}\",\"requirements\":[],\"chance\":{{\"amount\":1.0}},\"type\":\"{e.Type}\",\"sub_type\":\"{e.Sub}\",\"amount\":{Number(e.Amount)}}}")) + "]}";
    private static string Buffs(params string[] buffs) => "{\"buffs\":[" + string.Join(",", buffs) + "]}";
    private static string Buff(string id, string stat, string sub, float amount, string onHit = null) =>
        $"{{\"id\":\"{id}\",\"stat_type\":\"{stat}\",\"stat_sub_type\":\"{sub}\",\"amount\":{Number(amount)},\"duration_type\":\"combat_end\",\"duration\":4,\"rule_type\":\"always\""
        + (onHit == null ? "}" : $",\"attack_additional_effect_ids\":[\"{onHit}\"]}}");

    private Dd1Install Dd1 => Dd1Install.Find(_root);
    private static readonly string[] Hers = { "cauterize", "encourage", "kindle", "pickpocket", "play_with_fire" };
    private static readonly string[] Borrowed = { "encourage", "field_dressing", "marching_plan", "restring_crossbow", "triage" };

    [Fact]
    public void SheHasHerOwnWhereTheExpansionIsInstalledAndTheArbalestsElsewhere()
    {
        Assert.Equal(Borrowed, CampingSkills.Load(Dd1).ForClass("runaway").OrderBy(s => s));
        Expansion();
        var camping = CampingSkills.Load(Dd1);
        Assert.Equal(Hers, camping.ForClass("runaway").OrderBy(s => s));
        Assert.Equal(Borrowed, camping.ForClass("arbalest").OrderBy(s => s));
        Assert.All(camping.Starting("runaway", new Rng(3)), id => Assert.Contains(id, Hers));
    }

    [Fact]
    public void WhoeverLearnedTheArbalestsHasAsManyOfHerOwn()
    {
        HeroRecord Hired(string cls) => new() { ClassId = cls, CampingSkills = new() { "triage", "encourage", "restring_crossbow", "field_dressing" }, CampingBrought = new() { "field_dressing", "encourage" } };
        var early = Hired("runaway");
        Assert.False(CampingSkills.Load(Dd1).GiveOwn(early));
        Assert.Equal(Hired("runaway").CampingSkills, early.CampingSkills);

        Expansion();
        var camping = CampingSkills.Load(Dd1);
        Assert.True(camping.GiveOwn(early));
        Assert.Equal(new[] { "kindle", "encourage", "play_with_fire", "cauterize" }, early.CampingSkills);
        Assert.Equal(new[] { "cauterize", "encourage" }, early.CampingBrought);
        Assert.False(camping.GiveOwn(early));

        var never = new HeroRecord { ClassId = "runaway", CampingSkills = new() { "marching_plan" } };
        Assert.True(camping.GiveOwn(never));
        Assert.Null(never.CampingBrought);
        Assert.Equal("pickpocket", Assert.Single(never.CampingSkills));
        Assert.False(camping.GiveOwn(Hired("arbalest")));
    }

    [Fact]
    public void TheSkillsSayWhatTheyDo()
    {
        Expansion();
        var camping = CampingSkills.Load(Dd1);
        string[] Told(string id) => camping.DescribeAll(camping.Get(id)).ToArray();
        Assert.Equal(new[] { "All Companions: Blows set fire: 2 Burn (2 Battles)", "Self Only: Prevents nighttime ambush" }, Told("kindle"));
        Assert.Equal(new[] { "One Companion: Blows set fire: 3 Burn (4 Battles)", "One Companion: +10% DMG Taken (4 Battles)" }, Told("play_with_fire"));
        Assert.Equal(new[] { "Self Only: Finds a skeleton key" }, Told("pickpocket"));
        Assert.Equal(new[] { "All Companions: +30% DMG (vs Block) (4 Battles)" }, Told("way_of_serpent"));
        Assert.Equal(new[] { "One Companion: Cannot be marked (4 Battles)" }, Told("way_of_sway"));
    }

    [Fact]
    public void Dd2IsAskedForAFireNobodyResistsAndForAWordOnWhoCannotBeMarked()
    {
        Expansion();
        var buffs = Dd1Buffs.Load(Dd1);
        var fire = Dd1TrinketEffect.Adapt(buffs.Get("on_fire"));
        Assert.Equal(("dot_medium_burn_nr", null, null, null, false), (fire.OnHit, fire.Stats, fire.Tag, fire.Condition, fire.Idle));
        Assert.Equal("dot_small_burn_nr", Dd1TrinketEffect.Adapt(buffs.Get(Dd1Buffs.Embers)).OnHit);
        var unseen = Dd1TrinketEffect.Adapt(buffs.Get("hidden"));
        Assert.Equal((Dd1TrinketEffect.Unmarkable, null, null, false), (unseen.Tag, unseen.Stats, unseen.OnHit, unseen.Idle));

        var rules = new Dd1FoeRules(_ => null, _ => null, _ => null);
        string mark = rules.MarkOnly();
        string may = Assert.Single(rules.All, r => r.Kind == "Condition").Id;
        Assert.Contains("all_conditions," + may, Assert.Single(rules.All, r => r.Id == mark).Text);
        Assert.Contains(Dd1TrinketEffect.Unmarkable, Assert.Single(rules.All, r => r.Id == may).Text);
    }

    [Fact]
    public void KindleWarmsTheThreeOthersForTwoBattles()
    {
        Expansion();
        var content = new CrawlContent { Camping = CampingSkills.Load(Dd1), Buffs = Dd1Buffs.Load(Dd1) };
        var state = new ExpeditionState { Map = new DungeonMap(), Seed = 1, Party = { "her", "b", "c", "d" }, Camp = new CampState { RespiteLeft = 12 } };
        state.CampSkills["her"] = new() { "kindle" };
        var crawl = new Crawl(state, new CrawlRules(), new FakeParty("her", "b", "c", "d"), content);

        Assert.True(crawl.UseCampSkill("her", "kindle"));
        Assert.Equal(new[] { "b", "c", "d" }, crawl.FightBuffs().Where(b => b.Buff.Burn == 2).Select(b => b.Hero).OrderBy(h => h));
        Assert.Equal(2, crawl.BattlesLeft("b", content.Buffs.Get(Dd1Buffs.Embers)));
        Assert.Equal(1f, state.Camp.AmbushReduction);
        Assert.Contains("Bonuses\nBlows set fire: 2 Burn (2 Battles)", HeroPanel.Tray(false, 0f, Array.Empty<TravelEffect>(),
            crawl.FightBuffs().Where(b => b.Hero == "b").Select(b => (b.Buff, crawl.BattlesLeft("b", b.Buff))).ToList()).Select(t => t.Tip));
    }
}
