using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;

namespace DarkestDungeon3.Core.Tests;

/// <summary>What a curio's report tells DD1's sounds: which item was laid on it, and whether good came of it.</summary>
public class CurioReportTests
{
    private const string Hero = "hero";
    private static readonly CurioResolver Curios = CrawlContent.Load(Dd1TestInstall.Find()).Curios;

    private static CurioReport Touch(string curio, string item, int seed)
    {
        var state = new ExpeditionState { Map = new DungeonMap(), Quest = new QuestOffer { Difficulty = 1, Dungeon = "crypts" } };
        if (item != null) state.Pack.Add(item, 1);
        return Curios.Resolve(curio, Hero, item, state, new FakeParty(Hero), new Rng(seed));
    }

    [Fact]
    public void ItsItemsAreCountedFromOneAndTheBareHandIsZero()
    {
        Assert.Equal(1, Touch("shamblers_altar", Supply.Torch, 1).ItemNumber);
        Assert.Equal(0, Touch("shamblers_altar", null, 1).ItemNumber);
        // An item it does not know is not laid on it: it stays in the pack, and the hand decides.
        var wrong = Touch("shamblers_altar", Supply.Shovel, 1);
        Assert.Equal(0, wrong.ItemNumber);
        Assert.Null(wrong.ItemUsed);
    }

    [Theory]
    [InlineData("Loot", 2)]
    [InlineData("Scouting", 2)]
    [InlineData("Purge", 2)]
    [InlineData("Disease", 0)]
    [InlineData("Summon", 0)]
    [InlineData("Nothing", 1)]
    public void WhatCameOfItIsGoodOrBadAsDd1CountsIt(string outcome, int category) =>
        Assert.Equal(category, new CurioReport { OutcomeType = outcome }.Category(_ => false));

    [Fact]
    public void AQuirkAndAnEffectAreAsGoodAsTheyAre()
    {
        static bool Good(string quirk) => quirk == "tough";
        Assert.Equal(2, new CurioReport { OutcomeType = "Quirk", QuirkGained = "tough" }.Category(Good));
        Assert.Equal(0, new CurioReport { OutcomeType = "Quirk", QuirkGained = "soft" }.Category(Good));
        Assert.Equal(1, new CurioReport { OutcomeType = "Quirk" }.Category(Good));          // the hero already had it
        Assert.Equal(2, new CurioReport { OutcomeType = "Effect", EffectIsGood = true }.Category(Good));
        Assert.Equal(0, new CurioReport { OutcomeType = "Effect", EffectIsGood = false }.Category(Good));
        Assert.Equal(1, new CurioReport { OutcomeType = "Effect" }.Category(Good));
    }

    [Fact]
    public void Dd1SaysWhichEffectsAreGood()
    {
        // Holy water on the altar of light blesses; the iron maiden only ever hurts or pays.
        var blessed = Touch("altar_of_light", Supply.HolyWater, 3);
        Assert.Equal(("Effect", (bool?)true, 1), (blessed.OutcomeType, blessed.EffectIsGood, blessed.ItemNumber));
        Assert.Contains(Enumerable.Range(1, 60).Select(seed => Touch("travellers_tent", null, seed)),
            r => r.OutcomeType == "Effect" && r.EffectIsGood == false);
    }
}
