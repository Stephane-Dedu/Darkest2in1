using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Dd2Data;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>The player sees what a quirk does.</summary>
public class QuirkWordsTests
{
    private static readonly TrinketDescriptions Files = TrinketDescriptions.Load(Dd2TestInstall.StreamingAssets());
    private static readonly Dd2Tables Tables = Dd2Tables.Load(Path.Combine(Dd2TestInstall.StreamingAssets(), "Excel"));

    [Fact]
    public void EveryQuirkAndDiseaseTheCampaignGivesSaysAllItDoes()
    {
        var given = Tables.Quirks.Values.Where(q => q.CanGenerate("vestal")).ToList();
        Assert.True(given.Count > 100, given.Count + " quirks");
        foreach (var quirk in given)
        {
            var words = QuirkWords.Of(Files, quirk.Id);
            Assert.True(words.Complete && !string.IsNullOrWhiteSpace(words.Effects), quirk.Id + ": " + words.Effects);
            Assert.DoesNotContain("  ", words.Effects);
            Assert.DoesNotContain("<", words.Effects);
        }
    }

    [Fact]
    public void WhatNamesAnEnemySaysWhoThatIs()
    {
        var slayer = QuirkWords.Of(Files, "quirk_slayer_of_gentry_pos");
        Assert.Equal("vs Plague Eater: +5% CRIT\nvs Plague Eater: Execution 2", slayer.Effects);
        Assert.Contains("Foetor", slayer.Note);
        Assert.Contains("2 Death Armor", slayer.Note);
        var hater = QuirkWords.Of(Files, "quirk_hatred_of_fanatics_pos");
        Assert.Equal(new[] { "vs Fanatic: -20% DMG Taken", "vs Fanatic: +15% DMG", "vs Fanatic: Gain On Hit: -1 Stress (25%)" }, hater.Effects.Split('\n'));
        var afraid = QuirkWords.Of(Files, "quirk_fear_of_gentry_neg");
        Assert.Equal("Combat Start: Enemy Plague Eater present: +1 Stress (50%)", afraid.Effects);
        Assert.Contains("Foetor", afraid.Note);
        Assert.Equal("Paralyzed by capacious maws and festering wounds.", afraid.Story);
        Assert.Null(QuirkWords.Of(Files, "quirk_tough_pos").Note);
    }

    [Fact]
    public void WhatHasNoUseHereIsLeftOutAndTheStressBarSpeaksOfVirtue()
    {
        Assert.Equal("+15% Virtue Chance", QuirkWords.Of(Files, "quirk_ascetic_pos").Effects);   // nobody grows fond of anybody
        Assert.Contains("+10% Affliction Chance", QuirkWords.Of(Files, "quirk_cowardice_neg").Effects);
        Assert.Null(QuirkWords.Of(Files, "quirk_needler_neg").Effects);
        Assert.Equal("-20% Max HP", QuirkWords.Of(Files, "disease_wasting_disease").Effects);     // and nobody heals in a coach
    }

    [Fact]
    public void WhatDd2KeepsToItselfIsToldToo()
    {
        Assert.Equal("Gain On Hit: Disease (5%)", QuirkWords.Of(Files, "quirk_hypochondria_neg").Effects);
        Assert.StartsWith("Combat Start: -5% Max HP", QuirkWords.Of(Files, "disease_brittle_bones").Effects);
        Assert.Equal(new[] { "Combat Start: Blind x2 when Flame is 50 or more", "Combat Start: -1% Max HP until the quest ends" },
            QuirkWords.Of(Files, "disease_typhoid").Effects.Split('\n'));
        Assert.Equal("On Round 1: +5 Speed", QuirkWords.Of(Files, "quirk_quickdraw_pos").Effects);
        Assert.Contains("Fire Bomb", QuirkWords.Of(Files, "quirk_pyromania_neg").Note);
        Assert.Null(QuirkWords.Of(Files, "no_such_quirk").Effects);
    }
}
