using System;
using System.Globalization;

namespace DarkestDungeon3.Core.Dungeon;

public static class PaintedScenery
{
    public const string Prefix = "Painted.";
    public const int MaxSparks = 64;
    public enum Kind { Still, Glow, Mist, Shaft, Flame, Fire, Sparks, Hearth }

    public readonly struct Part
    {
        public readonly Kind Kind;
        public readonly int Clump, Drawing;
        public readonly Sheet Sheet;

        public Part(Kind kind, int clump = 0, int drawing = 0, Sheet sheet = default)
        {
            Kind = kind;
            Clump = clump;
            Drawing = drawing;
            Sheet = sheet;
        }
    }

    public readonly struct Sheet
    {
        public readonly int Columns, Rows, Drawings, Pace;

        public bool Holds
        {
            get
            {
                int columns = Columns;
                if (columns > 0 && columns <= MaxSparks)
                {
                    columns = Rows;
                    if (columns > 0 && columns <= MaxSparks && Drawings > 0)
                    {
                        columns = Pace;
                        if (columns > 0 && columns <= 60) return Columns * Rows % Drawings == 0;
                    }
                }
                return false;
            }
        }

        public Sheet(int columns, int rows, int drawings, int pace)
        {
            Columns = columns;
            Rows = rows;
            Drawings = drawings;
            Pace = pace;
        }

        public (float U, float V) Corner(float u, float v, int step)
        {
            int start = (int)Math.Floor(u);
            int loop = start / Drawings;
            int cell = loop * Drawings + (start - loop * Drawings + step) % Drawings;
            return (U: ((float)(cell % Columns) + (u - (float)start)) / (float)Columns,
                V: 1f - ((float)(cell / Columns + 1) - v) / (float)Rows);
        }
    }

    public static bool Is(string material) => material?.StartsWith(Prefix, StringComparison.Ordinal) ?? false;

    public static Part Read(string material)
    {
        if (!Is(material)) return default;
        var words = material.Substring(Prefix.Length).Split('.');
        switch (words[0])
        {
            case "Pool":
            case "Halo":
                return new Part(Kind.Glow);
            case "Mist": return new Part(Kind.Mist);
            case "Shaft": return new Part(Kind.Shaft);
            case "Flame":
            {
                if (words.Length == 3 && int.TryParse(words[1], NumberStyles.None, CultureInfo.InvariantCulture,
                    out var clump) && int.TryParse(words[2], NumberStyles.None, CultureInfo.InvariantCulture,
                    out var drawing))
                    return new Part(Kind.Flame, clump, drawing);
                break;
            }
            case "Fire":
            {
                if (words.Length != 6) break;
                var n = new int[5];
                for (int i = 0; i < n.Length; i++)
                {
                    if (!int.TryParse(words[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out n[i]))
                        return default;
                }
                var sheet = new Sheet(n[1], n[2], n[3], n[4]);
                if (!sheet.Holds) return default;
                return new Part(Kind.Fire, n[0], 0, sheet);
            }
            case "Sparks":
            {
                if (words.Length == 2 && int.TryParse(words[1], NumberStyles.None, CultureInfo.InvariantCulture,
                    out var count) && count > 0 && count <= MaxSparks)
                    return new Part(Kind.Sparks, count);
                break;
            }
            case "Hearth":
            {
                if (words.Length >= 2 && int.TryParse(words[1], NumberStyles.None, CultureInfo.InvariantCulture,
                    out var share) && share > 0 && share <= 100)
                    return new Part(Kind.Hearth, share);
                break;
            }
        }
        return default;
    }

    public static float Hearth(float seconds, int share) => 1f + (HeroLight.Flicker(seconds) - 1f) * (float)share / 100f;

    public static (float X, float Y, float Size, float Strength) Spark(float seconds, int index)
    {
        double life = 1.5 + 1.9 * Chance(index, 12.9898, 0.0);
        double num = (double)seconds / life + Chance(index, 78.233, 0.0);
        double flight = Math.Floor(num);
        double gone = num - flight;
        double x = (Chance(index, 39.425, flight) * 2.0 - 1.0) * (0.18 + 0.62 * gone) + 0.16
            * Math.Sin(gone * 6.3 * (0.8 + Chance(index, 93.989, flight)) + Chance(index, 11.13, flight) * 6.28) * gone;
        double y = (1.0 - Math.Pow(1.0 - gone, 1.45)) * (0.55 + 0.45 * Chance(index, 27.17, flight));
        double size = Math.Pow(1.0 - gone, 0.7) * (0.55 + 0.45 * Chance(index, 5.77, flight));
        return (X: (float)Math.Max(-1.0, Math.Min(1.0, x)), Y: (float)y, Size: (float)size,
            Strength: (float)(Ease(gone / 0.05) * Ease((1.0 - gone) / 0.38)));
    }

    private static double Chance(int index, double key, double flight)
    {
        double num = Math.Sin((double)(index + 1) * key + flight * 17.31) * 43758.5453;
        return num - Math.Floor(num);
    }

    private static double Ease(double t)
    {
        t = Math.Max(0.0, Math.Min(1.0, t));
        return t * t * (3.0 - 2.0 * t);
    }

    public static float Glow(float seconds, int index, bool cold)
    {
        double at = (double)index * 2.3;
        if (!cold)
        {
            return (float)(0.98 + 0.085 * Math.Sin((double)seconds * 6.4 + at) + 0.055
                * Math.Sin((double)seconds * 15.55 + at * 1.7));
        }
        return (float)(1.0 + 0.05 * Math.Sin((double)seconds * 1.3 + at));
    }

    public static (float X, float Strength) Drift(float seconds, int index)
    {
        double at = (double)index * 1.9;
        return (X: (float)(1.5 * Math.Sin((double)seconds * 0.083 + at)),
            Strength: (float)(0.86 + 0.14 * Math.Sin((double)seconds * 0.19 + at * 1.3)));
    }

    public static float Shaft(float seconds, int index) =>
        (float)(0.86 + 0.14 * Math.Sin((double)seconds * 0.31 + (double)index * 1.7));

    public static int Step(float seconds, int clump, in Sheet sheet)
    {
        double pace = (double)sheet.Pace * (1.0 + 0.03 * (double)(clump * 7 % 5 - 2));
        return (int)((long)Math.Floor((double)seconds * pace) % sheet.Drawings);
    }

    public static int Drawing(float seconds, int clump, int count)
    {
        if (count < 2) return 0;
        long num = (long)Math.Floor((double)(seconds * 9f) + (double)clump * 3.7);
        uint mix = (uint)((int)(num / count) * -1640531535 + clump * 40503);
        return (int)(((num % count + count) % count + (mix >> 13)) % count);
    }

    public static ((float X, float Y, float Z) Eye, (float X, float Y, float Z) Aim) Road(float progress, float from,
        float to)
    {
        float t = Math.Max(0f, Math.Min(1f, progress));
        float x = (float)(0.35 * Math.Sin(((double)t - 0.18) * Math.PI * 1.35));
        float z = from + (to - from) * t;
        return (Eye: (x, 2.35f, z), Aim: (x * 0.42f, 2.05f, z + 7f));
    }
}
