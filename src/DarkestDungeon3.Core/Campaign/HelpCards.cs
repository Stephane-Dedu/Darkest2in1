using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>One of DD1's help cards (<c>shared/tutorial_popup</c>): a picture, a title and a few sentences.</summary>
public sealed class HelpCard
{
    public string Id;
    /// <summary>The picture, <c>tutorial_popup.(name).png</c>; DD1 has none for some of its texts.</summary>
    public string Picture;
    /// <summary>Where it belongs: <c>town</c>, <c>quest</c> or <c>road</c>. The help key leafs through those of one place.</summary>
    public string Place;
    /// <summary>Our own words, where DD1's would not be true here. Else DD1's stand, up to <see cref="Until"/>.</summary>
    public string Title, Text, Until;
    /// <summary>A sentence of ours after DD1's.</summary>
    public string And;

    public string TitleKey => $"tutorial_popup_{Id}_title";
    public string TextKey => $"tutorial_popup_{Id}_description";
}

/// <summary>What the party's page shows that a card could be about.</summary>
public sealed class RoadView
{
    public bool InRoom, Curio, TrapSpotted, SecretDoor, AtDoor, Spoils, Camp, QuestDone, Firewood;
    public bool Bleeding, Blighted, AtDeathsDoor, Afflicted, Virtuous;
    public float Light = 100f, MostStress;
    public int Fallen, Steps, Read;
}

/// <summary>
/// DD1 explains itself with cards, each shown once in a campaign when its moment comes. Here they are DD1's own, with its pictures, for
/// every new estate; older ones may ask for them under the Hamlet's options. Pages say what is going on, and the first card of it that
/// nobody has read is shown.
/// </summary>
public static class HelpCards
{
    public const string Town = "town", Quest = "quest", Road = "road";

    public static readonly IReadOnlyList<HelpCard> All = new[]
    {
        new HelpCard { Id = "stage_coach", Picture = "stage_coach", Place = Town, Text = "New heroes come with the stagecoach {colour_start|notable}every week{colour_end}, "
            + "and they cost nothing.\n\nOpen the Stagecoach and {colour_start|notable}drag a hero{colour_end} over to your roster. A quest wants {colour_start|notable}four{colour_end} of them." },
        new HelpCard { Id = "embark", Picture = "embark", Place = Town },
        new HelpCard { Id = "trinkets", Picture = "hero_panel", Place = Town },
        new HelpCard { Id = "stress_relief", Picture = "stress_relief", Place = Town },
        new HelpCard { Id = "resolve_level", Picture = "resolve_level", Place = Town },
        new HelpCard { Id = "map_combat_skills", Picture = "map_combat_skills", Place = Town, Text = "A hero may learn every skill of the class, but brings only "
            + "{colour_start|notable}five{colour_end} along.\n\n{colour_start|town_activity_log_positive_result}[CLICK]{colour_end} a skill to add it or to take it out, "
            + "and mind {colour_start|notable}where the hero has to stand{colour_end} to use it." },
        new HelpCard { Id = "map_camping_skills", Picture = "map_camping_skills", Place = Town },
        new HelpCard { Id = "locking_pos_quirks", Picture = "locking_pos_quirks", Place = Town },
        new HelpCard { Id = "permanent_neg_quirks", Picture = "permanent_neg_quirks", Place = Town },

        new HelpCard { Id = "questparty", Picture = "quest_select", Place = Quest },
        new HelpCard { Id = "supplies", Picture = "supplies", Place = Quest },

        new HelpCard { Id = "map_nav", Picture = "map_nav", Place = Road },
        new HelpCard { Id = "hallway_nav", Picture = "hallway_nav", Place = Road, And = "Hold it to walk on." },
        new HelpCard { Id = "using_doors", Picture = "hallway_nav", Place = Road },
        new HelpCard { Id = "curio", Picture = "curio", Place = Road, Until = "Take a look at this tent" },
        new HelpCard { Id = "combat", Picture = "combat", Place = Road },
        new HelpCard { Id = "loot", Picture = "loot", Place = Road, Until = "(Press" },
        new HelpCard { Id = "torch", Picture = "torch", Place = Road, And = "{colour_start|town_activity_log_positive_result}[T]{colour_end} does the same." },
        new HelpCard { Id = "disarm_trap", Picture = "disarm_trap", Place = Road },
        new HelpCard { Id = "scout_hidden_door", Picture = "scout_hidden_door", Place = Road },
        new HelpCard { Id = "hero_panel", Picture = "hero_panel", Place = Road },
        new HelpCard { Id = "stress", Picture = "heart_attack", Place = Road },
        new HelpCard { Id = "bandage", Picture = "bandage", Place = Road, Text = "Your hero is {colour_start|pop_text_bleed}bleeding{colour_end}!\n\nEvery few steps cost them blood. Choose the hero and "
            + "{colour_start|town_activity_log_positive_result}[RIGHT-CLICK]{colour_end} a {colour_start|notable}bandage{colour_end} in the inventory to stop the flow." },
        new HelpCard { Id = "antivenom", Picture = "antivenom", Place = Road, Text = "Your hero is {colour_start|pop_text_poison}blighted{colour_end}!\n\nEvery few steps do them harm. Choose the hero and "
            + "{colour_start|town_activity_log_positive_result}[RIGHT-CLICK]{colour_end} the {colour_start|notable}anti-venom{colour_end} in the inventory to neutralize it." },
        new HelpCard { Id = "death_door", Picture = "death_door", Place = Road },
        new HelpCard { Id = "afflicted", Picture = "afflicted", Place = Road },
        new HelpCard { Id = "virtued", Picture = "virtued", Place = Road },
        new HelpCard { Id = "heart_attack", Picture = "heart_attack", Place = Road },
        new HelpCard { Id = "consider_retreat", Picture = "consider_retreat", Place = Road, Until = "{colour_start|town_activity_log_positive_result}[If this is the tutorial" },
        new HelpCard { Id = "camping_quest", Picture = "camping_quest", Place = Road },
        new HelpCard { Id = "camping", Picture = "camping", Place = Road },
        new HelpCard { Id = "quest_complete", Picture = "quest_complete", Place = Road },
        new HelpCard { Id = "press_h", Picture = "press_h", Place = Road, Text = "Press {colour_start|town_activity_log_positive_result}[H]{colour_end} to read these pages again: in town, "
            + "on the quest map and in the dungeon.\n\nThey can be put away for good under {colour_start|notable}Options{colour_end} in the Hamlet." },
    };

    private static readonly Dictionary<string, HelpCard> ById = All.ToDictionary(card => card.Id);

    public static HelpCard Of(string id) => id != null && ById.TryGetValue(id, out var card) ? card : null;

    /// <summary>Whether this estate has not read the card yet and wants to.</summary>
    public static bool Due(Estate estate, string id) => estate is { HelpCards: true } && Of(id) != null && !estate.HelpRead.Contains(id);

    public static string Next(Estate estate, IEnumerable<string> moments) => estate is { HelpCards: true } ? moments.FirstOrDefault(id => Due(estate, id)) : null;

    public static IReadOnlyList<HelpCard> Pages(string place) => All.Where(card => card.Place == place).ToList();

    /// <summary>What the town's page could explain, the most pressing first.</summary>
    /// <param name="building">The house that is open, or null in the street.</param>
    public static IEnumerable<string> InTown(Estate estate, string building)
    {
        int able = estate.Roster.Count(hero => hero.IsAvailable);
        if (building == null)
        {
            if (able < 4 && estate.Recruits.Count > 0) yield return "stage_coach";
            if (estate.Trinkets.Count > 0) yield return "trinkets";
            if (estate.Roster.Any(hero => hero.IsAvailable && hero.Stress >= 3f)) yield return "stress_relief";
            if (estate.Roster.Any(hero => hero.ResolveLevel > 0)) yield return "resolve_level";
            if (able >= 4) yield return "embark";
        }
        else if (building == "sanitarium")
        {
            yield return "locking_pos_quirks";
            yield return "permanent_neg_quirks";
        }
        else if (building == "guild") yield return "map_combat_skills";
        else if (building == "camping_trainer") yield return "map_camping_skills";
    }

    /// <summary>What the party's page could explain, the most pressing first.</summary>
    public static IEnumerable<string> OnTheRoad(RoadView road)
    {
        if (road.Spoils) { yield return "loot"; yield break; }
        if (road.Camp) { yield return "camping"; yield break; }
        if (road.Fallen > 0) yield return "consider_retreat";
        if (road.AtDeathsDoor) yield return "death_door";
        if (road.Afflicted) yield return "afflicted";
        if (road.Virtuous) yield return "virtued";
        if (road.MostStress >= 150f) yield return "heart_attack";
        if (road.Bleeding) yield return "bandage";
        if (road.Blighted) yield return "antivenom";
        if (road.QuestDone) yield return "quest_complete";
        if (road.TrapSpotted) yield return "disarm_trap";
        if (road.SecretDoor) yield return "scout_hidden_door";
        if (road.Curio) yield return "curio";
        yield return road.InRoom ? "map_nav" : "hallway_nav";
        if (!road.InRoom && road.AtDoor) yield return "using_doors";
        if (road.Light < 75f) yield return "torch";
        if (road.InRoom && road.Firewood) yield return "camping_quest";
        if (road.MostStress >= 10f) yield return "stress";
        if (road.InRoom && road.Steps > 0) yield return "hero_panel";
        if (road.InRoom && road.Read >= 4) yield return "press_h";
    }
}
