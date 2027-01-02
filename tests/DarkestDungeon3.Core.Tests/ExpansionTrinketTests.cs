using System;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Dd1;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>The expansions' trinkets for the classes they brought: found among those of their rarity, and never half working.</summary>
public sealed class ExpansionTrinketTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "dd1-" + Guid.NewGuid().ToString("N"));
    private readonly Dd1Trinkets _trinkets;
    private readonly Dd1Buffs _buffs;

    public ExpansionTrinketTests()
    {
        Put("scripts/map_generator.darkest", "");
        Directory.CreateDirectory(Path.Combine(_root, "dungeons"));
        Put("trinkets/base.entries.trinkets.json", Entries(Entry("ring", "common", 7500, 0, "\"life\"", ""), Entry("crown", "very_rare", 25000, 0, "\"life\"", "")));
        Put("shared/buffs/base.buffs.json", "{\"buffs\":[" + string.Join(",",
            Buff("life", "combat_stat_multiply", "max_hp", .2f), Buff("guarded", "guard_blocked", "", 1f), Buff("fear", "stress_dmg_received_percent", "", -.1f),
            Buff("rage", "combat_stat_multiply", "damage_low", .2f, "stress_above", 85)) + "]}");

        const string shieldbreaker = "dlc/702540_shieldbreaker/";
        Directory.CreateDirectory(Path.Combine(_root, shieldbreaker + "heroes/shieldbreaker"));
        Put(shieldbreaker + "trinkets/shieldbreaker.entries.trinkets.json", Entries(
            Entry("vial", "shieldbreaker", 0, 1, "\"life\"", "\"shieldbreaker\"", "\"visual_rarity\":\"common\""),
            Entry("dagger", "shieldbreaker", 0, 1, "\"life\"", "\"shieldbreaker\"", "\"set_id\":\"pair\""),
            Entry("hand", "shieldbreaker", 0, 1, "\"fear\"", "\"shieldbreaker\"", "\"set_id\":\"pair\""),
            Entry("torch", "shieldbreaker", 0, 1, "\"life\"", "\"shieldbreaker\"", "\"trigger_limit\":3"),
            Entry("heirloom", "common", 7500, 0, "\"life\"", "\"crusader\"")));
        Put(shieldbreaker + "trinkets/shieldbreaker.sets.trinkets.json", "{\"sets\":[{\"id\":\"pair\",\"buffs\":[\"life\",\"fear\",\"guarded\"]}]}");

        const string flagellant = "dlc/580100_crimson_court/features/flagellant/";
        Directory.CreateDirectory(Path.Combine(_root, flagellant + "heroes/flagellant"));
        Put(flagellant + "trinkets/flagellant.entries.trinkets.json", Entries(Entry("scourge", "very_rare", 25000, 0, "\"rage\"", "\"flagellant\"")));
        // The Courtyard has no class of its own: what its bosses leave is not for the other regions.
        Put("dlc/580100_crimson_court/features/crimson_court/trinkets/crimson_court.entries.trinkets.json",
            Entries(Entry("glass", "crimson_court", 25000, 0, "\"life\"", "\"flagellant\"")));

        var dd1 = Dd1Install.Find(_root);
        (_trinkets, _buffs) = (Dd1Trinkets.Load(dd1), Dd1Buffs.Load(dd1));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private void Put(string file, string text)
    {
        string path = Path.Combine(_root, file.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static string Entries(params string[] entries) => "{\"entries\":[" + string.Join(",", entries) + "]}";

    private static string Entry(string id, string rarity, int price, int limit, string buffs, string heroes, string? more = null) =>
        $"{{\"id\":\"{id}\",\"rarity\":\"{rarity}\",\"price\":{price},\"limit\":{limit},\"origin_dungeon\":\"\",\"buffs\":[{buffs}],\"hero_class_requirements\":[{heroes}]{(more == null ? "" : "," + more)}}}";

    private static string Buff(string id, string stat, string sub, float amount, string rule = "always", float number = 0) =>
        FormattableString.Invariant($"{{\"id\":\"{id}\",\"stat_type\":\"{stat}\",\"stat_sub_type\":\"{sub}\",\"amount\":{amount},\"rule_type\":\"{rule}\",\"is_false_rule\":false,\"rule_data\":{{\"float\":{number},\"string\":\"\"}}}}");

    private string[] Finds(string rarity, params string[] classes) => _trinkets.Finds(rarity, _buffs.Get, classes).Select(t => t.Id).ToArray();

    [Fact]
    public void TheyAreFoundAmongThoseOfTheirRarityOnceTheirClassCanWearThem()
    {
        Assert.Equal(new[] { "ring" }, Finds("common", "crusader"));
        Assert.Equal(new[] { "ring", "vial" }, Finds("common", "shieldbreaker"));
        Assert.Equal(new[] { "crown", "dagger", "hand", "scourge" }, Finds("very_rare", "shieldbreaker", "flagellant"));
        Assert.Equal("common", _trinkets.Get("vial").Look);
        Assert.Equal("shieldbreaker", _trinkets.Get("dagger").Look);
    }

    [Theory]
    [InlineData("torch")]      // burns down while it is used
    [InlineData("heirloom")]   // for a class that is not the expansion's
    [InlineData("glass")]
    public void WhatWouldOnlyHalfWorkOrBelongsElsewhereIsUnknown(string id) => Assert.Null(_trinkets.Get(id));

    [Theory]
    [InlineData("vial", 7500)]
    [InlineData("hand", 25000)]
    [InlineData("scourge", 25000)]
    public void WhatDd1NeverSellsCostsWhatOthersOfItsRarityDo(string id, int price) => Assert.Equal(price, _trinkets.Get(id).Price);

    [Fact]
    public void AWholeSetAddsWhatDd2CanDoWithIt()
    {
        Assert.Equal(new[] { "dagger", "hand" }, _trinkets.Pieces(_trinkets.Get("hand").Set).Select(t => t.Id));
        Assert.Empty(_trinkets.Pieces(_trinkets.Get("ring").Set));
        var life = Assert.Single(_trinkets.SetBuffs("pair").Select(b => Dd1TrinketEffect.WithSet(_buffs.Get(b), "pair", 2)).Where(b => b != null));
        Assert.Equal("+20% Max HP", life!.Text);
        Assert.Contains("m_ConditionType,item_equipped_tag,\nm_ConditionActorType,PERFORMER,\nm_ConditionString," + Dd1TrinketEffect.SetTag("pair") + ",\nm_ConditionNumber,2,", life.Condition);
    }

    [Fact]
    public void TheFlagellantStrikesHarderWhileHisStressIsHigh()
    {
        var rage = Dd1TrinketEffect.Adapt(_buffs.Get(_trinkets.Get("scourge").BuffIds.Single()));
        Assert.Equal("+20% DMG (Stress above 85)", rage.Text);
        Assert.Contains("m_ConditionType,stress,\nm_ConditionActorType,PERFORMER,\nm_ConditionString,,\nm_ConditionNumber,8.5,\nm_ConditionNumberType,GREATER_THAN,", rage.Condition);
    }
}
