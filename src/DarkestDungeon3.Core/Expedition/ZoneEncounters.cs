using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Expedition;

public enum FightKind { Hall, Room, Boss, CampAmbush }

/// <summary>A DD2 fight to start: a battle reference ("table:x" or "config:x") and arenas to try in order.</summary>
public sealed class FightPlan
{
    public string Battle;
    public List<string> Arenas = new();
    public FightKind Kind;
    /// <summary>Keep the native arena, camera lighting and enemy art for a DD2 destination.</summary>
    public bool NativePresentation;
    /// <summary>The boss needs nothing of its arena but the looks.</summary>
    public bool ArenaIsScenery;
    /// <summary>The fight happens in the boss's own arena, seen whole, with DD2's music and camera: the party is taken there. Every other
    /// fight begins where the party stands.</summary>
    public bool OwnArena;
    /// <summary>DD2 enemies translated from a rolled DD1 encounter (front rank first); when set, they are the
    /// battle and <see cref="Battle"/> is only the fallback.</summary>
    public List<string> Enemies;

    /// <summary>DD2's emptiest arena, from the Occultist's story: five pieces of scenery and a neutral light.</summary>
    public const string BareArena = "combat_arena_hero_story_occultist_origin_2";

    /// <summary>The arenas to try, in order. A fight where the party stands hides its arena behind the party's own scene,
    /// so it takes the emptiest one: a full arena's hundred pieces of scenery only made the fight start late. A boss of
    /// DD2's keeps its lair, which may hold more than scenery.</summary>
    public IEnumerable<string> ArenasToLoad(bool inPlace) =>
        inPlace && !OwnArena && (Kind != FightKind.Boss || Enemies != null || ArenaIsScenery) ? new[] { BareArena }.Concat(Arenas) : Arenas;

    public bool IsTable => Battle != null && Battle.StartsWith("table:", StringComparison.Ordinal);
    public string BattleId => Battle?.Substring(Battle.IndexOf(':') + 1);

    public override string ToString() => $"{Kind}: {(Enemies != null ? "[" + string.Join(", ", Enemies) + "] else " : "")}{Battle} in [{string.Join(", ", Arenas)}]";
}

/// <summary>Which DD2 encounters each DD1 zone uses (<c>data/zones.json</c>, shipped with the mod).</summary>
public sealed class ZoneEncounters
{
    private JObject _root = new();

    public static ZoneEncounters Load(string path) => Parse(File.ReadAllText(path));

    public static ZoneEncounters Parse(string json)
    {
        var z = new ZoneEncounters { _root = JObject.Parse(json) };
        foreach (var p in (z._root["zones"] as JObject)?.Properties() ?? Enumerable.Empty<JProperty>())
        {
            Core.Dungeon.ZoneBase.Register(p.Name, (string)p.Value["dd1_zone"], (p.Value["lairs"] as JArray)?.Select(lair =>
                new Core.Dungeon.LairBoss((string)lair["boss"], (lair["tiers"] as JArray)?.Select(t => (int)t).ToList(), (bool?)lair["altar"] ?? false,
                    (bool?)lair["beside"] ?? false, (lair["trinkets"] as JArray)?.Select(t => (string)t).ToList(), (string)lair["place"], (string)lair["trophy"],
                    (string)lair["monster"], (string)lair["old_place"])).ToList());
        }
        return z;
    }

    public IEnumerable<string> Zones => (_root["zones"] as JObject)?.Properties().Select(p => p.Name) ?? Enumerable.Empty<string>();

    public string ZoneName(string zone) => (string)_root["zones"]?[zone]?["name"] ?? zone;

    /// <summary>One line about an extra zone, for the estate options.</summary>
    public string Blurb(string zone) => (string)_root["zones"]?[zone]?["blurb"] ?? "";

    /// <summary>DD1 boss monster classes look like "necromancer_A"; strip the tier letter.</summary>
    public static string BossKey(string dd1MonsterClass)
    {
        if (string.IsNullOrEmpty(dd1MonsterClass)) return null;
        int us = dd1MonsterClass.LastIndexOf('_');
        return us > 0 && dd1MonsterClass.Length - us == 2 ? dd1MonsterClass.Substring(0, us) : dd1MonsterClass;
    }

    /// <summary>All possible regular encounters for this quest's tier, without selecting a fight or consuming
    /// randomness. Asset preparation uses the alternatives, never a future encounter's rolled configuration.</summary>
    public IEnumerable<FightPlan> PrewarmPlans(string zone, int difficulty, string dd1Boss = null)
    {
        var z = _root["zones"]?[zone] as JObject;
        if (z == null) yield break;
        var tier = Tier(z, difficulty);
        foreach (var kind in new[] { FightKind.Hall, FightKind.Room })
        {
            string slot = kind == FightKind.Hall ? "hall" : "room";
            var options = (tier?[slot] as JArray)?.Values<string>() ?? Enumerable.Empty<string>();
            foreach (string battle in options.Where(b => !string.IsNullOrEmpty(b)).Distinct())
                yield return Finish(new FightPlan
                {
                    Battle = battle, Kind = kind, NativePresentation = Dungeon.ZoneBase.OnDd2sStage(zone),
                    Arenas = Arenas(z, slot).ToList(),
                });
        }
        if (dd1Boss != null && z["bosses"]?[BossKey(dd1Boss)] is JObject boss)
        {
            var arenas = Arenas(z, "room").ToList();
            if (boss["arena"] != null) arenas.Insert(0, (string)boss["arena"]);
            yield return Finish(new FightPlan
            {
                Battle = (string)boss["battle"], Kind = FightKind.Boss, ArenaIsScenery = (bool?)boss["scenery"] ?? false,
                OwnArena = (bool?)boss["own_arena"] ?? false, NativePresentation = Dungeon.ZoneBase.OnDd2sStage(zone), Arenas = arenas,
            });
        }
    }

    public FightPlan Plan(string zone, int difficulty, FightKind kind, Rng rng, string dd1Boss = null)
    {
        var z = _root["zones"]?[zone] as JObject;
        var plan = new FightPlan { Kind = kind, NativePresentation = Dungeon.ZoneBase.OnDd2sStage(zone) };

        if (kind == FightKind.CampAmbush && !plan.NativePresentation)
        {
            plan.Battle = (string)_root["camp_ambush"];
            plan.Arenas.AddRange(Arenas(z, "room"));
            return Finish(plan);
        }

        if (kind == FightKind.Boss && z?["bosses"]?[BossKey(dd1Boss) ?? ""] is JObject boss)
        {
            plan.Battle = (string)boss["battle"];
            plan.ArenaIsScenery = (bool?)boss["scenery"] ?? false;
            plan.OwnArena = (bool?)boss["own_arena"] ?? false;
            if (boss["arena"] != null) plan.Arenas.Add((string)boss["arena"]);
            plan.Arenas.AddRange(Arenas(z, "room"));
            return Finish(plan);
        }

        // Nearest defined difficulty at or below the quest's (a veteran zone without its own table uses apprentice).
        var tier = Tier(z, difficulty);

        string slot = kind == FightKind.Hall ? "hall" : "room";
        var options = (tier?[slot] as JArray)?.Select(o => (string)o).ToList() ?? new List<string>();
        plan.Battle = options.Count > 0 ? rng.Pick(options) : (string)_root["fallback_battle"];
        var arenas = Arenas(z, slot).ToList();
        rng.Shuffle(arenas);
        plan.Arenas.AddRange(arenas);
        return Finish(plan);
    }

    /// <summary>DD2's bandits of the Old Road, in place of DD1's (front rank first): one on the road, two at its end.
    /// Null for a fight the road has no line-up for.</summary>
    public List<string> OldRoadEnemies(FightKind kind) =>
        (_root["old_road"]?[kind == FightKind.Room ? "room" : "hall"] as JArray)?.Select(e => (string)e).ToList();

    /// <summary>The fight with a rare visitor (DD1's wandering bosses) in a hall of this zone: DD2's own battle with
    /// them, where the party stands. Null when nobody in DD2 stands in for them.</summary>
    public FightPlan VisitorPlan(string zone, int difficulty, string dd1Monster, Rng rng)
    {
        if (Visitor(dd1Monster) is not { } visitor || (string)visitor["battle"] is not { } battle) return null;
        var plan = Plan(zone, difficulty, FightKind.Hall, rng);
        plan.Battle = battle;
        return plan;
    }

    /// <summary>Whether this visitor brings the stars with them: the place is gone while they are there.</summary>
    public bool BringsStars(string dd1Monster) => (bool?)Visitor(dd1Monster)?["star_field"] ?? false;

    /// <summary>What a boss's or visitor's battle has of DD2's own health and damage in a quest of this level, or null for
    /// any other battle. DD2 sends heroes with trained skills to its bosses; DD1's first boss of a region waits for beginners.</summary>
    public FoeStrength? StrengthOf(FightPlan plan, int difficulty)
    {
        string battle = plan?.Battle == null ? null : plan.Battle.Contains(":") ? plan.BattleId : plan.Battle;
        if (battle == null || _root["strength"]?[battle] is not JObject levels) return null;
        var own = levels.Properties().Where(level => int.Parse(level.Name) <= difficulty).OrderBy(level => int.Parse(level.Name)).LastOrDefault()?.Value;
        return own == null ? FoeStrength.Native : new FoeStrength((float)own[0], (float)own[1]);
    }

    private JObject Visitor(string dd1Monster) => _root["visitors"]?[BossKey(dd1Monster) ?? ""] as JObject;

    private FightPlan Finish(FightPlan plan)
    {
        plan.Battle ??= (string)_root["fallback_battle"];
        plan.Arenas = plan.Arenas.Distinct().ToList();
        return plan;
    }

    private static IEnumerable<string> Arenas(JObject zone, string slot) =>
        (zone?["arenas"]?[slot] as JArray)?.Select(a => (string)a) ?? Enumerable.Empty<string>();

    private static JToken Tier(JObject zone, int difficulty)
    {
        var battles = zone?["battles"] as JObject;
        return battles?.Properties()
            .Select(p => (Level: int.TryParse(p.Name, out var l) ? l : 0, p.Value))
            .OrderByDescending(t => t.Level)
            .FirstOrDefault(t => t.Level <= difficulty).Value
            ?? battles?.Properties().FirstOrDefault()?.Value;
    }
}
