using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class TownPaymentTests
{
    private static readonly Core.Dd1.Dd1Install Install = Dd1TestInstall.Find();
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Install);

    private static Hamlet NewHamlet()
    {
        var buildings = Buildings.Load(Install);
        var catalog = new FakeCatalog();
        var estate = Hamlet.NewEstate(31, Dd1, buildings, catalog);
        estate.QuestsCompleted = 5;
        estate.Add(Currency.Gold, 50000);
        return new Hamlet(estate, Dd1, buildings, catalog);
    }

    [Fact]
    public void CancellingAfterAPriceUpgradeRefundsTheOriginalPaymentAfterReload()
    {
        var h = NewHamlet();
        var hero = h.Estate.Roster[0];
        int before = h.Estate.Get(Currency.Gold);
        Assert.True(h.StartActivity(hero.Id, "abbey.prayer"));
        Assert.Equal(before - 1250, h.Estate.Get(Currency.Gold));
        h.Estate.Upgrades.Add("abbey.prayer:b");
        Assert.Equal(1050, h.ActivityCost(h.Buildings.Activity("abbey.prayer")).Amount);

        var reloaded = JsonConvert.DeserializeObject<Estate>(JsonConvert.SerializeObject(h.Estate))!;
        h = new Hamlet(reloaded, Dd1, h.Buildings, new FakeCatalog());
        h.CancelActivity(hero.Id);

        Assert.Equal(before, h.Estate.Get(Currency.Gold));
        h.CancelActivity(hero.Id);
        Assert.Equal(before, h.Estate.Get(Currency.Gold));
    }

    [Fact]
    public void AFreeStayCannotBeRefundedForGoldWhenTheEventChanges()
    {
        var h = NewHamlet();
        var hero = h.Estate.Roster[0];
        int before = h.Estate.Get(Currency.Gold);
        h.Estate.TownEventId = "free_abbey";
        Assert.True(h.StartActivity(hero.Id, "abbey.prayer"));
        Assert.Equal(before, h.Estate.Get(Currency.Gold));
        h.Estate.TownEventId = null;

        h.CancelActivity(hero.Id);

        Assert.Equal(before, h.Estate.Get(Currency.Gold));
    }

    [Fact]
    public void BookingTheSameHeroTwiceCannotChargeForASecondSlot()
    {
        var h = NewHamlet();
        h.Estate.Upgrades.Add("abbey.prayer:c");
        var hero = h.Estate.Roster[0];
        Assert.True(h.StartActivity(hero.Id, "abbey.prayer"));
        int paid = h.Estate.Get(Currency.Gold);

        Assert.False(h.StartActivity(hero.Id, "abbey.prayer"));

        Assert.Equal(paid, h.Estate.Get(Currency.Gold));
        Assert.Equal(1, h.UsedSlots("abbey.prayer"));
    }

    [Fact]
    public void SanitariumCancellationRetainsThePaidPriceAfterAnUpgrade()
    {
        var h = NewHamlet();
        var hero = h.Estate.Roster[0];
        hero.Quirks.Add("neg_test");
        int before = h.Estate.Get(Currency.Gold);
        Assert.True(h.StartTreatment(hero.Id, "neg_test"));
        int originalPrice = before - h.Estate.Get(Currency.Gold);
        var tiers = h.Buildings.Data(Buildings.Sanitarium)["activities"]!
            .First(a => (string?)a["id"] == "treatment")["data"]!["negative_quirk_cost_upgrades"]!;
        var discount = tiers.Last!;
        h.Estate.Upgrades.Add((string?)discount["upgrade_tree_id"] + ":" + (string?)discount["upgrade_requirement_code"]);
        Assert.True(h.TreatmentCost(hero, "neg_test").Amount < originalPrice);

        h.CancelActivity(hero.Id);

        Assert.Equal(before, h.Estate.Get(Currency.Gold));
        Assert.Contains("neg_test", hero.Quirks);
    }

    [Fact]
    public void AStayAlreadyReceivedCannotBeRefundedWhenASideEffectKeepsTheHero()
    {
        var h = NewHamlet();
        var hero = h.Estate.Roster[0];
        h.Buildings.Activity("abbey.prayer").Data["side_effects"] = JObject.Parse(
            "{ 'chance': 1, 'results': [{ 'type': 'activity_lock', 'chance': 1, 'data': [] }] }");
        Assert.True(h.StartActivity(hero.Id, "abbey.prayer"));
        int afterPayment = h.Estate.Get(Currency.Gold);
        h.EndWeek();
        Assert.Equal("abbey.prayer", hero.Activity);

        h.CancelActivity(hero.Id);

        Assert.Null(hero.Activity);
        Assert.Equal(afterPayment, h.Estate.Get(Currency.Gold));
    }

    [Fact]
    public void AnOlderSaveWithoutAPaymentReceiptCanStillCancelItsBooking()
    {
        var h = NewHamlet();
        var hero = h.Estate.Roster[0];
        int before = h.Estate.Get(Currency.Gold);
        hero.Activity = "abbey.prayer";
        h.Estate.Add(Currency.Gold, -1250);

        h.CancelActivity(hero.Id);

        Assert.Equal(before, h.Estate.Get(Currency.Gold));
        Assert.Null(hero.Activity);
    }
}
