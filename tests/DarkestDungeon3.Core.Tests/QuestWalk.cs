using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;

namespace DarkestDungeon3.Core.Tests;

/// <summary>
/// A party that walks a whole quest by the crawl's rules, the nearest unvisited room next, and wins every fight. It counts
/// what a player meets on the way: hungry stops, fights and everything that ends up in the pack.
/// </summary>
internal sealed class QuestWalk
{
    public readonly List<int> HungryInRoom = new();   // how many rooms the party had reached at each hungry stop
    public int Rooms, Fights, Ambushes, Traps;
    public readonly Dictionary<string, int> Loot = new();

    private readonly Crawl _crawl;
    private readonly float _torchBelow;
    private readonly ItemCatalog _values;
    private ExpeditionState State => _crawl.State;

    /// <param name="torchBelow">A new torch is lit once the light falls below this.</param>
    /// <param name="values">Given, a full pack gives up its poorest stack for a find that is worth more. Without it the
    /// find stays behind.</param>
    public QuestWalk(Crawl crawl, float torchBelow = 50f, ItemCatalog values = null)
    {
        _crawl = crawl;
        _torchBelow = torchBelow;
        _values = values;
    }

    public int Hungry => HungryInRoom.Count;
    public int Gold => Loot.TryGetValue(Currency.Gold, out int gold) ? gold : 0;

    /// <summary>Walks until the quest is complete, or until every room has been seen.</summary>
    public QuestWalk Play(bool everything = false)
    {
        Take(_crawl.Begin());
        for (int walks = 0; walks < 200 && !State.Ended; walks++)
        {
            if (State.QuestComplete && !everything) break;
            int next = NextRoom();
            if (next < 0) break;
            Take(_crawl.Travel(next));
            while (!State.InRoom)
            {
                var doors = _crawl.EnterDoor(next);
                if (doors.Any(e => e.Type == CrawlEventType.EnteredRoom)) { Rooms++; Take(doors); break; }
                Take(_crawl.Step(forward: true));
            }
        }
        return this;
    }

    /// <summary>The first step on the shortest way to a room the party has not seen.</summary>
    private int NextRoom()
    {
        var from = new Dictionary<int, int> { [State.RoomId] = -1 };
        var queue = new Queue<int>(new[] { State.RoomId });
        while (queue.Count > 0)
        {
            int room = queue.Dequeue();
            if (!State.Map.Room(room).Visited)
            {
                while (from[room] != State.RoomId) room = from[room];
                return room;
            }
            foreach (int next in State.Map.Neighbours(room))
                if (!from.ContainsKey(next)) { from[next] = room; queue.Enqueue(next); }
        }
        return -1;
    }

    private void Take(List<CrawlEvent> events)
    {
        foreach (var e in events)
            switch (e.Type)
            {
                case CrawlEventType.Hunger:
                    HungryInRoom.Add(Rooms);
                    Take(_crawl.AnswerHunger(_crawl.CanEat));
                    break;
                case CrawlEventType.Battle or CrawlEventType.Ambush:
                    if (e.Type == CrawlEventType.Ambush) Ambushes++;
                    Fights++;
                    var after = _crawl.ResolveBattle();
                    Keep(_crawl.LastSpoils?.Taken);
                    Keep(_crawl.LastSpoils?.LeftBehind);
                    MakeRoom(_crawl.LastSpoils?.LeftBehind);
                    _crawl.LastSpoils?.LeftBehind.Clear();
                    _crawl.DismissSpoils(_crawl.LastSpoils);
                    Take(after);
                    break;
                case CrawlEventType.Trap:
                    Take(_crawl.DisarmTrap(State.Party[0]));
                    break;
                case CrawlEventType.TrapSprung or CrawlEventType.TrapDisarmed:
                    Traps++;
                    break;
                case CrawlEventType.Obstacle:
                    State.Pack.Add(Supply.Shovel, 1);
                    Take(_crawl.ClearObstacle());
                    break;
                case CrawlEventType.Curio when _crawl.AltarHere:
                    Take(_crawl.WakeAltar(State.Party[0]));
                    break;
                case CrawlEventType.Curio:
                    var report = _crawl.InteractCurio(State.Party[0], null, out _);
                    if (report == null) break;
                    if (State.PendingEncounter != null) { Take(new List<CrawlEvent> { State.PendingEncounter }); break; }
                    Keep(report.Loot);
                    MakeRoom(report.LeftBehind);
                    report.LeftBehind.Clear();
                    _crawl.DismissCurio(report);
                    break;
            }
        if (State.Light < _torchBelow && State.Pack.Count(Supply.Torch) > 0) _crawl.UseTorch();
    }

    private void MakeRoom(List<LootDrop> left)
    {
        if (_values == null || left == null) return;
        foreach (var drop in left.OrderByDescending(d => Worth(d.Key, d.Amount)).ToList())
            while (!State.Pack.TryTake(drop, _values))
            {
                var poorest = State.Pack.Items.Keys.Where(key => key != drop.Key).Select(key => (Key: key, Amount: State.Pack.LastStack(key, _values)))
                    .OrderBy(stack => Worth(stack.Key, stack.Amount)).FirstOrDefault();
                if (poorest.Key == null || Worth(poorest.Key, poorest.Amount) >= Worth(drop.Key, drop.Amount)) break;
                State.Pack.Add(poorest.Key, -poorest.Amount);
            }
    }

    // What a player thinks a stack is worth, in gold: provisions less and less the more of the quest is behind the party.
    private float Worth(string key, int amount)
    {
        if (key.StartsWith("quest_item+")) return float.MaxValue;
        if (key.StartsWith("trinket:")) return 1500f;
        if (key == Currency.Gold) return amount;
        if (Currency.Heirlooms.Contains(key)) return amount * (key == Currency.Crest ? 35f : key == Currency.Portrait ? 150f : 100f);
        if (_values.Get(key) is not { } item) return 0f;
        if (item.Type == "gem") return item.SellPrice * amount;
        float ahead = State.Map.Rooms.Count(room => !room.Visited) / (float)State.Map.Rooms.Count;
        return item.BuyPrice * amount * ahead * (key == Supply.Food && State.Pack.Count(key) <= 8 ? 3f : 1f);
    }

    private void Keep(IEnumerable<LootDrop> drops)
    {
        foreach (var drop in drops ?? Enumerable.Empty<LootDrop>())
        {
            string key = drop.Type == "trinket" ? "trinket" : drop.Key;
            Loot[key] = (Loot.TryGetValue(key, out int have) ? have : 0) + drop.Amount;
        }
    }
}
