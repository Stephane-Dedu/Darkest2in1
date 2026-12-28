using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// A piece of DD1's music as its composer cut it: an opening heard once, then its parts in turn for as long as it lasts,
/// and an ending. DD1's music events carry the same names: one for exploring, whichever the dungeon, and a hallway and a
/// room battle for each.
/// </summary>
public sealed class Score
{
    public readonly string Opening, Ending;
    public readonly string[] Parts;
    /// <summary>Pieces of one set are the same music in other colours: one goes on where the other was.</summary>
    public readonly string Set;

    private Score(string set, string opening, string ending, params string[] parts)
    {
        Set = set;
        Opening = opening;
        Ending = ending;
        Parts = parts;
    }

    public static readonly Score Hamlet = new("hamlet", "Town_Stereo_Mix_INTRO", null, "Town_Stereo_Mix_LOOP_1", "Town_Stereo_Mix_LOOP_2");
    public static readonly Score Camp = new("camp", "Camping_Stereo_Mix_INTRO", "Camping_Stereo_Mix_OUTRO", "Camping_Stereo_Mix_LOOP_1", "Camping_Stereo_Mix_LOOP_2");

    private static readonly Score[] Explorations = Enumerable.Range(1, 4)
        .Select(level => new Score("exploration", null, null, $"Explore_Vaults_Level_{level}_Loop")).ToArray();

    private static readonly Dictionary<(string Zone, bool Hall, bool Fierce), Score> Battles = new()
    {
        [("crypts", false, false)] = new("crypts", "Combat_Level1_Intro", null, "Combat_Level1_Loop1", "Combat_Level1_Loop2"),
        [("crypts", false, true)] = new("crypts", "Combat_Level2_Intro", null, "Combat_Level2_Loop1", "Combat_Level2_Loop2"),
        [("crypts", true, false)] = new("crypts hall", "mus_combat_hallway_intro", null, "mus_combat_hallway_part_a", "mus_combat_hallway_part_b"),
        [("weald", false, false)] = new("weald", "Mournweald_LEVEL1_INTRO1_V11", null, "Mournweald_LEVEL1_LOOP1_V11"),
        [("weald", false, true)] = new("weald", "Mournweald_LEVEL2_INTRO1_V13b", null, "Mournweald_LEVEL2_LOOP1_V13b"),
        [("weald", true, false)] = new("weald hall", "mus_combat_weald_hallway_intro", null, "mus_combat_weald_hallway"),
        [("warrens", false, false)] = new("warrens", null, null, "WARRENS_Combat_LOOP1_LEVEL1_V06b"),
        [("warrens", false, true)] = new("warrens", "WARRENS_Combat_INTRO1_LEVEL2_V12", null, "WARRENS_Combat_LOOP1_LEVEL2_V12"),
        [("warrens", true, false)] = new("warrens hall", null, null, "mus_combat_warrens_hallway"),
        [("cove", false, false)] = new("cove", "mus_combat_cove_lvl1_intro", null, "mus_combat_cove_lvl1_loop1", "mus_combat_cove_lvl1_loop2"),
        [("cove", false, true)] = new("cove", "mus_combat_cove_lvl2_intro", null, "mus_combat_cove_lvl2_loop1", "mus_combat_cove_lvl2_loop2"),
        [("cove", true, false)] = new("cove hall", "mus_combat_cove_hallway_intro", null, "mus_combat_cove_hallway_a", "mus_combat_cove_hallway_b"),
        [("darkestdungeon", false, false)] = new("darkestdungeon", "mus_combat_dd_lvl1_intro", null, "mus_combat_dd_lvl1_loop1", "mus_combat_dd_lvl1_loop2"),
        [("darkestdungeon", false, true)] = new("darkestdungeon", "mus_combat_dd_lvl2_intro", null, "mus_combat_dd_lvl2_loop1", "mus_combat_dd_lvl2_loop2"),
        [("darkestdungeon", true, false)] = new("darkestdungeon hall", "mus_combat_dd_hallway_intro", null, "mus_combat_dd_hallway_a", "mus_combat_dd_hallway_b"),
        [("town", false, false)] = new("town", "Town-Combat-Level1-INTRO", null, "Town-Combat-Level1-LoopA", "Town-Combat-Level1-LoopB"),
        [("town", false, true)] = new("town", "TOWN-Combat-Level2-INTRO", null, "TOWN-Combat-Level2-LoopA", "TOWN-Combat-Level2-LoopB"),
    };

    /// <summary>The music for walking a dungeon, stranger as the torch burns down.</summary>
    public static Score Exploration(float light) => Explorations[light > 75 ? 0 : light > 50 ? 1 : light > 25 ? 2 : 3];

    /// <summary>The music of a fight. In a room it turns fiercer when the torch is low or the enemy a boss. The Shrieker is
    /// met with the music of a fight in the Hamlet.</summary>
    public static Score Battle(string zone, bool hall, bool fierce) =>
        zone == Soundscape.Perch ? Battle("town", hall, fierce)
            : Battles.TryGetValue((zone, hall, fierce && !hall), out var score) || Battles.TryGetValue((zone, false, fierce), out score)
            ? score : Battle("crypts", hall, fierce);

    public static IEnumerable<Score> All => Explorations.Concat(Battles.Values).Append(Hamlet).Append(Camp);

    /// <summary>The recording that follows this one: the opening leads into the first part, the last part back to it.</summary>
    public string After(string part)
    {
        int now = Array.IndexOf(Parts, part);
        return Parts[(now + 1) % Parts.Length];
    }
}
