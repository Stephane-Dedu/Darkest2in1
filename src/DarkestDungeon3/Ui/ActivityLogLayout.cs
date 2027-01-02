using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using DarkestDungeon3.Core.Campaign;

namespace DarkestDungeon3.Ui;

/// <summary>Measured DD1 week entries. Rendering can visit only the rows intersecting the scroll viewport.</summary>
internal sealed class ActivityLogLayout
{
    public const float Width = 600, ViewWidth = 620, ViewHeight = 550;
    public enum Kind { Week, Town, Raid }
    public sealed class Row
    {
        public Kind Type;
        public string Text;
        public ActivityRaid Raid;
        public ActivityTownActor Actor;
        public ActivityBuildingUpgrade Building;
        public float Y, Height, NameHeight;
        /// <summary>A face, a building or a sign stands left of the text.</summary>
        public bool HasPicture => Building != null || Actor is { } a && (a.HeroClass != null || a.Kind is ActivityEntryKind.Shrieker or ActivityEntryKind.Mountain);
    }

    public List<Row> Rows { get; } = new();
    public float Height { get; private set; }

    /// <param name="raidText">The caretaker's words for a party, and <paramref name="entryText"/> for anything else; null where the journal's plain line must do.</param>
    public static ActivityLogLayout Build(IEnumerable<ActivityWeek> weeks, Func<string, float, float> measure, Func<string, string> regionName = null,
        Func<ActivityBuildingUpgrade, string> buildingText = null, Func<ActivityRaid, string> raidText = null, Func<ActivityTownActor, string> entryText = null)
    {
        var layout = new ActivityLogLayout { _measure = measure, _regionName = regionName, _raidText = raidText, _entryText = entryText };
        foreach (var week in (weeks ?? Enumerable.Empty<ActivityWeek>()).OrderByDescending(w => w.Week))
        {
            if (week.Town.Count == 0 && week.Raids.Count == 0) continue;
            layout.Add(new Row { Type = Kind.Week, Text = $"Week {week.Week}", Height = 123 });
            // DD1 shows the return, the Hamlet's activities, then the departure for this week.
            foreach (var raid in week.Raids.Where(r => r.Result != "embark").Reverse()) layout.Party(raid);
            var actors = week.TownActors.GroupBy(a => a.MessageIndex).ToDictionary(g => g.Key, g => g.Last());
            var upgrades = week.BuildingUpgrades.GroupBy(b => b.MessageIndex).ToDictionary(g => g.Key, g => g.Last());
            var rested = new List<string>();
            for (int i = 0; i < week.Town.Count; i++)
            {
                if (CaretakerWords.Resting(week.Town[i]) is { } idle) { rested.Add(idle); continue; }
                upgrades.TryGetValue(i, out var upgrade);
                layout.Message(upgrade != null && buildingText != null ? buildingText(upgrade) : week.Town[i],
                    actors.TryGetValue(i, out var actor) ? actor : null, upgrade);
            }
            if (rested.Count > 0) layout.Message("Rested in the Hamlet: " + string.Join(", ", rested) + ".");
            foreach (var raid in week.Raids.Where(r => r.Result == "embark").Reverse()) layout.Party(raid);
        }
        return layout;
    }

    private void Add(Row row)
    {
        row.Y = Height;
        Rows.Add(row);
        Height += row.Height + 20; // activity_log_entry_layout.vertical_spacing
    }

    private Func<string, float, float> _measure;
    private Func<string, string> _regionName;
    private Func<ActivityRaid, string> _raidText;
    private Func<ActivityTownActor, string> _entryText;

    private void Message(string text, ActivityTownActor actor = null, ActivityBuildingUpgrade building = null)
    {
        text = _entryText?.Invoke(actor) ?? text;
        var row = new Row { Type = Kind.Town, Text = text, Actor = actor, Building = building };
        row.Height = Math.Max(120, _measure(text, row.HasPicture ? 440 : Width - 50) + 32);
        Add(row);
    }

    /// <summary>What became of a building, in DD1's words (<paramref name="text"/> is its string table): raised, or an upgrade of it burnt down.</summary>
    public static string BuildingText(ActivityBuildingUpgrade upgrade, Func<string, string> text)
    {
        string line = upgrade.Lost ? text("str_town_event_upgrade_destroyed_per_upgrade") ?? "%s upgrade destroyed"
            : text("str_building_upgraded_to_percent") ?? "%s has been leveled up to %d%%";
        string name = text(upgrade.Lost ? "upgrade_tree_name_" + upgrade.Tree : "town_name_" + upgrade.Building) ?? upgrade.Building.Replace('_', ' ');
        return Regex.Replace(line, @"\{[^}]*\}", "").Replace("%s", name).Replace("%d", upgrade.Percent.ToString()).Replace("%%", "%");
    }

    private void Party(ActivityRaid raid)
    {
        string text = _raidText?.Invoke(raid) ?? Plain(raid);
        float nameHeight = raid.Heroes.Take(4).Select(h => _measure(h.Name ?? "", 130)).DefaultIfEmpty(0).Max();
        Add(new Row { Type = Kind.Raid, Raid = raid, Text = text, NameHeight = nameHeight,
            Height = (raid.Result == "embark" ? 0 : 60) + 125 + nameHeight + _measure(text, Width - 50) + 16 });
        var actors = raid.MessageActors.GroupBy(a => a.MessageIndex).ToDictionary(g => g.Key, g => g.Last());
        var bare = new List<string>();      // what nobody in particular did stands together
        for (int i = 0; i < raid.Messages.Count; i++)
        {
            if (!actors.TryGetValue(i, out var actor)) { if (raid.Story == null) bare.Add(raid.Messages[i]); continue; }
            if (bare.Count > 0) { Message(string.Join("\n", bare)); bare.Clear(); }
            Message(raid.Messages[i], actor);
        }
        if (bare.Count > 0) Message(string.Join("\n", bare));
    }

    /// <summary>A raid as the log told it until 2 January 2027.</summary>
    private string Plain(ActivityRaid raid)
    {
        string quest = raid.Quest ?? "", suffix = " in " + raid.Region;
        if (quest.EndsWith(suffix, StringComparison.Ordinal) && _regionName != null)
            quest = quest.Substring(0, quest.Length - suffix.Length) + " in " + _regionName(raid.Region);
        return (raid.Result == "embark" ? "Embarked: " : raid.Result == "complete" ? "Quest complete: " : raid.Result == "defeat" ? "Party lost: " : "Retreated: ") + quest;
    }

    public IEnumerable<Row> Visible(float top, float height)
    {
        int low = 0, high = Rows.Count;
        while (low < high)
        {
            int mid = (low + high) / 2;
            if (Rows[mid].Y + Rows[mid].Height <= top) low = mid + 1; else high = mid;
        }
        for (int i = low; i < Rows.Count && Rows[i].Y < top + height; i++) yield return Rows[i];
    }
}
