using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// The map learns bit by bit what the party has scouted: the squares nearest to them light up first, then on outward down
/// every branch. What the party has walked is simply there, and so is all of a map seen for the first time.
/// </summary>
public sealed class MapReveal
{
    /// <summary>The first square waits a moment, each step outward takes <see cref="Step"/>, and even a whole map is
    /// lit within <see cref="Longest"/> of its first square.</summary>
    public const float Wait = .6f, Step = .11f, Longest = 2.4f, Flash = .55f;

    [Flags]
    public enum Found { Nothing = 0, Square = 1, Room = 2, Secret = 4 }

    private readonly Dictionary<object, float> _lights = new();
    private readonly HashSet<object> _known = new();
    private DungeonMap _map;
    private float _heard, _done;

    /// <summary>Places that were scouted a moment ago are still lighting up.</summary>
    public bool Busy => _lights.Count > 0;

    /// <summary>Look at the map again. True when something on it was scouted since the last look.</summary>
    /// <param name="party">The room or the square the party stands on.</param>
    public bool Watch(DungeonMap map, object party, float now)
    {
        bool first = map != _map;
        if (first)
        {
            _map = map;
            _known.Clear();
            _lights.Clear();
        }
        List<object> found = null;
        foreach (var hall in map.Corridors)
            foreach (var tile in hall.Tiles)
                if (tile.Scouted && _known.Add(tile) && !tile.Visited && !first) (found ??= new()).Add(tile);
        foreach (var room in map.Rooms)
            if (room.Scouted && _known.Add(room) && !room.Visited && !first) (found ??= new()).Add(room);
        if (found == null) return false;

        var steps = StepsFrom(map, party);
        int furthest = steps.Count == 0 ? 0 : steps.Values.Max();
        int Away(object place) => steps.TryGetValue(place, out int n) ? n : furthest;
        float step = Math.Min(Step, Longest / Math.Max(1, found.Max(Away)));
        foreach (var place in found) _lights[place] = now + Wait + step * Away(place);
        _heard = now;
        _done = _lights.Values.Max() + Flash;
        return true;
    }

    /// <summary>Scouted, but its light has not come on yet.</summary>
    public bool Dark(object place, float now) => _lights.TryGetValue(place, out float at) && now < at;

    /// <summary>1 as a place lights up, gone a moment later.</summary>
    public float Glow(object place, float now)
    {
        if (!_lights.TryGetValue(place, out float at) || now < at) return 0f;
        float left = Math.Max(0f, 1f - (now - at) / Flash);
        return left * left;
    }

    /// <summary>What has lit up since this was last asked.</summary>
    public Found LitUp(float now)
    {
        var lit = Found.Nothing;
        foreach (var light in _lights)
            if (light.Value > _heard && light.Value <= now)
                lit |= light.Key is not Room room ? Found.Square : room.IsSecret ? Found.Secret : Found.Room;
        _heard = now;
        if (now > _done) _lights.Clear();
        return lit;
    }

    /// <summary>How many squares and rooms away everything on the map is.</summary>
    private static Dictionary<object, int> StepsFrom(DungeonMap map, object party)
    {
        var next = new Dictionary<object, List<object>>();
        void Join(object a, object b)
        {
            if (!next.TryGetValue(a, out var there)) next[a] = there = new();
            if (!next.TryGetValue(b, out var back)) next[b] = back = new();
            there.Add(b);
            back.Add(a);
        }
        foreach (var hall in map.Corridors)
        {
            object from = map.Room(hall.RoomA);
            foreach (var tile in hall.Tiles)
            {
                Join(from, tile);
                if (tile.SecretRoomId >= 0) Join(tile, map.Room(tile.SecretRoomId));
                from = tile;
            }
            Join(from, map.Room(hall.RoomB));
        }
        var steps = new Dictionary<object, int> { [party] = 0 };
        var queue = new Queue<object>();
        queue.Enqueue(party);
        while (queue.Count > 0)
        {
            var place = queue.Dequeue();
            if (!next.TryGetValue(place, out var beside)) continue;
            foreach (var other in beside)
            {
                if (steps.ContainsKey(other)) continue;
                steps[other] = steps[place] + 1;
                queue.Enqueue(other);
            }
        }
        return steps;
    }
}
