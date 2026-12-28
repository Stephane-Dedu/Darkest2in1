using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Code.Combat;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>One of a fight's bodies as the camera sees it at this moment: where its skin is on the picture, and what of it
/// looks this way. Flat places are measured in the world's units on the plane through the body's middle.</summary>
internal sealed class SeenBody
{
    private const float Turned = .12f;                // skin that is seen at a flatter angle takes no mark
    private const float Nearer = .24f, Farther = .30f; // what belongs to one place on a body, in depth

    internal sealed class Part
    {
        public SkinnedMeshRenderer Body;
        public BodySkin Skin;
        public Vector2[] At;
        public float[] Deep;
        public bool[] Looks;
    }

    private static readonly List<Vector3> Points = new(), Ways = new();
    private static Mesh _pose;

    internal readonly List<Part> Parts = new();
    internal readonly Vector3 Eye, Right, Up, Ahead;
    internal Vector2 Low, High;
    private readonly float _away;

    internal Vector2 Middle => (Low + High) / 2f;
    internal float Height => High.y - Low.y;

    /// <summary>A weapon, a shield or a cart is not a body; what only glows or smokes is neither.</summary>
    internal static IEnumerable<SkinnedMeshRenderer> BodiesOf(CombatActorBhv actor) => actor.GetComponentsInChildren<SkinnedMeshRenderer>()
        .Where(part => part.enabled && !part.forceRenderingOff && part.sharedMesh is { vertexCount: >= 300 } mesh
            && mesh.name.IndexOf("_wpn_", StringComparison.OrdinalIgnoreCase) < 0 && mesh.name.IndexOf("vfx", StringComparison.OrdinalIgnoreCase) < 0);

    internal SeenBody(CombatActorBhv actor, Camera camera)
    {
        var view = camera.transform;
        (Eye, Right, Up, Ahead) = (view.position, view.right, view.up, view.forward);
        _away = Mathf.Max(.5f, Vector3.Dot(actor.transform.position - Eye, Ahead));
        (Low, High) = (Vector2.positiveInfinity, Vector2.negativeInfinity);
        if (_pose == null) _pose = new Mesh { name = "DD3 pose", hideFlags = HideFlags.HideAndDontSave };
        foreach (var body in BodiesOf(actor))
        {
            if (BodySkin.Of(body) is not { } skin) continue;
            body.BakeMesh(_pose, useScale: true);
            _pose.GetVertices(Points);
            _pose.GetNormals(Ways);
            if (Points.Count != skin.Rest.Length || Ways.Count != Points.Count) continue;
            var stands = body.transform.localToWorldMatrix;
            var part = new Part { Body = body, Skin = skin, At = new Vector2[Points.Count], Deep = new float[Points.Count], Looks = new bool[Points.Count] };
            See(part, stands);
            Parts.Add(part);
        }
    }

    // As On() has it for one point, for twenty thousand: written out, for Mono takes ten times as long over vectors.
    private void See(Part part, Matrix4x4 m)
    {
        float ex = Eye.x, ey = Eye.y, ez = Eye.z, ax = Ahead.x, ay = Ahead.y, az = Ahead.z, rx = Right.x, ry = Right.y, rz = Right.z, ux = Up.x, uy = Up.y, uz = Up.z;
        float m00 = m.m00, m01 = m.m01, m02 = m.m02, m10 = m.m10, m11 = m.m11, m12 = m.m12, m20 = m.m20, m21 = m.m21, m22 = m.m22, x0 = m.m03 - ex, y0 = m.m13 - ey, z0 = m.m23 - ez;
        float left = Low.x, bottom = Low.y, right = High.x, top = High.y;
        for (int i = 0; i < part.At.Length; i++)
        {
            var p = Points[i];
            float x = m00 * p.x + m01 * p.y + m02 * p.z + x0, y = m10 * p.x + m11 * p.y + m12 * p.z + y0, z = m20 * p.x + m21 * p.y + m22 * p.z + z0;
            float deep = x * ax + y * ay + z * az;
            if (deep < .05f) deep = .05f;
            float k = _away / deep, u = (x * rx + y * ry + z * rz) * k, v = (x * ux + y * uy + z * uz) * k;
            part.Deep[i] = deep;
            part.At[i].x = u;
            part.At[i].y = v;
            if (u < left) left = u;
            if (u > right) right = u;
            if (v < bottom) bottom = v;
            if (v > top) top = v;
            var n = Ways[i];
            float nx = m00 * n.x + m01 * n.y + m02 * n.z, ny = m10 * n.x + m11 * n.y + m12 * n.z, nz = m20 * n.x + m21 * n.y + m22 * n.z;
            float faces = -(nx * x + ny * y + nz * z);
            part.Looks[i] = faces > 0f && faces * faces > Turned * Turned * (nx * nx + ny * ny + nz * nz) * (x * x + y * y + z * z);
        }
        (Low, High) = (new Vector2(left, bottom), new Vector2(right, top));
    }

    /// <summary>Where a point of the world is on the picture, and how far away.</summary>
    internal Vector2 On(Vector3 point, out float deep)
    {
        var from = point - Eye;
        deep = Mathf.Max(.05f, Vector3.Dot(from, Ahead));
        return new Vector2(Vector3.Dot(from, Right), Vector3.Dot(from, Up)) * (_away / deep);
    }

    /// <summary>The point of the world that is seen there at that depth.</summary>
    internal Vector3 World(Vector2 at, float deep) => Eye + (Right * at.x + Up * at.y) * (deep / _away) + Ahead * deep;

    /// <summary>The skin under a place on the picture. Beside the body it is the nearest skin, a little inside its edge.</summary>
    internal bool Touch(ref Vector2 at, out float deep)
    {
        if (Under(at, out deep)) return true;
        float nearest = float.MaxValue;
        var best = at;
        foreach (var part in Parts)
            for (int i = 0; i < part.At.Length; i++)
                if (part.Looks[i] && (part.At[i] - at).sqrMagnitude is var away && away < nearest) (nearest, best) = (away, part.At[i]);
        if (nearest == float.MaxValue) return false;
        var inward = (best - at).normalized;
        for (float step = .09f; step >= 0f; step -= .03f)
            if (Under(best + inward * step, out deep)) { at = best + inward * step; return true; }
        return false;
    }

    private bool Under(Vector2 at, out float deep)
    {
        deep = float.MaxValue;
        foreach (var part in Parts)
        {
            var faces = part.Skin.Faces;
            var places = part.At;
            float x = at.x, y = at.y;
            for (int f = 0; f + 2 < faces.Length; f += 3)
            {
                int i = faces[f], j = faces[f + 1], k = faces[f + 2];
                float ax = places[i].x - x, bx = places[j].x - x, cx = places[k].x - x;
                if (ax > 0f && bx > 0f && cx > 0f || ax < 0f && bx < 0f && cx < 0f) continue;
                float ay = places[i].y - y, by = places[j].y - y, cy = places[k].y - y;
                float ab = ax * by - ay * bx, bc = bx * cy - by * cx, ca = cx * ay - cy * ax, all = ab + bc + ca;
                if (all == 0f || !(ab >= 0f && bc >= 0f && ca >= 0f || ab <= 0f && bc <= 0f && ca <= 0f)) continue;
                float d = (part.Deep[i] * bc + part.Deep[j] * ca + part.Deep[k] * ab) / all;
                if (d < deep) deep = d;
            }
        }
        return deep < float.MaxValue;
    }

    /// <summary>The skin of one part that a mark covers: its points, their places on the mark (0 to 1 is the mark), its faces by those points.</summary>
    internal (List<int> Points, List<Vector2> Places, List<int> Faces) Under(Part part, Vector2 at, float deep, Vector2 along, float length, float width)
    {
        var across = new Vector2(-along.y, along.x);
        var points = new List<int>();
        var places = new List<Vector2>();
        var faces = new List<int>();
        var known = new Dictionary<int, int>();
        var all = part.Skin.Faces;
        float reach = (length + width) / 2f;                 // farther from the middle than any corner of the mark
        for (int f = 0; f + 2 < all.Length; f += 3)
        {
            int a = all[f], b = all[f + 1], c = all[f + 2];
            if (!part.Looks[a] && !part.Looks[b] && !part.Looks[c]) continue;
            float left = part.At[a].x - at.x, middle = part.At[b].x - at.x, right = part.At[c].x - at.x;
            if (left > reach && middle > reach && right > reach || left < -reach && middle < -reach && right < -reach) continue;
            float d = (part.Deep[a] + part.Deep[b] + part.Deep[c]) / 3f;
            if (d < deep - Nearer || d > deep + Farther) continue;
            Vector2 pa = Place(a), pb = Place(b), pc = Place(c);
            if (Mathf.Min(pa.x, Mathf.Min(pb.x, pc.x)) >= 1f || Mathf.Max(pa.x, Mathf.Max(pb.x, pc.x)) <= 0f
                || Mathf.Min(pa.y, Mathf.Min(pb.y, pc.y)) >= 1f || Mathf.Max(pa.y, Mathf.Max(pb.y, pc.y)) <= 0f) continue;
            faces.Add(Known(a, pa));
            faces.Add(Known(b, pb));
            faces.Add(Known(c, pc));
        }
        return (points, places, faces);

        Vector2 Place(int point)
        {
            var from = part.At[point] - at;
            return new Vector2(Vector2.Dot(from, along) / length + .5f, Vector2.Dot(from, across) / width + .5f);
        }

        int Known(int point, Vector2 place)
        {
            if (known.TryGetValue(point, out int number)) return number;
            points.Add(point);
            places.Add(place);
            return known[point] = points.Count - 1;
        }
    }
}
