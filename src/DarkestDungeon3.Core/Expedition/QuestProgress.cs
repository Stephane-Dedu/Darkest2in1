using System;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Presentation;

namespace DarkestDungeon3.Core.Expedition;

/// <summary>What a quest asks for, in DD1's own sentences (town_quest_goal_start_*), and how far the party has come.</summary>
public static class QuestProgress
{
    /// <summary>How much of a counted goal is done, of how much. (0, 0) for a boss, or a road that only has an end.</summary>
    public static (int Done, int Of) Count(ExpeditionState state)
    {
        if (state?.Quest == null || state.Map == null || state.Goal?.Type == "tutorial_room") return (0, 0);
        switch (state.Quest.Type)
        {
            case "explore":
                int rooms = Crawl.ExploreRoomTarget(state);
                return (Math.Min(rooms, state.Map.QuestRooms.Count(r => r.Visited)), rooms);
            case "cleanse":
                return (state.Map.Rooms.Count(r => r.HasBattle && r.Cleared), state.Map.Rooms.Count(r => r.HasBattle));
            case "kill_boss":
                return (0, 0);
            default:
                return state.Goal == null ? (0, 0)
                    : (Math.Min(state.Goal.Amount, Crawl.QuestCurioProgress(state)), state.Goal.Amount);
        }
    }

    /// <param name="goal">The goal the quest names, or null for one that only has a type.</param>
    /// <param name="text">DD1's texts by id.</param>
    public static string Goal(QuestOffer quest, QuestGoal goal, Func<string, string> text)
    {
        string Say(string id, string otherwise, params object[] values) =>
            Dd1Format.Fill(text("town_quest_goal_start_" + id) is { Length: > 0 } dd1 ? dd1 : otherwise, values);
        if (Shrieker.IsPerch(quest?.PlotId) && text("town_quest_progress_" + quest.PlotId) is { Length: > 0 } perch) return perch;
        if (goal?.Type == "tutorial_room") return Say("plural_tutorial_room", "Find your way to the Hamlet...");
        switch (quest?.Type)
        {
            case "explore":
                return Say("plural_explore_room", "Explore %.0f%% of rooms.", Share(goal, .9f));
            case "cleanse":
                return Say("plural_battle_room", "Complete %.0f%% of room battles.", Share(goal, 1f));
            case "kill_boss":
                return $"Kill the {Words(ZoneEncounters.BossKey(quest.BossId))}.";
            case "gather" when goal != null:
                return Counted("gather", "Gather", "str_inventory_title_quest_item" + goal.QuestItem, goal.QuestItem);
            case "activate" or "inventory_activate" when goal != null:
                return Counted("activate", "Activate", "str_curio_title_" + goal.CurioName, goal.CurioName);
            default:
                return "";
        }

        string Counted(string kind, string verb, string name, string id)
        {
            string what = text(name)?.Replace(" [QUEST]", "") is { Length: > 0 } dd1 ? dd1 : Words(id);
            return goal.Amount == 1 ? Say("single_" + kind, verb + " %d %s.", 1, what)
                : Say("plural_" + kind, verb + " %d %ss.", goal.Amount, what);
        }
    }

    private static float Share(QuestGoal goal, float usual) => 100f * (goal?.Percentage > 0f ? goal.Percentage : usual);

    private static string Words(string id) => string.Join(" ", (id ?? "").Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries)
        .Select(word => char.ToUpperInvariant(word[0]) + word.Substring(1)));
}
