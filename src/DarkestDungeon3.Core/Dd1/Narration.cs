using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>One thing DD1's Ancestor may say, and how often.</summary>
public sealed class NarrationLine
{
    /// <summary>What it is counted under. DD1 lists some lines twice: once said for certain, once for the times after.</summary>
    public string Id;
    /// <summary>DD1's sound event ("/vo/bad/trap_01"), or null: he keeps quiet.</summary>
    public string Event;
    public double Chance;
    public int Priority;
    /// <summary>The most he says it in one expedition, in one stay at the Hamlet and in a campaign. 0 is no limit.</summary>
    public int PerRaid, PerVisit, PerCampaign;
    /// <summary>The quest it belongs to. On that quest he says nothing else.</summary>
    public string Quest;
    public string[] AllOf, AnyOf;
    /// <summary>Said after what he is saying already. Any other line is dropped if he is not silent.</summary>
    public bool Waits;

    /// <summary>One part of its text: the subtitle turns to the next at the marks of the event.</summary>
    public static string Text(string audioEvent, int part, Func<string, string> text)
    {
        string said = text("str" + audioEvent.Replace('/', '_') + "_" + part);
        return string.IsNullOrWhiteSpace(said) ? null : Regex.Replace(said.Trim(), @"\s+", " ");
    }
}

/// <summary>How often he has said each line that is not to be heard too often.</summary>
public sealed class NarrationMemory
{
    private readonly IDictionary<string, int> _raid, _visit, _campaign;

    /// <summary>Counts kept in the save. <paramref name="raid"/> is null while no expedition is under way.</summary>
    public NarrationMemory(IDictionary<string, int> raid, IDictionary<string, int> visit, IDictionary<string, int> campaign)
    {
        _raid = raid;
        _visit = visit;
        _campaign = campaign;
    }

    public bool Allows(NarrationLine line) => Below(_raid, line.Id, line.PerRaid) && Below(_visit, line.Id, line.PerVisit)
        && Below(_campaign, line.Id, line.PerCampaign);

    public void Said(NarrationLine line)
    {
        if (line.PerRaid > 0) Count(_raid, line.Id);
        if (line.PerVisit > 0) Count(_visit, line.Id);
        if (line.PerCampaign > 0) Count(_campaign, line.Id);
    }

    private static bool Below(IDictionary<string, int> said, string line, int most) =>
        most <= 0 || said == null || !said.TryGetValue(line, out int times) || times < most;

    private static void Count(IDictionary<string, int> said, string line)
    {
        if (said != null) said[line] = said.TryGetValue(line, out int times) ? times + 1 : 1;
    }
}

/// <summary>
/// When DD1's Ancestor speaks and what he says (audio/narration.json, and shared.narration.json from its later updates).
/// Each occasion has a chance of its own; of the lines that suit it, those of the highest priority are drawn by weight,
/// and weights that add up to less than one leave him silent for the rest.
/// </summary>
public sealed class Narration
{
    private sealed class Occasion
    {
        public double Chance = 1;
        public readonly List<NarrationLine> Lines = new();
    }

    private readonly Dictionary<string, Occasion> _occasions = new(StringComparer.Ordinal);
    private readonly HashSet<string> _quests = new(StringComparer.Ordinal);

    public IEnumerable<string> Occasions => _occasions.Keys;
    public IReadOnlyList<NarrationLine> Lines(string occasion) =>
        _occasions.TryGetValue(occasion, out var found) ? found.Lines : (IReadOnlyList<NarrationLine>)Array.Empty<NarrationLine>();

    public static Narration Load(Dd1Install dd1)
    {
        var narration = new Narration();
        foreach (string table in new[] { "narration.json", "shared.narration.json" })
        {
            string file = dd1.PathOf("audio", table);
            if (File.Exists(file)) narration.Add(JObject.Parse(File.ReadAllText(file)));
        }
        return narration;
    }

    private void Add(JObject table)
    {
        foreach (var entry in table["entries"] ?? new JArray())
        {
            if ((string)entry["id"] is not { Length: > 0 } id) continue;
            if (!_occasions.TryGetValue(id, out var occasion)) _occasions[id] = occasion = new Occasion();
            // A later table adds lines to an occasion, and only gives a chance to those it brings itself.
            if (entry["chance"] != null) occasion.Chance = (double)entry["chance"];
            foreach (var audio in entry["audio_events"] ?? new JArray())
            {
                string audioEvent = (string)audio["audio_event"];
                var line = new NarrationLine
                {
                    Event = string.IsNullOrEmpty(audioEvent) ? null : audioEvent,
                    Chance = (double?)audio["chance"] ?? 1,
                    Priority = (int?)audio["priority"] ?? 0,
                    PerRaid = (int?)audio["max_raid_occurrences"] ?? 0,
                    PerVisit = (int?)audio["max_town_visit_occurrences"] ?? 0,
                    PerCampaign = (int?)audio["max_campaign_occurrences"] ?? 0,
                    Quest = (string)audio["filter"] is { Length: > 0 } quest ? quest : null,
                    Waits = (bool?)audio["queue_while_audio_playing"] == true,
                };
                var tags = Tags(audio["tags"]);
                bool all = (bool?)audio["check_all_tags"] ?? true;
                line.AllOf = Tags(audio["all_tags"]).Concat(all ? tags : Array.Empty<string>()).ToArray();
                line.AnyOf = Tags(audio["single_tags"]).Concat(all ? Array.Empty<string>() : tags).ToArray();
                int before = occasion.Lines.Count(l => l.Event == line.Event);
                line.Id = id + ":" + line.Event + (before > 0 ? "#" + (before + 1) : "");
                occasion.Lines.Add(line);
                if (line.Quest != null) _quests.Add(line.Quest);
            }
        }
    }

    private static string[] Tags(JToken tags) => (tags as JArray)?.Select(t => (string)t).ToArray() ?? Array.Empty<string>();

    /// <summary>The boss he has words for: necromancer_B is a necromancer, whatever its tier.</summary>
    public static string BossClass(string bossId) => bossId == null ? null : Regex.Replace(bossId, "_[A-D]$", "");

    /// <summary>
    /// His first lessons speak of the Old Road and of the first day in the Hamlet. A campaign that is past them, or has
    /// had no Old Road, is not given them late.
    /// </summary>
    public static bool InTime(string audioEvent, bool oldRoad, int week) => audioEvent switch
    {
        "/vo/tutorial/first_dungeon" or "/vo/tutorial/first_battle" or "/vo/tutorial/second_battle" or "/vo/tutorial/first_curio" => oldRoad,
        "/vo/tutorial/first_town" or "/vo/tutorial/first_quest_select" => week <= 1,
        _ => true,
    };

    /// <summary>
    /// What he says now, or null. Nothing is remembered: the line may still be dropped (<see cref="NarrationMemory.Said"/>).
    /// </summary>
    /// <param name="tags">What the occasion is about: a zone and a goal, a boss, a hero's class, a building.</param>
    /// <param name="quest">The plot quest under way, if any.</param>
    /// <param name="suits">False for a line that is not true of this place.</param>
    public NarrationLine Pick(string occasion, IReadOnlyCollection<string> tags, string quest, NarrationMemory memory, Rng rng,
                              Func<NarrationLine, bool> suits = null)
    {
        if (!_occasions.TryGetValue(occasion, out var found) || !rng.Chance(found.Chance)) return null;
        string only = quest != null && _quests.Contains(quest) ? quest : null;
        var lines = found.Lines.Where(l => l.Quest == only && l.AllOf.All(tags.Contains)
            && (l.AnyOf.Length == 0 || l.AnyOf.Any(tags.Contains)) && memory.Allows(l) && (suits == null || suits(l))).ToList();
        if (lines.Count == 0) return null;
        int first = lines.Max(l => l.Priority);
        lines.RemoveAll(l => l.Priority != first);
        double roll = rng.NextDouble() * Math.Max(1, lines.Sum(l => l.Chance));
        foreach (var line in lines)
            if ((roll -= line.Chance) < 0) return line.Event == null ? null : line;
        return null;
    }
}
