using System; // woven
using System.Collections.Generic; // woven

namespace DarkestDungeon3.Core.Presentation;

public sealed class TownPicker
{
    private readonly List<Shape> _shapes = new();

    private sealed class Shape
    {
        public string Id;
        public float[] Points;
        public int[] Triangles;
        public float X0 = float.MaxValue, Y0 = float.MaxValue, Z0 = float.MaxValue, X1 = float.MinValue;
        public float Y1 = float.MinValue, Z1 = float.MinValue;
    }

    public void Add(string id, float[] points, int[] triangles)
    {
        if (id != null && points != null && triangles != null && triangles.Length != 0)
        {
            var shape = new Shape { Id = id, Points = points, Triangles = triangles };
            for (int i = 0; i + 2 < points.Length; i += 3)
            {
                shape.X0 = Math.Min(shape.X0, points[i]);
                shape.X1 = Math.Max(shape.X1, points[i]);
                shape.Y0 = Math.Min(shape.Y0, points[i + 1]);
                shape.Y1 = Math.Max(shape.Y1, points[i + 1]);
                shape.Z0 = Math.Min(shape.Z0, points[i + 2]);
                shape.Z1 = Math.Max(shape.Z1, points[i + 2]);
            }
            _shapes.Add(shape);
        }
    }

    public string Pick(HamletLayout.Point from, HamletLayout.Point along)
    {
        string found = null;
        float nearest = float.MaxValue;
        foreach (var shape in _shapes)
        {
            if (Reaches(shape, from, along, nearest))
            {
                float distance = Nearest(shape, from, along, nearest);
                if (distance < nearest)
                {
                    nearest = distance;
                    found = shape.Id;
                }
            }
        }
        return found;
    }

    private static bool Reaches(Shape s, HamletLayout.Point o, HamletLayout.Point d, float limit)
    {
        float near = 0f;
        float far = limit;
        if (Slab(o.X, d.X, s.X0, s.X1, ref near, ref far) && Slab(o.Y, d.Y, s.Y0, s.Y1, ref near, ref far))
            return Slab(o.Z, d.Z, s.Z0, s.Z1, ref near, ref far);
        return false;
    }

    private static bool Slab(float o, float d, float low, float high, ref float near, ref float far)
    {
        if (Math.Abs(d) < 1E-09f)
        {
            if (o >= low) return o <= high;
            return false;
        }
        float a = (low - o) / d;
        float b = (high - o) / d;
        if (a > b)
        {
            float num = b;
            b = a;
            a = num;
        }
        near = Math.Max(near, a);
        far = Math.Min(far, b);
        return near <= far;
    }

    private static float Nearest(Shape s, HamletLayout.Point o, HamletLayout.Point d, float limit)
    {
        var p = s.Points;
        var t = s.Triangles;
        for (int i = 0; i + 2 < t.Length; i += 3)
        {
            int a = t[i] * 3;
            int b = t[i + 1] * 3;
            int c = t[i + 2] * 3;
            float e1x = p[b] - p[a];
            float e1y = p[b + 1] - p[a + 1];
            float e1z = p[b + 2] - p[a + 2];
            float e2x = p[c] - p[a];
            float e2y = p[c + 1] - p[a + 1];
            float e2z = p[c + 2] - p[a + 2];
            float hx = d.Y * e2z - d.Z * e2y;
            float hy = d.Z * e2x - d.X * e2z;
            float hz = d.X * e2y - d.Y * e2x;
            float det = e1x * hx + e1y * hy + e1z * hz;
            if (Math.Abs(det) < 1E-12f) continue;
            float f = 1f / det;
            float sx = o.X - p[a];
            float sy = o.Y - p[a + 1];
            float sz = o.Z - p[a + 2];
            float u = f * (sx * hx + sy * hy + sz * hz);
            if (u < 0f || u > 1f) continue;
            float qx = sy * e1z - sz * e1y;
            float qy = sz * e1x - sx * e1z;
            float qz = sx * e1y - sy * e1x;
            float v = f * (d.X * qx + d.Y * qy + d.Z * qz);
            if (!(v < 0f) && !(u + v > 1f))
            {
                float distance = f * (e2x * qx + e2y * qy + e2z * qz);
                if (distance > 0f && distance < limit) limit = distance;
            }
        }
        return limit;
    }
}
