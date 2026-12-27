using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Expedition;

/// <summary>The light band the party is in and what it changes (DD1's "darkness" table).</summary>
public sealed class DarknessBand
{
    public float Lower, Upper;
    public float StressChanceIncrease, StressDamageIncrease;
    public float ScoutingIncrease;
    public float MonstersSurprisedIncrease, HeroesSurprisedIncrease;
    public float LootGoldIncrease, TreasureDrawsIncrease;
}

/// <summary>How likely DD1 is to put one kind of danger into a corridor the party walks again: more so in the dark.</summary>
public sealed class ReturnChance
{
    private readonly float _base;
    private readonly List<(float Lower, float Upper, float More)> _dark = new();

    public ReturnChance(float chance) => _base = chance;

    public static ReturnChance FromDd1(JToken data)
    {
        var chance = new ReturnChance((float)data["base_chance"]);
        foreach (var band in data["base_dark_mod_table"]?["range_table"] ?? new JArray())
            chance._dark.Add(((float)band["range"]["lower"], (float)band["range"]["upper"], (float)band["value"]));
        return chance;
    }

    /// <summary>The chance at a light from 0 to 100. As in <see cref="CrawlRules.Band"/>, a band leaves out its lower bound.</summary>
    public float At(float light) => _base + _dark.FirstOrDefault(b => light > b.Lower && light <= b.Upper).More;
}

/// <summary>DD1's crawl rules from <c>shared/rules.json</c>, converted to DD2 scales where needed.</summary>
public sealed class CrawlRules
{
    /// <summary>Compatible storage scale. Resolve is at 10 units/100 stress; heart attack at 20/200.</summary>
    public const float Dd1StressPerDd2Point = 10f;

    public float LightLossNewTile = 6f, LightLossVisitedTile = 1f;
    public float TorchLight = 25f;
    public float StressChanceForward = 0.3f, StressDd1Forward = 2f;
    public float StressChanceBack = 0.55f, StressDd1Back = 5f;
    public float HungerHealFraction = 0.05f, StarveHpFraction = 0.2f, StarveStressDd1 = 15f;
    /// <summary>Eating a provision from the pack in the dungeon heals this much of max HP (provision_hp_heal).</summary>
    public float ProvisionHeal = 0.05f;
    public int MaxProvisionsBeforeFull = 4;
    public float DotHallwayStepRatio = 0.5f;
    public float ScoutChanceBase = 0.25f;
    public float ScoutCriticalChance = 0.5f;
    public float ScoutEntryChance;
    public float SurpriseCorridorParty = 0.1f, SurpriseCorridorMonsters = 0.1f;
    public float SurpriseRoomParty = 0.1f, SurpriseRoomMonsters = 0.1f;
    public float SurpriseMaxParty = 0.65f, SurpriseMaxMonsters = 0.65f;
    // Battles in a scouted room/corridor ("known"): the party can't be surprised; ambushes always surprise it.
    public float SurpriseKnownCorridorParty = -1f, SurpriseKnownCorridorMonsters = 0.25f;
    public float SurpriseKnownRoomParty = -1f, SurpriseKnownRoomMonsters = 0.25f;
    public float SurpriseAmbushParty = 1f, SurpriseAmbushMonsters = 0f;
    public float TrapScoutDisarmBonus = 0.4f;
    public float[] TrapDifficultyPenalty = { 0, 0, 0, 0.2f, 0.2f, 0.4f, 0.5f };
    public ReturnChance ReturnBattle = new(0.05f), ReturnHunger = new(0.075f), ReturnTrap = new(0.05f);
    /// <summary>After setting out, after every hungry stop and after a camp, hunger keeps away for this many rooms
    /// (DD1's hunger_room_buffer: the corridor the party is in and the one after it).</summary>
    public int HungerRest = 2;
    public float AmbushCampChance = 0.33f;
    /// <summary>DD1 combat retreat: chance, bonus per failed attempt (shared/rules.json).</summary>
    public float RetreatChance = 0.7f, RetreatBonusPerAttempt = 0.05f;
    /// <summary>How often the heroes speak up: round the fire ("masterBarkChance") and at a critical hit of their own.</summary>
    public float TalkChance = 0.5f, CritTalkChance = HeroTalk.Crit;
    public int CampPoints = 12;
    public float CampRestoreTorch = 100f;
    /// <summary>A camp ambush changes the torch by this much (DD1 -100: the fight is in the dark).</summary>
    public float AmbushTorchChange = -100f;
    /// <summary>DD1 meals: food per living hero, HP healed (fraction of max), DD1 stress (negative relieves).</summary>
    public Dictionary<Meal, (float RationsPer, float Heal, float StressDd1)> Meals = new()
    {
        [Meal.None] = (0f, -0.2f, 15f), [Meal.Half] = (0.5f, 0f, 0f),
        [Meal.Full] = (1f, 0.1f, 0f), [Meal.Feast] = (2f, 0.25f, -10f),
    };
    public List<DarknessBand> Darkness = new();

    public string DescribeMeal(Meal meal)
    {
        var tuple = Meals[meal];
        float heal = tuple.Heal;
        float stress = tuple.StressDd1;
        var words = new List<string>();
        if (heal != 0f) words.Add(Signed(heal * 100f) + "% HP");
        if (stress != 0f) words.Add(Signed(stress) + " stress");
        if (words.Count != 0) return string.Join(", ", words);
        return "Enough to keep hunger away";
        static string Signed(float change) => change.ToString("+0.#;-0.#", CultureInfo.InvariantCulture);
    }

    public static CrawlRules Defaults() => new();

    public static CrawlRules FromDd1(JObject rules)
    {
        var r = new CrawlRules();
        if (rules == null) return r;

        foreach (var e in rules["tile_light_loss"] ?? new JArray())
        {
            string key = (string)e["key"];
            float v = (float)e["data"];
            if (key == "clear") r.LightLossVisitedTile = v;
            else r.LightLossNewTile = v;
        }

        var hs = rules["hallway_stress"];
        if (hs != null)
        {
            r.StressChanceForward = (float)hs["hallway_per_tile_stress_damage_chance_fwd"];
            r.StressDd1Forward = (float)hs["hallway_per_tile_stress_damage_fwd"];
            r.StressChanceBack = (float)hs["hallway_per_tile_stress_damage_chance_backing_up"];
            r.StressDd1Back = (float)hs["hallway_per_tile_stress_damage_backing_up"];
        }

        r.HungerHealFraction = Get(rules, "hallway_hunger_HPrestore", r.HungerHealFraction);
        r.StarveHpFraction = Get(rules, "hallway_hunger_starve_HPdmg", r.StarveHpFraction);
        var none = rules["meals_table"]?.FirstOrDefault(m => (string)m["type"] == "none");
        if (none != null) r.StarveStressDd1 = (float)none["stress"];

        r.ScoutChanceBase = Get(rules, "scouting_chance_base", r.ScoutChanceBase);
        r.ScoutCriticalChance = Get(rules, "scouting_crit_success", r.ScoutCriticalChance);
        r.ScoutEntryChance = Get(rules, "scouting_enter_dungeon_scout_chance", r.ScoutEntryChance);
        r.SurpriseCorridorParty = Get(rules, "surprise_corridor_party_base_chance", r.SurpriseCorridorParty);
        r.SurpriseCorridorMonsters = Get(rules, "surprise_corridor_monsters_base_chance", r.SurpriseCorridorMonsters);
        r.SurpriseRoomParty = Get(rules, "surprise_room_party_base_chance", r.SurpriseRoomParty);
        r.SurpriseRoomMonsters = Get(rules, "surprise_room_monsters_base_chance", r.SurpriseRoomMonsters);
        r.SurpriseMaxParty = Get(rules, "surprise_max_party_surprised_chance", r.SurpriseMaxParty);
        r.SurpriseMaxMonsters = Get(rules, "surprise_max_monsters_surprised_chance", r.SurpriseMaxMonsters);
        r.SurpriseKnownCorridorParty = Get(rules, "surprise_known_corridor_party_base_chance", r.SurpriseKnownCorridorParty);
        r.SurpriseKnownCorridorMonsters = Get(rules, "surprise_known_corridor_monsters_base_chance", r.SurpriseKnownCorridorMonsters);
        r.SurpriseKnownRoomParty = Get(rules, "surprise_known_room_party_base_chance", r.SurpriseKnownRoomParty);
        r.SurpriseKnownRoomMonsters = Get(rules, "surprise_known_room_monsters_base_chance", r.SurpriseKnownRoomMonsters);
        r.SurpriseAmbushParty = Get(rules, "surprise_ambush_party_base_chance", r.SurpriseAmbushParty);
        r.SurpriseAmbushMonsters = Get(rules, "surprise_ambush_monsters_base_chance", r.SurpriseAmbushMonsters);
        r.TrapScoutDisarmBonus = Get(rules, "trap_scout_disarm_bonus", r.TrapScoutDisarmBonus);
        if (rules["difficulty_trap_base"] is JArray trap) r.TrapDifficultyPenalty = trap.Select(t => (float)t).ToArray();
        r.AmbushCampChance = Get(rules, "ambush_camping_base_chance", r.AmbushCampChance);
        r.RetreatChance = Get(rules, "combat_retreat_chance", r.RetreatChance);
        r.RetreatBonusPerAttempt = Get(rules, "combat_retreat_bonus_chance_per_attempt", r.RetreatBonusPerAttempt);
        r.TalkChance = Get(rules, "masterBarkChance", r.TalkChance);
        r.CritTalkChance = Get(rules, "playerCritBarkChance", r.CritTalkChance);
        r.CampPoints = (int)Get(rules, "camp_start_camping_points", r.CampPoints);
        r.CampRestoreTorch = Get(rules, "camp_restore_torch", r.CampRestoreTorch);
        r.ProvisionHeal = Get(rules, "provision_hp_heal", r.ProvisionHeal);
        r.MaxProvisionsBeforeFull = (int)Get(rules, "max_provisions_before_full", r.MaxProvisionsBeforeFull);
        r.DotHallwayStepRatio = Get(rules, "dotHallwayStepRatio", r.DotHallwayStepRatio);
        r.AmbushTorchChange = Get(rules, "ambush_torch_reduction", r.AmbushTorchChange);
        foreach (var m in rules["meals_table"] ?? new JArray())
        {
            var meal = (string)m["type"] switch { "none" => Meal.None, "half" => Meal.Half, "full" => Meal.Full, _ => Meal.Feast };
            r.Meals[meal] = ((float)m["rations_per"], (float)m["healing"], (float)m["stress"]);
        }

        foreach (var e in rules["corridor_return_content"] ?? new JArray())
        {
            var chance = ReturnChance.FromDd1(e["data"]);
            switch ((string)e["key"])
            {
                case "ac_battle": r.ReturnBattle = chance; break;
                case "ac_hunger": r.ReturnHunger = chance; break;
                case "ac_trap": r.ReturnTrap = chance; break;
            }
        }

        foreach (var band in rules["darkness"]?["range_table"] ?? new JArray())
        {
            var v = band["value"];
            r.Darkness.Add(new DarknessBand
            {
                Lower = (float)band["range"]["lower"],
                Upper = (float)band["range"]["upper"],
                StressChanceIncrease = (float?)v["stress_chance_increase"] ?? 0,
                StressDamageIncrease = (float?)v["stress_damage_increase"] ?? 0,
                ScoutingIncrease = (float?)v["player_scouting_increase"] ?? 0,
                MonstersSurprisedIncrease = (float?)v["monsters_surprised_increase"] ?? 0,
                HeroesSurprisedIncrease = (float?)v["heroes_surprised_increase"] ?? 0,
                LootGoldIncrease = (float?)v["loot_increase_gold"] ?? 0,
                TreasureDrawsIncrease = (float?)v["loot_increase_treasure_draws"] ?? 0,
            });
        }
        return r;
    }

    /// <summary>DD1 ranges exclude their lower bound ("lowest_excluded"), so 75 light is Dim, not Radiant.</summary>
    public DarknessBand Band(float light) =>
        Darkness.FirstOrDefault(b => light > b.Lower && light <= b.Upper)
        ?? Darkness.LastOrDefault()
        ?? new DarknessBand();

    /// <summary>DD1's five steps of light, from 0 (radiant) to 4 (black as pitch).</summary>
    public static int BandIndex(float light) => light > 75 ? 0 : light > 50 ? 1 : light > 25 ? 2 : light > 0 ? 3 : 4;

    private static float Get(JObject o, string key, float fallback) => o[key] != null ? (float)o[key] : fallback;
}
