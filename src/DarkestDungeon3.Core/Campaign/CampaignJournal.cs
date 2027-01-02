using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>DD1's persistent week records, independent of runtime messages and gameplay RNG.</summary>
public static class CampaignJournal
{
    public static bool Initialize(Estate estate)
    {
        if (estate.ActivityLog != null) return false;
        estate.ActivityLog = new List<ActivityWeek>
        {
            new() { Week = estate.Week, Town = new List<string>(estate.TownLog ?? new List<string>()) }
        };
        return true;
    }

    private static ActivityWeek Current(Estate estate)
    {
        Initialize(estate);
        var week = estate.ActivityLog.FirstOrDefault(w => w.Week == estate.Week);
        if (week != null) return week;
        week = new ActivityWeek { Week = estate.Week };
        estate.ActivityLog.Add(week);
        return week;
    }

    /// <param name="story">DD1's sentence for it and the words that go into it (<see cref="CaretakerWords"/>).</param>
    public static void Town(Estate estate, string message, HeroRecord hero = null, ActivityEntryKind kind = ActivityEntryKind.HeroActivity,
        string story = null, params string[] words)
    {
        var week = Current(estate); // import legacy messages before appending this one
        (estate.TownLog ??= new List<string>()).Add(message);
        week.Town.Add(message);
        if (hero != null || story != null) week.TownActors.Add(Actor(hero, week.Town.Count - 1, kind, story, words));
    }

    /// <summary>Resolve town activities into the newly advanced week, keeping the previous week's entries.</summary>
    public static void TownResults(Estate estate, IEnumerable<string> messages, IEnumerable<ActivityTownActor> actors = null,
        IEnumerable<ActivityBuildingUpgrade> buildings = null)
    {
        var week = Current(estate);
        estate.TownLog = messages.ToList();
        int start = week.Town.Count;
        week.Town.AddRange(estate.TownLog);
        foreach (var actor in actors ?? Enumerable.Empty<ActivityTownActor>())
            if (actor.MessageIndex >= 0 && actor.MessageIndex < estate.TownLog.Count)
                week.TownActors.Add(CopyActor(actor, start));
        foreach (var building in buildings ?? Enumerable.Empty<ActivityBuildingUpgrade>())
            week.BuildingUpgrades.Add(new ActivityBuildingUpgrade
            {
                MessageIndex = start + building.MessageIndex, Building = building.Building, Tree = building.Tree, Code = building.Code,
                Percent = building.Percent, Lost = building.Lost
            });
    }

    public static ActivityTownActor Actor(HeroRecord hero, int messageIndex, ActivityEntryKind kind = ActivityEntryKind.HeroActivity,
        string story = null, params string[] words) => new()
    {
        MessageIndex = messageIndex, HeroId = hero?.Id, HeroName = hero?.Name, HeroClass = hero?.ClassId, Kind = kind,
        Story = story, Words = words.Length > 0 ? words.ToList() : null
    };

    public static void BuildingUpgrade(Estate estate, string building, string tree, string code, int percent)
    {
        Town(estate, $"{building.Replace('_', ' ')} has been leveled up to {percent}%.");
        var week = Current(estate);
        week.BuildingUpgrades.Add(new ActivityBuildingUpgrade
        {
            MessageIndex = week.Town.Count - 1, Building = building, Tree = tree, Code = code, Percent = percent
        });
    }

    private static ActivityTownActor CopyActor(ActivityTownActor actor, int offset = 0) => new()
    {
        MessageIndex = offset + actor.MessageIndex, HeroId = actor.HeroId,
        HeroName = actor.HeroName, HeroClass = actor.HeroClass, Kind = actor.Kind, Story = actor.Story, Words = actor.Words?.ToList()
    };

    public static void Embark(Estate estate, QuestOffer quest, IEnumerable<HeroRecord> heroes)
    {
        var (story, words) = CaretakerWords.Of(quest, "embark");
        Current(estate).Raids.Add(new ActivityRaid
        {
            Quest = quest.ToString(), Region = quest.Dungeon, Result = "embark", Story = story, Words = words,
            Heroes = heroes.Select(h => new ActivityHero
            {
                Id = h.Id, Name = h.Name, ClassId = h.ClassId,
                ResolveBefore = h.ResolveLevel, ResolveAfter = h.ResolveLevel
            }).ToList()
        });
    }

    public static void Return(Estate estate, HomecomingReport report)
    {
        var (story, words) = CaretakerWords.Of(report.Quest, report.Result, prize: report.Quest.Stolen.Count > 0);
        Current(estate).Raids.Add(new ActivityRaid
        {
            Quest = report.Quest.ToString(), Region = report.Quest.Dungeon, Result = report.Result, Story = story, Words = words, Spoils = Spoils(report),
            Messages = report.Log.ToList(),
            MessageActors = report.MessageActors.Where(a => a.MessageIndex >= 0 && a.MessageIndex < report.Log.Count)
                .Select(a => CopyActor(a)).ToList(),
            Heroes = report.Heroes.Select(h => new ActivityHero
            {
                Id = h.Id, Name = h.Name, ClassId = h.ClassId, Died = h.Died, Covered = h.Died && h.Cause == Homecoming.CoveredTheRetreat,
                ResolveBefore = h.ResolveBefore, ResolveAfter = h.ResolveAfter
            }).ToList()
        });
    }

    /// <summary>All that came home with the party: what it carried, what its gems fetched, what the quest paid.</summary>
    private static List<string> Spoils(HomecomingReport report)
    {
        var sums = new Dictionary<string, int>();
        void Count(string kind, int amount) { if (amount > 0) sums[kind] = (sums.TryGetValue(kind, out int had) ? had : 0) + amount; }
        Count(Currency.Gold, report.GemGold);
        foreach (var kv in report.Loot) Count(kv.Key, kv.Value);
        foreach (var reward in report.Rewards.Where(r => r.Type != "trinket")) Count(reward.Type, reward.Amount);
        var spoils = sums.OrderBy(s => s.Key == Currency.Gold ? 0 : 1).ThenBy(s => s.Key, System.StringComparer.Ordinal).Select(s => $"{s.Key}:{s.Value}")
            .Concat(report.Trinkets.Select(t => "trinket:" + t)).ToList();
        return spoils.Count > 0 ? spoils : null;
    }
}

public sealed class ActivityWeek
{
    public int Week;
    public List<string> Town = new();
    /// <summary>Actor snapshots keyed to Town's append-only message indices; older records have none.</summary>
    public List<ActivityTownActor> TownActors = new();
    public List<ActivityBuildingUpgrade> BuildingUpgrades = new();
    public List<ActivityRaid> Raids = new();
}

public sealed class ActivityTownActor
{
    public int MessageIndex;
    /// <summary>Nobody for an entry about the Hamlet itself.</summary>
    public string HeroId, HeroName, HeroClass;
    public ActivityEntryKind Kind;
    /// <summary>DD1's sentence for the entry and the words that go into it (<see cref="CaretakerWords"/>); none in older records.</summary>
    public string Story;
    public List<string> Words;
}

/// <summary>What an entry is about: DD1 has a backdrop for each.</summary>
public enum ActivityEntryKind { HeroActivity, LevelUp, TownEvent, Shrieker, Region, Mountain, Note }

public sealed class ActivityBuildingUpgrade
{
    public int MessageIndex, Percent;
    public string Building, Tree, Code;
    /// <summary>Burnt down instead of built.</summary>
    public bool Lost;
}

public sealed class ActivityRaid
{
    public string Quest, Region, Result;
    /// <summary>DD1's sentence for it and the words that go into it (<see cref="CaretakerWords"/>); none in older records, whose Messages tell everything.</summary>
    public string Story;
    public List<string> Words;
    /// <summary>What the party brought home: "gold:5763", "bust:4", "trinket:…".</summary>
    public List<string> Spoils;
    public List<ActivityHero> Heroes = new();
    public List<string> Messages = new();
    public List<ActivityTownActor> MessageActors = new();
}

public sealed class ActivityHero
{
    public string Id, Name, ClassId;
    public bool Died;
    /// <summary>They stayed behind so that the others got away.</summary>
    public bool Covered;
    public int ResolveBefore, ResolveAfter;
}
