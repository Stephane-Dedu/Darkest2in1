using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>The altar of the past in the last room of a quest for one of DD1's bosses: nobody comes until it is touched.</summary>
public class AltarTests
{
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Dd1TestInstall.Find());
    private static readonly CrawlContent Content = CrawlContent.Load(Dd1TestInstall.Find());
    private static readonly ZoneEncounters Zones = ZoneEncounters.Load(Path.GetFullPath(Path.Combine(System.AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "zones.json")));

    private static (Crawl Crawl, ExpeditionState State, FakeParty Party, Room Room) BeforeIt()
    {
        Assert.NotNull(Zones);
        var estate = new Estate { Seed = 5, LairPlan = LairLine.Version };
        estate.ZoneXp["dd2_city"] = Dd1.ZoneLevelThresholds[2];
        var quest = QuestBoard.PlotOffers(estate, Dd1, new[] { "dd2_city" }).Single(q => q.PlotId.StartsWith("region_"));
        var heroes = new[] { "a", "b", "c", "d" }.Select(id => new HeroRecord { Id = id, ClassId = "highwayman" }).ToList();
        var state = Embark.Create(Dd1, quest, heroes, new Inventory());
        var party = new FakeParty("a", "b", "c", "d");
        var crawl = new Crawl(state, CrawlRules.FromDd1(Dd1.Rules), party, Content);
        crawl.Begin();
        // The hall that ends at its door, with nothing left to stop the party.
        var room = state.Map.Room(state.Map.BossRoomId);
        var hall = state.Map.Corridor(room.CorridorIds[0]);
        foreach (var tile in hall.Tiles) tile.Resolved = true;
        state.RoomId = -1;
        state.CorridorId = hall.Id;
        state.HeadingRoomId = room.Id;
        state.TileIndex = hall.RoomB == room.Id ? hall.Tiles.Count - 1 : 0;
        return (crawl, state, party, room);
    }

    [Fact]
    public void NobodyIsThereUntilAHandIsLaidOnIt()
    {
        var (crawl, state, _, room) = BeforeIt();
        Assert.Equal((RoomContent.Boss, Altar.CurioId), (room.Content, room.CurioId));
        var events = crawl.EnterDoor(room.Id);
        Assert.DoesNotContain(events, e => e.Type == CrawlEventType.Battle);
        Assert.Contains(events, e => e.Type == CrawlEventType.Curio && e.ContentId == Altar.CurioId);
        Assert.True(crawl.AltarHere);
        Assert.False(crawl.FightWaiting || crawl.IsBlocked || state.QuestComplete);
        Assert.True(crawl.CanNavigate);

        // No tent before it, no offering for it, and nobody walks past it for good.
        state.Pack.Add(Supply.Firewood, 1);
        state.Pack.Add(Supply.HolyWater, 1);
        Assert.False(crawl.CanCamp);
        Assert.Null(crawl.InteractCurio("a", null, out _));
        Assert.Null(crawl.InteractCurio("a", Supply.HolyWater, out _));
        crawl.SkipCurio();
        Assert.True(crawl.AltarHere);
        // The way out is free, and it still stands there afterwards, also after a break.
        var hall = state.Map.Corridor(room.CorridorIds[0]);
        Assert.Contains(crawl.Travel(hall.RoomA == room.Id ? hall.RoomB : hall.RoomA), e => e.Type == CrawlEventType.EnteredTile);
        Assert.False(room.CurioTaken);
        state.RoomId = room.Id;
        state.CorridorId = state.TileIndex = state.HeadingRoomId = -1;
        Assert.DoesNotContain(crawl.Resume(), e => e.Type == CrawlEventType.Battle);

        Assert.DoesNotContain(crawl.WakeAltar("nobody"), e => e.Type == CrawlEventType.Battle);
        var woken = crawl.WakeAltar("b");
        var battle = Assert.Single(woken, e => e.Type == CrawlEventType.Battle);
        Assert.False(battle.HeroesSurprised || battle.MonstersSurprised);
        Assert.True(crawl.FightWaiting && crawl.IsBlocked && !crawl.AltarHere);
        Assert.Equal(new[] { "necromancer_A" }, crawl.FightMonsters("boss"));
        Assert.Contains(crawl.Resume(), e => e.Type == CrawlEventType.Battle);
        Assert.DoesNotContain(crawl.WakeAltar("b"), e => e.Type == CrawlEventType.Battle);
    }

    /// <summary>DD2's design is how DD1's bosses look everywhere: DD1's drawings are for those who have no other look of their own.</summary>
    [Fact]
    public void DD1sDrawingsStandThereOnlyForABossWithoutAnyOtherLook()
    {
        var bodies = Dd1FoeBodies.Load(Path.GetFullPath(Path.Combine(System.AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "foes.json")));
        var altars = new[] { "dd2_city", "dd2_farm", "dd2_forest", "dd2_coast" }.SelectMany(ZoneBase.BossesOf).Where(boss => boss.Altar).ToList();
        Assert.Equal(8, altars.Count);
        foreach (var boss in altars)
        {
            Assert.NotNull(bodies.Of(bodies.Family(boss.Monster)));
            Assert.False(Altar.AsItWas(boss, bodies, figure: true));
            Assert.Equal(boss.Key != "brigand_cannon", Altar.AsItWas(boss, bodies, figure: false));      // DD2 has this cannon itself
        }
        Assert.False(Altar.AsItWas(null, bodies, figure: false));
        Assert.False(Altar.AsItWas(new LairBoss("librarian", null), bodies, figure: false));
        Assert.True(Altar.AsItWas(new LairBoss("hag", null, altar: true), null, figure: false));
    }

    [Fact]
    public void WhoRunsFromHimFindsTheAltarAsItWas()
    {
        var (crawl, state, _, room) = BeforeIt();
        crawl.EnterDoor(room.Id);
        crawl.WakeAltar("a");
        crawl.FightMonsters("boss");
        Assert.Contains(crawl.FleeBattle(), e => e.Type == CrawlEventType.Retreated);
        Assert.False(state.InRoom);
        Assert.True(Altar.Sleeps(room));
        crawl.EnterDoor(room.Id);
        Assert.True(crawl.AltarHere && !crawl.FightWaiting);
        Assert.Contains(crawl.WakeAltar("a"), e => e.Type == CrawlEventType.Battle);
        Assert.Equal(new[] { "necromancer_A" }, crawl.FightMonsters("boss"));
    }

    [Fact]
    public void WhenHeIsDeadTheAltarIsAndTheQuestIsDone()
    {
        var (crawl, state, _, room) = BeforeIt();
        crawl.EnterDoor(room.Id);
        crawl.WakeAltar("a");
        crawl.FightMonsters("boss");
        Assert.Contains(crawl.ResolveBattle(), e => e.Type == CrawlEventType.QuestComplete);
        Assert.Equal("boss", crawl.LastSpoils.Kind);
        Assert.Equal(new[] { "necromancer_A" }, crawl.LastSpoils.Dd1Monsters);
        Assert.True(state.QuestComplete && room.CurioTaken && room.Cleared);
        Assert.Null(crawl.CurioHere);
        crawl.DismissSpoils(crawl.LastSpoils);
        state.Pack.Add(Supply.Firewood, 1);
        Assert.True(crawl.CanCamp);
    }

    [Fact]
    public void OnlyAQuestForAnOldBossHasOne()
    {
        var estate = new Estate { Seed = 5, LairPlan = LairLine.Version };
        foreach (string zone in CampaignRegions.Primary) estate.ZoneXp[zone] = Dd1.ZoneLevelThresholds[7];
        estate.CompletedPlotQuests.UnionWith(CampaignRegions.Primary.SelectMany(z => new[] { $"region_{z}_altar_1", $"region_{z}_altar_2", $"region_{z}_boss_1", $"region_{z}_boss_2" }));
        var heroes = new[] { new HeroRecord { Id = "a", ClassId = "highwayman" } };
        foreach (var quest in QuestBoard.PlotOffers(estate, Dd1, CampaignRegions.Primary).Where(q => q.PlotId.StartsWith("region_")))
        {
            Assert.Null(Altar.Boss(quest));
            Assert.DoesNotContain(Embark.Create(Dd1, quest, heroes, new Inventory()).Map.Rooms, r => r.CurioId == Altar.CurioId);
        }
    }
}
