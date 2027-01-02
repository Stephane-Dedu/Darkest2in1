using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Expedition;

public sealed class TrapDef
{
    public string Id;
    public float HealthFraction;            // negative = damage as a fraction of max HP
    public List<string> FailEffects = new();
    public List<string> SuccessEffects = new();
}

/// <summary>DD1 traps (<c>props/trap_definitions.json</c>), with per-difficulty variations.</summary>
public sealed class TrapLibrary
{
    private readonly Dictionary<string, JObject> _traps = new();
    private readonly Dictionary<string, string> _ofZone = new();

    /// <summary>DD1's per-class trap disarm chance (heroes/&lt;class&gt;/&lt;class&gt;.info.darkest, "resistances: .trap 40%").</summary>
    public Dictionary<string, float> ClassDisarm { get; } = new();

    /// <summary>A DD1 class's base chance to disarm a trap (40% if DD1 doesn't say).</summary>
    public float DisarmBase(string dd1Class) => dd1Class != null && ClassDisarm.TryGetValue(dd1Class, out var c) ? c : 0.4f;

    public static TrapLibrary Load(Dd1Install dd1)
    {
        var lib = new TrapLibrary();
        string heroes = dd1.PathOf("heroes");
        if (Directory.Exists(heroes))
            foreach (var dir in Directory.GetDirectories(heroes))
            {
                string cls = Path.GetFileName(dir), info = Path.Combine(dir, cls + ".info.darkest");
                if (!File.Exists(info)) continue;
                var m = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(info), @"resistances:[^\n]*\.trap\s+(\d+(?:\.\d+)?)%");
                if (m.Success) lib.ClassDisarm[cls] = float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) / 100f;
            }
        string dungeons = dd1.PathOf("dungeons");
        if (Directory.Exists(dungeons))
            foreach (var dir in Directory.GetDirectories(dungeons))
            {
                string zone = Path.GetFileName(dir), props = dd1.ZoneProps(zone);
                if (File.Exists(props) && ZoneProps.Load(props).Table(ZoneProps.Traps) is { Count: > 0 } traps) lib._ofZone[zone] = traps[0].Id;
            }
        var path = dd1.PathOf("props", "trap_definitions.json");
        if (!File.Exists(path)) return lib;
        foreach (JObject p in JToken.Parse(File.ReadAllText(path))["props"] ?? new JArray())
            lib._traps[(string)p["name"]] = p;
        return lib;
    }

    /// <summary>Where DD1 keeps its picture, below its own files. An ambush's spikes are the ordinary ones.</summary>
    public string FolderOf(string id) => id != null && _traps.TryGetValue(id, out var trap) ? ObstacleLibrary.FolderOf((string)trap["default_data"]?["graphics_file"]) : null;

    /// <summary>The trap a region sets (DD1 gives each of them one), or null.</summary>
    public string OfZone(string dungeon) => dungeon != null && _ofZone.TryGetValue(ZoneBase.Of(dungeon), out var trap) ? trap : null;

    /// <summary>The trap at a difficulty: the default data, overridden by the highest variation at or below it.</summary>
    public TrapDef Get(string id, int difficulty)
    {
        if (id == null || !_traps.TryGetValue(id, out var t)) return null;
        var data = (JObject)t["default_data"]?.DeepClone() ?? new JObject();
        var variation = (t["difficulty_variations"] as JArray ?? new JArray())
            .Where(v => (int?)v["level"] <= difficulty)
            .OrderBy(v => (int?)v["level"])
            .LastOrDefault();
        if (variation is JObject v) data.Merge(v, new JsonMergeSettings { MergeArrayHandling = MergeArrayHandling.Replace });

        return new TrapDef
        {
            Id = id,
            HealthFraction = (float?)data["health"] ?? 0f,
            FailEffects = (data["fail_effects"] as JArray ?? new JArray()).Select(e => (string)e).ToList(),
            SuccessEffects = (data["success_effects"] as JArray ?? new JArray()).Select(e => (string)e).ToList(),
        };
    }
}

/// <summary>The DD1 content libraries the crawl draws on.</summary>
public sealed class CrawlContent
{
    public CurioResolver Curios;
    public TrapLibrary Traps;
    public ObstacleLibrary Obstacles;
    public EffectLibrary Effects;
    public LootTables Loot;
    public DarkLoot Dark;
    public ItemCatalog Items;
    public CampingSkills Camping;
    public BattleLoot Battles;
    public Dd1Buffs Buffs;

    public static CrawlContent Load(Dd1Install dd1) => Load(dd1, includeDlcCurios: false);

    /// <summary>Opt-in data and scoped curio loot; does not create encounters or implement special outcomes.</summary>
    public static CrawlContent Load(Dd1Install dd1, bool includeDlcCurios)
    {
        var effects = EffectLibrary.Load(dd1);
        var loot = LootTables.Load(dd1);
        var library = CurioLibrary.Load(dd1, includeDlcCurios);
        CurioResolver curios;
        if (includeDlcCurios)
        {
            var scopes = new Dictionary<string, LootTables>(StringComparer.Ordinal);
            foreach (string source in library.Curios.Keys.Select(library.ContentSourceOf).Distinct())
                if (source != "base") scopes.Add(source, LootTables.LoadForContent(dd1, source));
            curios = new CurioResolver(library, effects, loot, scopes);
        }
        else curios = new CurioResolver(library, effects, loot);
        var buffs = Dd1Buffs.Load(dd1);
        return new CrawlContent { Effects = effects, Loot = loot, Dark = DarkLoot.Load(dd1), Traps = TrapLibrary.Load(dd1),
            Obstacles = ObstacleLibrary.Load(dd1), Items = ItemCatalog.Load(dd1), Camping = CampingSkills.Load(dd1, buffs),
            Battles = BattleLoot.Load(dd1), Buffs = buffs, Curios = curios };
    }
}
