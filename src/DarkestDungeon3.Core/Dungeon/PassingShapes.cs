using System;
using System.Collections.Generic;

namespace DarkestDungeon3.Core.Dungeon;

public static class PassingShapes
{
    public const float PixelsPerUnit = 245f, Width = 512f;
    private const float First = 4.5f, Apart = 8f, Spread = 5f, Beyond = 5f, FadeSeconds = 0.22f;

    public static List<(float X, int Shape, bool Mirrored)> Along(int seed, int corridor, float from, float to, int shapes)
    {
        var along = new List<(float, int, bool)>();
        if (shapes < 1 || !(to >= from) || float.IsInfinity(to - from)) return along;
        int roll = 0;
        int last = -1;
        for (float x = from + First + Next() * Spread; x <= to + Beyond; x += Apart + Next() * Spread)
        {
            if (along.Count >= 32) break;
            int shape = shapes != 1 ? (last < 0 ? ((int)(Next() * (float)shapes))
                : ((last + 1 + (int)(Next() * (float)(shapes - 1))) % shapes)) : 0;
            along.Add((x, last = Math.Min(shapes - 1, shape), Next() < 0.5f));
        }
        return along;
        float Next() => Hash(seed, corridor * 31 + roll++);
    }

    public static float ScreenX(float x, float view) => 600f + (x - view) * PixelsPerUnit;

    public static bool InView(float x, float view)
    {
        float middle = ScreenX(x, view);
        if (middle > -256f) return middle < 2176f;
        return false;
    }

    public static (float Strength, bool Barred) Next(float strength, bool barred, bool inView, bool running, float seconds)
    {
        if (!inView) return (Strength: 1f, Barred: false);
        barred = barred || !running;
        return (Strength: barred ? Math.Max(0f, strength - Math.Max(0f, seconds) / FadeSeconds) : strength, Barred: barred);
    }

    private static float Hash(int seed, int index)
    {
        int num = seed * -1640531527 ^ (index + 1) * -2048144789;
        int num2 = (num ^ (num >>> 16)) * -1028477387;
        int num3 = (num2 ^ (num2 >>> 13)) * 668265263;
        return (float)((uint)(num3 ^ (num3 >>> 16)) % 65536u) / 65536f;
    }
}
