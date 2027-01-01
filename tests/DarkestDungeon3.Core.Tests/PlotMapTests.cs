using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>DD1's hand-made plot maps (maps/*.dm) turned into dungeon maps.</summary>
public class PlotMapTests
{
    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Install);

    private static DungeonMap Load(string name, string dungeon, string type = "kill_boss") =>
        PlotMap.Load(Install, name, dungeon, type, 7, Dd1.Props(dungeon));

    private static void Connected(DungeonMap map) => Assert.True(map.IsConnected());

    [Fact]
    public void TheDarkestDungeonsFirstPartIsDd1sMap()
    {
        var map = Load("DD_map1", "darkestdungeon");
        Assert.Equal(15, map.Rooms.Count);
        Assert.Equal(18, map.Corridors.Count);
        Assert.Equal(108, map.AllTiles.Count());
        Connected(map);

        // DD1: the party enters in rooE and the Shuffler waits in rooK (entrance_id / final_room_id).
        Assert.Equal(RoomContent.Entrance, map.Room(map.EntranceRoomId).Content);
        var boss = map.Room(map.BossRoomId);
        Assert.Equal(RoomContent.Boss, boss.Content);
        Assert.True(boss.IsQuestGoal);
        Assert.NotEqual(map.EntranceRoomId, map.BossRoomId);

        // Named battles from darkestdungeon.6.mash.darkest, and the corridor content DD1 set.
        Assert.Equal(4, map.Rooms.Count(r => r.Content == RoomContent.Battle));
        Assert.Contains(map.Rooms, r => r.MashName == "dd_quest_1_mash_07" && r.Content == RoomContent.Battle);
        var guarded = Assert.Single(map.Rooms, r => r.Content == RoomContent.GuardedCurio);
        Assert.Equal("dd_quest_1_mash_09", guarded.MashName);
        Assert.Contains(guarded.CurioId, new[] { "stack_of_books", "discarded_pack", "sconce", "crate", "sack" });   // room_curios
        Assert.Equal(8, map.AllTiles.Count(t => t.Content == HallContent.Battle && t.MashName != null));
        Assert.Equal(3, map.AllTiles.Count(t => t.Content == HallContent.Hunger));
        Assert.All(map.Corridors, c => Assert.NotEqual(c.RoomA, c.RoomB));
    }

    [Fact]
    public void TheHeartsCaveIsOneLongCorridorWithItsObstacles()
    {
        var map = Load("DD_map4", "darkestdungeon");
        Assert.Equal(3, map.Rooms.Count);
        Assert.Equal(2, map.QuestRooms.Count());
        var corridor = Assert.Single(map.Corridors);
        Assert.Equal(28, corridor.Tiles.Count);
        // What stands in the way there is no rubble: the map names the Ancestor's own image, three times.
        Assert.Equal(new[] { (5, "ancestor"), (12, "ancestor"), (21, "ancestor") }, corridor.Tiles.Where(t => t.Content == HallContent.Obstacle).Select(t => (t.Index, t.ContentId)));
        Assert.Equal(map.EntranceRoomId, corridor.RoomA);
        Assert.Equal(map.BossRoomId, corridor.RoomB);
        Assert.Equal((20, 2), (map.Room(map.BossRoomId).X, map.Room(map.BossRoomId).Y));
    }

    [Fact]
    public void TheTownInvasionAndTheCrowsLair()
    {
        var town = Load("town_invasion_0", "town");
        Assert.Equal(8, town.Rooms.Count);
        Assert.Equal(7, town.QuestRooms.Count());
        Assert.Equal(7, town.Corridors.Count);
        Connected(town);
        Assert.Equal(6, town.AllTiles.Count(t => t.Content == HallContent.Obstacle));
        Assert.Equal(4, town.AllTiles.Count(t => t.Content == HallContent.Curio));
        Assert.Contains(town.AllTiles, t => t.MashName == "town_incursion_weak_07");
        Assert.Equal(RoomContent.Boss, town.Room(town.BossRoomId).Content);

        var crow = Load("crow_map1", "weald");
        var lair = Assert.Single(crow.Rooms);
        Assert.Empty(crow.Corridors);
        Assert.Equal(lair.Id, crow.EntranceRoomId);
        Assert.Equal("crow_1", lair.MashName);
        Assert.Equal(RoomContent.Boss, lair.Content);         // a boss quest naming no final room: the lair is the boss's room
        Assert.Equal(lair.Id, crow.BossRoomId);
    }

    private static readonly CrawlContent Content = CrawlContent.Load(Install);

    [Fact]
    public void SetFightsAreDd1sNamedMashRows()
    {
        var b = Content.Battles;
        Assert.Equal(new[] { "cultist_shrouded_D", "cultist_warlord_D", "cultist_harpy_D", "cultist_harpy_D" },
            b.NamedEncounter("darkestdungeon", 6, "dd_quest_1_mash_07", new Rng(1)));
        // The same name at each level of the zone: the crow's lair by quest level (weald.1/3/5.mash.darkest).
        Assert.Equal(new[] { "nest_A", "crow_A" }, b.NamedEncounter("weald", 1, "crow_1", new Rng(1)));
        Assert.Equal(new[] { "nest_B", "crow_B" }, b.NamedEncounter("weald", 3, "crow_1", new Rng(1)));
        Assert.Equal(new[] { "nest_C", "crow_C" }, b.NamedEncounter("weald", 5, "crow_1", new Rng(1)));
        Assert.Equal(new[] { "brigand_cutthroat_B", "brigand_blood_A", "brigand_fusilier_B" },
            b.NamedEncounter("town", 6, "town_incursion_weak_07", new Rng(1)));
        Assert.Null(b.NamedEncounter("crypts", 1, "dd_quest_1_mash_07", new Rng(1)));

        // In the Darkest Dungeon's first part, the room DD1 set with mash_07 fights exactly that group.
        var map = Load("DD_map1", "darkestdungeon");
        var quest = new QuestOffer { Dungeon = "darkestdungeon", Type = "kill_boss", Length = 3, Difficulty = 6, MapSeed = 7 };
        var state = new ExpeditionState { Quest = quest, Map = map, Seed = 7, Party = { "a", "b", "c", "d" } };
        var crawl = new Crawl(state, CrawlRules.FromDd1(Dd1.Rules), new FakeParty("a", "b", "c", "d"), Content);
        crawl.Begin();
        state.RoomId = map.Rooms.First(r => r.MashName == "dd_quest_1_mash_07").Id;
        Assert.Equal(new[] { "cultist_shrouded_D", "cultist_warlord_D", "cultist_harpy_D", "cultist_harpy_D" }, crawl.FightMonsters("room"));
    }

    /// <summary>The third part of the Darkest Dungeon: the white cell beside the great cyst sends the party into one of the map's dead ends.
    /// Whoever comes back finds both as hurt as they were.</summary>
    [Fact]
    public void TheLastQuestHasNoTorchAndEndsWithAFilm()
    {
        var parts = Dd1.Goals.Plot.Where(p => p.Dungeon == QuestBoard.DarkestDungeon && p.Progression && p.Id != Confessions.Added).ToList();
        Assert.Equal(new[] { true, true, true, false }, parts.Select(p => p.TorchBurns));
        Assert.Equal(new[] { null, null, null, "epilog" }, parts.Select(p => p.Film));
        Assert.False(parts[3].CanRetreat);
        Assert.All(Dd1.Goals.Plot.Except(parts.Skip(3)), p => Assert.True(p.TorchBurns && p.Film == null));

        var last = parts[3];
        var heroes = new[] { "a", "b", "c", "d" }.Select(id => new HeroRecord { Id = id, Name = id, ClassId = "crusader", ResolveLevel = 6 }).ToList();
        var quest = new QuestOffer { Id = last.Id, PlotId = last.Id, IsPlot = true, Dungeon = last.Dungeon, Type = last.Type, Length = last.Length, Difficulty = last.Difficulty, MapSeed = 3, GoalId = last.GoalIds[0],
            MapName = last.MapName, TorchBurns = last.TorchBurns, CanRetreat = last.CanRetreat, BossId = "ancestor_heart_D" };
        var state = Campaign.Embark.Create(Dd1, quest, heroes, new Inventory());
        var crawl = new Crawl(state, CrawlRules.FromDd1(Dd1.Rules), new FakeParty("a", "b", "c", "d"), Content);
        crawl.Begin();
        float light = state.Light;
        crawl.Darken(40);
        Assert.Equal(light, state.Light);
        Assert.Equal(new[] { 3, 28 }, new[] { state.Map.Corridors[0].Tiles.Count(t => t.Content == HallContent.Obstacle), state.Map.Corridors[0].Tiles.Count });
        // Three times he stands in the way and only wants to be heard: it costs nothing, not even the shovel, and he says something else each time.
        Assert.Null(crawl.ImageSpeaks);
        state.Pack.Add(Supply.Shovel, 1);
        (state.RoomId, state.CorridorId, state.HeadingRoomId) = (-1, 0, state.Map.Corridors[0].RoomB);
        var said = new List<string>();
        foreach (var tile in state.Map.Corridors[0].Tiles.Where(t => t.Content == HallContent.Obstacle))
        {
            state.TileIndex = tile.Index;
            said.Add(crawl.ImageSpeaks);
            Assert.Single(crawl.ClearObstacle(byHand: true), e => e.Type == CrawlEventType.ObstacleCleared);
            Assert.Null(crawl.ImageSpeaks);
        }
        Assert.Equal(new[] { "ancestor_talk_0", "ancestor_talk_1", "ancestor_talk_2" }, said);
        Assert.Equal(1, state.Pack.Count(Supply.Shovel));
        state.CorridorId = -1;
        state.RoomId = state.Map.Rooms.Single(r => r.Content == RoomContent.Boss).Id;
        Assert.Equal(new[] { "ancestor_small_D" }, crawl.FightMonsters("boss"));
        crawl.ResolveBattle();
        Assert.True(state.QuestComplete);
    }

    [Fact]
    public void TheWhiteCellCarriesThePartyOff()
    {
        var part = Dd1.Goals.Plot.Single(p => p.Id == "plot_darkest_dungeon_3");
        var heroes = new[] { "a", "b", "c", "d" }.Select(id => new HeroRecord { Id = id, Name = id, ClassId = "crusader", ResolveLevel = 5 }).ToList();
        var quest = new QuestOffer { Id = part.Id, PlotId = part.Id, Dungeon = part.Dungeon, Type = part.Type, Length = part.Length, Difficulty = part.Difficulty, MapSeed = 3, GoalId = part.GoalIds[0], MapName = part.MapName };
        var landed = new HashSet<int>();
        for (int seed = 1; seed <= 40; seed++)
        {
            var state = Campaign.Embark.Create(Dd1, quest, heroes, new Inventory());
            state.Seed = seed;
            var crawl = new Crawl(state, CrawlRules.FromDd1(Dd1.Rules), new FakeParty("a", "b", "c", "d"), Content);
            crawl.Begin();
            var lair = state.Map.Rooms.Single(r => r.MashName == "dd_quest_3_teleport");
            state.RoomId = lair.Id;
            Assert.Equal(new[] { "cyst_D", "cell_white_D" }, crawl.FightMonsters("room"));
            Assert.Null(crawl.FoesLeft);

            var events = crawl.CarryOff(new[] { new LeftFoe { Monster = "cyst_D", Life = .4f }, new LeftFoe { Monster = "cell_white_D", Life = 1f } });
            Assert.Equal(CrawlEventType.CarriedOff, events[0].Type);
            Assert.False(lair.Cleared);
            Assert.True(state.InRoom && state.RoomId != lair.Id);
            Assert.Single(crawl.CurrentRoom.CorridorIds);
            landed.Add(state.RoomId);
            if (crawl.CurrentRoom.HasBattle)
            {
                Assert.Contains(events, e => e.Type == CrawlEventType.Battle);
                Assert.NotEqual(new[] { "cyst_D", "cell_white_D" }, crawl.FightMonsters("room"));
                crawl.FleeBattle();                                             // and there is a way out of there
                Assert.False(state.InRoom);
            }

            var saved = Newtonsoft.Json.JsonConvert.DeserializeObject<ExpeditionState>(Newtonsoft.Json.JsonConvert.SerializeObject(state));
            (saved.RoomId, saved.CorridorId, saved.TileIndex) = (lair.Id, -1, -1);
            var again = new Crawl(saved, CrawlRules.FromDd1(Dd1.Rules), new FakeParty("a", "b", "c", "d"), Content);
            Assert.Equal(new[] { "cyst_D", "cell_white_D" }, again.FightMonsters("room"));
            Assert.Equal(new[] { .4f, 1f }, again.FoesLeft);
            again.ResolveBattle();
            Assert.Null(again.FoesLeft);

            // In a hall it is the same: the fight stays on its square.
            var hall = state.Map.Corridors.First(c => c.Tiles.Any(t => t.Content == HallContent.Battle));
            var tile = hall.Tiles.First(t => t.Content == HallContent.Battle);
            (state.RoomId, state.CorridorId, state.TileIndex, state.HeadingRoomId) = (-1, hall.Id, tile.Index, hall.RoomB);
            crawl.CarryOff(new[] { new LeftFoe { Monster = "cell_white_D", Life = .5f } });
            Assert.True(state.InRoom && !tile.Resolved);
            (state.RoomId, state.CorridorId, state.TileIndex, state.HeadingRoomId) = (-1, hall.Id, tile.Index, hall.RoomB);
            Assert.Equal(new[] { "cell_white_D" }, crawl.FightMonsters("hall"));
            Assert.Equal(new[] { .5f }, crawl.FoesLeft);
            crawl.ResolveBattle();
            Assert.True(tile.Resolved && tile.Left == null);
        }
        Assert.Equal(new[] { 0, 5, 6, 14, 20, 29, 30 }, landed.OrderBy(id => id));
    }

    [Fact]
    public void TheDarkestDungeonEmbarksOnDd1sOwnMaps()
    {
        var parts = Dd1.Goals.Plot.Where(p => p.Id.StartsWith("plot_darkest_dungeon_")).OrderBy(p => p.Id).ToList();
        Assert.Equal(new[] { "DD_map1", "DD_map2", "DD_map3", "DD_map4" }, parts.Select(p => p.MapName));
        Assert.Null(Dd1.Goals.Plot.First(p => p.Id == "plot_kill_necromancer_1").MapName);   // boss quests stay generated

        var heroes = new[] { "crusader", "vestal", "highwayman", "plague_doctor" }
            .Select((c, i) => new HeroRecord { Id = "h" + i, Name = c, ClassId = c, ResolveLevel = 5 }).ToList();
        ExpeditionState Embark(PlotQuest p) => Campaign.Embark.Create(Dd1, new QuestOffer
        {
            Id = p.Id, PlotId = p.Id, Dungeon = p.Dungeon, Type = p.Type, Length = p.Length, Difficulty = p.Difficulty,
            MapSeed = 3, GoalId = p.GoalIds.FirstOrDefault(), MapName = p.MapName,
        }, heroes, new Inventory());

        var one = Embark(parts[0]).Map;
        Assert.Equal(15, one.Rooms.Count);                        // DD_map1, not a generated map
        Assert.Equal(RoomContent.Boss, one.Room(one.BossRoomId).Content);

        var two = Embark(parts[1]);                                // three beacons, each behind a miniboss
        var beacons = two.Map.Rooms.Where(r => r.IsQuestGoal).ToList();
        Assert.Equal(3, beacons.Count);
        Assert.All(beacons, r => Assert.Equal("beacon", r.CurioId));
        Assert.All(beacons, r => Assert.StartsWith("dd_quest_2_miniboss_", r.MashName));
        Assert.Equal(3, two.Pack.Count(ItemCatalog.QuestKey("beacon_light")));

        var three = Embark(parts[2]).Map;                          // the teleporter behind its guards
        var teleporter = Assert.Single(three.Rooms, r => r.IsQuestGoal);
        Assert.Equal("teleporter", teleporter.CurioId);
        Assert.Equal("dd_quest_3_teleport", teleporter.MashName);

        var four = Embark(parts[3]).Map;
        Assert.Equal(28, Assert.Single(four.Corridors).Tiles.Count);
    }

    [Fact]
    public void TheOpeningRaidIsTheRoadWhereTheBanditsWait()
    {
        // scripts/starting_save: persist.raid.json + persist.map.json.
        var start = StartingSave.Load(Install);
        var quest = start.OpeningQuest(5);
        Assert.Equal(("weald", "explore", 1, "tutorial_final_room"), (quest.Dungeon, quest.Type, quest.Difficulty, quest.GoalId));
        Assert.Equal(5000, quest.Rewards.Single(r => r.Type == Currency.Gold).Amount);
        Assert.Equal((100, 2), (start.Opening.Torch, start.Opening.Provisions));
        Assert.Equal(new[] { "Reynauld", "Dismas" }, start.Opening.PartyOrder.Select(i => start.Heroes[i].Name));

        var goal = Dd1.Goals.For(quest);
        Assert.Equal(("tutorial_room", "rooB"), (goal.Type, goal.RoomId));
        var heroes = new[] { new HeroRecord { Id = "r", Name = "Reynauld", ClassId = "man_at_arms" }, new HeroRecord { Id = "d", Name = "Dismas", ClassId = "highwayman" } };
        var pack = new Inventory();
        pack.Add(Supply.Food, start.Opening.Provisions);
        var state = Campaign.Embark.Create(Dd1, quest, heroes, pack);
        var map = state.Map;
        Assert.Equal(2, map.Rooms.Count);
        var road = Assert.Single(map.Corridors);
        Assert.Equal(6, road.Tiles.Count);
        Assert.Equal("tutorial_1", road.Tiles[2].MashName);                      // a Brigand Cutthroat on the road
        Assert.Equal(("travellers_tent_tutorial", HallContent.Curio), (road.Tiles[4].ContentId, road.Tiles[4].Content));
        var last = map.Room(road.RoomB);
        Assert.Equal((RoomContent.GuardedCurio, "tutorial_2", "bandits_trapped_chest", true), (last.Content, last.MashName, last.CurioId, last.IsQuestGoal));
        Assert.Equal(road.RoomA, map.EntranceRoomId);
        Assert.Equal(new[] { "brigand_cutthroat_A" }, Content.Battles.NamedEncounter("weald", 1, "tutorial_1", new Rng(1)));
        Assert.Equal(new[] { "brigand_blood_A", "brigand_fusilier_A" }, Content.Battles.NamedEncounter("weald", 1, "tutorial_2", new Rng(1)));

        // Done when the party has reached the last room and won its fight.
        var crawl = new Crawl(state, CrawlRules.FromDd1(Dd1.Rules), new FakeParty("r", "d"), Content);
        crawl.Begin();
        last.Visited = true;
        crawl.CheckQuest();
        Assert.False(state.QuestComplete);
        last.Cleared = true;
        crawl.CheckQuest();
        Assert.True(state.QuestComplete);

        // The quest's goal is the room: the bandits' chest in it opens like any other.
        state.RoomId = last.Id;
        var chest = crawl.InteractCurio("r", null, out _);
        Assert.NotEqual("Quest", chest.OutcomeType);
        Assert.DoesNotContain("Quest objective", chest.Text ?? "");
        Assert.True(last.CurioTaken);
    }

    [Theory]
    [InlineData("weald")]
    [InlineData("dd2_forest")]
    public void TheOldRoadPaysWhatItsOwnBanditsCarry(string region)
    {
        var quest = StartingSave.Load(Install).OpeningQuest(5);
        quest.Dungeon = region;
        var heroes = new[] { new HeroRecord { Id = "r", Name = "Reynauld", ClassId = "man_at_arms" }, new HeroRecord { Id = "d", Name = "Dismas", ClassId = "highwayman" } };
        var state = Campaign.Embark.Create(Dd1, quest, heroes, new Inventory());
        var crawl = new Crawl(state, CrawlRules.FromDd1(Dd1.Rules), new FakeParty("r", "d"), Content);
        crawl.Begin();
        var road = Assert.Single(state.Map.Corridors);
        (state.CorridorId, state.TileIndex, state.RoomId) = (road.Id, 2, -1);
        crawl.ResolveBattle();
        Assert.Equal(new[] { "brigand_cutthroat_A" }, crawl.LastSpoils.Dd1Monsters);
        crawl.DismissSpoils(crawl.LastSpoils);
        (state.CorridorId, state.TileIndex, state.RoomId) = (-1, -1, road.RoomB);
        crawl.ResolveBattle();
        Assert.Equal(new[] { "brigand_blood_A", "brigand_fusilier_A" }, crawl.LastSpoils.Dd1Monsters);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheOldRoadIsQuestOneAndOpensNothingOnTop(bool won)
    {
        var quest = StartingSave.Load(Install).OpeningQuest(5);
        quest.Dungeon = "dd2_forest";
        var estate = new Estate { Seed = 2, Roster = { new HeroRecord { Id = "r", Name = "Reynauld", ClassId = "man_at_arms" } } };
        var state = Campaign.Embark.Create(Dd1, quest, estate.Roster, new Inventory());
        state.QuestComplete = won;
        Homecoming.Apply(estate, Dd1, state, new[] { new HeroOutcome { HeroId = "r" } });
        Assert.Equal(1, estate.QuestsCompleted);
        Assert.Empty(estate.ZoneXp);
        // DD1's first week: two quests, both in the Ruins (here the Sprawl).
        var board = QuestBoard.Generate(estate, Dd1);
        Assert.Equal(2, board.Count);
        Assert.All(board, q => Assert.Equal("dd2_city", q.Dungeon));
    }

    [Fact]
    public void TheRuinsTutorialIsOnTheBoardOnItsOwnMap()
    {
        var estate = new Estate { Seed = 3 };
        var offer = Assert.Single(QuestBoard.Generate(estate, Dd1), q => q.PlotId == "plot_tutorial_crypts");
        Assert.Equal(3000, offer.Rewards.Single(r => r.Type == Currency.Gold).Amount);
        var heroes = new[] { "man_at_arms", "highwayman", "plague_doctor", "vestal" }
            .Select((c, i) => new HeroRecord { Id = "h" + i, Name = c, ClassId = c }).ToList();
        var map = Campaign.Embark.Create(Dd1, offer, heroes, new Inventory()).Map;
        Assert.Equal(8, map.Rooms.Count);                              // maps/tutorial_crypts.dm, not a generated map
        Assert.Equal(8, map.Corridors.Count);
        Assert.Contains(map.Rooms, r => r.MashName == "tutorial_mash_05" && r.Content == RoomContent.GuardedTreasure);
        Assert.Contains(map.AllTiles, t => t.MashName == "tutorial_mash_02" && t.Content == HallContent.Battle);
        Assert.Equal(new[] { "skeleton_common_A", "skeleton_common_A" }, Content.Battles.NamedEncounter("crypts", 1, "tutorial_mash_01", new Rng(1)));
    }

    [Theory]
    [InlineData("DD_map2", "darkestdungeon", "inventory_activate", 18, 22)]
    [InlineData("DD_map3", "darkestdungeon", "activate", 31, 43)]
    public void TheMiddlePartsLoadWhole(string name, string dungeon, string type, int rooms, int corridors)
    {
        var map = Load(name, dungeon, type);
        Assert.Equal(rooms, map.Rooms.Count);
        Assert.Equal(corridors, map.Corridors.Count);
        Assert.Equal(-1, map.BossRoomId);                         // no boss: their goals are curios
        Connected(map);
    }
}
