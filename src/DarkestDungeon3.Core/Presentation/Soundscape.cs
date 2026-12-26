using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign.Town;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// What a place sounds like in DD1: a steady ambience, a darker one that rises under it as the torch burns down, and
/// noises scattered over both. DD1's banks keep the mix of its events to themselves, so <see cref="Level"/> evens out how
/// loud its recordings are: the campfire's is a hundred times quieter than the Darkest Dungeon's.
/// </summary>
public sealed class Soundscape
{
    /// <summary>The steady recordings, by sample name. <see cref="Dark"/> is null where it never gets dark.</summary>
    public readonly string Steady, Dark;
    /// <summary>The families of noises, by what their sample names begin with.</summary>
    public readonly string[] Noises, DarkNoises;
    public readonly float Level;
    /// <summary>Seconds from one noise to the next.</summary>
    public readonly float Least, Most;

    private static readonly string[] None = Array.Empty<string>();

    private Soundscape(string steady, string dark, float decibels, float least, float most, string[] noises, string[] darkNoises = null)
    {
        Steady = steady;
        Dark = dark;
        Level = (float)Math.Pow(10, decibels / 20);
        Least = least;
        Most = most;
        Noises = noises;
        DarkNoises = darkNoises ?? None;
    }

    private static Soundscape Halls(string name, float decibels, string[] noises, params string[] darkNoises) =>
        new($"amb_dun_{name}_base", $"amb_dun_{name}_dark", decibels, 6, 15, noises, darkNoises);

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
    };

    public static readonly Soundscape Hamlet = new("amb_town_gen_base", null, 3, 8, 20, new[] { "amb_town_gen_base_os" });

    private static readonly Dictionary<string, Soundscape> Houses = new()
    {
        [Buildings.Tavern] = new("amb_town_tavern", null, -2, 2, 7, new[] { "amb_town_tavern_os_bar", "amb_town_tavern_os_chair" }),
        [Buildings.Blacksmith] = new("amb_town_blacksmith", null, 5, 4, 10, new[] { "amb_town_blacksmith_os" }),
        [Buildings.Abbey] = new("amb_town_abbey", null, -4, 25, 60, new[] { "amb_town_abbey_os_whispers", "amb_town_abbey_os_chants" }),
        [Buildings.Guild] = new("amb_town_guild", null, -2, 0, 0, None),
        [Buildings.Survivalist] = new("amb_local_campfire", null, 12, 0, 0, None),
        [Buildings.Sanitarium] = new("amb_town_sanitarium", null, -4, 5, 14, new[] { "amb_town_sanitarium_os_gen" }),
        [Buildings.Graveyard] = new("amb_town_graveyard", null, 2, 6, 15, new[] { "amb_town_graveyard_os" }),
        [Buildings.Memorial] = new("amb_town_graveyard", null, 2, 6, 15, new[] { "amb_town_graveyard_os" }),
    };

    private static readonly Dictionary<string, Soundscape> Camps = Dungeons.ToDictionary(place => place.Key, place =>
        // Beyond the firelight the place goes on: now and then one of its dark noises comes from far off.
        new Soundscape("amb_local_campfire", null, 12, 14, 32, None, place.Value.DarkNoises));

    public static Soundscape Dungeon(string zone, bool camping = false)
    {
        var places = camping ? Camps : Dungeons;
        return zone != null && places.TryGetValue(zone, out var place) ? place : places["crypts"];
    }

    /// <summary>The building's own noise while its window is open, null for one DD1 gave none.</summary>
    public static Soundscape House(string building) =>
        building != null && Houses.TryGetValue(building, out var house) ? house : null;

    public static IEnumerable<Soundscape> All => Dungeons.Values.Concat(Camps.Values).Concat(Houses.Values).Append(Hamlet);

    /// <summary>How much of the dark is heard: nothing by a good torch, all of it when the torch is out.</summary>
    public static float Darkness(float light)
    {
        float t = Math.Max(0, Math.Min(1, (70 - light) / 70));
        return t * t * (3 - 2 * t);
    }
}

/// <summary>Picks DD1's scattered noises: something drips, creaks or howls every few seconds, near or far, left or right,
/// never the same one twice in a row. In the dark they come sooner and turn to the place's darker ones.</summary>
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
        bool dark = place.Noises.Length == 0 || place.DarkNoises.Length > 0 && _rng.Chance(.85 * darkness);
        var families = dark ? place.DarkNoises : place.Noises;
        if (families.Length == 0) return null;
        // Drawn from all of the families' recordings at once, so that a small family is not heard over and over.
        var all = new List<string>();
        foreach (string family in families) all.AddRange(samples(family));
        var fresh = all.Where(sample => !_heard.Contains(sample)).ToList();
        if (fresh.Count == 0) fresh = all;
        if (fresh.Count == 0) return null;
        string pick = _rng.Pick(fresh);
        _heard.Enqueue(pick);
        while (_heard.Count > Math.Min(Remembered, all.Count - 1)) _heard.Dequeue();
        float far = (float)_rng.NextDouble();
        return new Noise(pick, 1.15f - .6f * far, (float)(_rng.NextDouble() * 1.6 - .8), 1 - .55f * far);
    }

    private float Pause(Soundscape place, float darkness) =>
        (place.Least + (place.Most - place.Least) * (float)_rng.NextDouble()) * (1 - .4f * darkness);
}
