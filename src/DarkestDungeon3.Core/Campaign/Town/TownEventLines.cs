using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;

namespace DarkestDungeon3.Core.Campaign.Town;

/// <summary>
/// What the week's event does, in DD1's own words: the lines its page shows in the dark band under the description. An
/// event with a sentence of its own (town_event_info_&lt;event&gt;) has only that one; the others have a line for each effect
/// (town_event_info_format_&lt;effect&gt;).
/// </summary>
public static class TownEventLines
{
    /// <param name="text">DD1's "miscellaneous" texts by id.</param>
    /// <param name="hero">A hero class's name, or null if no such hero can join the campaign.</param>
    /// <param name="place">The name of the campaign's region or regions that stand for one of DD1's dungeons.</param>
    /// <param name="quest">A plot quest's name.</param>
    public static List<string> Of(TownEvent e, Dd1Buffs buffs, Func<string, string> text, Func<string, string> hero,
        Func<string, string> place, Func<string, string> quest)
    {
        var lines = new List<string>();
        if (e == null) return lines;
        if (Dd1Format.Fill(text("town_event_info_" + e.Id)) is { Length: > 0 } own) return new List<string> { own };
        foreach (var (type, id, number) in e.Data)
        {
            string line = Line(type, id, number, buffs, text, hero, place, quest);
            // DD1 keeps the low and the high end of a damage bonus apart; both read the same.
            if (!string.IsNullOrEmpty(line) && !lines.Contains(line)) lines.Add(line);
        }
        return lines;
    }

    /// <summary>Whether the event makes a difference to an area of the map this week: what it gives holds only there, or its quest leads there. DD1 hangs a torch
    /// beside the name of such a dungeon.</summary>
    public static bool Concerns(TownEvent e, Dd1Buffs buffs, string zone, IEnumerable<QuestOffer> board) => e != null && e.Data.Any(d => d.Type switch
    {
        "embark_party_buff" => buffs?.Get(d.Str) is { Rule: "in_dungeon" } buff && buff.RuleString == ZoneBase.Of(zone),
        "plot_quest" => board.Any(q => q.PlotId == d.Str && q.Dungeon == zone),
        _ => false
    });

    private static string Line(string type, string id, float number, Dd1Buffs buffs, Func<string, string> text,
        Func<string, string> hero, Func<string, string> place, Func<string, string> quest)
    {
        string format = text("town_event_info_format_" + type);
        string Say(params object[] values) => Dd1Format.Fill(format, values);
        string Percent(float share) => (share > 0 ? "+" : "") + (int)Math.Round(share * 100f);
        switch (type)
        {
            case "free_activity":
            case "activity_lock":
                return Say(Activity(id, text));
            case "activity_cost_change":
                return Say(Activity(id, text), Percent(number));
            case "provision_item_type_cost_change":
            case "provision_item_type_amount_change":
                return Say(text("str_inventory_type_name_" + id) ?? id, Percent(number));
            case "upgrade_tag_discount":
                return Say(text("upgrade_tag_name_" + id) ?? id, Percent(-number));
            case "upgrade_tag_free":
                return Say(text("upgrade_tag_name_" + id) ?? id, number);
            case "idle_resolve_level":
                // DD1's sentence puts an s behind the name ("Highwaymans").
                return hero(id) is { } idle ? Say(idle, number).Replace(idle + "s", Many(idle)) : null;
            case "embark_party_buff":
            case "idle_buff":
                return Buff(buffs?.Get(id), text, place) is { } what ? Say(what) : null;
            case "plot_quest":
                return Say(quest(id));
            case "trinket_retention_add_from_storage":
                return Say(number);
            // DD1 shows these two as the heroes themselves; here they step out of the Stage Coach.
            case "bonus_recruit":
                return hero(id) is { } recruit ? $"{(int)number} {Many(recruit)} wait at the Stage Coach" : null;
            case "dead_recruit":
                return $"{(int)number} of the fallen wait at the Stage Coach; one may return";
            default:
                return Say();
        }
    }

    private static string Many(string name) =>
        name.StartsWith("Man-", StringComparison.Ordinal) ? "Men" + name.Substring(3)
        : name.EndsWith("man", StringComparison.Ordinal) ? name.Substring(0, name.Length - 3) + "men" : name + "s";

    private static string Activity(string id, Func<string, string> text) => text("town_activity_name_" + id) ?? id;

    private static string Buff(Dd1Buff buff, Func<string, string> text, Func<string, string> place)
    {
        if (buff == null) return null;
        string stat = Dd1Format.Fill(text("buff_stat_tooltip_" + buff.Stat + (buff.Sub.Length > 0 ? "_" + buff.Sub : "")), buff.Amount * 100f);
        if (stat == null) return null;
        return buff.Rule == "in_dungeon" ? Dd1Format.Fill(text("buff_rule_tooltip_in_dungeon"), stat, place(buff.RuleString)) : stat;
    }
}
