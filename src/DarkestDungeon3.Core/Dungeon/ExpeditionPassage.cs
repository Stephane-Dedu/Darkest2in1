using System;

namespace DarkestDungeon3.Core.Dungeon;

/// <summary>Camera and hinge choreography for a single physical corridor endpoint.</summary>
public static class ExpeditionPassage
{
    public const float ApproachSeconds = .82f, ArrivalSeconds = .70f;
    public const float HingeX = -2f;
    public static float Ease(float time)
    {
        float t = Math.Max(0, Math.Min(time, 1));
        return t * t * (3 - 2 * t);
    }

    public static (float HingeDegrees, float Approach) Pose(float progress, bool arriving)
    {
        float t = Math.Max(0, Math.Min(1, progress));
        if (arriving) t = 1 - t;
        return (-84 * Ease(t / ArrivalSeconds), Ease((t - .15f) / .85f));
    }

    // The side-on crawl faces forward in both directions. Reflect the scenery about the
    // midpoint on reverse entry so landmarks still belong to their physical map tile.
    public static float SceneryX(float worldX, float start, float end, bool reverse) =>
        reverse ? start + end - worldX : worldX;

    // Order actual connections by their bearing on the dungeon map. Two doors sharing
    // a side still get distinct positions; the same corridor keeps its slot on revisit.
    public static float RoomAnchor(DungeonMap map, Room room, int corridorId)
    {
        var active = map.Corridor(corridorId);
        var neighbour = map.Room(active.Other(room.Id));
        double Angle(Room r) => Math.Atan2(r.Y - room.Y, r.X - room.X);
        double bearing = Angle(neighbour);
        int before = 0, count = room.CorridorIds.Count;
        foreach (int id in room.CorridorIds)
        {
            var r = map.Room(map.Corridor(id).Other(room.Id));
            double angle = Angle(r);
            int horizontal = Math.Abs(angle).CompareTo(Math.Abs(bearing));
            if (horizontal < 0 || horizontal == 0 && (angle < bearing || angle == bearing && id < corridorId)) before++;
        }
        if (count == 1) return neighbour.X < room.X ? 290 : 1590;
        // Keep the central group of heroes clear and arrange paired exits left to right.
        return 275 + (count - 1 - before) * 1370f / Math.Max(1, count - 1);
    }
}

