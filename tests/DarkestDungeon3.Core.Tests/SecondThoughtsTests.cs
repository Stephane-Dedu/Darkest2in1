using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

/// <summary>DD1's one question before the provisioner opens.</summary>
public class SecondThoughtsTests
{
    private static readonly Dd1Install Install = Dd1TestInstall.Find();
    private static readonly QuestGoals Goals = QuestGoals.Load(Install);
    private static readonly Dd1Lore Lore = Dd1Lore.Load(Install);

    private static List<HeroRecord> Party(int heroes, int talismans = 0) => Enumerable.Range(0, heroes).Select(i =>
    {
        var hero = new HeroRecord { Id = "h" + i };
        if (i < talismans) hero.Trinkets.Add(Talismans.Id);
        return hero;
    }).ToList();

    private static QuestOffer Quest(string plot, string dungeon = "dd2_city") => Goals.Plot.FirstOrDefault(p => p.Id == plot) is { } story
        ? new QuestOffer { Id = plot, Dungeon = story.Dungeon, IsPlot = true, PlotId = plot, CanRetreat = story.CanRetreat, RetreatKillCount = story.RetreatKillCount }
        : new QuestOffer { Id = "q", Dungeon = dungeon, Type = "explore" };

    private static string Ask(QuestOffer quest, List<HeroRecord> party, bool couldBringMore = false, params QuestOffer[] others) =>
        SecondThoughts.About(quest, party, Goals.Plot.FirstOrDefault(p => p.Id == quest.PlotId), others.Append(quest), id => Lore.Text(id), id => "Talisman of the Flame", _ => couldBringMore);

    [Fact]
    public void NobodyIsAskedForNothing() => Assert.Null(Ask(Quest(null), Party(4)));

    [Fact]
    public void TheSecondQuestAsksForItsTalismans()
    {
        string plot = "plot_darkest_dungeon_2";
        Assert.StartsWith("You should equip the following trinkets", Ask(Quest(plot), Party(4)));
        Assert.EndsWith("\nTalisman of the Flame x 3", Ask(Quest(plot), Party(4, talismans: 2)));
        Assert.Contains("Someone must sacrifice themselves", Ask(Quest(plot), Party(4, talismans: 3)));
        Assert.Contains("Someone must sacrifice themselves", Ask(Quest("plot_darkest_dungeon_1"), Party(4)));
    }

    [Fact]
    public void ThereIsNoWayBackFromTheLast() => Assert.StartsWith("You can not retreat from this quest", Ask(Quest("plot_darkest_dungeon_4"), Party(4)));

    [Fact]
    public void TheGravestReasonComesFirst()
    {
        Assert.StartsWith("Grave danger awaits", Ask(Quest(null), Party(3), couldBringMore: true));
        Assert.StartsWith("Some of your heroes do not have", Ask(Quest(null), Party(4), couldBringMore: true));
        var raid = new QuestOffer { Id = "raid", IsPlot = true, PlotId = "plot_town_invasion_0", Dungeon = "town" };
        Assert.StartsWith("By ignoring the Brigand Incursion", Ask(Quest(null), Party(3), false, raid));
        Assert.StartsWith("You must battle the merciless Brigands", Ask(raid, Party(4)));
    }
}
