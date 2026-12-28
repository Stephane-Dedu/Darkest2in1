using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Expedition;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>
/// What DD1 asks once a party and its quest are chosen, before the provisioner opens: one question, about the gravest reason there is to
/// think again. The words are DD1's own (`town_quest_…_confirm`).
/// </summary>
public static class SecondThoughts
{
    private const string Said = "town_quest_quest_select_", Brigands = "plot_town_invasion_0";

    /// <param name="plot">DD1's story quest behind <paramref name="quest"/>, or null.</param>
    /// <param name="open">All quests that may be chosen this week.</param>
    /// <param name="text">DD1's words by their key, or null.</param>
    /// <param name="trinket">A trinket's name by its id.</param>
    /// <param name="couldBringMore">The hero knows a skill more than they bring and has room for it.</param>
    /// <returns>The question, or null when nothing speaks against setting out.</returns>
    public static string About(QuestOffer quest, IReadOnlyCollection<HeroRecord> party, PlotQuest plot, IEnumerable<QuestOffer> open, Func<string, string> text,
        Func<string, string> trinket, Func<HeroRecord, bool> couldBringMore)
    {
        if (quest == null) return null;
        var lacking = plot?.SuggestedTrinkets.Where(s => party.Sum(h => h.WornTrinkets.Count(id => id == s.Id)) < s.Amount).ToList();
        if (lacking?.Count > 0)
            return (text(Said + "suggested_trinket_confirm") ?? "You should equip the following trinkets before embarking, or failure is nearly certain:")
                + string.Concat(lacking.Select(s => $"\n{trinket(s.Id) ?? s.Id} x {s.Amount}"));
        if (!quest.CanRetreat) return text(Said + "cant_retreat_confirm") ?? "You can not retreat from this quest. Are you sure you want to proceed?";
        if (quest.Dungeon == QuestBoard.DarkestDungeon)
            return text(Said + "darkest_dungeon_confirm") ?? "If a Darkest Dungeon quest is abandoned, somebody must stay behind to hold off the fiends.";
        if (quest.PlotId == Brigands) return text("town_quest_select_town_event_plot_quest_" + Brigands + "_confirm");
        if (open.Any(q => q.PlotId == Brigands) && text("town_quest_select_not_town_event_plot_quest_" + Brigands + "_confirm") is { } razed) return razed;
        if (party.Count < 4) return text(Said + "small_team_confirm") ?? "Do you wish to continue without a full contingent?";
        return party.Any(couldBringMore) ? text(Said + "more_combat_skills_can_be_equipped_confirm") ?? "Some of your heroes do not have all of their combat skills equipped." : null;
    }
}
