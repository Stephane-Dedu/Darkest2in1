using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Dungeon;

/// <summary>What is solid in a place, for whatever flies into it.</summary>
public sealed class SceneSolids
{
    /// <summary>Where a line meets something solid: how far along (in lengths of the line's way) and which way the surface looks.</summary>
    public readonly struct Spot
    {
        public readonly float Far, X, Y, Z;

        public Spot(float far, float x, float y, float z)
        {
            Far = far;
            X = x;
            Y = y;
            Z = z;
        }

        /// <summary>It is more floor than wall.</summary>
        public bool Lies => Math.Abs(Y) > .7f;
    }

    private const int Together = 48;         // so many triangles share a box: most of a place is passed by box

    private sealed class Part
    {
        public float[] Points;
        public int[] Triangles;
        public float[] Boxes;                // low x, y, z, high x, y, z of every bunch
    }

    private readonly Part[] _parts;

    /// <param name="parts">Points (x, y, z each) and triangles, which are kept, not copied.</param>
    public SceneSolids(IEnumerable<(float[] Points, int[] Triangles)> parts) => _parts = parts.Select(Boxed).ToArray();

    private static Part Boxed((float[] Points, int[] Triangles) part)
    {
        var (points, triangles) = part;
        int corners = triangles.Length / 3 * 3, bunch = Together * 3;
        var boxes = new float[(corners + bunch - 1) / bunch * 6];
        for (int i = 0; i < boxes.Length; i++) boxes[i] = i % 6 < 3 ? float.MaxValue : float.MinValue;
        for (int i = 0; i < corners; i++)
        {
            int box = i / bunch * 6, point = triangles[i] * 3;
            for (int axis = 0; axis < 3; axis++)
            {
                float at = points[point + axis];
                if (at < boxes[box + axis]) boxes[box + axis] = at;
                if (at > boxes[box + 3 + axis]) boxes[box + 3 + axis] = at;
            }
        }
        return new Part { Points = points, Triangles = triangles, Boxes = boxes };
    }

    // Whether the line comes through a box before "most".
    private static bool Crosses(float[] boxes, int box, float x, float y, float z, float rx, float ry, float rz, float most)
    {
        float a = (boxes[box] - x) * rx, b = (boxes[box + 3] - x) * rx, near = Math.Min(a, b), far = Math.Max(a, b);
        a = (boxes[box + 1] - y) * ry;
        b = (boxes[box + 4] - y) * ry;
        near = Math.Max(near, Math.Min(a, b));
        far = Math.Min(far, Math.Max(a, b));
        a = (boxes[box + 2] - z) * rz;
        b = (boxes[box + 5] - z) * rz;
        near = Math.Max(near, Math.Min(a, b));
        far = Math.Min(far, Math.Max(a, b));
        return far >= Math.Max(0f, near) - 1e-4f && near <= most;
    }

    private static float Per(float way) => 1f / (Math.Abs(way) < 1e-7f ? 1e-7f : way);

    /// <summary>The first solid thing on a line, whichever side of it is met.</summary>
    /// <param name="x">Where the line begins.</param>
    /// <param name="ways">The way it goes; <paramref name="most"/> is how often that far it may go.</param>
    public Spot? Meets(float x, float y, float z, (float X, float Y, float Z) ways, float most)
    {
        var (dx, dy, dz) = ways;
        float best = most;
        Spot? spot = null;
        float everyX = Per(dx), everyY = Per(dy), everyZ = Per(dz);
        foreach (var part in _parts)
        {
            var points = part.Points;
            var triangles = part.Triangles;
            for (int t = 0; t + 2 < triangles.Length; t += 3)
            {
                if (t % (Together * 3) == 0 && !Crosses(part.Boxes, t / (Together * 3) * 6, x, y, z, everyX, everyY, everyZ, best))
                {
                    t += Together * 3 - 3;
                    continue;
                }
                int a = triangles[t] * 3, b = triangles[t + 1] * 3, c = triangles[t + 2] * 3;
                float ax = points[a], ay = points[a + 1], az = points[a + 2];
                float ux = points[b] - ax, uy = points[b + 1] - ay, uz = points[b + 2] - az;
                float vx = points[c] - ax, vy = points[c + 1] - ay, vz = points[c + 2] - az;
                float px = dy * vz - dz * vy, py = dz * vx - dx * vz, pz = dx * vy - dy * vx;
                float det = ux * px + uy * py + uz * pz;
                if (det > -1e-9f && det < 1e-9f) continue;
                float qx = x - ax, qy = y - ay, qz = z - az;
                float u = (qx * px + qy * py + qz * pz) / det;
                if (u < 0f || u > 1f) continue;
                float rx = qy * uz - qz * uy, ry = qz * ux - qx * uz, rz = qx * uy - qy * ux;
                float v = (dx * rx + dy * ry + dz * rz) / det;
                if (v < 0f || u + v > 1f) continue;
                float far = (vx * rx + vy * ry + vz * rz) / det;
                if (far <= 1e-4f || far >= best) continue;
                best = far;
                float nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
                float length = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (nx * dx + ny * dy + nz * dz > 0f) length = -length;         // it looks at whoever comes
                spot = new Spot(far, nx / length, ny / length, nz / length);
            }
        }
        return spot;
    }
}
