using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>One of DD2's five confessions, and the quest of the Mountain that ends before its boss.</summary>
public sealed class Confession
{
    /// <summary>"denial"… also the boss's key in the zone's "bosses" (zones.json).</summary>
    public readonly string Id;
    /// <summary>What DD2 calls the expedition that ends with this boss: its sounds and its torch go by that.</summary>
    public readonly string Boss;
    /// <summary>The quest of the Mountain it belongs to.</summary>
    public readonly string Plot;
    /// <summary>Through whose places the quest leads, 1 to 4 (<see cref="ZoneBase.DarkestParts"/>).</summary>
    public readonly int Part;
    /// <summary>The party walks DD1's map the other way round: in where the boss waits else.</summary>
    public readonly bool TurnsMap;
    /// <summary>The quest's name and its letter.</summary>
    public readonly string Title, Letter;

    internal Confession(string id, string boss, string plot, int part, string title, string letter, bool turnsMap = false) =>
        (Id, Boss, Plot, Part, Title, Letter, TurnsMap) = (id, boss, plot, part, title, letter, turnsMap);
}

/// <summary>
/// Every quest of the Mountain ends before one of DD2's confession bosses, in DD2's order (the owner, 29 December 2026). DD1 has four
/// quests there and DD2 five confessions, so the fourth is a quest of our own (<see cref="AddTo"/>) and DD1's last stays the last.
/// DD1's own bosses are gone from there; what they left behind is still what the party finds.
/// </summary>
public static class Confessions
{
    /// <summary>The quest DD1 does not have.</summary>
    public const string Added = "plot_mountain_ambition";
    private const string First = "plot_darkest_dungeon_1", Before = "plot_darkest_dungeon_3";

    public static readonly IReadOnlyList<Confession> All = new[]
    {
        new Confession("denial", "brain", First, 1, "Denial",
            "There is a door under the mountain, and four locks that each deny the others. One wants your blade, one your aim, one your calm, one the hands that heal. "
            + "You will tell yourself that you never needed it. Break them before you believe it."),
        new Confession("resentment", "lungs", "plot_darkest_dungeon_2", 2, "Resentment",
            "The church stands broken, and something in it is breathing. Light its three crowns. At the last of them you will meet what has held its breath over every slight "
            + "since the first. It will not let go by itself."),
        new Confession("obsession", "eyes", Before, 3, "Obsession",
            "Deep in the belly a beacon waits, and before it something that never learned to blink. What it looks at it wants, and what it wants it looks at for ever. "
            + "Stay out of its sight for as long as you can. Then put out the eye."),
        new Confession("ambition", "arms", Added, 2, "Ambition",
            "Hands have grown up through the ruins, each reaching a little higher than the one before, and nothing they ever held is whole. Go in by the way you once came out. "
            + "Teach them to let go.", turnsMap: true),
        new Confession("cowardice", "body", "plot_darkest_dungeon_4", 4, "Cowardice",
            "There is nothing left to climb, and nowhere left to hide. At the end of the last hall waits all that you ever ran from, in one body, and it knows your faces. "
            + "No torch, and no way back. This time, stay."),
    };

    /// <summary>The confession this quest ends with, or null for a quest anywhere else.</summary>
    public static Confession Of(QuestOffer quest) => quest?.Dungeon == QuestBoard.DarkestDungeon ? OfPlot(quest.PlotId) : null;

    public static Confession OfPlot(string plotId) => All.FirstOrDefault(c => c.Plot == plotId);

    public static Confession Find(string id) => All.FirstOrDefault(c => c.Id == id);

    /// <summary>
    /// The confession whose boss waits in this room, or null. In the lair of a quest that has one; else in the last guarded room of the
    /// quest's goal: before the beacon, and before the third of the three crowns, whichever the party comes to last.
    /// </summary>
    public static Confession In(QuestOffer quest, DungeonMap map, Room room)
    {
        if (map == null || room is not { Cleared: false, HasBattle: true } || Of(quest) is not { } confession) return null;
        if (room.Content == RoomContent.Boss) return confession;
        return room.IsQuestGoal && map.Rooms.All(r => r == room || !r.IsQuestGoal || !r.HasBattle || r.Cleared) ? confession : null;
    }

    /// <summary>Puts the fifth quest among DD1's, before its last. It pays what the first one pays, and leaves what its boss left; the
    /// Talismans are given only once.</summary>
    internal static void AddTo(QuestGoals goals)
    {
        int at = goals.Plot.FindIndex(p => p.Id == Before);
        var model = goals.Plot.FirstOrDefault(p => p.Id == First);
        if (at < 0 || model == null || goals.Plot.Any(p => p.Id == Added)) return;
        goals.Plot.Insert(at + 1, new PlotQuest
        {
            Id = Added, ZoneLevel = model.ZoneLevel, Dungeon = model.Dungeon, Type = model.Type, Difficulty = model.Difficulty, Length = model.Length,
            GoalIds = model.GoalIds.ToList(), ResolveXp = model.ResolveXp, Progression = true, Goal = true, CanRetreat = model.CanRetreat, RetreatKillCount = model.RetreatKillCount,
            Rewards = model.Rewards.Where(r => r.Id != Talismans.Id).Select(r => new Reward(r.Type, r.Amount, r.Id)).ToList(),
            SurpriseEnabled = model.SurpriseEnabled, ScoutingEnabled = model.ScoutingEnabled, ClearsRosterStress = model.ClearsRosterStress,
            CompletionDungeonXp = model.CompletionDungeonXp, RosterBuffsOnFailure = model.RosterBuffsOnFailure.ToList(), RosterBuffMinResolve = model.RosterBuffMinResolve,
            TorchBurns = model.TorchBurns, MapName = model.MapName,
        });
    }

    /// <summary>How many of the Mountain's quests a campaign has behind it.</summary>
    public static int Won(Estate estate) => All.Count(c => estate.CompletedPlotQuests.Contains(c.Plot));
}

/// <summary>
/// The last form of the last boss. DD2 gives him 999 life and lets nobody hurt him while a hero stands before their own failure. Whoever beats it
/// strikes him once for 200 and a fifth of his life. Three such blows are enough; heroes without a failure cannot strike one.
/// </summary>
public static class LastConfession
{
    /// <summary>What he keeps of his life for a party in which so many can strike that blow.</summary>
    public static float LifeLeft(int faced) => faced switch { >= 3 => 1f, 2 => .7f, 1 => .4f, _ => .15f };
}
