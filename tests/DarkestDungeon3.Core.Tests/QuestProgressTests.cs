using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class QuestProgressTests
{
    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly Dd1Campaign Dd1 = Dd1Campaign.Load(Install);
    private static readonly Dd1Lore Lore = Dd1Lore.Load(Install);

    [Theory]
    [InlineData("explore", "crypts", "Explore 90% of rooms.")]
    [InlineData("cleanse", "weald", "Complete 100% of room battles.")]
    [InlineData("gather", "crypts", "Gather 3 Holy Relics.")]
    [InlineData("gather", "weald", "Gather 3 Medicines.")]
    [InlineData("inventory_activate", "crypts", "Activate 3 Corrupted Altars.")]
    public void AGoalReadsAsInDd1(string type, string zone, string words)
    {
        var goal = Dd1.Goals.For(type, zone);
        var quest = new QuestOffer { Type = type, Dungeon = zone, GoalId = goal.Id };
        Assert.Equal(words, QuestProgress.Goal(quest, goal, Lore.Text));
    }

    [Fact]
    public void AGoalStillReadsWithoutDd1sSentences()
    {
        var quest = new QuestOffer { Type = "gather", Dungeon = "crypts" };
        Assert.Equal("Gather 3 Holy Relics.", QuestProgress.Goal(quest, Dd1.Goals.For("gather", "crypts"), _ => null));
        Assert.Equal("Explore 90% of rooms.", QuestProgress.Goal(new QuestOffer { Type = "explore" }, null, _ => null));
        Assert.Equal("Kill the Necromancer.", QuestProgress.Goal(new QuestOffer { Type = "kill_boss", BossId = "necromancer_A" }, null, _ => null));
        Assert.Equal("Find your way to the Hamlet...", QuestProgress.Goal(new QuestOffer { Type = "explore" },
            new QuestGoal { Type = "tutorial_room" }, Lore.Text));
    }

    private static ExpeditionState State(string type, string zone = "crypts") => new()
    {
        Quest = new QuestOffer { Type = type, Dungeon = zone, Difficulty = 1, Length = 1 },
        Goal = Dd1.Goals.For(type, zone),
        Map = MapGenerator.Generate(Dd1.MapGen.Find(zone, "short", type) ?? Dd1.MapGen.Find(zone, "medium", type), 5, Dd1.Props(zone)),
    };

    [Fact]
    public void ExploringCountsTheRoomsTheQuestNeeds()
    {
        var state = State("explore");
        foreach (var room in state.Map.Rooms) room.Visited = false;
        state.Map.QuestRooms.First().Visited = true;
        Assert.Equal((1, Crawl.ExploreRoomTarget(state)), QuestProgress.Count(state));
        foreach (var room in state.Map.Rooms) room.Visited = true;
        var (done, of) = QuestProgress.Count(state);
        Assert.Equal(of, done);   // the rooms beyond the goal are not counted
    }

    [Fact]
    public void CleansingCountsRoomBattlesAndGatheringTheThingsInThePack()
    {
        var cleanse = State("cleanse");
        var battles = cleanse.Map.Rooms.Where(r => r.HasBattle).ToList();
        battles[0].Cleared = true;
        Assert.Equal((1, battles.Count), QuestProgress.Count(cleanse));

        var gather = State("gather");
        gather.Pack.Add(ItemCatalog.QuestKey(gather.Goal.QuestItem), 2);
        Assert.Equal((2, 3), QuestProgress.Count(gather));
    }

    [Fact]
    public void ABossAndTheOldRoadAreNotCounted()
    {
        var boss = State("explore");
        boss.Quest.Type = "kill_boss";
        Assert.Equal((0, 0), QuestProgress.Count(boss));
        var road = State("explore");
        road.Goal = new QuestGoal { Type = "tutorial_room" };
        Assert.Equal((0, 0), QuestProgress.Count(road));
        Assert.Equal((0, 0), QuestProgress.Count(null));
    }
}
