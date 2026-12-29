using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Dd1;

namespace DarkestDungeon3.Core.Expedition;

/// <summary>
/// DD1's battle loot. Our fights are DD2 battles, so the loot follows the DD1 encounter the fight stands for:
/// roll one from the zone's mash file for the quest level (dungeons/&lt;zone&gt;/&lt;zone&gt;.&lt;level&gt;.mash.darkest:
/// hall / room / boss lists of DD1 monster classes), then each monster's loot codes
/// (monsters/**/&lt;class&gt;.info.darkest, "loot: .code "A" .count 1") draw from DD1's loot tables.
/// </summary>
public sealed class BattleLoot
{
    private sealed class Encounter
    {
        public float Weight;
        public List<string> Monsters = new();
    }

    // zone -> level -> kind (hall/room/boss) -> encounters
    private readonly Dictionary<string, Dictionary<int, Dictionary<string, List<Encounter>>>> _mash = new();
    // DD1's "named:" rows (the hand-made maps' set fights): zone -> level -> name -> entries.
    private readonly Dictionary<string, Dictionary<int, Dictionary<string, List<Encounter>>>> _named = new();
    private readonly Dictionary<string, List<(string Code, int Count)>> _monsterLoot = new();
    private readonly Dictionary<string, string> _next = new();     // what a monster turns into when its life is out: the Ancestor, up to the heart

    /// <summary>A row of DD1's conditional files: a rare visitor who takes an ordinary fight over when its condition is
    /// met. The Shambler wants total darkness, the Collector a pack that is nearly full.</summary>
    private sealed class Visit
    {
        public string Kind, Monster;
        public float Chance;
        public float LightFrom, LightTo = 100f;
        public float PackFrom, PackTo = 1f;
        /// <summary>How often he comes in one expedition.</summary>
        public int Limit;
    }

    // zone -> level -> visitors, in the file's order.
    private readonly Dictionary<string, Dictionary<int, List<Visit>>> _visits = new();

    /// <summary>How a monster bends DD1's surprise roll ("battle_modifier:" in its info file). Bosses neither surprise
    /// nor are surprised, and the Shambler always comes as a surprise.</summary>
    public readonly struct SurpriseRule
    {
        public readonly bool CanSurprise, CanBeSurprised, AlwaysSurprises;
        public SurpriseRule(bool canSurprise, bool canBeSurprised, bool alwaysSurprises)
        {
            CanSurprise = canSurprise;
            CanBeSurprised = canBeSurprised;
            AlwaysSurprises = alwaysSurprises;
        }
        public static readonly SurpriseRule Ordinary = new(true, true, false);
    }

    private readonly Dictionary<string, SurpriseRule> _surprise = new();

    public int MonsterCount => _monsterLoot.Count;

    public static BattleLoot Load(Dd1Install dd1)
    {
        var loot = new BattleLoot();
        string monsters = dd1.PathOf("monsters");
        if (Directory.Exists(monsters))
            foreach (var file in Directory.GetFiles(monsters, "*.info.darkest", SearchOption.AllDirectories))
            {
                string id = Path.GetFileName(file).Replace(".info.darkest", "");
                var info = DarkestFile.Load(file);
                var codes = info.Where(r => r.Type == "loot")
                    .Select(r => (Code: r.Str("code", ""), Count: r.Int("count")))
                    .Where(c => c.Code.Length > 0 && c.Code != "NONE" && c.Count > 0).ToList();
                loot._monsterLoot[id] = codes;
                if (info.FirstOrDefault(r => r.Type == "death_class" && r.Str("type") != "corpse")?.Str("monster_class_id") is { } next && !next.StartsWith("corpse", StringComparison.Ordinal)) loot._next[id] = next;
                if (info.FirstOrDefault(r => r.Type == "battle_modifier") is { } modifier)
                    loot._surprise[id] = new SurpriseRule(Yes(modifier, "can_surprise", true),
                        Yes(modifier, "can_be_surprised", true), Yes(modifier, "always_surprise", false));
            }

        string dungeons = dd1.PathOf("dungeons");
        if (Directory.Exists(dungeons))
            foreach (var zoneDir in Directory.GetDirectories(dungeons))
            {
                string zone = Path.GetFileName(zoneDir);
                foreach (var file in Directory.GetFiles(zoneDir, zone + ".*.mash.darkest"))
                {
                    // <zone>.<level>.mash.darkest, and <zone>.conditional.<level>.mash.darkest for the rare visitors.
                    string middle = Path.GetFileName(file).Substring(zone.Length + 1).Replace(".mash.darkest", "");
                    const string conditional = "conditional.";
                    if (middle.StartsWith(conditional) && int.TryParse(middle.Substring(conditional.Length), out int visitLevel))
                    {
                        if (!loot._visits.TryGetValue(zone, out var visits)) loot._visits[zone] = visits = new Dictionary<int, List<Visit>>();
                        visits[visitLevel] = DarkestFile.Load(file).Where(r => r.Values("types").Count > 0).Select(r => new Visit
                        {
                            Kind = r.Type, Monster = r.Values("types")[0], Chance = r.Float("chance"),
                            LightFrom = r.Float("darkness_range", 0, 0f), LightTo = r.Float("darkness_range", 1, 100f),
                            PackFrom = r.Float("inventory_valid_item_percent_range", 0, 0f),
                            PackTo = r.Float("inventory_valid_item_percent_range", 1, 1f),
                            Limit = r.Int("limit", 0, int.MaxValue),
                        }).ToList();
                        continue;
                    }
                    if (!int.TryParse(middle, out int level)) continue;
                    if (!loot._mash.TryGetValue(zone, out var levels)) loot._mash[zone] = levels = new Dictionary<int, Dictionary<string, List<Encounter>>>();
                    var kinds = levels[level] = new Dictionary<string, List<Encounter>>();
                    foreach (var r in DarkestFile.Load(file))
                    {
                        if (!r.Has("types")) continue;
                        if (r.Type == "named")
                        {
                            if (!loot._named.TryGetValue(zone, out var byLevel)) loot._named[zone] = byLevel = new Dictionary<int, Dictionary<string, List<Encounter>>>();
                            if (!byLevel.TryGetValue(level, out var byName)) byLevel[level] = byName = new Dictionary<string, List<Encounter>>();
                            string name = r.Str("name", "");
                            if (!byName.TryGetValue(name, out var same)) byName[name] = same = new List<Encounter>();
                            same.Add(new Encounter { Weight = r.Float("chance", 0, 1f), Monsters = r.Values("types").ToList() });
                            continue;
                        }
                        if (!kinds.TryGetValue(r.Type, out var list)) kinds[r.Type] = list = new List<Encounter>();
                        list.Add(new Encounter { Weight = r.Float("chance", 0, 1f), Monsters = r.Values("types").ToList() });
                    }
                }
            }
        return loot;
    }

    private static bool Yes(DarkestRecord record, string key, bool otherwise) =>
        record.Str(key) is { } said ? said.Equals("true", System.StringComparison.OrdinalIgnoreCase) : otherwise;

    /// <summary>
    /// The rare visitor who takes this fight over, as a DD1 monster class, or null for an ordinary fight. DD1 tries each
    /// visitor whose condition is met, one after the other.
    /// </summary>
    /// <param name="light">The torch, 0 to 100.</param>
    /// <param name="packFill">How much of the pack's slots is taken, 0 to 1.</param>
    /// <param name="met">Who has come on this expedition already (a class appears once for each time).</param>
    public string Visitor(string zone, int difficulty, string kind, float light, float packFill,
                          IReadOnlyCollection<string> met, Rng rng)
    {
        foreach (var visit in VisitsWith(zone, difficulty, kind, light, packFill, met, lightSlack: 0f, packSlack: 0f))
            if (rng.Chance(visit.Chance)) return visit.Monster;
        return null;
    }

    /// <summary>The visitors whose condition is met or nearly so, whatever their chance: a torch that burns out in a hall
    /// or two, a pack that lacks a slot or two.</summary>
    public List<string> VisitorsNear(string zone, int difficulty, string kind, float light, float packFill,
                                     IReadOnlyCollection<string> met) =>
        VisitsWith(zone, difficulty, kind, light, packFill, met, lightSlack: 20f, packSlack: .13f).Select(v => v.Monster).ToList();

    private IEnumerable<Visit> VisitsWith(string zone, int difficulty, string kind, float light, float packFill,
                                          IReadOnlyCollection<string> met, float lightSlack, float packSlack)
    {
        zone = Core.Dungeon.ZoneBase.Of(zone);
        if (zone == null || !_visits.TryGetValue(zone, out var levels) || levels.Count == 0) return Enumerable.Empty<Visit>();
        return levels[Level(levels.Keys, difficulty)].Where(visit => visit.Kind == kind
            && light >= visit.LightFrom - lightSlack && light <= visit.LightTo + lightSlack
            && packFill >= visit.PackFrom - packSlack && packFill <= visit.PackTo + packSlack
            && (met == null || met.Count(m => m == visit.Monster) < visit.Limit));
    }

    /// <summary>How these monsters bend the surprise roll: one that always surprises decides it, and nobody is surprised
    /// by (or surprises) a group of which none can.</summary>
    public SurpriseRule SurpriseOf(IReadOnlyCollection<string> monsters)
    {
        if (monsters == null || monsters.Count == 0) return SurpriseRule.Ordinary;
        var rules = monsters.Select(m => m != null && _surprise.TryGetValue(m, out var rule) ? rule : SurpriseRule.Ordinary).ToList();
        return new SurpriseRule(rules.Any(r => r.CanSurprise), rules.Any(r => r.CanBeSurprised), rules.Any(r => r.AlwaysSurprises));
    }

    /// <summary>Everybody a hand-made map's set fight can put there (see <see cref="NamedEncounter"/>).</summary>
    public List<string> NamedMonsters(string zone, int difficulty, string name)
    {
        var rows = NamedRows(zone, difficulty, name);
        return rows == null ? new List<string>() : rows.SelectMany(e => e.Monsters).Distinct().ToList();
    }

    /// <summary>The DD1 monsters of an encounter of this kind (hall, room, boss), for the zone and quest difficulty.</summary>
    public List<string> RollEncounter(string zone, int difficulty, string kind, Rng rng)
    {
        zone = Core.Dungeon.ZoneBase.Of(zone);
        if (zone == null || !_mash.TryGetValue(zone, out var levels) || levels.Count == 0) return new List<string>();
        var kinds = levels[Level(levels.Keys, difficulty)];
        if (!kinds.TryGetValue(kind, out var list) || list.Count == 0)
            if (!kinds.TryGetValue(kind == "boss" ? "room" : "hall", out list) || list.Count == 0) return new List<string>();
        return Pick(list, rng);
    }

    /// <summary>The boss a quest is after, with whoever stands by it. DD1 lists the bosses of a dungeon together. Null for a boss
    /// that is on none of its lists.</summary>
    public List<string> BossEncounter(string zone, int difficulty, string boss, Rng rng) =>
        BossRows(zone, difficulty, boss) is { Count: > 0 } rows ? Pick(rows, rng) : null;

    private List<Encounter> BossRows(string zone, int difficulty, string boss)
    {
        zone = Core.Dungeon.ZoneBase.Of(zone);
        if (zone == null || boss == null || !_mash.TryGetValue(zone, out var levels) || levels.Count == 0) return null;
        return levels[Level(levels.Keys, difficulty)].TryGetValue("boss", out var list)
            ? list.Where(e => e.Monsters.SelectMany(Forms).Any(m => m == boss || Dd1Bestiary.Split(m).Family == boss)).ToList() : null;
    }

    // Itself and everything it turns into before it is really dead.
    private IEnumerable<string> Forms(string monster)
    {
        for (int i = 0; monster != null && i < 9; monster = _next.TryGetValue(monster, out string next) ? next : null, i++) yield return monster;
    }

    /// <summary>Everyone who waits somewhere on a hand-made map, the quest's boss among them.</summary>
    public List<string> OnMap(Core.Dungeon.DungeonMap map, string zone, int difficulty, string boss) =>
        map.Rooms.Select(room => room.MashName).Concat(map.Corridors.SelectMany(hall => hall.Tiles).Select(tile => tile.MashName))
            .Where(name => name != null).Distinct().SelectMany(name => NamedMonsters(zone, difficulty, name))
            .Concat(BossRows(zone, difficulty, boss)?.SelectMany(e => e.Monsters) ?? Enumerable.Empty<string>()).Distinct().ToList();

    /// <summary>Every DD1 monster that can stand in a zone's halls and rooms on a quest of this difficulty.</summary>
    public List<string> Everyone(string zone, int difficulty)
    {
        zone = Core.Dungeon.ZoneBase.Of(zone);
        if (zone == null || !_mash.TryGetValue(zone, out var levels) || levels.Count == 0) return new List<string>();
        return levels[Level(levels.Keys, difficulty)].Where(k => k.Key is "hall" or "room").SelectMany(k => k.Value)
            .SelectMany(e => e.Monsters).Distinct().ToList();
    }

    /// <summary>A hand-made map's set fight: DD1's <c>named:</c> mash row of that name, from the level file closest to
    /// the quest difficulty that has it (the crow's lair is crow_A, B or C by level). Null when the zone has no such row.</summary>
    public List<string> NamedEncounter(string zone, int difficulty, string name, Rng rng) =>
        NamedRows(zone, difficulty, name) is { } rows ? Pick(rows, rng) : null;

    private List<Encounter> NamedRows(string zone, int difficulty, string name)
    {
        zone = Core.Dungeon.ZoneBase.Of(zone);
        if (zone == null || string.IsNullOrEmpty(name) || !_named.TryGetValue(zone, out var levels)) return null;
        var withName = levels.Where(l => l.Value.ContainsKey(name)).Select(l => l.Key).ToList();
        return withName.Count == 0 ? null : levels[Level(withName, difficulty)][name];
    }

    // DD1 quest difficulty -> mash level file (6, the Darkest Dungeon, reads level 5's when a zone has no level 6).
    private static int Level(IEnumerable<int> levels, int difficulty)
    {
        int want = difficulty >= 6 ? 5 : System.Math.Max(1, difficulty);
        var list = levels.ToList();
        return list.Contains(difficulty) ? difficulty : list.OrderBy(l => System.Math.Abs(l - want)).ThenBy(l => l).First();
    }

    private static List<string> Pick(List<Encounter> list, Rng rng)
    {
        float total = list.Sum(e => e.Weight), pick = (float)rng.NextDouble() * total;
        foreach (var e in list)
        {
            pick -= e.Weight;
            if (pick <= 0) return new List<string>(e.Monsters);
        }
        return new List<string>(list[list.Count - 1].Monsters);
    }

    public IReadOnlyList<(string Code, int Count)> LootOf(string monster) =>
        monster != null && _monsterLoot.TryGetValue(monster, out var codes) ? codes : new List<(string, int)>();

    /// <summary>Everything a won fight of this kind leaves behind. Zones without DD1 tables (DD2 zones) use a plain
    /// three-monster draw from DD1's common table.</summary>
    public List<LootDrop> Roll(LootTables tables, string zone, int difficulty, string kind, Rng rng, out List<string> monsters)
    {
        monsters = RollEncounter(zone, difficulty, kind, rng);
        return RollFor(tables, monsters, zone, difficulty, rng);
    }

    /// <summary>What these DD1 monsters leave behind (DD1's per-monster loot codes); none rolled → a common draw.</summary>
    public List<LootDrop> RollFor(LootTables tables, IReadOnlyList<string> monsters, string zone, int difficulty, Rng rng)
    {
        var drops = new List<LootDrop>();
        if (monsters.Count == 0)
        {
            if (tables.Has("A")) drops.AddRange(tables.Roll("A", 3, difficulty, zone, rng));
            return LootDrop.Merge(drops);
        }
        foreach (var m in monsters)
            foreach (var (code, count) in LootOf(m))
                if (tables.Has(code)) drops.AddRange(tables.Roll(code, count, difficulty, zone, rng));
        return LootDrop.Merge(drops);
    }
}

/// <summary>What the party picked up from a battle or camping skill, and what didn't fit.</summary>
public sealed class BattleSpoils
{
    public string Kind;
    public List<string> Dd1Monsters = new();
    public List<LootDrop> Taken = new();
    public List<LootDrop> LeftBehind = new();
}
