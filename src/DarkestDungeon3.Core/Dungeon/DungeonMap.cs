using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace DarkestDungeon3.Core.Dungeon;

public enum RoomContent
{
    Empty,
    Entrance,
    Battle,
    Curio,
    GuardedCurio,     // battle, then a curio
    Treasure,
    GuardedTreasure,  // battle, then a treasure curio
    Boss,
}

public enum HallContent
{
    Empty,
    Battle,
    Trap,
    Obstacle,
    Curio,
    Hunger,           // a hunger check when the party steps here
}

/// <summary>A foe of a fight that was broken off: DD1's monster and what is left of its life (0 to 1).</summary>
public sealed class LeftFoe
{
    public string Monster;
    public float Life = 1f;
}

/// <summary>A DD1 room. Rooms sit on a coarse grid; X/Y are fine coordinates (grid * spacing + nudge).</summary>
public sealed class Room
{
    public int Id;
    public int GridX, GridY;
    public int X, Y;
    public RoomContent Content;
    /// <summary>Curio id for Curio/GuardedCurio/Treasure/GuardedTreasure rooms (from the zone's props table).</summary>
    public string CurioId;
    public bool IsQuestGoal;
    /// <summary>A hand-made map's named battle (DD1 mash "named:" entry), else null (rolled from the zone).</summary>
    public string MashName;
    /// <summary>A hidden branch room, excluded from the ordinary room graph and exploration quota.</summary>
    public bool IsSecret;
    public List<int> CorridorIds = new();

    // Expedition state.
    public bool Visited, Scouted, Cleared, CurioTaken;
    /// <summary>Who still waits here, and how hurt, after the party was carried off in the middle of the fight; null everywhere else.</summary>
    public List<LeftFoe> Left;

    public bool HasBattle => Content is RoomContent.Battle or RoomContent.GuardedCurio or RoomContent.GuardedTreasure or RoomContent.Boss;
}

/// <summary>One hall square of a corridor.</summary>
public sealed class HallTile
{
    public int Index;
    public int X, Y;
    public HallContent Content;
    public string ContentId;
    public bool IsQuestGoal;
    /// <summary>A hand-made map's named battle (DD1 mash "named:" entry), else null (rolled from the zone).</summary>
    public string MashName;
    /// <summary>The rare visitor who took this square's fight over (a DD1 monster class: the Shambler, the Collector),
    /// else null. He stays until he is beaten.</summary>
    public string Visitor;
    /// <summary>A fight here that was broken off, with everybody as it left them (DD1's white cell sends a party away), or null.</summary>
    public List<LeftFoe> Left;
    /// <summary>Plot-map secret door target; -1 for ordinary squares and older saves.</summary>
    public int SecretRoomId = -1;
    public bool SecretDoorAlwaysAccessible;

    // Expedition state.
    public bool Visited, Scouted, Resolved;
    /// <summary>A trap that went off, unlike one that was disarmed: it stays as it struck.</summary>
    public bool Sprung;
    /// <summary>Something came here after the party had passed (<see cref="Expedition.WalkedHall"/>): it is news on the next
    /// step onto this square, and the map says nothing of it until it is scouted.</summary>
    public bool Fresh;

    /// <summary>Whether the map may show what this square holds, once it shows the square itself.</summary>
    public bool Told => !Fresh || Scouted;

    /// <summary>Whether something stands here for the party to see from down the hall. DD1's curios and obstacles come
    /// into view while walking up to them, and only the map waits for scouting. A trap shows once it is spotted.</summary>
    public bool InPlainSight() => Content switch
    {
        HallContent.Curio => true,
        HallContent.Obstacle => !Resolved,
        HallContent.Trap => Scouted && !Resolved,
        _ => false,
    };
}

/// <summary>A corridor between two rooms. Tiles run from RoomA to RoomB.</summary>
public sealed class Corridor
{
    public int Id;
    public int RoomA, RoomB;
    public List<HallTile> Tiles = new();

    public int Other(int roomId) => roomId == RoomA ? RoomB : RoomA;
}

public sealed class DungeonMap
{
    public int Seed;
    public string Dungeon, Size, QuestType;
    public List<Room> Rooms = new();
    public List<Corridor> Corridors = new();
    public int EntranceRoomId;
    public int BossRoomId = -1;
    /// <summary>Every hall begins and ends with an empty square before its door, as in DD1. Dungeons begun before January 2027 have none.</summary>
    public bool Doors;

    public Room Room(int id) => Rooms[id];
    public Corridor Corridor(int id) => Corridors[id];

    public IEnumerable<HallTile> AllTiles => Corridors.SelectMany(c => c.Tiles);

    /// <summary>The squares where something can be: all but the ones before the doors.</summary>
    public IEnumerable<HallTile> InnerTiles => Corridors.SelectMany(Inner);

    public IEnumerable<HallTile> Inner(Corridor hall) => Doors ? hall.Tiles.Skip(1).Take(hall.Tiles.Count - 2) : hall.Tiles;
    public IEnumerable<Room> QuestRooms => Rooms.Where(r => !r.IsSecret);

    public Corridor FindCorridor(int a, int b) =>
        Corridors.FirstOrDefault(c => (c.RoomA == a && c.RoomB == b) || (c.RoomA == b && c.RoomB == a));

    public (Corridor Corridor, HallTile Tile) SecretEntrance(int roomId)
    {
        if (roomId < 0 || roomId >= Rooms.Count || !Room(roomId).IsSecret) return (null, null);
        foreach (var corridor in Corridors)
            foreach (var tile in corridor.Tiles)
                if (tile.SecretRoomId == roomId) return (corridor, tile);
        return (null, null);
    }

    public IEnumerable<int> Neighbours(int roomId) => Rooms[roomId].CorridorIds.Select(cid => Corridors[cid].Other(roomId));

    /// <summary>Room-graph distance from a room (corridors count as one step).</summary>
    public int[] Distances(int from)
    {
        var dist = Enumerable.Repeat(-1, Rooms.Count).ToArray();
        var queue = new Queue<int>();
        dist[from] = 0;
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            int r = queue.Dequeue();
            foreach (int n in Neighbours(r))
                if (dist[n] < 0) { dist[n] = dist[r] + 1; queue.Enqueue(n); }
        }
        return dist;
    }

    public bool IsConnected()
    {
        var distances = Distances(EntranceRoomId);
        return QuestRooms.All(r => distances[r.Id] >= 0);
    }

    /// <summary>DD1 scouting spends a square budget down each branch. Owner rule (2026-10-10): a branch the budget
    /// reaches is always shown to its end, so the party can see where it leads; only fully paid corridors carry the rest
    /// of the budget on to the next room.</summary>
    public int ScoutFrom(int from, int squares, bool revealSecrets = false)
    {
        if (squares <= 0) return 0;
        int revealed = 0;
        var best = new Dictionary<int, int> { [from] = squares };
        var queue = new Queue<(int Room, int Left)>();
        queue.Enqueue((from, squares));
        while (queue.Count > 0)
        {
            var (room, left) = queue.Dequeue();
            foreach (int cid in Room(room).CorridorIds)
            {
                var corridor = Corridor(cid);
                int count = corridor.Tiles.Count;
                for (int i = 0; i < count; i++)
                {
                    var tile = corridor.Tiles[room == corridor.RoomA ? i : corridor.Tiles.Count - 1 - i];
                    if (!tile.Scouted) { tile.Scouted = true; revealed++; }
                    // Only the path goes past the budget: a secret door still needs the scouting to reach it.
                    if (i < left && tile.SecretRoomId >= 0 && (revealSecrets || tile.SecretDoorAlwaysAccessible))
                    {
                        var secret = Room(tile.SecretRoomId);
                        if (!secret.Scouted) { secret.Scouted = true; revealed++; }
                    }
                }
                int other = corridor.Other(room);
                var next = Room(other);
                if (other != from && !next.Scouted) { next.Scouted = true; revealed++; }
                int remaining = left - count;
                if (remaining > 0 && (!best.TryGetValue(other, out var prior) || remaining > prior))
                {
                    best[other] = remaining;
                    queue.Enqueue((other, remaining));
                }
            }
        }
        return revealed;
    }

    /// <summary>ASCII picture for logs and tests: rooms as letters, hall tiles as symbols.</summary>
    public string ToAscii()
    {
        var points = Rooms.Select(r => (r.X, r.Y)).Concat(AllTiles.Select(t => (t.X, t.Y))).ToList();
        int minX = points.Min(p => p.X), maxX = points.Max(p => p.X);
        int minY = points.Min(p => p.Y), maxY = points.Max(p => p.Y);
        var grid = new char[maxY - minY + 1, maxX - minX + 1];
        for (int y = 0; y < grid.GetLength(0); y++)
            for (int x = 0; x < grid.GetLength(1); x++)
                grid[y, x] = ' ';

        foreach (var t in AllTiles)
            grid[t.Y - minY, t.X - minX] = t.Content switch
            {
                HallContent.Battle => 'b',
                HallContent.Trap => 't',
                HallContent.Obstacle => 'o',
                HallContent.Curio => 'c',
                HallContent.Hunger => 'h',
                _ => '.',
            };
        foreach (var r in Rooms)
            grid[r.Y - minY, r.X - minX] = r.Content switch
            {
                RoomContent.Entrance => 'E',
                RoomContent.Battle => 'B',
                RoomContent.Curio => 'C',
                RoomContent.GuardedCurio => 'G',
                RoomContent.Treasure => 'T',
                RoomContent.GuardedTreasure => 'X',
                RoomContent.Boss => '!',
                _ => 'o',
            };

        var sb = new StringBuilder();
        for (int y = 0; y < grid.GetLength(0); y++)
        {
            for (int x = 0; x < grid.GetLength(1); x++) sb.Append(grid[y, x]);
            sb.AppendLine();
        }
        return sb.ToString();
    }
}
