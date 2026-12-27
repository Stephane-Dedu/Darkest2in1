using System;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>A colour table of DD1 (colours/*_colour_grade.png): 16 slices of 16 by 16 one below the other, red to the right, green
/// down inside a slice, blue from slice to slice.</summary>
public sealed class ColourGrade
{
    private const int Side = 16;
    private readonly byte[] _rgba;

    /// <param name="rgba">The picture, top row first.</param>
    public ColourGrade(byte[] rgba, int width, int height)
    {
        if (rgba == null || width != Side || height != Side * Side || rgba.Length < width * height * 4)
            throw new ArgumentException("DD1's colour tables are 16 by 256");
        _rgba = rgba;
    }

    /// <summary>The colour that takes the place of this one, all from 0 to 255.</summary>
    public (byte R, byte G, byte B) Of(float r, float g, float b)
    {
        (int r0, float rt) = Cell(r);
        (int g0, float gt) = Cell(g);
        (int b0, float bt) = Cell(b);
        return (Mixed(0), Mixed(1), Mixed(2));

        byte Mixed(int channel)
        {
            float At(int x, int y, int z) => _rgba[((z * Side + y) * Side + x) * 4 + channel];
            float Row(int y, int z) => Mix(At(r0, y, z), At(r0 + 1, y, z), rt);
            float Slice(int z) => Mix(Row(g0, z), Row(g0 + 1, z), gt);
            return (byte)(Mix(Slice(b0), Slice(b0 + 1), bt) + .5f);
        }
    }

    /// <summary>Another table led through this one: every colour it gives becomes what DD1 makes of it.</summary>
    /// <param name="table">Any table's colours, four bytes each.</param>
    public byte[] After(byte[] table)
    {
        var made = new byte[table.Length];
        for (int i = 0; i + 3 < table.Length; i += 4)
        {
            // Neighbours in a table are often alike.
            if (i > 0 && table[i] == table[i - 4] && table[i + 1] == table[i - 3] && table[i + 2] == table[i - 2])
                (made[i], made[i + 1], made[i + 2]) = (made[i - 4], made[i - 3], made[i - 2]);
            else (made[i], made[i + 1], made[i + 2]) = Of(table[i], table[i + 1], table[i + 2]);
            made[i + 3] = table[i + 3];
        }
        return made;
    }

    /// <summary>A step between two tables, the first with only a part of its colour.</summary>
    /// <param name="coloured">1 leaves the first table's colours, 0 makes them grey.</param>
    /// <param name="graded">How far it has gone over to the second table.</param>
    public static void Blend(byte[] plain, byte[] grade, float coloured, float graded, byte[] into)
    {
        int keep = (int)(Math.Max(0f, Math.Min(1f, coloured)) * 256f), over = (int)(Math.Max(0f, Math.Min(1f, graded)) * 256f);
        for (int i = 0; i + 3 < plain.Length; i += 4)
        {
            int r = plain[i], g = plain[i + 1], b = plain[i + 2], grey = (r * 77 + g * 150 + b * 29) >> 8;
            into[i] = Step(r, grade[i]);
            into[i + 1] = Step(g, grade[i + 1]);
            into[i + 2] = Step(b, grade[i + 2]);
            into[i + 3] = 255;

            byte Step(int own, int other)
            {
                int left = grey + (((own - grey) * keep) >> 8);
                return (byte)(left + (((other - left) * over) >> 8));
            }
        }
    }

    private static (int At, float Share) Cell(float value)
    {
        float x = Math.Max(0f, Math.Min(1f, value / 255f)) * (Side - 1);
        int at = Math.Min(Side - 2, (int)x);
        return (at, x - at);
    }

    private static float Mix(float a, float b, float t) => a + (b - a) * t;
}
