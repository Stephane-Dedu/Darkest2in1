using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>
/// The caretaker's log in DD1's own sentences. The journal keeps which sentence fits an entry and the words that go into it; the sentence itself comes from
/// DD1's string table when the page is drawn. What DD1 never had to tell, DD2's regions and the Mountain's confessions, is told here in the same manner.
/// Entries from before 2 January 2027 have no sentence: for them the journal's plain line stands.
///
/// A word is plain ("35") or stands for a name: "text:" and the id of another of DD1's strings, "quirk:", "trinket:", "class:" and "region:" with the id of one,
/// "hero:" for whom the entry is about, "party:" for those who set out or came home.
/// </summary>
public static class CaretakerWords
{
    /// <summary>A quest's kind and region: how a party sets out, how it comes home with the quest done, and how without.</summary>
    private static readonly Dictionary<string, (string Out, string Won, string Lost)> Ours = new()
    {
        ["explore_dd2_city"] = ("set forth to map the burning streets of the Sprawl.", "came home from the Sprawl with a map of what still stands.",
            "lost their way in the smoke of the Sprawl."),
        ["cleanse_dd2_city"] = ("went to put out the Fanatics' pyres in the Sprawl.", "left many a Fanatic slain among the pyres of the Sprawl.",
            "had to flee the Fanatics of the Sprawl."),
        ["gather_dd2_city"] = ("set off to save the Holy Relics from the fires of the Sprawl.", "returned from the Sprawl with the Holy Relics!",
            "did not find the Holy Relics in the ash of the Sprawl."),
        ["inventory_activate_dd2_city"] = ("went to cleanse the altars of the Sprawl before the last one burns.", "gave the altars of the Sprawl back to the Light.",
            "could not save the altars of the Sprawl."),
        ["explore_dd2_farm"] = ("set forth to walk the fouled fields of the Foetor.", "walked the Foetor from gate to gate and touched nothing.",
            "could not finish exploring the Foetor."),
        ["cleanse_dd2_farm"] = ("went to put an end to supper in the Foetor.", "cut the Plague Eaters down at their own tables in the Foetor.",
            "were driven out of the Foetor by its hungry folk."),
        ["gather_dd2_farm"] = ("went to fetch the last clean grain from the lofts of the Foetor.", "returned from the Foetor with the clean grain!",
            "did not find the clean grain in the Foetor."),
        ["inventory_activate_dd2_farm"] = ("set out to knock down the shrines of bone and fat in the Foetor.", "tore down the shrines of the Foetor.",
            "left the shrines of the Foetor standing."),
        ["explore_dd2_forest"] = ("set forth to find a way through the Tangle.", "found a way through the Tangle, and the way back.",
            "could not find a way through the Tangle."),
        ["cleanse_dd2_forest"] = ("set out to break the lines of the Lost Battalion in the Tangle.", "laid many a soldier of the Lost Battalion to rest in the Tangle.",
            "could not break the lines of the Lost Battalion in the Tangle."),
        ["gather_dd2_forest"] = ("set off to find the army's lost medicines in the Tangle.", "returned from the Tangle with the army's medicines!",
            "did not find the army's medicines in the Tangle."),
        ["inventory_activate_dd2_forest"] = ("set off to treat the fallen of the Tangle before the sickness spreads.", "cleansed the sick dead of the Tangle.",
            "could not reach the sick dead of the Tangle."),
        ["explore_dd2_coast"] = ("set forth along the piers of the Shroud.", "charted the Shroud as far as the fog would let them.",
            "lost the shoreline of the Shroud in the fog."),
        ["cleanse_dd2_coast"] = ("went down to the Shroud to meet the Fisherfolk at the waterline.", "drove the Fisherfolk of the Shroud back into the tide.",
            "were overwhelmed by the Fisherfolk of the Shroud."),
        ["gather_dd2_coast"] = ("went to gather the Ancestor's cargo on the shore of the Shroud.", "returned from the Shroud with the Ancestor's cargo!",
            "did not find the Ancestor's cargo in the Shroud."),
        ["inventory_activate_dd2_coast"] = ("set out to light the old wards along the Shroud.", "lit the wards along the Shroud, and the water keeps its distance.",
            "could not light the wards along the Shroud."),
        ["boss"] = ("set forth to slay the %s in %s.", "put an end to the %s!", "were unable to stop the %s."),
        ["altar"] = ("went to the black stone in %s, to bury the %s once more.", "buried the %s once more!", "were unable to stop the %s."),
        ["confession"] = ("climbed the Mountain to face %s.", "faced %s on the Mountain and came home!", "turned back before %s."),
        ["quest"] = ("set out for %s.", "came home from %s with the quest done!", "came home from %s with nothing to show for it."),
    };

    private const string SetOut = "embarked_on_", CameHome = "returned_from_", OldRoad = "tutorial_all_alive";

    // ---- what fits ----

    /// <summary>Which sentence tells of a party on this quest, and its words.</summary>
    /// <param name="result">"embark", "complete", "retreat" or "defeat".</param>
    /// <param name="prize">They came home with what they went for, done or not: the trinkets from the Shrieker's perch.</param>
    public static (string Story, List<string> Words) Of(QuestOffer quest, string result, bool prize = false)
    {
        if (quest.MapName == PlotMap.Opening) return (OldRoad, new() { "party:" });
        bool leaving = result == "embark";
        string way = leaving ? SetOut : CameHome, end = leaving ? "" : result == "complete" || prize ? "_success" : "_failure";
        string[] how = { "text:str_difficulty_" + quest.Difficulty, "text:town_quest_length_" + quest.Length };
        (string, List<string>) Told(string story, params string[] words) => (way + story + end, new[] { "party:" }.Concat(words).Concat(how).ToList());

        if (Confessions.Of(quest) is { } confession) return Told("confession", confession.Title);
        string region = "region:" + quest.Dungeon, boss = QuestText.Target(quest);
        if (quest.PlotId?.StartsWith("region_", StringComparison.Ordinal) == true)
            return quest.Tale == null ? leaving ? Told("boss", boss, region) : Told("boss", boss)
                : leaving ? Told("altar", region, boss) : Told(quest.Tale);                                  // whom DD1 buried, DD1 buries again
        // The story's first quest reads as a walk through the Ruins; it leads into whatever region stands in their place.
        if (quest.IsPlot && quest.PlotId != null && !(ZoneBase.IsExtra(quest.Dungeon) && quest.PlotId == "plot_tutorial_crypts")) return Told(quest.PlotId);
        string kind = quest.Type + "_" + quest.Dungeon;
        return ZoneBase.IsExtra(quest.Dungeon) && !Ours.ContainsKey(kind) ? Told("quest", region) : Told(kind);
    }

    // ---- what it says ----

    /// <summary>What happened in the Hamlet, or what came of a quest besides: "Tavern: Junia had a night on the town and recovered 35 stress."</summary>
    /// <param name="text">DD1's strings by id.</param>
    /// <param name="name">What one of its kind is called: ("quirk", "gambler").</param>
    public static string Entry(ActivityTownActor entry, Func<string, string> text, Func<string, string, string> name) =>
        entry == null ? null : Tell(entry.Story, entry.Words, text, (kind, id) => kind == "hero" ? entry.HeroName : name(kind, id));

    /// <summary>A party's way out or home, and who did not come back.</summary>
    public static string Raid(ActivityRaid raid, Func<string, string> text, Func<string, string, string> name)
    {
        if (raid?.Story == null) return null;
        string Names(IEnumerable<ActivityHero> heroes) => Party(heroes.Select(h => h.Name).ToList(), text);
        string Said(string story, params string[] words) => Tell(story, words, text, name);
        List<ActivityHero> home = raid.Heroes.Where(h => !h.Died).ToList(), fallen = raid.Heroes.Where(h => h.Died).ToList();
        if (raid.Story == OldRoad && fallen.Count > 0)
            return home.Count == 0 ? Said("tutorial_all_perished", Names(fallen)) : Said("tutorial_alive_perished_mixed", Names(home), Names(fallen));
        if (home.Count == 0 && fallen.Count > 0) return Said("allperished", Names(fallen));

        var lines = new List<string> { Tell(raid.Story, raid.Words, text, (kind, id) => kind == "party" ? Names(home) : name(kind, id)) };
        if (fallen.Where(h => h.Covered).ToList() is { Count: > 0 } brave)
            lines.Add(Said(raid.Region == QuestBoard.Town ? "perished_from_town_exit" : "perished_from_darkest_dungeon_exit", Names(brave)));
        if (fallen.Where(h => !h.Covered).ToList() is { Count: > 0 } lost) lines.Add(Said("perished", Names(lost)));
        return lines[0] == null ? null : string.Join("\n", lines.Where(l => l != null));
    }

    /// <summary>"Reynauld, Dismas and Junia".</summary>
    private static string Party(IReadOnlyList<string> names, Func<string, string> text) =>
        text("str_party_members_" + names.Count) is { } format ? Dd1Format.Fill(format, names.ToArray<object>()) : string.Join(", ", names);

    private static string Tell(string story, IEnumerable<string> words, Func<string, string> text, Func<string, string, string> name)
    {
        if (story == null || (text("str_" + story) ?? Own(story)) is not { Length: > 0 } sentence) return null;
        bool leaving = story.StartsWith(SetOut, StringComparison.Ordinal), quest = leaving || story.StartsWith(CameHome, StringComparison.Ordinal);
        string replaced = null;
        var values = new List<object>();
        foreach (string word in words ?? Enumerable.Empty<string>())
        {
            int colon = word.IndexOf(':');
            string kind = colon < 0 ? null : word.Substring(0, colon), id = word.Substring(colon + 1);
            string said = kind switch
            {
                null => word,
                "text" => text(id) is { } own ? Dd1Format.Fill(own) : Plain(id),
                "region" => name("region", id) is { } region && quest && region.StartsWith("The ", StringComparison.Ordinal) ? "the " + region.Substring(4) : name("region", id),
                "replaced" => name("quirk", id),
                _ => string.Join(", ", id.Split('|').Select(one => name(kind, one))),
            };
            if (kind == "replaced") replaced = said; else values.Add(said);
        }
        // Three of DD1's sentences leave out who it was.
        if (leaving && !sentence.Contains("%") && values.Count > 0)
            sentence = "%s " + char.ToLowerInvariant(sentence[0]) + sentence.Substring(1);
        string told = Dd1Format.Fill(sentence, values.ToArray());
        return replaced == null ? told : told + " " + Dd1Format.Fill(text("str_activity_log_quirk_replaces") ?? "(Replaced: %s)", replaced);
    }

    private static string Own(string story)
    {
        bool leaving = story.StartsWith(SetOut, StringComparison.Ordinal), won = story.EndsWith("_success", StringComparison.Ordinal);
        if (!leaving && !story.StartsWith(CameHome, StringComparison.Ordinal)) return null;
        string kind = leaving ? story.Substring(SetOut.Length) : story.Substring(CameHome.Length, story.Length - CameHome.Length - "_success".Length);
        return Ours.TryGetValue(kind, out var told) ? $"%s {(leaving ? told.Out : won ? told.Won : told.Lost)} (%s %s)" : null;
    }

    /// <summary>"Toxic" for str_affliction_name_toxic, which DD1 does not know.</summary>
    private static string Plain(string id)
    {
        string last = id.Substring(id.LastIndexOf('_') + 1);
        return last.Length == 0 ? "" : char.ToUpperInvariant(last[0]) + last.Substring(1);
    }

    /// <summary>What the party brought home, in one line: "Brought home 5,763 gold, 4 busts and the Wolfsblood."</summary>
    public static string Spoils(ActivityRaid raid, Func<string, string, string> name)
    {
        if (raid?.Spoils == null || raid.Spoils.Count == 0) return null;
        var told = raid.Spoils.Select(s => s.Split(new[] { ':' }, 2)).Select(s => s[0] == "trinket" ? name("trinket", s[1])
            : $"{int.Parse(s[1]).ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} {(s[0] == Currency.Gold || s[1] == "1" ? s[0] : s[0] + "s")}").ToList();
        return "Brought home " + (told.Count == 1 ? told[0] : string.Join(", ", told.Take(told.Count - 1)) + " and " + told[told.Count - 1]) + ".";
    }

    // ---- the idle ----

    private const string Rest = " rested in the Hamlet: stress ";

    /// <summary>The line of a hero with nothing to do. There is one for each of them every week, so the page draws them together (<see cref="Resting"/>).</summary>
    public static string Rested(string hero, int before, int after) => $"{hero}{Rest}{before} → {after}.";

    /// <summary>"Junia 35 → 30" out of such a line, or null for any other.</summary>
    public static string Resting(string line) =>
        line?.IndexOf(Rest, StringComparison.Ordinal) is > 0 and var at ? line.Substring(0, at) + " " + line.Substring(at + Rest.Length).TrimEnd('.') : null;
}
