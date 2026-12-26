using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Ui;
using UnityEngine;
using Xunit;

namespace DarkestDungeon3.Ui.Tests;

public class LootGridTests : IDisposable
{
    private static readonly CrawlContent Content = CrawlContent.Load(Dd1TestInstall.Find());
    private readonly LootGridUi _grid = new();

    private static void Send(EventType type, float x = 0, float y = 0)
    {
        ItemArt.Cards.Clear();
        Event.current = new Event { type = type, rawType = type, mousePosition = new Vector2(x, y) };
        GUI.enabled = true;
    }

    public void Dispose() { ItemArt.Cards.Clear(); Gui.Tips.Clear(); Gui.Texts.Clear(); GUI.enabled = true; }

    private const float Middle = 1342, Top = 335;

    private static void Click(Rect at) => Send(EventType.MouseUp, at.center.x, at.center.y);
    private static void NextPage() => Click(LootGridUi.Arrow(Middle, Top, previous: false));
    private static void ClickTile(int index, int shown) => Click(LootGridUi.Tile(Middle, Top, index, shown));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void QuestLootBeyondOneRowCanBeReachedAndCollected(bool curio)
    {
        var questDrop = new LootDrop { Type = "quest_item", Id = "holy_relic", Amount = 1 };
        var spoils = new BattleSpoils { LeftBehind = { questDrop } };
        var report = new CurioReport { LeftBehind = { questDrop } };
        for (int i = 0; i < LootGridUi.MostTiles; i++)
        {
            var collected = new LootDrop { Type = "gold", Amount = 1 };
            spoils.Taken.Add(collected);
            report.Loot.Add(collected);
        }
        report.Loot.Add(questDrop);
        int Draw() => curio ? _grid.DrawCurio(report, Middle, Top, Content.Items) : _grid.DrawBattle(spoils, Middle, Top, Content.Items);
        Send(EventType.Repaint); Draw();
        Assert.False(Crawl.CanLeave(curio ? report.LeftBehind : spoils.LeftBehind));
        NextPage(); Draw();
        Send(EventType.Repaint); Draw();
        Assert.Contains(ItemArt.Cards, c => c.Key == questDrop.Key && c.Dim);
        ClickTile(0, 1);
        int waiting = Draw();
        Assert.Equal(0, waiting);
        var state = new ExpeditionState();
        var crawl = new Crawl(state, new CrawlRules(), null, Content);
        var left = curio ? report.LeftBehind : spoils.LeftBehind;
        Assert.True(crawl.TakeLeftBehind(left, waiting, curio ? null : spoils.Taken));
        Assert.True(Crawl.CanLeave(left));
        Assert.Equal(1, state.Pack.Count(questDrop.Key));
    }

    [Fact]
    public void PartialPickupOnLaterPageRetainsClickableRemainderAfterTakenListGrows()
    {
        var spoils = new BattleSpoils();
        for (int i = 0; i < 10; i++) spoils.Taken.Add(new LootDrop { Type = "gold", Amount = 1 });
        var gold = new LootDrop { Type = "gold", Amount = 200 };
        var quest = new LootDrop { Type = "quest_item", Id = "holy_relic", Amount = 1 };
        spoils.LeftBehind.AddRange(new[] { gold, quest });
        var state = new ExpeditionState { RandomCounter = 31 };
        int limit = Content.Items.StackLimit(gold.Key);
        state.Pack.Add(gold.Key, limit - 50);
        for (int i = 0; i < Inventory.Slots - 1; i++) state.Pack.Add("filler" + i, 1);
        var crawl = new Crawl(state, new CrawlRules(), null, Content);
        int Draw() => _grid.DrawBattle(spoils, Middle, Top, Content.Items);
        Send(EventType.Repaint); Draw();
        NextPage(); Assert.Equal(-1, Draw());
        Assert.Equal(EventType.Used, Event.current.type);
        ClickTile(1, 3);                                  // the tenth taken, then the gold, then the relic
        Assert.True(crawl.TakeLeftBehind(spoils.LeftBehind, Draw(), spoils.Taken));
        Assert.Equal(150, gold.Amount);
        Send(EventType.Repaint); Draw();
        Assert.Contains(ItemArt.Cards, c => c.Amount == 150 && c.Dim);
        ClickTile(2, 4);
        int waiting = Draw();
        Assert.Equal(0, waiting);
        Assert.False(crawl.TakeLeftBehind(spoils.LeftBehind, waiting, spoils.Taken));
        Assert.True(crawl.Discard("filler0"));
        Assert.True(crawl.TakeLeftBehind(spoils.LeftBehind, waiting, spoils.Taken));
        Assert.Same(quest, Assert.Single(spoils.LeftBehind));
        Assert.False(Crawl.CanLeave(spoils.LeftBehind));
        Assert.True(crawl.Discard("filler1"));
        ClickTile(3, 4);
        Assert.True(crawl.TakeLeftBehind(spoils.LeftBehind, Draw(), spoils.Taken));
        Assert.True(Crawl.CanLeave(spoils.LeftBehind));
        Assert.Equal(limit + 150, state.Pack.Count(gold.Key));
        Assert.Equal(1, state.Pack.Count(quest.Key));
        Assert.Equal(31, state.RandomCounter);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CurioPageClicksMapToWaitingListNotDisplayIndexIncludingAfterReload(bool reload)
    {
        var report = new CurioReport();
        for (int i = 0; i < 12; i++) report.Loot.Add(new LootDrop { Type = "gold", Amount = i + 1 });
        report.LeftBehind.Add(report.Loot[8]);
        report.LeftBehind.Add(report.Loot[11]);
        if (reload)
        {
            var state = SaveFile.FromJson(new SaveFile { Expedition = new ExpeditionState { PendingCurio = report } }.ToJson()).Expedition;
            var crawl = new Crawl(state, new CrawlRules(), null, Content);
            report = crawl.LastCurio;
        }
        int Draw() => _grid.DrawCurio(report, Middle, Top, Content.Items);
        Send(EventType.Repaint); Draw();
        ClickTile(8, 9);                                  // display index 8 is waiting index 0
        Assert.Equal(0, Draw());
        NextPage(); Draw();
        ClickTile(2, 3);                                  // display index 11 is waiting index 1
        Assert.Equal(1, Draw());
        ClickTile(1, 3);                                  // collected display index 10
        Assert.Equal(-1, Draw());
    }

    [Fact]
    public void PagesClampAfterRemovalAndResetForANewReportWithoutChangingReportData()
    {
        var spoils = new BattleSpoils();
        for (int i = 0; i < 19; i++) spoils.LeftBehind.Add(new LootDrop { Type = "gold", Amount = i + 1 });
        int Draw(BattleSpoils report) => _grid.DrawBattle(report, Middle, Top, Content.Items);
        string before = new SaveFile { Expedition = new ExpeditionState { PendingSpoils = spoils } }.ToJson();
        Send(EventType.Repaint); Draw(spoils);
        NextPage(); Draw(spoils);
        NextPage(); Draw(spoils);
        Send(EventType.Repaint); Draw(spoils);
        Assert.Equal(19, Assert.Single(ItemArt.Cards).Amount);
        Assert.Equal(before, new SaveFile { Expedition = new ExpeditionState { PendingSpoils = spoils } }.ToJson());
        spoils.LeftBehind.RemoveAt(18);
        Send(EventType.Repaint); Draw(spoils);
        Assert.Equal(10, ItemArt.Cards[0].Amount); // former page 3 clamps to page 2
        Click(LootGridUi.Arrow(Middle, Top, previous: true)); Draw(spoils);
        Send(EventType.Repaint); Draw(spoils);
        Assert.Equal(1, ItemArt.Cards[0].Amount);
        NextPage(); Draw(spoils);
        var next = new BattleSpoils();
        next.LeftBehind.AddRange(spoils.LeftBehind);
        Send(EventType.Repaint); Draw(next);
        Assert.Equal(1, ItemArt.Cards[0].Amount);
    }

    [Fact]
    public void DisabledPageCannotNavigateOrPickUpAndASingleTileLiesInTheMiddle()
    {
        var spoils = new BattleSpoils();
        for (int i = 0; i < 11; i++) spoils.LeftBehind.Add(new LootDrop { Type = "gold", Amount = i + 1 });
        Send(EventType.Repaint); _grid.DrawBattle(spoils, Middle, Top, Content.Items);
        NextPage(); GUI.enabled = false;
        Assert.Equal(-1, _grid.DrawBattle(spoils, Middle, Top, Content.Items));
        Send(EventType.Repaint); _grid.DrawBattle(spoils, Middle, Top, Content.Items);
        Assert.Equal(1, ItemArt.Cards[0].Amount);
        var small = new BattleSpoils { LeftBehind = { new LootDrop { Type = "gold", Amount = 25 } } };
        Send(EventType.Repaint); _grid.DrawBattle(small, Middle, Top, Content.Items);
        var card = Assert.Single(ItemArt.Cards);
        Assert.Equal(Middle, card.Rect.center.x); Assert.Equal(Top, card.Rect.y);
        ClickTile(0, 1); GUI.enabled = false;
        Assert.Equal(-1, _grid.DrawBattle(small, Middle, Top, Content.Items));
    }

    [Fact]
    public void NineTilesStayOnTheScreenBesideTheParty()
    {
        Assert.True(LootGridUi.Tile(Middle, Top, 0, LootGridUi.MostTiles).x > 900);
        Assert.True(LootGridUi.Arrow(Middle, Top, previous: false).xMax < 1920);
        for (int i = 1; i < LootGridUi.MostTiles; i++)
            Assert.True(LootGridUi.Tile(Middle, Top, i, 9).x >= LootGridUi.Tile(Middle, Top, i - 1, 9).xMax);
    }
}
