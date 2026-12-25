using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using HarmonyLib;
using UnityEngine;

namespace DarkestDungeon3.Ui;

// Unsaved QA fixture: walk the generated Sprawl map to its first reachable hall curio and use it through the real
// crawl UI. Synthetic IMGUI events go through UiRoot's ordinary pass, so the 3D relief hit test, the curio panel,
// the pack's drag source and the relief's drop target all run unchanged.
internal static partial class CrawlSceneryCheck
{
    // A nested holder initializes on first use: the main file's ViewChecking initializer runs before this
    // file's static fields, so a plain field would still read false there.
    private static class CurioRouteFlag { internal static readonly bool On = Environment.GetCommandLineArgs().Contains("-dd3-expedition-curio-check"); }
    internal static bool CurioRouteChecking => CurioRouteFlag.On;
    private static Queue<int> _curioRoute;
    private static int _curioHall = -1, _curioTile = -1, _curioCounterBefore, _torchBefore;
    private static string _curioId, _curioItem, _curioHero;
    private static float _stressBefore;
    private static string _traitBefore;
    private static Vector2 _opaque, _padding;
    private static bool _steppedForward;
    private static Event _pendingInput;
    private static int _pressFrame;
    private static readonly System.Reflection.FieldInfo CrawlScreen = AccessTools.Field(typeof(UiRoot), "_crawl");
    private static readonly System.Reflection.FieldInfo CurioPanel = AccessTools.Field(typeof(CrawlUi), "_curioPanel");
    private static readonly System.Reflection.FieldInfo InventoryTab = AccessTools.Field(typeof(CrawlUi), "_inventoryTab");
    private static readonly System.Reflection.MethodInfo PackCell = AccessTools.Method(typeof(CrawlUi), "PackCell");

    /// <summary>UiRoot asks once per repaint; a queued fixture event gets its own full UI pass first.</summary>
    internal static Event TakeCrawlInput(Event current)
    {
        if (_pendingInput == null || current.type != EventType.Repaint || !OwnsSession || Driver.Instance?.Phase != Phase.Crawling) return null;
        var e = _pendingInput;
        _pendingInput = null;
        return e;
    }

    private static void Queue(EventType type, Vector2 at) =>
        _pendingInput = new Event { type = type, button = 0, mousePosition = at, delta = type == EventType.MouseDrag ? new Vector2(1, 0) : Vector2.zero };

    private static bool PanelOpen(Driver d)
    {
        string expected = CrawlInventoryInput.CurioPanelKey(d.Crawl);
        if (expected == null) return false;
        // The plugin host uses HideAndDontSave, so FindObjectOfType cannot discover this live UI root.
        var screen = CurrentCrawlUi();
        return screen != null && (string)CurioPanel.GetValue(screen) == expected;
    }

    private static CrawlUi CurrentCrawlUi()
    {
        var host = Driver.Instance;
        var root = host == null ? null : host.GetComponent<UiRoot>();
        return root == null ? null : (CrawlUi)CrawlScreen.GetValue(root);
    }

    // Rooms to select, ending with the room beyond the hall that holds the nearest untouched curio. No room fight or
    // hall fight lies on the way, so the route reaches the curio without a different encounter first.
    private static Queue<int> CurioRoute(DungeonMap map, int start, out int hall)
    {
        var parents = new Dictionary<int, int> { [start] = -1 };
        var todo = new Queue<int>();
        todo.Enqueue(start);
        while (todo.Count > 0)
        {
            int room = todo.Dequeue();
            foreach (int id in map.Room(room).CorridorIds)
            {
                var corridor = map.Corridor(id);
                int next = corridor.Other(room);
                if (map.Room(next).IsSecret) continue;
                for (int i = 0; i < corridor.Tiles.Count; i++)
                {
                    var tile = corridor.Tiles[room == corridor.RoomA ? i : corridor.Tiles.Count - 1 - i];
                    if (tile.Content == HallContent.Battle && !tile.Resolved) break;
                    if (tile.Content != HallContent.Curio || tile.Resolved) continue;
                    var path = new Stack<int>();
                    path.Push(next);
                    for (int at = room; at != start; at = parents[at]) path.Push(at);
                    hall = id;
                    return new Queue<int>(path);
                }
                if (parents.ContainsKey(next) || map.Room(next).HasBattle && !map.Room(next).Cleared ||
                    corridor.Tiles.Any(t => t.Content == HallContent.Battle && !t.Resolved)) continue;
                parents[next] = room;
                todo.Enqueue(next);
            }
        }
        throw new InvalidOperationException("No unobstructed route to a generated hall curio");
    }

    private static void HeroState(Driver d, string heroId, out float stress, out string trait)
    {
        var actor = Dd2Api.Actor(d.Party.Guid(heroId));
        Require(actor != null, "Investigating hero has no native actor");
        stress = actor.Stress;
        trait = Dd1Stress.Trait(actor);
    }

    private static void CheckGeneratedCurio(Driver d)
    {
        var exp = d.Expedition;
        var view = ExpeditionViewStage.Instance;
        if (d.Phase == Phase.Fighting) throw new InvalidOperationException("An encounter interrupted the curio route");
        if (_step >= 373 && _step <= 388 && _pendingInput != null) return;  // wait for the UI pass to take the event
        switch (_step)
        {
            case 1:
                if (!ViewReady(d) || !view.HasGates(exp) || !NativeCurioArt.Ready) return;
                _curioRoute = CurioRoute(exp.Map, exp.RoomId, out _curioHall);
                CurioCapture("curio-expedition-start");
                Advance($"generated-curio-route-{string.Join("-", _curioRoute)}-hall-{_curioHall}", d, 370, .5f);
                break;
            case 370:
                if (!ViewReady(d) || view.IsCrossing(exp) || !view.HasGates(exp)) return;
                _nextRoom = _curioRoute.Dequeue();
                d.SelectMapRoom(_nextRoom);
                Require(view.IsCrossing(exp), "Selected room exit did not open");
                Advance("depart-room", d, 371, .5f);
                break;
            case 371:
                if (!ViewReady(d) || view.IsCrossing(exp)) return;
                Require(!exp.InRoom && exp.HeadingRoomId == _nextRoom, "Wrong generated corridor");
                if (exp.CorridorId == _curioHall && d.Crawl.CurioHere is { } found)
                {
                    _curioId = found;
                    _curioTile = exp.TileIndex;
                    Require(NativeCurioArt.TryGet(found, false, out _, out _) && NativeCurioArt.TryGet(found, true, out _, out _),
                        "Generated curio has no registered closed and used paintings: " + found);
                    _curioItem = new[] { Supply.Torch, Supply.Shovel, Supply.Food }
                        .FirstOrDefault(item => exp.Pack.Count(item) > 0 && Session.Current.Content.Curios.UsefulItems(found).Contains(item));
                    Require(_curioItem != null, "The fixture pack holds no useful item for " + found);
                    Advance($"arrived-{found}-tile-{_curioTile}-item-{_curioItem}", d, 373, .8f);
                    break;
                }
                if (d.Crawl.IsBlocked)
                {
                    if (d.Crawl.CurrentTile.Content == HallContent.Obstacle) d.ClearObstacle();
                    else if (d.Crawl.CurrentTile.Content == HallContent.Trap) d.DisarmTrap();
                    else throw new InvalidOperationException("Unexpected blocking encounter on the curio route");
                    return;
                }
                if (d.Crawl.CanEnterDoor(_nextRoom))
                {
                    Require(exp.CorridorId != _curioHall, "Walked past the generated curio");
                    Advance("at-threshold", d, 372, .6f);
                    break;
                }
                int before = exp.TileIndex;
                d.Step(true);
                if (exp.TileIndex != before) Advance("ordinary-hall-step", d, 371, d.StepAnimationSeconds + .15f);
                break;
            case 372:
                Require(d.EnterDoor(_nextRoom), "Generated room refused its door");
                Advance("enter-room", d, 370, .6f);
                break;
            case 373:
                if (!ViewReady(d) || view.IsCrossing(exp) || !view.ProbeCurio(_curioTile, _curioId, false, out _opaque, out _padding)) return;
                _curioHero = d.SelectedHeroId;
                Require(_curioHero != null && d.Party.Alive.Contains(_curioHero), "No selected living hero");
                HeroState(d, _curioHero, out _stressBefore, out _traitBefore);
                _torchBefore = exp.Pack.Count(_curioItem);
                _curioCounterBefore = exp.RandomCounter;
                CurioCapture("curio-closed");
                Queue(EventType.MouseDown, _padding);
                _pressFrame = Time.frameCount;
                Advance($"relief-padding {_padding.x:0},{_padding.y:0}; opaque {_opaque.x:0},{_opaque.y:0}", d, 374, .3f);
                break;
            case 374:
                Require(view.LastHitFrame(_curioTile) < _pressFrame, "Transparent padding passed the relief alpha test");
                Queue(EventType.MouseUp, _padding);
                Advance("padding-release", d, 375, .3f);
                break;
            case 375:
                Require(!PanelOpen(d), "Transparent relief padding opened the curio");
                Queue(EventType.MouseDown, _opaque);
                _pressFrame = Time.frameCount;
                Advance("relief-press", d, 376, .3f);
                break;
            case 376:
                Require(view.LastHitFrame(_curioTile) >= _pressFrame, "The press on a painted point missed the projected relief hit test");
                Queue(EventType.MouseUp, _opaque);
                Advance("relief-release", d, 377, .3f);
                break;
            case 377:
                CurioCapture("curio-relief-clicked");
                Require(PanelOpen(d), "A click on the projected relief did not open its curio panel");
                Advance("curio-panel-open", d, 378, 1.5f);   // the inspection camera eases in
                break;
            case 378:
            {
                if (!ViewReady(d) || !view.ProbeCurio(_curioTile, _curioId, false, out _opaque, out _)) return;
                CurioCapture("curio-panel");
                // The pack is intentionally behind DD1's inventory tab; visit the real tab before dragging.
                _padding = new Vector2(1656, 1017); // center of DrawHud's bagTab rect
                Queue(EventType.MouseDown, _padding);
                Advance("inventory-tab-press", d, 389, .3f);
                break;
            }
            case 389:
                Queue(EventType.MouseUp, _padding);
                Advance("inventory-tab-release", d, 390, .3f);
                break;
            case 390:
            {
                var screen = CurrentCrawlUi();
                Require(screen != null && (bool)InventoryTab.GetValue(screen), "The inventory tab did not open");
                CurioCapture("curio-inventory");
                var stack = exp.Pack.Arrange(Session.Current.Content.Items).FirstOrDefault(st => st.Key == _curioItem && st.Slot < Inventory.Slots);
                Require(stack != null, "Useful item is not on the first pack page");
                var cell = (Rect)PackCell.Invoke(null, new object[] { stack.Slot });
                _padding = cell.center;   // reused as the drag origin
                Queue(EventType.MouseDown, _padding);
                Advance($"pack-press slot {stack.Slot}; inspected relief {_opaque.x:0},{_opaque.y:0}", d, 379, .3f);
                break;
            }
            case 379:
                Queue(EventType.MouseDrag, Vector2.Lerp(_padding, _opaque, .5f));
                Advance("pack-drag", d, 380, .3f);
                break;
            case 380:
                Require(Drag.Payload is PackStack { Key: var key } && key == _curioItem, "The item did not lift from the pack");
                Queue(EventType.MouseDrag, _opaque);
                Advance("drag-over-relief", d, 381, .3f);
                break;
            case 381:
                Queue(EventType.MouseUp, _opaque);
                Advance("drop-on-relief", d, 382, .3f);
                break;
            case 382:
            {
                var report = d.Crawl.LastCurio;
                Require(report != null && report.CurioId == _curioId && report.ItemUsed == _curioItem && report.HeroId == _curioHero,
                    "Dropping the item on the relief did not investigate with it");
                Require(exp.Pack.Count(_curioItem) == _torchBefore - 1, "The item was not consumed exactly once");
                Require(d.Crawl.CurrentTile.Resolved && d.Crawl.CurioHere == null && !Drag.Active, "Curio or drag state did not settle");
                HeroState(d, _curioHero, out float stress, out string trait);
                Plugin.Log.LogInfo($"[expedition curio] RESULT {_curioId} with {_curioItem}: {report.OutcomeType}; effects {string.Join(",", report.Effects)}; " +
                    $"hero {_curioHero} stress {_stressBefore:0.##}->{stress:0.##}, trait {_traitBefore ?? "none"}->{trait ?? "none"}; RNG {_curioCounterBefore}->{exp.RandomCounter}; {report.Text}");
                Require(exp.RandomCounter > _curioCounterBefore, "Item resolution did not use the expedition RNG");
                if (report.OutcomeType == "Effect" && report.Effects.Any(e => e.StartsWith("Stress", StringComparison.Ordinal)))
                    Require(stress > _stressBefore || trait != _traitBefore, "A stress effect left the hero's stress and resolve unchanged");
                Advance("curio-resolved", d, 383, 1f);
                break;
            }
            case 383:
                CurioCapture("curio-result");
                d.DismissCurio(d.Crawl.LastCurio);
                Require(d.Crawl.LastCurio == null, "Curio report did not close");
                Advance("report-dismissed", d, 384, 1f);
                break;
            case 384:
            {
                if (!ViewReady(d) || !view.ProbeCurio(_curioTile, _curioId, true, out _, out _)) return;
                Require(!view.ProbeCurio(_curioTile, _curioId, false, out _, out _), "Closed painting still drawn after use");
                CurioCapture("curio-used");
                int usedTile = exp.TileIndex;
                d.Step(true);
                _steppedForward = exp.TileIndex != usedTile;
                if (!_steppedForward) d.Step(false);
                Require(exp.TileIndex != usedTile, "Could not step away from the used curio");
                Advance("leave-used-curio", d, 385, d.StepAnimationSeconds + .3f);
                break;
            }
            case 385:
                if (!ViewReady(d) || view.IsCrossing(exp)) return;
                d.Step(!_steppedForward);
                Require(exp.TileIndex == _curioTile, "Did not return to the used curio");
                Advance("revisit-used-curio", d, 386, d.StepAnimationSeconds + .5f);
                break;
            case 386:
                if (!ViewReady(d) || !view.ProbeCurio(_curioTile, _curioId, true, out _opaque, out _)) return;
                Require(d.Crawl.CurrentTile.Resolved && d.Crawl.CurioHere == null, "Revisited curio is active again");
                Queue(EventType.MouseDown, _opaque);
                Advance("used-press", d, 387, .3f);
                break;
            case 387:
                Queue(EventType.MouseUp, _opaque);
                Advance("used-release", d, 388, .3f);
                break;
            case 388:
                CurioCapture("curio-revisit");
                Require(!PanelOpen(d) && d.Crawl.LastCurio == null && exp.Pack.Count(_curioItem) == _torchBefore - 1,
                    "The used curio reopened or consumed another item");
                _done = true;
                Plugin.Log.LogInfo($"[expedition curio] PASS generated {_curioId} in hall {_curioHall} tile {_curioTile}: padding ignored, " +
                    $"relief click opened the panel, {_curioItem} dragged from the pack onto the inspected relief, used art and inactive revisit; unsaved fixture");
                break;
        }
    }
}
