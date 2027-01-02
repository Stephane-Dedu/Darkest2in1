using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dd2Data;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>The Mountain's five quests, each of which ends before one of DD2's confession bosses.</summary>
public class ConfessionTests
{
    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Install);
    private static readonly CrawlContent Content = CrawlContent.Load(Install);
    private static readonly ZoneEncounters Zones = ZoneEncounters.Load(Path.GetFullPath(Path.Combine(System.AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "zones.json")));
    private static readonly string[] Order = { "denial", "resentment", "obsession", "ambition", "cowardice" };

    private static QuestOffer Offer(string id) =>
        QuestBoard.PlotOffer(new Estate { Seed = 5 }, Dd1, Dd1.Goals.Plot.Single(p => p.Id == Confessions.Find(id).Plot));

    private static Crawl SetOut(string id)
    {
        var heroes = new[] { "a", "b", "c", "d" }.Select(h => new HeroRecord { Id = h, Name = h, ClassId = "highwayman", ResolveLevel = 6 }).ToList();
        var state = Embark.Create(Dd1, Offer(id), heroes, new Inventory());
        var crawl = new Crawl(state, CrawlRules.FromDd1(Dd1.Rules), new FakeParty("a", "b", "c", "d"), Content);
        crawl.Begin();
        return crawl;
    }

    [Fact]
    public void FiveQuestsInDd2sOrder()
    {
        Assert.Equal(Order, Confessions.All.Select(c => c.Id));
        var quests = Dd1.Goals.Plot.Where(p => p.Dungeon == QuestBoard.DarkestDungeon && p.Progression).ToList();
        Assert.Equal(Confessions.All.Select(c => c.Plot), quests.Select(p => p.Id));
        Assert.Equal(Order, Order.Select(id => Confessions.Of(Offer(id)).Id));
        Assert.Null(Confessions.Of(new QuestOffer { Dungeon = "dd2_farm", PlotId = Confessions.Added }));
        Assert.Null(Confessions.Of(null));

        // Ours pays what the first pays, but the Talismans are given once; nobody can turn back from the last alone.
        PlotQuest first = quests[0], ours = quests[3];
        Assert.Equal(first.Rewards.Where(r => r.Id != Talismans.Id).Select(r => r.ToString()), ours.Rewards.Select(r => r.ToString()));
        Assert.DoesNotContain(ours.Rewards, r => r.Id == Talismans.Id);
        Assert.Equal((first.Difficulty, first.ResolveXp, first.RetreatKillCount, first.ClearsRosterStress), (ours.Difficulty, ours.ResolveXp, ours.RetreatKillCount, ours.ClearsRosterStress));
        Assert.Equal(new[] { true, true, true, true, false }, quests.Select(p => p.CanRetreat));
    }

    [Fact]
    public void EachHasANameALetterAndPlacesOfItsOwn()
    {
        string none(string id) => null;
        string dd1(string id) => "DD1's words for " + id;
        Assert.Equal(new[] { "Denial", "Resentment", "Obsession", "Ambition", "Cowardice" }, Order.Select(id => QuestText.Name(Offer(id), dd1)));
        Assert.Equal(5, Order.Select(id => QuestText.Description(Offer(id), dd1)).Distinct().Count());
        Assert.All(Order, id => Assert.DoesNotContain("DD1's words", QuestText.Description(Offer(id), dd1)));
        Assert.Equal(new[] { "Shackles of Denial", "Seething Sigh", "Focused Fault", "Ravenous Reach", "Body of Work" }, Order.Select(id => QuestText.Target(Offer(id))));
        Assert.Equal("Kill the Ravenous Reach.", QuestProgress.Goal(Offer("ambition"), Dd1.Goals.For(Offer("ambition")), none));
        Assert.Equal(new[] { 1, 2, 3, 2, 4 }.Select(part => "darkestdungeon_" + part), Order.Select(id => RegionalScenery.Of(Offer(id))));
        Assert.Equal("Necromancer", QuestText.Target(new QuestOffer { Dungeon = "crypts", BossId = "necromancer_A" }));
    }

    [Theory]
    [InlineData("denial")]
    [InlineData("ambition")]
    [InlineData("cowardice")]
    public void HeWaitsInTheLair(string id)
    {
        var crawl = SetOut(id);
        var map = crawl.State.Map;
        var lair = Assert.Single(map.Rooms, r => crawl.ConfessionIn(r) != null);
        Assert.Equal((id, map.BossRoomId), (crawl.ConfessionIn(lair).Id, lair.Id));
        crawl.State.RoomId = lair.Id;
        // What is found there is what DD1's boss would have left.
        Assert.Contains(crawl.FightMonsters("boss"), m => m == (id == "cowardice" ? "ancestor_small_D" : "shuffler_D"));
        crawl.ResolveBattle();
        Assert.Null(crawl.ConfessionIn(lair));
        Assert.True(crawl.State.QuestComplete);
        Assert.False(crawl.State.Ended);          // the party walks home
    }

    [Fact]
    public void HeWaitsAtTheLastOfTheThreeCrownsWhicheverThatIs()
    {
        for (int last = 0; last < 3; last++)
        {
            var crawl = SetOut("resentment");
            var crowns = crawl.State.Map.Rooms.Where(r => r.IsQuestGoal).ToList();
            Assert.Equal(3, crowns.Count);
            var order = crowns.Where((_, i) => i != last).Append(crowns[last]).ToList();
            foreach (var crown in order.Take(2))
            {
                Assert.DoesNotContain(crawl.State.Map.Rooms, r => crawl.ConfessionIn(r) != null);
                crown.Cleared = true;
            }
            Assert.Same(order[2], Assert.Single(crawl.State.Map.Rooms, r => crawl.ConfessionIn(r) != null));
            crawl.State.RoomId = order[2].Id;
            crawl.ResolveBattle();
            Assert.DoesNotContain(crawl.State.Map.Rooms, r => crawl.ConfessionIn(r) != null);
            Assert.False(crawl.State.QuestComplete);          // the crown still has to be lit
        }
    }

    [Fact]
    public void HeWaitsBeforeTheBeacon()
    {
        var crawl = SetOut("obsession");
        var lair = Assert.Single(crawl.State.Map.Rooms, r => crawl.ConfessionIn(r) != null);
        Assert.Equal("teleporter", lair.CurioId);
        Assert.Null(crawl.ConfessionIn(null));
    }

    [Fact]
    public void AmbitionWalksTheFirstMapTheOtherWayRound()
    {
        DungeonMap first = SetOut("denial").State.Map, ours = SetOut("ambition").State.Map;
        Assert.Equal((first.EntranceRoomId, first.BossRoomId), (ours.BossRoomId, ours.EntranceRoomId));
        Assert.Equal(RoomContent.Entrance, ours.Room(ours.EntranceRoomId).Content);
        Assert.False(ours.Room(ours.EntranceRoomId).HasBattle || ours.Room(ours.EntranceRoomId).IsQuestGoal);
        Assert.Equal(RoomContent.Boss, ours.Room(ours.BossRoomId).Content);
        Assert.True(ours.IsConnected());
        Assert.Equal(first.AllTiles.Count(t => t.Content == HallContent.Battle), ours.AllTiles.Count(t => t.Content == HallContent.Battle));
        Assert.True(ours.Distances(ours.EntranceRoomId)[ours.BossRoomId] > 2);
        // A map without a lair stays as it is.
        var plain = SetOut("obsession").State.Map;
        int door = plain.EntranceRoomId;
        PlotMap.TurnAround(plain);
        Assert.Equal((door, -1), (plain.EntranceRoomId, plain.BossRoomId));
    }

    [Fact]
    public void Dd2KnowsTheirBattlesArenasAndSounds()
    {
        string tables = Path.Combine(Dd2TestInstall.StreamingAssets(), "Excel");
        var blocks = Directory.GetFiles(tables, "*.csv", SearchOption.AllDirectories).SelectMany(Dd2Tables.BlockLines).ToList();
        var battles = blocks.Where(b => b.Item2 == "BattleConfiguration").GroupBy(b => b.Item1).ToDictionary(g => g.Key, g => g.First().Item4);
        var rolls = blocks.Where(b => b.Item2 == "BattleConfigurationTable").GroupBy(b => b.Item1).ToDictionary(g => g.Key, g => g.First().Item4);
        var bosses = blocks.Where(b => b.Item2 == "Boss").Select(b => b.Item1).ToHashSet();
        var actors = blocks.Where(b => b.Item2 == "ActorDataClass").GroupBy(b => b.Item1).ToDictionary(g => g.Key, g => g.First().Item4);
        foreach (var confession in Confessions.All)
        {
            Assert.Contains(confession.Boss, bosses);
            var plan = Zones.Plan(QuestBoard.DarkestDungeon, 6, FightKind.Boss, new Rng(1), confession.Id);
            Assert.True(plan.OwnArena && plan.NativePresentation && !plan.ArenaIsScenery, confession.Id);
            Assert.Equal(plan.Arenas[0], plan.ArenasToLoad(inPlace: true).First());
            Assert.Contains(Zones.PrewarmPlans(QuestBoard.DarkestDungeon, 6, confession.Id), p => p.Kind == FightKind.Boss && p.Battle == plan.Battle && p.OwnArena);
            var ids = plan.IsTable ? rolls[plan.BattleId].Single(l => l[0] == "m_ids").Skip(1).Where(id => id.Length > 0).ToList() : new() { plan.BattleId };
            foreach (string id in ids)
            {
                Assert.True(battles.TryGetValue(id, out var battle), id);
                Assert.Equal(plan.Arenas[0], battle.Single(l => l[0] == "m_BackgroundSceneOverride")[1]);
                var foes = battle.Single(l => l[0] == "m_EnemyActors").Skip(1).Where(a => a.Length > 0).ToList();
                Assert.All(foes, foe => Assert.Contains("end_boss", actors[foe].First(l => l[0] == "m_Tags")));
                // A fight taken up again names the battle that was rolled: it must be as strong as before.
                Assert.Equal(Zones.StrengthOf(plan, 6), Zones.StrengthOf(new FightPlan { Battle = id }, 6));
            }
            var strength = Zones.StrengthOf(plan, 6);
            Assert.True(strength is { IsNative: false }, confession.Id);                                                     // measured in whole fights
            if (confession.Id == "cowardice") Assert.True(999f * strength.Value.Health > 2 * (200f + .2f * 999f * strength.Value.Health), "two blows would do for his last form");
        }
    }

    [Fact]
    public void AFightTakenUpAgainGoesBackToTheSameArena()
    {
        var plan = Zones.Plan(QuestBoard.DarkestDungeon, 6, FightKind.Boss, new Rng(1), "ambition");
        var saved = new FightCheckpoint { Kind = plan.Kind, BattleId = plan.BattleId, Arena = plan.Arenas[0], NativePresentation = true, OwnArena = plan.OwnArena };
        var again = Newtonsoft.Json.JsonConvert.DeserializeObject<FightCheckpoint>(Newtonsoft.Json.JsonConvert.SerializeObject(saved)).Plan();
        Assert.True(again.OwnArena);
        Assert.Equal(plan.Arenas[0], again.ArenasToLoad(inPlace: true).First());
        Assert.False(new FightCheckpoint { BattleId = "x" }.Plan().OwnArena);
    }

    [Fact]
    public void TheKeysCallThemInOrder()
    {
        Assert.Equal(Order, BossTrial.Confessions.Select(t => t.Boss.Key));
        Assert.All(BossTrial.Confessions, t => Assert.True(t.Plan(Zones, 1, new Rng(1)).OwnArena));
        Assert.All(BossTrial.Confessions, t => Assert.Null(t.Monsters(Content.Battles, 1, new Rng(1))));
        Assert.All(BossTrial.Confessions, t => Assert.True(Zones.StrengthOf(t.Plan(Zones, 1, new Rng(1)), 1)?.IsNative ?? true));   // DD2's own strength for a test
    }

    [Theory]
    [InlineData(4, 1000f)]
    [InlineData(3, 1000f)]
    [InlineData(2, 1000f)]
    [InlineData(1, 1000f)]
    [InlineData(0, 1000f)]
    [InlineData(4, 800f)]                            // the Mountain's own strength for him (data/zones.json)
    [InlineData(3, 800f)]
    [InlineData(2, 800f)]
    [InlineData(1, 800f)]
    [InlineData(0, 800f)]
    public void TheBlowsWonFromTheirFailuresNearlyEndHim(int faced, float life)
    {
        float left = LastConfession.LifeLeft(faced) * life, blow = 200f + .2f * left;
        Assert.True(left - faced * blow <= 200f, $"{left} against {faced} blows of {blow}");
        Assert.True(faced == 0 || left > (System.Math.Min(faced, 3) - 1) * blow, "not one blow fewer");
    }
}
