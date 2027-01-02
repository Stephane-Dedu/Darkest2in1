using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Ui;
using Xunit;

namespace DarkestDungeon3.Ui.Tests;

public class ActivityLogLayoutTests
{
    private static float Measure(string text, float width) => MathF.Max(22, MathF.Ceiling((text?.Length ?? 0) * 11 / width) * 22);

    [Fact]
    public void WeekOrderMatchesDd1ReturnTownThenEmbarkAndSkipsEmptyWeeks()
    {
        var first = new ActivityWeek { Week = 0, Town = { "Older week" } };
        var current = new ActivityWeek
        {
            Week = 2, Town = { "Town outcome" },
            Raids = { new() { Result = "embark", Quest = "short explore in dd2_sprawl", Region = "dd2_sprawl" }, new() { Result = "complete", Quest = "short explore in dd2_sprawl", Region = "dd2_sprawl", Messages = { "Reward: 100 gold" } } }
        };
        var layout = ActivityLogLayout.Build(new[] { first, new ActivityWeek { Week = 1 }, current }, Measure, _ => "The Sprawl");
        Assert.Equal(new[] { "Week 2", "Quest complete: short explore in The Sprawl", "Reward: 100 gold", "Town outcome", "Embarked: short explore in The Sprawl", "Week 0", "Older week" }, layout.Rows.Select(r => r.Text));
        Assert.Equal(new[] { ActivityLogLayout.Kind.Week, ActivityLogLayout.Kind.Raid, ActivityLogLayout.Kind.Town, ActivityLogLayout.Kind.Town, ActivityLogLayout.Kind.Raid, ActivityLogLayout.Kind.Week, ActivityLogLayout.Kind.Town }, layout.Rows.Select(r => r.Type));
    }

    [Fact]
    public void LongTextAndSavedNamesIncreaseHeightWithoutOverlappingFollowingRows()
    {
        var raid = new ActivityRaid { Result = "retreat", Quest = new string('Q', 300), Heroes = { new() { Name = new string('N', 80) } } };
        var layout = ActivityLogLayout.Build(new[] { new ActivityWeek { Week = 6, Town = { new string('T', 600) }, Raids = { raid } } }, Measure);
        var party = layout.Rows.Single(r => r.Type == ActivityLogLayout.Kind.Raid);
        Assert.True(party.NameHeight > 22);
        Assert.True(party.Height >= 60 + 125 + party.NameHeight + Measure(party.Text, 550) + 16);
        Assert.True(layout.Rows.Single(r => r.Type == ActivityLogLayout.Kind.Town).Height > 120);
        for (int i = 1; i < layout.Rows.Count; i++) Assert.Equal(layout.Rows[i - 1].Y + layout.Rows[i - 1].Height + 20, layout.Rows[i].Y);
        Assert.Equal(layout.Rows.Last().Y + layout.Rows.Last().Height + 20, layout.Height);
    }

    [Fact]
    public void ThousandWeekHistoryOnlyExposesVisibleRowsAndCanReachTheOldestEntry()
    {
        var weeks = Enumerable.Range(0, 1000).Select(w => new ActivityWeek { Week = w, Town = { $"Outcome {w}" } });
        var layout = ActivityLogLayout.Build(weeks, Measure);
        Assert.Equal(2000, layout.Rows.Count);
        Assert.Equal("Week 999", layout.Rows[0].Text);
        var newest = layout.Visible(0, ActivityLogLayout.ViewHeight).ToList();
        Assert.InRange(newest.Count, 1, 6);
        var oldest = layout.Visible(layout.Height - ActivityLogLayout.ViewHeight, ActivityLogLayout.ViewHeight).ToList();
        Assert.InRange(oldest.Count, 1, 6);
        Assert.Equal("Outcome 0", oldest.Last().Text);
        Assert.All(oldest, r => Assert.True(r.Y + r.Height > layout.Height - ActivityLogLayout.ViewHeight && r.Y < layout.Height));
        Assert.Empty(layout.Visible(layout.Height, ActivityLogLayout.ViewHeight));
    }

    [Fact]
    public void NullEmptyAndOpeningHistoriesKeepTheDd1ViewportBounds()
    {
        Assert.Empty(ActivityLogLayout.Build(null, Measure).Rows);
        Assert.Equal(0, ActivityLogLayout.Build(new[] { new ActivityWeek() }, Measure).Height);
        Assert.Equal(620, ActivityLogLayout.ViewWidth);
        Assert.Equal(550, ActivityLogLayout.ViewHeight);
        Assert.True(ActivityLogLayout.Width < ActivityLogLayout.ViewWidth);
        var opening = ActivityLogLayout.Build(new[] { new ActivityWeek { Week = 0, Raids = { new() { Result = "embark", Quest = "Opening raid" } } } }, Measure);
        Assert.Equal("Week 0", opening.Rows[0].Text);
        Assert.All(opening.Visible(0, ActivityLogLayout.ViewHeight), r => Assert.InRange(r.Y, 0, ActivityLogLayout.ViewHeight));
    }

    [Fact]
    public void SavedTownActorsUseDd1PortraitAndTextWidthsWhileLegacyEntriesKeepFullWidth()
    {
        var widths = new List<float>();
        var week = new ActivityWeek
        {
            Town = { "Legacy message", new string('T', 600) },
            TownActors = { new() { MessageIndex = 1, HeroName = "Dismas", HeroClass = "highwayman" } }
        };
        var layout = ActivityLogLayout.Build(new[] { week }, (text, width) => { widths.Add(width); return Measure(text, width); });
        Assert.Equal(new[] { 550f, 440f }, widths);
        var entries = layout.Rows.Where(r => r.Type == ActivityLogLayout.Kind.Town).ToList();
        Assert.Null(entries[0].Actor);
        Assert.Equal("highwayman", entries[1].Actor.HeroClass);
        Assert.Equal("Dismas", entries[1].Actor.HeroName);
        Assert.True(entries[1].Height >= Measure(entries[1].Text, 440) + 32);
        Assert.True(20 + 90 < 135); // portrait clears the text's left edge
        Assert.True(135 + 440 <= ActivityLogLayout.Width);
    }

    [Fact]
    public void LevelUpMetadataStylesTheExistingReturnLineOnceAndDoesNotGuessLegacyActors()
    {
        var raid = new ActivityRaid
        {
            Result = "complete", Quest = "Short quest",
            Messages = { "Reward: 100 gold", "Dismas reached resolve level 1.", "Quest complete." },
            MessageActors = { new() { MessageIndex = 1, HeroId = "a", HeroName = "Dismas", HeroClass = "highwayman", Kind = ActivityEntryKind.LevelUp } }
        };
        var layout = ActivityLogLayout.Build(new[] { new ActivityWeek { Week = 1, Raids = { raid } } }, Measure);
        var level = Assert.Single(layout.Rows, r => r.Actor?.Kind == ActivityEntryKind.LevelUp);
        Assert.Equal("Dismas reached resolve level 1.", level.Text);
        Assert.Equal("a", level.Actor.HeroId);
        Assert.Single(layout.Rows, r => r.Text == level.Text);
        raid.MessageActors.Clear();
        var legacy = ActivityLogLayout.Build(new[] { new ActivityWeek { Raids = { raid } } }, Measure);
        Assert.All(legacy.Rows, r => Assert.Null(r.Actor));
        Assert.Single(legacy.Rows, r => r.Text == string.Join("\n", raid.Messages)); // nobody's lines share one entry
    }

    [Fact]
    public void TheCaretakersSentenceStandsForTheResultsPagesLinesAndTheIdleShareOneEntry()
    {
        var raid = new ActivityRaid
        {
            Result = "complete", Quest = "Short quest", Story = "returned", Messages = { "Brought home 4 bust", "Dismas reached resolve level 1.", "The Shrieker carried off 1 trinket." },
            MessageActors =
            {
                new() { MessageIndex = 1, HeroName = "Dismas", HeroClass = "highwayman", Kind = ActivityEntryKind.LevelUp, Story = "is_now_a" },
                new() { MessageIndex = 2, Kind = ActivityEntryKind.Shrieker },
            }
        };
        var week = new ActivityWeek
        {
            Week = 4, Raids = { raid }, Town = { "Junia rested in the Hamlet: stress 35 → 30.", "Town Event: free abbey.", "Baldwin rested in the Hamlet: stress 5 → 0." },
            TownActors = { new() { MessageIndex = 0, HeroName = "Junia", HeroClass = "vestal" }, new() { MessageIndex = 1, Kind = ActivityEntryKind.TownEvent } }
        };
        var layout = ActivityLogLayout.Build(new[] { week }, Measure, raidText: r => "They " + r.Story, entryText: a => a?.Story == null ? null : a.HeroName + " " + a.Story);
        Assert.Equal(new[] { "Week 4", "They returned", "Dismas is_now_a", "The Shrieker carried off 1 trinket.", "Town Event: free abbey.",
            "Rested in the Hamlet: Junia 35 → 30, Baldwin 5 → 0." }, layout.Rows.Select(r => r.Text));
        Assert.Equal(new[] { false, false, true, true, false, false }, layout.Rows.Select(r => r.HasPicture));
    }

    [Fact]
    public void BuildingCardUsesNativeNamesAndTemplateWithSavedPercentageAndOneMessage()
    {
        var lore = Dd1Lore.Load(Dd1TestInstall.Find());
        var upgrade = new ActivityBuildingUpgrade { MessageIndex = 0, Building = "stage_coach", Tree = "stage_coach.rostersize", Code = "a", Percent = 8 };
        string Format(ActivityBuildingUpgrade b) => ActivityLogLayout.BuildingText(b, lore.Text);
        Assert.Equal("Stage Coach has been leveled up to 8%", Format(upgrade));
        var week = new ActivityWeek { Town = { "Fallback upgrade message" }, BuildingUpgrades = { upgrade } };
        var layout = ActivityLogLayout.Build(new[] { week }, Measure, buildingText: Format);
        var row = Assert.Single(layout.Rows, r => r.Building != null);
        Assert.Equal("Stage Coach has been leveled up to 8%", row.Text);
        Assert.Equal(8, row.Building.Percent);
        Assert.Null(row.Actor);
        Assert.Equal(2, layout.Rows.Count); // week header and the existing purchase entry
        Assert.Equal("Survivalist has been leveled up to 100%", Format(new ActivityBuildingUpgrade { Building = "camping_trainer", Percent = 100 }));
        Assert.Equal("Survivalist has been leveled up to 100%", ActivityLogLayout.BuildingText(new ActivityBuildingUpgrade { Building = "camping_trainer", Percent = 100 }, id => id == "town_name_camping_trainer" ? "Survivalist" : null));
        Assert.DoesNotContain("{", row.Text);
        Assert.DoesNotContain("%%", row.Text);
        // What the brigands burnt down.
        upgrade.Lost = true;
        Assert.Equal("Hero Barracks upgrade destroyed", Format(upgrade));
        Assert.Equal("stage coach upgrade destroyed", ActivityLogLayout.BuildingText(upgrade, _ => null));
    }
}
