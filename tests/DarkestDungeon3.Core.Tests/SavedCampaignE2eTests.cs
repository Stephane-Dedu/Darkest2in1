using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;

namespace DarkestDungeon3.Core.Tests;

/// <summary>Saved main-feature loop through the production Core entry points. Native combat is simulated.</summary>
public class SavedCampaignE2eTests
{
    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Install);
    private static readonly CrawlContent Content = CrawlContent.Load(Install);

    [Theory]
    [InlineData("dd2_city")]
    [InlineData("dd2_farm")]
    [InlineData("dd2_forest")]
    [InlineData("dd2_coast")]
    public void TownProvisionsTrapObstacleCurioFightCampQuestReturnAndReload(string region)
    {
        var hamlet = DepartureLifecycleTests.NewHamlet();
        hamlet.Estate.OpeningRaidPending = false;
        var heroes = hamlet.Estate.Roster.Take(4).ToList();
        heroes[0].CampingSkills.Add("encourage");
        string[] ids = heroes.Select(h => h.Id).ToArray();
        Assert.True(hamlet.StartActivity("resting", "abbey.prayer"));
        int gold = hamlet.Estate.Get(Currency.Gold), week = hamlet.Estate.Week;
        var cart = new Inventory();
        cart.Add(Supply.Food, 12); cart.Add(Supply.Torch, 4);
        cart.Add(Supply.Shovel, 1); cart.Add("skeleton_key", 1);
        var provisions = Provisioner.Load(Install, Content.Items);
        int price = cart.Items.Sum(kv => hamlet.ProvisionPrice(provisions, Content.Items, kv.Key) * kv.Value);
        var quest = DepartureLifecycleTests.Quest(region);
        var save = new SaveFile { Estate = hamlet.Estate };
        using var files = new SyntheticSave();
        var slot = new CampaignSaveSlot { Save = save };
        save.Save(files.Path); slot.Select(files.Path);
        save = slot.Save;
        hamlet = new Hamlet(save.Estate, Dd1, hamlet.Buildings, new FakeCatalog());
        heroes = ids.Select(id => save.Estate.Hero(id)).ToList();

        Assert.Null(Embark.PrepareDeparture(save, hamlet, quest, heroes, cart, provisions, Content.Items, () => slot.Persist()));
        Assert.Equal(week + 1, save.Estate.Week);
        Assert.Equal(gold - price, save.Estate.Get(Currency.Gold));
        Assert.NotNull(save.Expedition.DepartureEstate);
        Assert.NotEmpty(save.Expedition.Map.Rooms); // real regional map generation ran
        Assert.Equal(12, cart.Count(Supply.Food)); // provision previews/cart are not mutated
        Assert.True(save.Expedition.Pack.Count(Supply.Firewood) > 0);
        Assert.True(save.Estate.Hero("resting").ActivityPayment == null || save.Estate.Hero("resting").ActivityPayment.Amount == 0);

        // A fixed map visits each action deterministically, without claiming any natural spawn rate.
        save.Expedition.Map = new DungeonMap
        {
            Rooms = { new Room { Id = 0, Content = RoomContent.Entrance, CorridorIds = { 0 } },
                      new Room { Id = 1, Content = RoomContent.Empty, CorridorIds = { 0 } } },
            Corridors = { new Corridor { Id = 0, RoomA = 0, RoomB = 1, Tiles = {
                new HallTile { Index = 0, Content = HallContent.Trap, ContentId = "spikes", Scouted = true },
                new HallTile { Index = 1, Content = HallContent.Obstacle },
                new HallTile { Index = 2, Content = HallContent.Curio, ContentId = "heirloom_chest" },
                new HallTile { Index = 3, Content = HallContent.Battle }
            } } }
        };
        save.Expedition.Goal = new QuestGoal { Type = "explore_room", Amount = 2 };
        var party = new OfflineParty(ids);
        var rules = CrawlRules.FromDd1(Dd1.Rules); rules.AmbushCampChance = 0;
        Crawl NewCrawl() => new(save.Expedition, rules, party, Content);
        Crawl Reload()
        {
            ExpeditionParty.Capture(save.Expedition, ids.Select(id => new ExpeditionHeroState {
                Hp = party.Hp[id] * 30, HpMax = 30, Stress = party.Stress[id], Outcome = new HeroOutcome { HeroId = id }
            }));
            Assert.All(ids, id => Assert.True(ExpeditionParty.IsValid(save.Expedition.PartyStates[id])));
            string expected = save.ToJson();
            Assert.True(slot.Persist());
            slot.Select(files.Path); save = slot.Save;
            Assert.Equal(expected, save.ToJson());
            var previousParty = party;
            party = new OfflineParty(ids);
            foreach (string id in ids)
            {
                var condition = save.Expedition.PartyStates[id];
                var restored = ExpeditionParty.HeroForRestore(save.Estate.Hero(id), condition);
                Assert.NotNull(restored);
                party.Hp[id] = condition.Hp / condition.HpMax;
                party.Stress[id] = restored.Stress;
                Assert.Equal(previousParty.Hp[id], party.Hp[id], 5);
                Assert.Equal(previousParty.Stress[id], party.Stress[id]);
            }
            var resumed = NewCrawl();
            string beforeResume = save.ToJson();
            resumed.Resume();
            Assert.Equal(beforeResume, save.ToJson());
            Assert.Equal(region, save.Expedition.Quest.Dungeon);
            Assert.Equal(ids, save.Expedition.Party);
            Assert.Equal(week + 1, save.Estate.Week);
            return resumed;
        }

        var crawl = NewCrawl(); crawl.Begin();
        Assert.Null(save.Expedition.DepartureEstate);
        Assert.False(ExpeditionRecovery.CancelDeparture(save));
        crawl.Travel(1);
        Assert.True(crawl.IsBlocked);
        crawl = Reload();
        var trap = crawl.DisarmTrap(ids[0]);
        Assert.Contains(trap, e => e.Type is CrawlEventType.TrapDisarmed or CrawlEventType.TrapSprung);
        Assert.True(crawl.CurrentTile.Resolved);
        crawl = Reload();
        string resolvedTrap = save.ToJson();
        crawl.DisarmTrap(ids[0]);
        Assert.Equal(resolvedTrap, save.ToJson());

        crawl.Step(true);
        int shovels = save.Expedition.Pack.Count(Supply.Shovel);
        Assert.Contains(crawl.ClearObstacle(), e => e.Type == CrawlEventType.ObstacleCleared);
        Assert.Equal(shovels - 1, save.Expedition.Pack.Count(Supply.Shovel));
        crawl = Reload();
        string cleared = save.ToJson();
        crawl.ClearObstacle(); Assert.Equal(cleared, save.ToJson());

        crawl.Step(true);
        string untouched = save.ToJson();
        Assert.Null(crawl.InteractCurio(ids[0], Supply.Torch, out _));
        Assert.Equal(untouched, save.ToJson());
        int keys = save.Expedition.Pack.Count("skeleton_key");
        var curio = crawl.InteractCurio(ids[0], "skeleton_key", out _);
        Assert.NotNull(curio);
        Assert.Equal(keys - 1, save.Expedition.Pack.Count("skeleton_key"));
        crawl = Reload();
        string looted = save.ToJson();
        Assert.Null(crawl.InteractCurio(ids[0], "skeleton_key", out _));
        Assert.Equal(looted, save.ToJson());
        Assert.True(crawl.DismissCurio(crawl.LastCurio));

        crawl.Step(true);
        Assert.NotNull(save.Expedition.PendingEncounter);
        crawl = Reload();
        crawl.ResolveBattle(); // simulated result at the native-combat boundary
        Assert.Equal(1, save.Expedition.BattlesWon);
        crawl = Reload();
        Assert.NotNull(crawl.LastSpoils);
        Assert.True(crawl.DismissSpoils(crawl.LastSpoils));
        crawl.EnterDoor(1);
        Assert.True(save.Expedition.QuestComplete);
        crawl.MakeCamp();
        Assert.True(crawl.EatMeal(Meal.Full));
        Assert.True(crawl.UseCampSkill(ids[0], "encourage", ids[1]));
        int food = save.Expedition.Pack.Count(Supply.Food), respite = save.Expedition.Camp.RespiteLeft;
        crawl = Reload();
        Assert.False(crawl.EatMeal(Meal.Full));
        Assert.False(crawl.UseCampSkill(ids[0], "encourage", ids[1]));
        Assert.Equal(food, save.Expedition.Pack.Count(Supply.Food));
        Assert.Equal(respite, save.Expedition.Camp.RespiteLeft);
        crawl.BreakCamp();
        Assert.True(crawl.TryLeave());
        Assert.False(crawl.TryLeave());
        crawl = Reload();
        Assert.Equal(ExpeditionLoadRoute.Results, ExpeditionRecovery.Inspect(save));
        int loot = save.Expedition.Pack.Count(Currency.Gold);
        var result = Homecoming.Report(save.Estate, Dd1, save.Expedition, ExpeditionParty.Outcomes(save.Expedition, save.Estate));
        Assert.Equal("complete", result.Result);
        Assert.Equal(gold - price + quest.Rewards.Where(r => r.Type == Currency.Gold).Sum(r => r.Amount) + loot, save.Estate.Get(Currency.Gold));
        Assert.Equal(6, save.Estate.QuestsCompleted);
        Assert.True(save.Estate.ZoneXp[region] > 0);
        Assert.All(ids, id => Assert.Equal(Homecoming.ResolveXp(quest), save.Estate.Hero(id).ResolveXp));
        save.Expedition = null;
        string town = save.ToJson();
        for (int i = 0; i < 3; i++)
        {
            Assert.True(slot.Persist()); slot.Select(files.Path); save = slot.Save;
            Assert.Equal(ExpeditionLoadRoute.Town, ExpeditionRecovery.Inspect(save));
            Assert.Equal(town, save.ToJson());
        }
    }

    // Native stress healing stops at zero; the generic lightweight FakeParty allows negatives.
    // The persisted-actor test needs valid native conditions, including when a trap relieves stress.
    private sealed class OfflineParty : FakeParty, IParty
    {
        public OfflineParty(params string[] ids) : base(ids) { }
        public new void AddStress(string heroId, float points, string cause) => Stress[heroId] = Math.Max(0, Stress[heroId] + points);
    }
}
