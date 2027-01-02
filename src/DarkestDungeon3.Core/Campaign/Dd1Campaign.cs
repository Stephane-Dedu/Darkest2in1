using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>DD1's campaign rules, read from the user's DD1 install.</summary>
public sealed class Dd1Campaign
{
    public Dd1Install Install { get; private set; }
    public MapGenTable MapGen { get; private set; }

    /// <summary>Zone id → number of finished quests needed before it appears on the board.</summary>
    public Dictionary<string, int> ZoneUnlocks { get; } = new();
    /// <summary>Per zone, per progression index (0..7): weighted (type, length) options.</summary>
    public Dictionary<string, List<List<(string Type, int Length, float Chance)>>> QuestTables { get; } = new();
    /// <summary>Quests on the board per town visit, by progression index.</summary>
    public List<int> QuestsPerVisit { get; } = new();
    /// <summary>The most of those in one region.</summary>
    public int QuestsPerRegion { get; private set; } = 4;
    /// <summary>Zone XP gained per finished quest, by quest length (see Homecoming.ZoneXp).</summary>
    public List<int> ZoneXpPerQuest { get; } = new();
    /// <summary>Zone XP needed for each zone level.</summary>
    public List<int> ZoneLevelThresholds { get; } = new();
    /// <summary>Zone → heirloom types its quests pay out.</summary>
    public Dictionary<string, List<string>> HeirloomTypes { get; } = new();
    /// <summary>heirloom type → [difficulty][length] amount.</summary>
    public Dictionary<string, JArray> HeirloomAmounts { get; } = new();
    /// <summary>[difficulty][length] → gold.</summary>
    public JArray GoldTable { get; private set; }
    /// <summary>Trinket rarity → [difficulty][length] chance that a finished quest pays one.</summary>
    private readonly List<(string Rarity, JArray Chances)> _trinketChances = new();
    public JObject Rules { get; private set; }
    /// <summary>DD1's quirk limits (quirks_max_*), with replacement over the cap.</summary>
    public QuirkLimits QuirkLimits { get; private set; } = new();
    /// <summary>DD1's quirks that live on under their own names. Which those are is known once DD2's are (the plugin sets it).</summary>
    public CampaignQuirks Quirks { get; set; } = CampaignQuirks.None;
    public AfterQuest AfterQuest { get; private set; } = new();
    /// <summary>DD1's trinket rarities, the rarest first.</summary>
    public List<string> TrinketRarities { get; } = new();
    /// <summary>DD1 stress (of 100) every hero takes when a quest is abandoned (quest.exit_penalty.json fail_penalty).</summary>
    public float AbandonStressDd1 { get; private set; } = 20f;
    public QuestGoals Goals { get; private set; }
    public Town.HeroUpgrades HeroUpgrades { get; private set; }
    public Town.PartyNames PartyNames { get; private set; }
    public Town.TownEvents TownEvents { get; private set; }
    /// <summary>DD1's town backgrounds by state (town_render_data.json).</summary>
    public Dd1Buffs Buffs { get; private set; }
    /// <summary>DD1's heirloom exchange (campaign/heirloom_exchange): give so many of one kind for so many of another.</summary>
    public List<(string From, int FromAmount, string To, int ToAmount)> HeirloomRates { get; } = new();
    /// <summary>Hero resolve levels (campaign/roster/roster.variables.json), not the dungeons' table.</summary>
    public List<int> HeroResolveThresholds { get; } = new() { 0, 2, 8, 14, 24, 36, 48 };
    /// <summary>DD1 stress an idle hero sheds each town visit.</summary>
    public float IdleStressHeal { get; private set; } = 5f;

    private readonly Dictionary<string, ZoneProps> _props = new();

    public static Dd1Campaign Load(Dd1Install dd1)
    {
        var c = new Dd1Campaign { Install = dd1 };
        c.MapGen = MapGenTable.Load(dd1.MapGenerator);

        var gen = (JObject)ReadJson(dd1.PathOf("campaign", "quest", "quest.generation.json"))["generation"];
        c.QuestsPerRegion = (int?)gen["dungeon"]["generated_quests_max_threshold"] ?? 4;
        foreach (var z in gen["dungeon"]["generated_dungeons"])
            c.ZoneUnlocks[(string)z["id"]] = (int)z["required_number_of_quests_finished"];

        foreach (var entry in gen["type"]["available_quests_table"])
        {
            var tables = new List<List<(string, int, float)>>();
            foreach (JArray row in entry["generated_quest_table"])
                tables.Add(row.Select(o => ((string)o["type"], (int)o["length"], (float)o["chance"])).ToList());
            c.QuestTables[(string)entry["dungeon"]] = tables;
        }

        var rewards = gen["rewards"];
        foreach (var m in rewards["heirloom_type_map"])
            c.HeirloomTypes[(string)m["dungeon"]] = m["types"].Select(t => (string)t).ToList();
        foreach (var a in rewards["heirloom_amount_table"])
            c.HeirloomAmounts[(string)a["type"]] = (JArray)a["amounts"];
        c.GoldTable = (JArray)rewards["item_table"];
        foreach (var row in rewards["trinket_chance_table"] ?? new JArray())
            c._trinketChances.Add(((string)row["rarity"], (JArray)row["chances"]));

        var number = ReadJson(dd1.PathOf("campaign", "quest", "number.quest.generation.json"));
        c.QuestsPerVisit.AddRange(number["generation"]["number"]["number_of_quests_per_town_visit_table"].Select(t => (int)t));

        var progression = ReadJson(dd1.PathOf("campaign", "progression", "progression.json"));
        c.ZoneXpPerQuest.AddRange(progression["dungeon"]["quest_completion_xp_table"].Select(t => (int)t));
        c.ZoneLevelThresholds.AddRange(progression["dungeon"]["level_threshold_table"].Select(t => (int)t));

        c.Rules = (JObject)ReadJson(dd1.Rules);
        c.QuirkLimits = QuirkLimits.FromDd1(c.Rules);
        var exitPenalty = dd1.PathOf("campaign", "quest", "quest.exit_penalty.json");
        if (File.Exists(exitPenalty)) c.AbandonStressDd1 = (float?)ReadJson(exitPenalty)["fail_penalty"]?["stress_damage"] ?? c.AbandonStressDd1;
        c.Goals = QuestGoals.Load(dd1);
        c.AfterQuest = AfterQuest.FromDd1(c.Rules, c.Goals);
        string rarities = dd1.PathOf("trinkets", "base.rarities.trinkets.json");
        if (File.Exists(rarities)) c.TrinketRarities.AddRange((ReadJson(rarities)["rarities"] ?? new JArray()).Select(r => (string)r["id"]));
        c.HeroUpgrades = Town.HeroUpgrades.Load(dd1);
        c.PartyNames = Town.PartyNames.Load(dd1);
        c.TownEvents = Town.TownEvents.Load(dd1);
        c.Buffs = Dd1Buffs.Load(dd1);
        var roster = dd1.PathOf("campaign", "roster", "roster.variables.json");
        if (File.Exists(roster))
        {
            var vars = ReadJson(roster);
            if (vars["resolve_level_thresholds"] is JArray t && t.Count > 0)
            {
                c.HeroResolveThresholds.Clear();
                c.HeroResolveThresholds.AddRange(t.Select(x => (int)x));
            }
            c.IdleStressHeal = (float?)vars["town_visit_town_progression"]?["idle_hero_stress_heal"] ?? 5f;
        }
        var exchange = dd1.PathOf("campaign", "heirloom_exchange", "heirloom_exchange.json");
        if (File.Exists(exchange))
            foreach (var r in ReadJson(exchange)["exchange_rates"] ?? new JArray())
                c.HeirloomRates.Add(((string)r["exchange_from_type"], (int)r["exchange_from_amount"], (string)r["exchange_to_type"], (int)r["exchange_to_amount"]));
        return c;
    }

    public ZoneProps Props(string zone)
    {
        zone = ZoneBase.Of(zone);
        if (_props.TryGetValue(zone, out var p)) return p;
        var path = Install.ZoneProps(zone);
        return _props[zone] = File.Exists(path) ? ZoneProps.Load(path) : ZoneProps.Empty;
    }

    /// <summary>DD1 hero resolve level from resolve XP (0..6).</summary>
    public int HeroResolveLevel(int xp)
    {
        int level = 0;
        for (int i = 0; i < HeroResolveThresholds.Count; i++)
            if (xp >= HeroResolveThresholds[i]) level = i;
        return level;
    }

    /// <summary>A hero's level and the way they have gone to the next one: 2.5 is half way from the second to the third. This is what DD1 holds a quest's
    /// difficulty against.</summary>
    public float LevelOf(HeroRecord hero)
    {
        int level = Math.Max(0, Math.Min(HeroResolveThresholds.Count - 1, hero.ResolveLevel));
        if (level + 1 >= HeroResolveThresholds.Count) return level;
        float from = HeroResolveThresholds[level], to = HeroResolveThresholds[level + 1];
        return to <= from ? level : level + Math.Max(0f, Math.Min(1f, (hero.ResolveXp - from) / (to - from)));
    }

    /// <summary>DD1 zone level from XP (0..thresholds-1).</summary>
    public int ZoneLevel(int xp)
    {
        int level = 0;
        for (int i = 0; i < ZoneLevelThresholds.Count; i++)
            if (xp >= ZoneLevelThresholds[i]) level = i;
        return level;
    }

    /// <summary>Highest quest difficulty a zone offers: levels 0-2 apprentice, 3-4 veteran, 5+ champion.</summary>
    public static int MaxDifficultyForZoneLevel(int level) => level >= 5 ? 5 : level >= 3 ? 3 : 1;

    /// <summary>Gold for a finished quest. DD1's table cells are item lists: [difficulty][length] → [{type, amount}].</summary>
    public int Gold(int difficulty, int length) =>
        Cell(GoldTable, difficulty, length) is JArray items
            ? items.Where(i => (string)i["type"] == Currency.Gold).Sum(i => (int)i["amount"])
            : 0;

    /// <summary>Heirlooms for a finished quest. Cells are plain numbers: [difficulty][length].</summary>
    public int HeirloomAmount(string type, int difficulty, int length) =>
        HeirloomAmounts.TryGetValue(type, out var t) && Cell(t, difficulty, length) is JValue v ? (int)v : 0;

    /// <summary>The rarities of the trinkets a finished quest pays: DD1 gives one for every quest, the finer the longer and
    /// the harder it was.</summary>
    public IEnumerable<string> TrinketRewards(int difficulty, int length, Rng rng) =>
        _trinketChances.Where(row => rng.Chance((float?)Cell(row.Chances, difficulty, length) ?? 0f)).Select(row => row.Rarity).ToList();

    private static JToken Cell(JArray table, int row, int col) =>
        table != null && row >= 0 && row < table.Count && table[row] is JArray r && col >= 0 && col < r.Count ? r[col] : null;

    private static JToken ReadJson(string path) => JToken.Parse(File.ReadAllText(path));
}
