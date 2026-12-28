using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>
/// What is said about DD2's regions. DD2's narrator has lines of his own for each (entries of its narration tables, by
/// id). A region also borrows a DD1 zone, but the Ancestor's words about that zone's halls are not all true of burning
/// streets or rotten fields.
/// </summary>
public static class RegionNarration
{
    /// <summary>On the way there, and when half of its rooms are behind the party.</summary>
    public const string SettingOut = "setting_out", Halfway = "halfway";
    /// <summary>The quest's goal, on arrival: the quest type, "activate" for both kinds of it.</summary>
    public const string Explore = "explore", Cleanse = "cleanse", Gather = "gather", Activate = "activate", Lair = "kill_boss";
    /// <summary>Before the lair's own battle, and for a finished quest that DD1 has no words for.</summary>
    public const string LairBattle = "lair_battle", Finished = "finished";

    private static readonly Dictionary<string, Dictionary<string, string[]>> Own = new()
    {
        ["dd2_city"] = Region("city", explore: new[] { "biome_halfway_city_01" },
            cleanse: Several("node_activate_resist_city", 1, 3), halfway: Several("biome_halfway_city", 2, 4), lairBattles: 2),
        ["dd2_farm"] = Region("farm", explore: new[] { "biome_halfway_farm_02" },
            cleanse: Several("node_activate_resist_farm", 1, 2), halfway: new[] { "biome_halfway_farm_01", "biome_halfway_farm_03" },
            lairBattles: 2, activate: new[] { "biome_halfway_farm_04" }),
        ["dd2_forest"] = Region("forest", cleanse: Several("node_activate_resist_forest", 1, 2),
            halfway: Several("biome_halfway_forest", 1, 4), lairBattles: 2),
        ["dd2_coast"] = Region("coast", cleanse: Several("node_activate_resist_coast", 1, 2),
            halfway: Several("biome_halfway_coast", 1, 4), lairBattles: 1),
        ["dd2_cave"] = Region("cave", cleanse: Several("node_activate_resist_cave", 1, 2),
            halfway: Several("biome_halfway_cave", 1, 3)),
    };

    /// <summary>What is true of a region's second boss, on arrival and before its battle. The Exemplar he greets by himself (DD2's
    /// narrator, whenever one appears in a fight); of the Mother and the Archduke neither game has a word.</summary>
    private static readonly Dictionary<string, (string[] Arrival, string[] Battle)> Seconds = new()
    {
        ["exemplar"] = (new[] { "node_destination_cultist_territory_01", "node_activate_cultist_territory_general_01" }, Array.Empty<string>()),
        ["meat_hook"] = (new[] { "kingdom_boss_reveal_beastmen_01" }, new[] { "boss_appear_rot_claw_elite_01", "boss_battle_start_beastmen_alpha_01" }),
    };

    /// <summary>What the Ancestor says of a DD1 zone's halls, tombs and swine that the region has none of.</summary>
    private static readonly Dictionary<string, HashSet<string>> Untrue = new()
    {
        ["dd2_city"] = new()
        {
            "/vo/neutral/crypts_explore", "/vo/neutral/crypts_cleanse", "/vo/good/crypts_success_explore_01",
            "/vo/good/crypts_success_explore_02", "/vo/good/crypts_success_cleanse_01",
        },
        ["dd2_farm"] = new()
        {
            "/vo/neutral/warrens_explore", "/vo/neutral/warrens_cleanse", "/vo/neutral/warrens_activate", "/vo/bad/obstacle_warrens",
            "/vo/good/warrens_success_explore_01", "/vo/good/warrens_success_explore_02", "/vo/good/warrens_success_cleanse_01",
            "/vo/good/warrens_success_cleanse_02", "/vo/good/warrens_success_gather_01", "/vo/good/warrens_success_activate_02",
        },
    };

    private static Dictionary<string, string[]> Region(string name, string[] cleanse, string[] halfway, string[] explore = null,
                                                       string[] activate = null, int lairBattles = 0)
    {
        var lines = new Dictionary<string, string[]>
        {
            [SettingOut] = Several("biome_start_" + name, 1, 1).Concat(Several("route_select_" + name, 1, 2)).ToArray(),
            [Cleanse] = cleanse,
            [Halfway] = halfway,
            [Finished] = new[] { "run_end_victory_02", "combat_victory_04", "run_end_victory_04", "combat_victory_07" },
        };
        if (explore != null) lines[Explore] = explore;
        if (activate != null) lines[Activate] = activate;
        if (lairBattles > 0)
        {
            lines[Lair] = new[] { $"boss_battle_start_{name}_dungeon_first_01" };
            lines[LairBattle] = Several($"boss_battle_start_{name}_dungeon_final", 1, lairBattles);
        }
        return lines;
    }

    private static string[] Several(string name, int first, int last) =>
        Enumerable.Range(first, last - first + 1).Select(n => $"{name}_{n:00}").ToArray();

    /// <summary>DD2's narration entries for a region and an occasion, none for a DD1 zone.</summary>
    /// <param name="boss">Whose lair it is, where the occasion is one of a lair's: what is said of the region's master is true of
    /// nobody else. Of DD1's old bosses DD1's Ancestor speaks himself.</param>
    public static IReadOnlyList<string> Lines(string zone, string occasion, string boss = null)
    {
        if (occasion is Lair or LairBattle && boss != null && Dungeon.ZoneBase.BossesOf(zone).Any(b => (b.Second || b.Altar) && b.Key == boss))
            return !Seconds.TryGetValue(boss, out var his) ? Array.Empty<string>() : occasion == Lair ? his.Arrival : his.Battle;
        return zone != null && occasion != null && Own.TryGetValue(zone, out var lines) && lines.TryGetValue(occasion, out var found) ? found : Array.Empty<string>();
    }

    /// <summary>Whether a line DD1 wrote for the zone that <paramref name="zone"/> borrows is true of it.</summary>
    public static bool Suits(string zone, string audioEvent) =>
        zone == null || audioEvent == null || !Untrue.TryGetValue(zone, out var lines) || !lines.Contains(audioEvent);

    /// <summary>The line he has said least often in this campaign: the first of them to begin with, any of them later. Null
    /// where DD2 has none.</summary>
    public static string Next(string zone, string occasion, IReadOnlyDictionary<string, int> said, Rng rng, string boss = null)
    {
        var lines = Lines(zone, occasion, boss);
        if (lines.Count == 0) return null;
        int Times(string line) => said.TryGetValue(line, out int times) ? times : 0;
        int least = lines.Min(Times);
        if (least == 0 && lines.All(l => Times(l) == 0)) return lines[0];
        return rng.Pick(lines.Where(l => Times(l) == least).ToList());
    }

    /// <summary>DD2's word for a hero DD1 never had at its stagecoach, or null.</summary>
    public static string Newcomer(string dd2Class) => dd2Class switch
    {
        "runaway" => "recruit_hero_run_01",
        "flagellant" => "recruit_hero_flg_01",
        _ => null,
    };

    public static IEnumerable<string> All => Own.Values.SelectMany(r => r.Values).Concat(Seconds.Values.SelectMany(s => new[] { s.Arrival, s.Battle })).SelectMany(l => l)
        .Concat(new[] { Newcomer("runaway"), Newcomer("flagellant") }).Distinct();
}
