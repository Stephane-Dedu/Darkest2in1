using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dungeon;
using static DarkestDungeon3.Core.Presentation.Curves;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// What a place sounds like: recordings that go round, and noises scattered over them. DD1's places and the Hamlet have
/// DD1's: a steady ambience, and a darker one that rises under it as the torch burns down. DD2's regions have DD2's, and
/// each of their halls and rooms may add what stands in it. Neither game's banks give away how loud they play a
/// recording, so the levels here even them out: DD1's campfire is recorded a hundred times quieter than its last dungeon.
/// </summary>
public sealed class Soundscape
{
    /// <summary>By which torch a recording is heard.</summary>
    public enum Torch { Any, Bright, Low, Out }

    /// <summary>A recording that goes round for as long as the party is there.</summary>
    public sealed class Bed
    {
        public readonly string Sample;
        public readonly Torch By;
        public readonly float Level, Pan;

        internal Bed(string sample, Torch by, float decibels, float pan = 0f)
        {
            Sample = sample;
            By = by;
            Level = Gain(decibels);
            Pan = pan;
        }

        /// <summary>How loud it is in this darkness (<see cref="Darkness"/>).</summary>
        public float Heard(float darkness) => Level * By switch
        {
            Torch.Bright => 1f - .45f * darkness,
            Torch.Low => .8f * darkness,
            Torch.Out => Smooth((darkness - .5f) * 2f),
            _ => 1f,
        };
    }

    /// <summary>Noises of one kind: all recordings whose names begin so.</summary>
    public readonly struct Family
    {
        public readonly string Name;
        public readonly float Level;

        internal Family(string name, float decibels) : this(name, Gain(decibels), 1f) { }

        private Family(string name, float level, float share)
        {
            Name = name;
            Level = level * share;
        }

        internal Family Quieter(float share) => new(Name, Level, share);
    }

    public readonly IReadOnlyList<Bed> Beds;
    public readonly IReadOnlyList<Family> Noises, DarkNoises;
    /// <summary>Seconds from one noise to the next. A place without noises has no <see cref="Most"/>.</summary>
    public readonly float Least, Most;

    private static readonly Family[] None = Array.Empty<Family>();

    private Soundscape(float least, float most, IEnumerable<Bed> beds, IEnumerable<Family> noises, IEnumerable<Family> darkNoises = null)
    {
        Least = least;
        Most = most;
        Beds = beds.ToArray();
        Noises = noises.ToArray();
        DarkNoises = darkNoises?.ToArray() ?? None;
    }

    /// <summary>DD1 mixes all of a place together, so one level serves all of its recordings.</summary>
    private static Soundscape Dd1(string steady, float decibels, float least = 0, float most = 0, string[] noises = null, string dark = null, string[] darkNoises = null)
    {
        var beds = new List<Bed> { new(steady, Torch.Bright, decibels) };
        if (dark != null) beds.Add(new Bed(dark, Torch.Low, decibels));
        return new Soundscape(least, most, beds, Of(noises), Of(darkNoises));

        IEnumerable<Family> Of(string[] names) => (names ?? Array.Empty<string>()).Select(name => new Family(name, decibels));
    }

    private static Soundscape Halls(string name, float decibels, string[] noises, params string[] darkNoises) =>
        Dd1($"amb_dun_{name}_base", decibels, 6, 15, noises, $"amb_dun_{name}_dark", darkNoises);

    private static readonly Dictionary<string, Soundscape> Dungeons = new()
    {
        ["crypts"] = Halls("ruins", 1, new[] { "amb_dun_ruins_os_base", "amb_dun_ruins_os2_base" }, "amb_dun_ruins_os_dark", "amb_dun_ruins_os2_dark"),
        ["weald"] = Halls("weald", -3, new[] { "amb_dun_weald_os_base", "amb_dun_weald_os2_base" }, "amb_dun_weald_os_dark", "amb_dun_weald_os2_dark"),
        ["warrens"] = Halls("warrens", 4, new[] { "amb_dun_warrens_os_base", "amb_dun_warrens_os_steam" }, "amb_dun_warrens_os_dark"),
        ["cove"] = Halls("cove", -6, new[] { "amb_dun_cove_os_base" }, "amb_dun_cove_os_dark"),
        ["town"] = Halls("town", -1, new[] { "amb_dun_town_os_base_A", "amb_dun_town_os_base_B", "amb_dun_town_os_base_C" },
            "amb_dun_town_os_dark_A", "amb_dun_town_os_dark_B", "amb_dun_town_os_dark_E"),
        ["darkestdungeon"] = Halls("darkest_1", -11, new[] { "amb_dun_darkest_1_os_c", "amb_dun_darkest_1_os_d", "amb_dun_darkest_1_os_e" },
            "amb_dun_darkest_1_os_dark_b", "amb_dun_darkest_1_os_a"),
        // The other three of its quests. DD1 recorded the second louder still, and the last almost silent.
        ["darkestdungeon_2"] = Halls("darkest_2", -12, new[] { "amb_dun_darkest_2_os_base_a", "amb_dun_darkest_2_os_base_b" }, "amb_dun_darkest_2_os_dark_a"),
        ["darkestdungeon_3"] = Halls("darkest_3", -5, new[] { "amb_dun_darkest_3_os_base_a", "amb_dun_darkest_3_os_base_b",
            "amb_dun_darkest_3_os_base_c", "amb_dun_darkest_3_os_base_d", "amb_dun_darkest_3_os_base_e" }, "amb_dun_darkest_3_os_dark_a", "amb_dun_darkest_3_os_dark_b"),
        ["darkestdungeon_4"] = new Soundscape(9, 24, new[] { new Bed("amb_dun_darkest_4_base", Torch.Any, 11), new Bed("amb_dun_darkest_4_superlow", Torch.Any, -8) },
            new[] { new Family("amb_dun_darkest_4_med", 1) }),
        [Perch] = Dd1("amb_perch_base", 2, 6, 15, new[] { "amb_town_graveyard_os" }, "amb_perch_dark"),
    };

    /// <summary>The Shrieker's nest, wherever it lies: DD1 gives its quests a sound and a music of their own.</summary>
    public const string Perch = "perch";

    /// <summary>The place a quest sounds like where that is not its region: the Shrieker's nest, and the Hamlet with brigands in its streets. Null for any other.</summary>
    public static string Of(QuestOffer quest) =>
        Shrieker.IsPerch(quest?.PlotId) ? Perch : quest?.Dungeon == QuestBoard.Town ? QuestBoard.Town : null;

    public static readonly Soundscape Hamlet = Dd1("amb_town_gen_base", 3, 8, 20, new[] { "amb_town_gen_base_os" });

    private static readonly Dictionary<string, Soundscape> Houses = new()
    {
        [Buildings.Tavern] = Dd1("amb_town_tavern", -2, 2, 7, new[] { "amb_town_tavern_os_bar", "amb_town_tavern_os_chair" }),
        [Buildings.Blacksmith] = Dd1("amb_town_blacksmith", 5, 4, 10, new[] { "amb_town_blacksmith_os" }),
        [Buildings.Abbey] = Dd1("amb_town_abbey", -4, 25, 60, new[] { "amb_town_abbey_os_whispers", "amb_town_abbey_os_chants" }),
        [Buildings.Guild] = Dd1("amb_town_guild", -2),
        [Buildings.Survivalist] = Dd1("amb_local_campfire", 12),
        [Buildings.Academy] = Dd1("amb_local_campfire", 5),   // the hearth of the study
        [Buildings.Sanitarium] = Dd1("amb_town_sanitarium", -4, 5, 14, new[] { "amb_town_sanitarium_os_gen" }),
        [Buildings.Graveyard] = Dd1("amb_town_graveyard", 2, 6, 15, new[] { "amb_town_graveyard_os" }),
        [Buildings.Memorial] = Dd1("amb_town_graveyard", 2, 6, 15, new[] { "amb_town_graveyard_os" }),
    };

    /// <summary>DD1's results page, louder than a place because nothing else is heard on it.</summary>
    public static readonly Soundscape Victory = Dd1("gen_raid_success_loop", 9), Defeat = Dd1("gen_raid_fail_loop", 9);

    // ---------------- DD2's regions ----------------

    private static Family F(string name, float decibels) => new(name, decibels);
    private static Bed Left(string sample, Torch by, float decibels) => new(sample, by, decibels, -.8f);
    private static Bed Right(string sample, Torch by, float decibels) => new(sample, by, decibels, .8f);

    private static readonly Dictionary<string, Soundscape> Regions = new()
    {
        // A city that has burned for weeks: walls settle, chains swing, and someone is still in the houses.
        ["dd2_city"] = new Soundscape(4, 11, new[]
            {
                Left("amb_city_base_light_A_right", Torch.Bright, -15), Right("amb_city_base_light_B_right", Torch.Bright, -15),
                Left("amb_city_base_dark_A_right", Torch.Low, -9), Right("amb_city_base_dark_B_right", Torch.Low, -8),
                new Bed("sfx_amb_city_darkness_loop_a", Torch.Out, -8),
            }, new[]
            {
                F("amb_city_tile_house_creaking_a_os", -10), F("amb_city_tile_house_creaking_b_os", -9), F("amb_city_tile_house_creaking_c_os", -6),
                F("amb_city_tile_house_woodDebris_os", -3), F("amb_city_tile_house_stoneDebris_a_os", 0), F("amb_city_tile_house_stoneDebris_b_os", -3),
                F("amb_city_tile_house_stoneDebris_c_os", 1), F("amb_city_tile_fire_os_heavy", -18), F("amb_city_tile_graveyard_dirt_os", -2),
            }, new[]
            {
                F("amb_city_tile_house_groans_os", -15), F("amb_city_tile_house_baby_cries_os", -16), F("amb_city_tile_house_creature_scream_os", -17),
                F("amb_city_tile_graveyard_groans_a_os", -15), F("amb_city_tile_graveyard_groans_b_os", -16),
                F("amb_city_tile_house_shackles_a_os", -4), F("amb_city_tile_house_shackles_b_os", -4),
            }),
        // Wind in the dead corn by day. In the dark, whatever is eaten there is not dead yet.
        ["dd2_farm"] = new Soundscape(5, 12, new[]
            {
                Left("amb_farm_base_light_03", Torch.Bright, 3), Right("amb_farm_base_light_04", Torch.Bright, 3),
                Left("amb_farm_base_dark_03", Torch.Low, -3), Right("amb_farm_base_dark_04", Torch.Low, -3),
                new Bed("sfx_amb_farm_darkness_loop_a", Torch.Out, -9),
                new Bed("amb_farm_flies_loop_02", Torch.Any, -23, .4f),
            }, new[]
            {
                F("amb_farm_cornstalks_os_gust_a", -12), F("amb_farm_cornstalks_os_gust_b", -10), F("amb_farm_cornstalks_os_rustle_a", -5),
                F("amb_farm_cornstalks_os_rustle_b", -5), F("amb_farm_tile_field_wind_gusts_os", 1), F("amb_farm_tile_farmstand_woodCreaking_os", -2),
                F("amb_farm_tile_field_dog_bark_os", -19),
            }, new[]
            {
                F("amb_farm_cornstalks_os_scraping_a", -10), F("amb_farm_cornstalks_os_scraping_b", -10), F("amb_farm_tile_thatchRoofHouse_woodRattle_os", -11),
                F("amb_farm_tile_thatchRoofHouse_breath_os", -16), F("amb_farm_tile_thatchRoofHouse_growl_a_os", -17), F("amb_farm_tile_field_creature_bark_os", -17),
                F("amb_farm_tile_meat_scream_cow_os", -21), F("amb_farm_tile_meat_scream_pig_os", -18), F("amb_farm_tile_meat_scream_nell_os", -19),
            }),
        // Birds that are gone when the torch is.
        ["dd2_forest"] = new Soundscape(4, 11, new[]
            {
                Left("amb_forest_base_light_03", Torch.Bright, -4), Right("amb_forest_base_light_04", Torch.Bright, -4),
                Left("amb_forest_base_dark_03", Torch.Low, -2), Right("amb_forest_base_dark_04", Torch.Low, -2),
                new Bed("sfx_amb_forest_darkness_loop_a", Torch.Out, -7),
            }, new[]
            {
                F("amb_forest_tile_bird_a", -12), F("amb_forest_tile_bird_b", -9), F("amb_forest_tile_bird_c", -12), F("amb_forest_tile_bird_d", -10),
                F("amb_forest_tile_foliage_rustle_a", -6), F("amb_forest_tile_foliage_rustle_b", -9), F("amb_forest_tile_foliage_rustle_c", -10),
                F("amb_forest_tile_foliage_branches_a", -5), F("amb_forest_tile_foliage_branches_b", -3), F("amb_forest_tile_distant_os_a", -9),
                F("amb_forest_tile_swamp_os_a", -9), F("amb_forest_tile_swamp_os_b", -6), F("amb_forest_tile_swamp_os_c", -8),
            }, new[]
            {
                F("amb_forest_tile_creature_a", -17), F("amb_forest_tile_creature_b", -6), F("amb_forest_tile_creature_c", -8),
                F("amb_forest_tile_creature_d", -9), F("amb_forest_tile_distant_os_b", -8), F("amb_forest_tile_effigy_os_a", -6), F("amb_forest_tile_effigy_os_b", -6),
            }),
        // The tide, the rigging, and a buoy bell far out.
        ["dd2_coast"] = new Soundscape(4, 11, new[]
            {
                new Bed("amb_coast_base_light_st", Torch.Bright, -11), new Bed("amb_coast_base_dark_st", Torch.Low, -8),
                new Bed("amb_coast_dark_OS_loop_A", Torch.Out, -6), new Bed("amb_coast_tile_sandyShore", Torch.Any, -5),
            }, new[]
            {
                F("amb_coast_base_os_birds", -16), F("amb_coast_base_os_birds_long", -13), F("amb_coast_base_os_buoyBell", -16),
                F("amb_coast_tile_ropeCreaks_os_A", -11), F("amb_coast_tile_ropeCreaks_os_B", -8), F("amb_coast_tile_ropeCreaks_os_C", -7),
                F("amb_coast_tile_buildingCreaks_os_A", -11), F("amb_coast_tile_floatingBoat", -10), F("amb_coast_tile_smallWaves", -7),
            }, new[]
            {
                F("amb_coast_base_os_birds_low", -17), F("amb_coast_tile_buildingCreaks_os_C", -13), F("amb_coast_tile_building_strangeCreaks_os", -14),
                F("amb_coast_dark_OS_waterBubbles_A", -13),
            }),
    };

    /// <summary>What stands in a hall or a room of a region adds to it, by the name of its scenery.</summary>
    private static readonly Dictionary<string, Soundscape> Scenes = new()
    {
        ["dd2_city/hall-stacks"] = With("dd2_city", F("amb_city_tile_booksbq_os_sizzle_a", -4), F("amb_city_tile_booksbq_os_sizzle_b", -3)),
        ["dd2_city/room-library"] = With("dd2_city", F("amb_city_tile_booksbq_os_sizzle_a", -4), F("amb_city_tile_booksbq_os_sizzle_b", -3)),
        ["dd2_city/room-gallows"] = With("dd2_city", F("amb_city_tile_house_shackles_light_os", 0), F("amb_city_tile_house_shackles_a_os", -4)),
        ["dd2_city/room-gatehouse"] = With("dd2_city", F("amb_city_tile_house_shackles_a_os", -4), F("amb_city_tile_house_shackles_b_os", -4)),
        ["dd2_city/room-archive"] = With("dd2_city", F("amb_city_tile_booksbq_os_sizzle_a", -2), F("amb_city_tile_booksbq_os_sizzle_b", -1)),
        ["dd2_city/room-sanctum"] = With("dd2_city", F("amb_city_tile_house_groans_os", -12), F("amb_city_tile_house_creature_scream_os", -18)),
        ["dd2_city/room-nave"] = With("dd2_city", F("amb_city_tile_house_shackles_light_os", 0), F("amb_city_tile_house_shackles_b_os", -4)),
        ["dd2_city/room-cistern"] = With("dd2_city", F("amb_city_tile_house_shackles_a_os", -3), F("amb_city_tile_house_shackles_b_os", -3), F("amb_city_tile_graveyard_groans_b_os", -18)),
        ["dd2_city/room-graves"] = With("dd2_city", F("amb_city_tile_graveyard_groans_a_os", -13), F("amb_city_tile_graveyard_groans_b_os", -14)),
        ["dd2_farm/hall-lane"] = With("dd2_farm", new[] { new Bed("amb_farm_cornstalks_base_loop", Torch.Any, -21) }),
        ["dd2_farm/room-yard"] = With("dd2_farm", new[] { new Bed("amb_farm_cornstalks_base_loop", Torch.Any, -23) }, F("amb_farm_tile_farmstand_flap_os", -12)),
        ["dd2_farm/room-field"] = With("dd2_farm", new[] { new Bed("amb_farm_cornstalks_base_loop", Torch.Any, -19) }),
        ["dd2_farm/hall-shambles"] = Rotting(-17), ["dd2_farm/room-feast"] = Rotting(-19), ["dd2_farm/room-kitchen"] = Rotting(-19),
        ["dd2_farm/room-table"] = Rotting(-18), ["dd2_farm/room-den"] = Rotting(-17), ["dd2_farm/room-larder"] = Rotting(-16), ["dd2_farm/room-well"] = Rotting(-19),
        ["dd2_forest/room-aqueduct"] = With("dd2_forest", new[] { new Bed("amb_forest_tile_water_draining_loop_a", Torch.Any, -13) }),
        ["dd2_forest/hall-rampart"] = Manned(), ["dd2_forest/room-checkpoint"] = Manned(), ["dd2_forest/room-outpost"] = Manned(),
        ["dd2_forest/room-camp"] = Manned(), ["dd2_forest/room-battery"] = Manned(),
        ["dd2_forest/room-weave"] = With("dd2_forest", F("amb_forest_tile_effigy_os_a", -4), F("amb_forest_tile_effigy_os_b", -4)),
        ["dd2_forest/room-taproot"] = With("dd2_forest", F("amb_forest_tile_effigy_os_b", -8), F("amb_forest_tile_creature_b", -10)),
        ["dd2_forest/room-ossuary"] = With("dd2_forest", F("amb_forest_tile_effigy_os_a", -9)),
        ["dd2_coast/hall-pier"] = With("dd2_coast", F("amb_coast_tile_floatingWood", -11)),
        ["dd2_coast/room-quay"] = With("dd2_coast", F("amb_coast_tile_floatingWood", -11)),
        ["dd2_coast/room-loft"] = With("dd2_coast", F("amb_coast_tile_buildingCreaks_os_B", -9), F("amb_coast_tile_windChimes", -12)),
        ["dd2_coast/room-garden"] = With("dd2_coast", F("amb_coast_tile_windChimes", -11)),
        ["dd2_coast/room-bower"] = With("dd2_coast", F("amb_coast_tile_windChimes", -10)),
        ["dd2_coast/room-shrine"] = With("dd2_coast", F("amb_coast_dark_OS_waterBubbles_A", -10), F("amb_coast_tile_floatingWood", -11)),
        ["dd2_coast/room-reef"] = With("dd2_coast", F("amb_coast_dark_OS_waterBubbles_A", -9)),
        ["dd2_coast/room-wreck"] = With("dd2_coast", F("amb_coast_tile_floatingWood", -8), F("amb_coast_tile_buildingCreaks_os_B", -10)),
        ["dd2_coast/room-catch"] = With("dd2_coast", F("amb_coast_tile_floatingWood", -11)),
    };

    private static Soundscape With(string region, params Family[] noises) => With(region, Array.Empty<Bed>(), noises);

    private static Soundscape With(string region, Bed[] beds, params Family[] noises)
    {
        var place = Regions[region];
        return new Soundscape(place.Least, place.Most, place.Beds.Concat(beds), place.Noises.Concat(noises), place.DarkNoises);
    }

    /// <summary>Meat that still moves, under flies.</summary>
    private static Soundscape Rotting(float flies) => With("dd2_farm", new[]
        {
            new Bed("amb_farm_tile_meat_small_loop", Torch.Any, -9, -.2f), new Bed("amb_farm_flies_loop_01", Torch.Any, flies, -.7f),
            new Bed("amb_farm_flies_loop_03", Torch.Any, flies, .8f),
        }, F("amb_farm_tile_meat_slush_a_os", -8), F("amb_farm_tile_meat_slush_long_os", -9));

    /// <summary>The Lost Battalion's works: timber under strain, and canvas.</summary>
    private static Soundscape Manned() => With("dd2_forest", F("amb_forest_tile_overpass_creak", -6), F("amb_forest_tile_tent_flap_a", -9));

    /// <summary>Beyond the firelight a place goes on: now and then one of its dark noises comes from far off.</summary>
    private static readonly Dictionary<string, Soundscape> Camps = Dungeons.Concat(Regions).ToDictionary(place => place.Key, place =>
        new Soundscape(14, 32, Dd1("amb_local_campfire", 12).Beds, None, place.Value.DarkNoises.Select(noise => noise.Quieter(.7f))));

    /// <summary>The sound of a dungeon, of its camp, or of one hall or room of it (<paramref name="scene"/>).</summary>
    public static Soundscape Dungeon(string zone, bool camping = false, string scene = null)
    {
        if (zone == null || !Camps.ContainsKey(zone)) zone = ZoneBase.Of(zone);
        if (zone == null || !Camps.ContainsKey(zone)) zone = "crypts";
        if (camping) return Camps[zone];
        if (scene != null && Scenes.TryGetValue(zone + "/" + scene, out var here)) return here;
        return Regions.TryGetValue(zone, out var region) ? region : Dungeons[zone];
    }

    private static readonly Dictionary<string, string> Grounds = new()
    {
        ["weald"] = "dirt", ["cove"] = "dirt", ["dd2_farm"] = "dirt", ["dd2_forest"] = "dirt", ["dd2_coast"] = "dirt",
        ["dd2_city/room-graves"] = "dirt", ["dd2_city/room-cistern"] = "wet",
        ["dd2_farm/hall-shambles"] = "mud", ["dd2_farm/room-den"] = "mud", ["dd2_farm/room-larder"] = "mud", ["dd2_farm/room-kitchen"] = "stone",
        ["darkestdungeon_3"] = "mud",
        ["dd2_forest/room-hollow"] = "grass", ["dd2_forest/room-coven"] = "grass", ["dd2_forest/room-aqueduct"] = "wet",
        ["dd2_forest/room-taproot"] = "grass", ["dd2_forest/room-weave"] = "grass", ["dd2_forest/room-camp"] = "grass", ["dd2_forest/room-ossuary"] = "grass",
        ["dd2_coast/hall-shore"] = "wet", ["dd2_coast/room-strand"] = "wet", ["dd2_coast/room-shrine"] = "wet", ["dd2_coast/room-reef"] = "wet",
        ["dd2_coast/room-wreck"] = "wet", ["dd2_coast/room-catch"] = "wet", ["dd2_coast/room-bower"] = "stone",
        // Planks: DD1 has no steps on wood, and those on stone come nearest.
        ["dd2_coast/hall-pier"] = "stone", ["dd2_coast/room-quay"] = "stone", ["dd2_coast/room-loft"] = "stone", ["dd2_farm/room-table"] = "stone",
    };

    /// <summary>What the party walks on, by the names of DD1's footsteps.</summary>
    public static string Ground(string zone, string scene = null) =>
        zone == null ? "stone" : Grounds.TryGetValue(zone + "/" + scene, out string here) || Grounds.TryGetValue(zone, out here) ? here : "stone";

    /// <summary>The building's own noise while its window is open, null for one DD1 gave none.</summary>
    public static Soundscape House(string building) =>
        building != null && Houses.TryGetValue(building, out var house) ? house : null;

    public static IEnumerable<string> RegionNames => Regions.Keys;
    public static IEnumerable<string> SceneNames => Scenes.Keys;
    public static IEnumerable<Soundscape> All => Dungeons.Values.Concat(Houses.Values).Concat(Regions.Values).Concat(Scenes.Values).Concat(Camps.Values)
        .Concat(new[] { Hamlet, Victory, Defeat });

    /// <summary>How much of the dark is heard: nothing by a good torch, all of it when the torch is out.</summary>
    public static float Darkness(float light) => Smooth((70 - light) / 70);

    private static float Gain(float decibels) => (float)Math.Pow(10, decibels / 20);
}

/// <summary>Picks a place's scattered noises: something drips, creaks or howls every few seconds, near or far, left or
/// right, never the same one twice in a row. In the dark they come sooner and turn to the place's darker ones.</summary>
public sealed class DistantNoises
{
    /// <summary>One noise as it reaches the party. <see cref="Clear"/> is 1 close by; from far off it is dull.</summary>
    public readonly struct Noise
    {
        public readonly string Sample;
        public readonly float Level, Pan, Clear;

        public Noise(string sample, float level, float pan, float clear)
        {
            Sample = sample;
            Level = level;
            Pan = pan;
            Clear = clear;
        }
    }

    private const int Remembered = 6;
    private readonly Rng _rng;
    private readonly Queue<string> _heard = new();
    private Soundscape _place;
    private float _wait;

    public DistantNoises(Rng rng) => _rng = rng;

    /// <summary>The noise that starts within these seconds, if any. <paramref name="samples"/> gives a family's recordings.</summary>
    public Noise? Next(Soundscape place, float darkness, float seconds, Func<string, IReadOnlyList<string>> samples)
    {
        if (place == null || place.Most <= 0) { _place = null; return null; }
        if (_place != place)
        {
            _place = place;
            _wait = Pause(place, darkness) * .5f;   // the first one comes soon, but not with the door still closing
        }
        _wait -= seconds;
        if (_wait > 0) return null;
        _wait = Pause(place, darkness);
        bool dark = place.Noises.Count == 0 || place.DarkNoises.Count > 0 && _rng.Chance(.85 * darkness);
        // Drawn from all of the families' recordings at once, so that a small family is not heard over and over.
        var all = new List<(string Sample, float Level)>();
        foreach (var family in dark ? place.DarkNoises : place.Noises)
            foreach (string sample in samples(family.Name)) all.Add((sample, family.Level));
        var fresh = all.Where(noise => !_heard.Contains(noise.Sample)).ToList();
        if (fresh.Count == 0) fresh = all;
        if (fresh.Count == 0) return null;
        var pick = _rng.Pick(fresh);
        _heard.Enqueue(pick.Sample);
        while (_heard.Count > Math.Min(Remembered, all.Count - 1)) _heard.Dequeue();
        float far = (float)_rng.NextDouble();
        return new Noise(pick.Sample, pick.Level * (1.15f - .6f * far), (float)(_rng.NextDouble() * 1.6 - .8), 1 - .55f * far);
    }

    private float Pause(Soundscape place, float darkness) =>
        (place.Least + (place.Most - place.Least) * (float)_rng.NextDouble()) * (1 - .4f * darkness);
}
