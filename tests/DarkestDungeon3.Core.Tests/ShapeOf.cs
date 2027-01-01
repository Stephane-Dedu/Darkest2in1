using DarkestDungeon3.Core.Dd1;

namespace DarkestDungeon3.Core.Tests;

/// <summary>A boss's corners in arrays. The mod itself has them written straight into what it gives to Unity.</summary>
internal static unsafe class ShapeOf
{
    [ThreadStatic] private static float[] _rest;          // what these tests do not look at

    public static void Shape(this IBossLife life, int from, int to, float[] places)
    {
        if (_rest == null || _rest.Length < places.Length * 2) _rest = new float[places.Length * 2];
        fixed (float* p = places, rest = _rest) life.Shape(from, to, p, rest, rest + places.Length);
    }

    public static (float[] Places, float[] Normals, float[] Contour) All(this BossBones life)
    {
        float[] places = new float[life.Corners * 3], normals = new float[places.Length], contour = new float[places.Length];
        fixed (float* p = places, n = normals, c = contour) life.Shape(0, life.Corners, p, n, c);
        return (places, normals, contour);
    }
}
