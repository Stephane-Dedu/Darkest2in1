using System;
using System.Collections.Generic;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// A picture that burns away from one point, as paper does: the hole has a ragged rim, runs ahead here and there, and leaves flakes behind it.
/// Every knot of a net over the picture has its moment, and a cut through the net at any time gives what is left and the rim that burns.
/// Points are those of the 1920 x 720 picture, y upwards from its bottom edge.
/// </summary>
public sealed class BurningPicture
{
    public const int Width = 1920, Height = 720, Cell = 8, Across = Width / Cell, Down = Height / Cell;

    private readonly float[] _when = new float[(Across + 1) * (Down + 1)];

    /// <summary>What is left: points (x, y) and triangles.</summary>
    public readonly List<(float X, float Y)> Points = new();
    public readonly List<int> Triangles = new();
    /// <summary>The rim in short pieces, two entries each: a point of it, the way to where the picture still is, and how hot it is there, 0 to 1.</summary>
    public readonly List<(float X, float Y, float TowardsX, float TowardsY, float Heat)> Rim = new();
    private readonly int _seed;

    public BurningPicture(float x, float y, int seed)
    {
        _seed = seed;
        float far = 1f;
        foreach (float cornerX in new[] { 0f, Width })
            foreach (float cornerY in new[] { 0f, Height }) far = Math.Max(far, Distance(cornerX - x, cornerY - y));
        float least = float.MaxValue, most = float.MinValue;
        for (int row = 0; row <= Down; row++)
            for (int column = 0; column <= Across; column++)
            {
                float px = column * Cell, py = row * Cell, away = Distance(px - x, py - y) / far;
                // Broad tongues, and bites with sharp teeth between them.
                float uneven = .19f * Noise(px / 300f, py / 300f, seed) + .10f * Bites(px / 120f, py / 120f, seed + 1) + .052f * Bites(px / 46f, py / 46f, seed + 2)
                    + .022f * Bites(px / 19f, py / 19f, seed + 3);
                float when = away + uneven * Math.Min(1f, .06f + away * 2.1f);      // one hole at first, at the point itself
                _when[Knot(column, row)] = when;
                least = Math.Min(least, when);
                most = Math.Max(most, when);
            }
        for (int i = 0; i < _when.Length; i++) _when[i] = (_when[i] - least) / (most - least);
    }

    /// <summary>When this knot of the net burns, 0 to 1.</summary>
    public float When(int column, int row) => _when[Knot(column, row)];

    private static int Knot(int column, int row) => row * (Across + 1) + column;
    private static float Distance(float x, float y) => (float)Math.Sqrt(x * x + y * y);

    /// <summary>Cuts the picture as it is at <paramref name="time"/>: whole before 0, gone from 1 on.</summary>
    public void Cut(float time)
    {
        Points.Clear();
        Triangles.Clear();
        Rim.Clear();
        for (int row = 0; row < Down; row++)
        {
            int from = -1;                                  // whole cells side by side are one piece
            for (int column = 0; column <= Across; column++)
            {
                int left = column == Across ? 0 : Standing(column, row, time);
                if (left == 4) { if (from < 0) from = column; continue; }
                if (from >= 0) Whole(from, column, row);
                from = -1;
                if (left > 0) Broken(column, row, time);
            }
        }
    }

    private int Standing(int column, int row, float time) => (When(column, row) > time ? 1 : 0) + (When(column + 1, row) > time ? 1 : 0)
        + (When(column + 1, row + 1) > time ? 1 : 0) + (When(column, row + 1) > time ? 1 : 0);

    private void Whole(int from, int to, int row)
    {
        int first = Points.Count;
        Points.Add((from * Cell, row * Cell));
        Points.Add((to * Cell, row * Cell));
        Points.Add((to * Cell, (row + 1) * Cell));
        Points.Add((from * Cell, (row + 1) * Cell));
        Fan(first);
    }

    private void Broken(int column, int row, float time)
    {
        int first = Points.Count;
        (float, float, float, float, float)? open = null, start = null;
        for (int side = 0; side < 4; side++)
        {
            var (ax, ay) = Corner(column, row, side);
            var (bx, by) = Corner(column, row, (side + 1) % 4);
            float a = When(ax, ay), b = When(bx, by);
            if (a > time) Points.Add((ax * Cell, ay * Cell));
            if (a > time == b > time) continue;
            float t = (time - a) / (b - a), x = (ax + (bx - ax) * t) * Cell, y = (ay + (by - ay) * t) * Cell;
            Points.Add((x, y));
            var (sa, ua) = Slope(ax, ay);
            var (sb, ub) = Slope(bx, by);
            float towardsX = sa + (sb - sa) * t, towardsY = ua + (ub - ua) * t, long_ = Math.Max(1e-6f, Distance(towardsX, towardsY));
            var end = (x, y, towardsX / long_, towardsY / long_, Math.Max(0f, Math.Min(1f, .5f + .75f * Noise(x / 74f, y / 74f, _seed + 9) + .3f * Noise(x / 23f, y / 23f, _seed + 10))));
            // Out of the picture on this side, and in again on another: between the two it burns.
            if (a > time) open = end;
            else if (open is { } o) { Rim.Add(o); Rim.Add(end); open = null; }
            else start = end;
        }
        if (open is { } last && start is { } again) { Rim.Add(last); Rim.Add(again); }
        Fan(first);
    }

    private static (int X, int Y) Corner(int column, int row, int side) => side switch
    {
        0 => (column, row), 1 => (column + 1, row), 2 => (column + 1, row + 1), _ => (column, row + 1),
    };

    private void Fan(int first)
    {
        for (int i = first + 1; i + 1 < Points.Count; i++)
        {
            Triangles.Add(first);
            Triangles.Add(i + 1);
            Triangles.Add(i);
        }
    }

    private (float X, float Y) Slope(int column, int row) =>
        (When(Math.Min(Across, column + 1), row) - When(Math.Max(0, column - 1), row), When(column, Math.Min(Down, row + 1)) - When(column, Math.Max(0, row - 1)));

    private static float Bites(float x, float y, int seed) => 1f - 2.6f * Math.Abs(Noise(x, y, seed));

    /// <summary>Uneven but smooth, -1 to 1.</summary>
    private static float Noise(float x, float y, int seed)
    {
        int column = (int)Math.Floor(x), row = (int)Math.Floor(y);
        float u = x - column, v = y - row;
        u = u * u * (3f - 2f * u);
        v = v * v * (3f - 2f * v);
        float low = At(column, row) + (At(column + 1, row) - At(column, row)) * u, high = At(column, row + 1) + (At(column + 1, row + 1) - At(column, row + 1)) * u;
        return low + (high - low) * v;

        float At(int c, int r)
        {
            unchecked
            {
                uint h = (uint)(c * 374761393 + r * 668265263 + seed * 1274126177);
                h = (h ^ h >> 13) * 1274126177u;
                return ((h ^ h >> 16) & 0xFFFF) / 32767.5f - 1f;
            }
        }
    }
}
