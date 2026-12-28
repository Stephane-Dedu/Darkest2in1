using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Expedition;

namespace DarkestDungeon3.Core.Dungeon;

/// <summary>Which painted place each room and hall of one map shows. A region has a handful of places and a map three
/// times as many rooms, so the places are dealt out over the whole map: rooms a hall apart look different as long as the
/// region allows it, and a place that comes back stands the other way round first. The same map always gets the same
/// deal.</summary>
public sealed class SceneCast
{
    /// <summary>A place, and whether it stands the other way round, as in a mirror. A hall's side is the one seen while
    /// walking from its room A to its room B.</summary>
    public readonly struct Look
    {
        public readonly ExpeditionViewPack.Scene Place;
        public readonly bool Turned;

        public Look(ExpeditionViewPack.Scene place, bool turned)
        {
            Place = place;
            Turned = turned;
        }
    }

    // What it costs to see a place again: right behind the next door, two doors on, or anywhere else on the map.
    // Seeing it the other way round costs less than seeing it just as it was.
    private const float NextDoor = 1000, NextDoorTurned = 400, TwoDoors = 20, TwoDoorsTurned = 6, Again = 3, AgainTurned = 1;
    /// <summary>A place made for another kind of room comes in before the right one is seen a third time.</summary>
    private const float Borrowed = 5;
    /// <summary>The boss's lair should not have been seen before the boss.</summary>
    private const float Lair = 100;

    /// <summary>The Old Road leads from the arches where the heir's coach broke down to the brigands' gate.</summary>
    internal const string OldRoadStart = "room-aqueduct", OldRoadEnd = "room-checkpoint";

    private readonly DungeonMap _map;
    private readonly int _seed;
    private readonly bool _oldRoad;
    private readonly string _lair;
    private readonly Look[] _rooms, _halls;

    internal SceneCast(ExpeditionViewPack pack, DungeonMap map, int seed, bool oldRoad, string lair)
    {
        _map = map;
        _seed = seed;
        _oldRoad = oldRoad;
        _lair = lair;
        _rooms = new Look[map.Rooms.Count];
        _halls = new Look[map.Corridors.Count];
        var doors = Doors(map);
        DealRooms(pack, doors);
        DealHalls(pack.Halls, map.EntranceRoomId < 0 || map.EntranceRoomId >= map.Rooms.Count
            ? new int[map.Rooms.Count] : Steps(doors, map.EntranceRoomId));
    }

    public bool IsFor(DungeonMap map, int seed) => ReferenceEquals(_map, map) && _seed == seed;

    public Look Room(int id) => id >= 0 && id < _rooms.Length ? _rooms[id] : default;
    public Look Hall(int id) => id >= 0 && id < _halls.Length ? _halls[id] : default;
    public Look Here(ExpeditionState exp) => exp.InRoom ? Room(exp.RoomId) : Hall(exp.CorridorId);

    private void DealRooms(ExpeditionViewPack pack, List<int>[] doors)
    {
        int entrance = _map.EntranceRoomId;
        var steps = _map.Rooms.Select(room => Steps(doors, room.Id)).ToArray();
        // The boss first, then outward from the entrance: what the party meets early gets the widest choice.
        foreach (var room in _map.Rooms.OrderByDescending(room => room.Content == RoomContent.Boss)
                     .ThenBy(room => room.IsSecret).ThenBy(room => entrance < 0 || entrance >= steps.Length
                         ? 0 : steps[entrance][room.Id]).ThenBy(room => room.Id))
        {
            string set = _oldRoad ? room.Id == entrance ? OldRoadStart : OldRoadEnd : room.Content == RoomContent.Boss ? _lair : null;
            if (set != null && pack.RoomNamed(set) is { } own)
            {
                _rooms[room.Id] = new Look(own, turned: false);
                continue;
            }
            var options = new List<(Look Look, float Cost)>();
            foreach (var (place, borrowed) in pack.PlacesFor(room))
                foreach (bool turned in place.Role == "entrance" ? new[] { false } : new[] { false, true })
                {
                    float cost = borrowed ? Borrowed : 0;
                    foreach (var other in _map.Rooms)
                    {
                        var seen = _rooms[other.Id];
                        if (seen.Place != place || other == room) continue;
                        bool same = seen.Turned == turned;
                        int far = steps[room.Id][other.Id];
                        cost += far == 1 ? same ? NextDoor : NextDoorTurned : far == 2 ? same ? TwoDoors : TwoDoorsTurned
                            : same ? Again : AgainTurned;
                        if (other.Content == RoomContent.Boss) cost += Lair;
                    }
                    options.Add((new Look(place, turned), cost));
                }
            _rooms[room.Id] = Cheapest(options, room.Id);
        }
    }

    private void DealHalls(IReadOnlyList<ExpeditionViewPack.Scene> places, int[] fromEntrance)
    {
        bool Outward(Corridor hall) => fromEntrance[hall.RoomA] <= fromEntrance[hall.RoomB];
        // Compared as the party sees them on its way out, whichever way round the map holds the hall.
        bool SeenTurned(Corridor hall) => _halls[hall.Id].Turned == Outward(hall);
        foreach (var hall in _map.Corridors.OrderBy(hall => Math.Min(fromEntrance[hall.RoomA], fromEntrance[hall.RoomB]))
                     .ThenBy(hall => hall.Id))
        {
            var options = new List<(Look Look, float Cost)>();
            foreach (var place in places)
                foreach (bool seenTurned in new[] { false, true })
                {
                    float cost = 0;
                    foreach (var other in _map.Corridors)
                    {
                        if (other == hall || _halls[other.Id].Place != place) continue;
                        bool same = SeenTurned(other) == seenTurned;
                        bool meets = other.RoomA == hall.RoomA || other.RoomA == hall.RoomB ||
                                     other.RoomB == hall.RoomA || other.RoomB == hall.RoomB;
                        cost += meets ? same ? NextDoor : NextDoorTurned : same ? Again : AgainTurned;
                    }
                    options.Add((new Look(place, seenTurned == Outward(hall)), cost));
                }
            _halls[hall.Id] = Cheapest(options, ~hall.Id);
        }
    }

    private Look Cheapest(List<(Look Look, float Cost)> options, int id)
    {
        Look best = default;
        float least = float.MaxValue;
        for (int i = 0; i < options.Count; i++)
        {
            float cost = options[i].Cost + Lot(id, i);
            if (cost < least) { least = cost; best = options[i].Look; }
        }
        return best;
    }

    /// <summary>Between equals the map's own number decides.</summary>
    private float Lot(int id, int option)
    {
        unchecked
        {
            uint lot = (uint)_seed * 0x9E3779B1u ^ (uint)id * 0x85EBCA77u ^ (uint)(option + 1) * 0xC2B2AE3Du;
            lot = (lot ^ lot >> 15) * 0x2C1B3C6Du;
            lot = (lot ^ lot >> 12) * 0x297A2D39u;
            return (lot ^ lot >> 15) / 4294967296f * .9f;
        }
    }

    /// <summary>The rooms behind each room's halls. A secret room opens off the hall that hides it, so it lies next to
    /// both of that hall's rooms.</summary>
    private static List<int>[] Doors(DungeonMap map)
    {
        var doors = map.Rooms.Select(_ => new List<int>()).ToArray();
        void Join(int a, int b)
        {
            if (a < 0 || b < 0 || a >= doors.Length || b >= doors.Length || a == b || doors[a].Contains(b)) return;
            doors[a].Add(b);
            doors[b].Add(a);
        }
        foreach (var hall in map.Corridors)
        {
            Join(hall.RoomA, hall.RoomB);
            foreach (var tile in hall.Tiles)
            {
                if (tile.SecretRoomId < 0) continue;
                Join(hall.RoomA, tile.SecretRoomId);
                Join(hall.RoomB, tile.SecretRoomId);
            }
        }
        return doors;
    }

    private static int[] Steps(List<int>[] doors, int from)
    {
        var steps = Enumerable.Repeat(int.MaxValue, doors.Length).ToArray();
        var next = new Queue<int>();
        steps[from] = 0;
        next.Enqueue(from);
        while (next.Count > 0)
        {
            int room = next.Dequeue();
            foreach (int door in doors[room])
            {
                if (steps[door] != int.MaxValue) continue;
                steps[door] = steps[room] + 1;
                next.Enqueue(door);
            }
        }
        return steps;
    }
}
