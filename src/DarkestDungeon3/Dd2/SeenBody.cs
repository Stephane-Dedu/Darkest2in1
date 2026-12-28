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
            for (int i = 0; i < Points.Count; i++)
            {
                var point = stands.MultiplyPoint3x4(Points[i]);
                part.At[i] = On(point, out part.Deep[i]);
                part.Looks[i] = Vector3.Dot(stands.MultiplyVector(Ways[i]).normalized, (Eye - point).normalized) > Turned;
                Low = Vector2.Min(Low, part.At[i]);
                High = Vector2.Max(High, part.At[i]);
            }
            Parts.Add(part);
        }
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
            for (int f = 0; f < faces.Length; f += 3)
            {
                Vector2 a = part.At[faces[f]] - at, b = part.At[faces[f + 1]] - at, c = part.At[faces[f + 2]] - at;
                float ab = a.x * b.y - a.y * b.x, bc = b.x * c.y - b.y * c.x, ca = c.x * a.y - c.y * a.x, all = ab + bc + ca;
                if (all == 0f || !(ab >= 0f && bc >= 0f && ca >= 0f || ab <= 0f && bc <= 0f && ca <= 0f)) continue;
                float d = (part.Deep[faces[f]] * bc + part.Deep[faces[f + 1]] * ca + part.Deep[faces[f + 2]] * ab) / all;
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
        for (int f = 0; f < all.Length; f += 3)
        {
            int a = all[f], b = all[f + 1], c = all[f + 2];
            if (!part.Looks[a] && !part.Looks[b] && !part.Looks[c]) continue;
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
