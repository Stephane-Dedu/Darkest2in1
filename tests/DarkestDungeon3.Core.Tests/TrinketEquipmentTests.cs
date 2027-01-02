using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Expedition;
using Newtonsoft.Json;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class TrinketEquipmentTests
{
    private readonly Estate E = new();
    private readonly FakeCatalog C = new();
    private HeroRecord Hero(string id, string cls = "highwayman", params string[] worn)
    {
        var h = new HeroRecord { Id = id, ClassId = cls, Trinkets = worn.ToList() };
        E.Roster.Add(h); return h;
    }
    private bool Move(string id, HeroRecord source, HeroRecord target, int slot, int fromSlot = -1) =>
        TrinketEquipment.Transfer(E, C, id, source?.Id, fromSlot, target, slot);

    [Fact]
    public void DuplicateRefusalDoesNotConsumeTheStashAndUnlimitedItemsStillFit()
    {
        var h = Hero("a", "highwayman", "ring"); E.Trinkets.Add("ring");
        Assert.False(Move("ring", null, h, 1)); Assert.Equal(new[] { "ring" }, E.Trinkets); Assert.Single(h.WornTrinkets);
        h.Trinkets[0] = "unlimited"; E.Trinkets[0] = "unlimited";
        Assert.True(Move("unlimited", null, h, 1)); Assert.Equal(2, h.WornTrinkets.Count());
    }
    [Fact]
    public void StaleSourceAndRestrictedSwapLeaveBothHeroesAndStashUnchanged()
    {
        var a = Hero("a", "jester", "jester_only"); var b = Hero("b", "highwayman", "ring");
        Assert.False(Move("missing", b, a, 0));
        Assert.False(Move("ring", b, a, 0)); // Jester's displaced item cannot move to highwayman.
        Assert.Equal("jester_only", a.TrinketAt(0)); Assert.Equal("ring", b.TrinketAt(0)); Assert.Empty(E.Trinkets);
    }
    [Fact]
    public void SwapReturnsTheDisplacedItemToItsSourceAndMovingWithinAHeroKeepsSlots()
    {
        var a = Hero("a", "highwayman", "ring", "charm"); var b = Hero("b", "highwayman", "belt");
        Assert.True(Move("ring", a, b, 0)); Assert.Equal("belt", a.TrinketAt(0)); Assert.Equal("ring", b.TrinketAt(0));
        Assert.True(Move("belt", a, a, 1)); Assert.Equal(new[] { "charm", "belt" }, a.Trinkets);
        E.Trinkets.Add("scroll"); Assert.True(Move("scroll", null, a, 1)); Assert.Equal(new[] { "belt" }, E.Trinkets);
    }
    [Fact]
    public void RightOnlyEquipmentSurvivesSerializationAndUnequippingTheLeftDoesNotShiftIt()
    {
        var h = Hero("a", "highwayman", "ring", "charm");
        Assert.True(TrinketEquipment.Unequip(E, h, 0)); Assert.Null(h.TrinketAt(0)); Assert.Equal("charm", h.TrinketAt(1));
        var restored = JsonConvert.DeserializeObject<HeroRecord>(JsonConvert.SerializeObject(h));
        Assert.Null(restored.TrinketAt(0)); Assert.Equal("charm", restored.TrinketAt(1)); Assert.Single(restored.WornTrinkets);
        Assert.True(TrinketEquipment.Unequip(E, h, 1)); Assert.Empty(h.Trinkets); Assert.Equal(new[] { "ring", "charm" }, E.Trinkets);
    }
    [Fact]
    public void MissingBusyDeadAndUnrecruitedHeroesCannotTransferEquipment()
    {
        var h = Hero("a"); E.Trinkets.Add("ring");
        h.Activity = "abbey.prayer"; Assert.False(Move("ring", null, h, 0));
        h.Activity = null; h.MissingWeeks = 1; Assert.False(Move("ring", null, h, 0));
        h.MissingWeeks = 0; h.IsDead = true; Assert.False(Move("ring", null, h, 0));
        h.IsDead = false; E.Roster.Clear(); Assert.False(Move("ring", null, h, 0)); Assert.Single(E.Trinkets);
    }

    [Fact]
    public void HomecomingPreservesARightOnlyTrinketFromDd2sCompactInventory()
    {
        var h = Hero("a"); h.SetTrinket(1, "charm");
        var expedition = new Core.Expedition.ExpeditionState { Quest = new QuestOffer { Dungeon = "dd2_city", Difficulty = 1, Length = 1 } };
        Homecoming.Apply(E, Dd1Campaign.Load(Dd1TestInstall.Find()), expedition,
            new[] { new HeroOutcome { HeroId = h.Id, Trinkets = new() { "charm" } } });
        Assert.Null(h.TrinketAt(0)); Assert.Equal("charm", h.TrinketAt(1));
        Assert.Empty(E.Trinkets);
    }

    [Fact]
    public void ReturnedItemCountsAccountForLossesDuplicatesAndNewItems()
    {
        Assert.Equal(new string[] { null, "charm" }, TrinketEquipment.RestoreSlots(new[] { "ring", "charm" }, new[] { "charm" }));
        Assert.Equal(new[] { "belt", "charm" }, TrinketEquipment.RestoreSlots(new[] { "ring", "charm" }, new[] { "charm", "belt" }));
        Assert.Equal(new[] { "ring" }, TrinketEquipment.RestoreSlots(new[] { "ring", "ring" }, new[] { "ring" }));
        Assert.Equal(new[] { "ring", "ring" }, TrinketEquipment.RestoreSlots(new[] { "ring" }, new[] { "ring", "ring" }));
        Assert.Empty(TrinketEquipment.RestoreSlots(new string[] { null, "charm" }, new string[0]));
    }

    // ---- On the road ----

    private static Inventory Pack(params string[] keys)
    {
        var pack = new Inventory(); foreach (var k in keys) pack.Add(k, 1);
        pack.Arrange(Items); return pack;
    }
    private static readonly ItemCatalog Items = new();

    [Fact]
    public void ATrinketFromThePackChangesPlacesWithTheWornOne()
    {
        var h = Hero("a", "highwayman", "ring"); var pack = Pack("food", "trinket:belt", "trinket:charm");
        int place = pack.Layout.IndexOf("trinket:belt");
        Assert.True(TrinketEquipment.PutOn(C, pack, "belt", place, h, 0));
        Assert.Equal("belt", h.TrinketAt(0)); Assert.Equal("trinket:ring", pack.At(place)); Assert.Equal(0, pack.Count("trinket:belt"));
        Assert.Equal(TrinketEquipment.FreeSlot(h), 1);
        int other = pack.Layout.IndexOf("trinket:charm");
        Assert.True(TrinketEquipment.PutOn(C, pack, "charm", other, h, 1)); Assert.Null(pack.At(other));
        Assert.Equal(new[] { "belt", "charm" }, h.Trinkets); Assert.Equal(-1, TrinketEquipment.FreeSlot(h));
        Assert.Equal(new[] { "trinket:ring" }, pack.Arrange(Items).Where(x => x.Key != "food").Select(x => x.Key));
    }
    [Fact]
    public void AFullPackStillLetsThemChangePlacesButHasNoRoomForOneMore()
    {
        var h = Hero("a", "highwayman", "ring");
        var pack = Pack(Enumerable.Range(0, Inventory.Slots).Select(i => "trinket:t" + i).ToArray());
        Assert.False(TrinketEquipment.TakeOff(pack, Items, h, 0)); Assert.Equal("ring", h.TrinketAt(0));
        Assert.True(TrinketEquipment.PutOn(C, pack, "t3", pack.Layout.IndexOf("trinket:t3"), h, 0));
        Assert.Equal(Inventory.Slots, pack.SlotsUsed(Items)); Assert.Equal(1, pack.Count("trinket:ring"));
    }
    [Fact]
    public void OneOfTwoAlikeIsPutOnAndTheOtherStaysWhereItLies()
    {
        var h = Hero("a"); var pack = Pack("trinket:unlimited"); pack.Add("trinket:unlimited", 1); pack.Arrange(Items);
        int second = pack.Layout.LastIndexOf("trinket:unlimited"), first = pack.Layout.IndexOf("trinket:unlimited");
        Assert.NotEqual(first, second);
        Assert.True(TrinketEquipment.PutOn(C, pack, "unlimited", first, h, 0));
        var left = Assert.Single(pack.Arrange(Items)); Assert.Equal(second, left.Slot); Assert.Equal(1, left.Count);
    }
    [Fact]
    public void ATrinketTakenOffLiesWhereItWasPutDown()
    {
        var h = Hero("a", "highwayman", "ring", "charm"); var pack = Pack("food");
        Assert.True(TrinketEquipment.TakeOff(pack, Items, h, 0, place: 9)); Assert.Equal("trinket:ring", pack.At(9));
        Assert.Null(h.TrinketAt(0)); Assert.Equal("charm", h.TrinketAt(1));
        Assert.True(TrinketEquipment.TakeOff(pack, Items, h, 1, place: pack.Layout.IndexOf("food")));   // not onto the bread
        Assert.Equal(new[] { "food", "trinket:charm", "trinket:ring" }, pack.Arrange(Items).Select(x => x.Key).OrderBy(x => x, System.StringComparer.Ordinal));
        Assert.Empty(h.WornTrinkets); Assert.False(TrinketEquipment.TakeOff(pack, Items, h, 1));
    }
    [Fact]
    public void WhatCannotBeWornStaysInThePack()
    {
        var h = Hero("a", "highwayman", "ring"); var pack = Pack("trinket:jester_only", "trinket:ring", "trinket:very_common", "food");
        foreach (var id in new[] { "jester_only", "ring", "gone" }) Assert.False(TrinketEquipment.PutOn(C, pack, id, -1, h, 1));
        Assert.Equal(4, pack.Items.Count); Assert.Single(h.WornTrinkets);
        Assert.Null(TrinketEquipment.Packed("trinket:very_common")); Assert.Null(TrinketEquipment.Packed("food")); Assert.Equal("ring", TrinketEquipment.Packed("trinket:ring"));
        h.IsDead = true; pack.Add("trinket:belt", 1); Assert.False(TrinketEquipment.PutOn(C, pack, "belt", -1, h, 0));
    }
}
