using System.Collections.Generic;
using Assets.Code.Combat;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// How far one of DD2's own bodies reaches, for the camera of a close-up: the outermost points of its skin as it stands, from its feet.
/// The boxes that Unity keeps round a body do not tell it: the swine brute's ends below his knees. What a body carries does not count.
/// </summary>
internal static class Girth
{
    // To the top and to the right, each also for what stands nearer to the camera: a cannon's shield looks taller than the barrel behind it.
    private static readonly Vector3[] Ways = { new(0f, 1f, 0f), new(0f, 1f, -.35f), new(1f, 0f, 0f), new(1f, 0f, -.35f) };
    private static readonly List<Vector3> Points = new();
    private static Mesh _pose;

    internal const int Tops = 2;        // so many of the points are the top, the others the right edge

    /// <summary>Which body it has now: DD2 gives some of them another one, when they wake or turn into something else.</summary>
    internal static Mesh Body(CombatActorBhv fighter)
    {
        foreach (var body in SeenBody.BodiesOf(fighter)) return body.sharedMesh;
        return null;
    }

    /// <summary>Of both the one that reaches farther, point by point. The second may be null.</summary>
    internal static Vector3[] Larger(Vector3[] one, Vector3[] other)
    {
        if (other == null) return one;
        var most = new Vector3[one.Length];
        for (int way = 0; way < most.Length; way++) most[way] = Vector3.Dot(other[way] - one[way], Ways[way]) > 0f ? other[way] : one[way];
        return most;
    }

    /// <summary>Null where nothing of DD2's own is seen, because a figure of ours stands there.</summary>
    internal static Vector3[] Measure(CombatActorBhv fighter)
    {
        if (_pose == null) _pose = new Mesh { name = "DD3 girth", hideFlags = HideFlags.HideAndDontSave };
        var feet = fighter.transform.position;
        Vector3[] outermost = null;
        foreach (var body in SeenBody.BodiesOf(fighter))
        {
            body.BakeMesh(_pose, useScale: true);
            _pose.GetVertices(Points);
            if (Points.Count == 0) continue;
            var stands = body.transform.localToWorldMatrix;
            var turned = stands.transpose;
            bool first = outermost == null;
            outermost ??= new Vector3[Ways.Length];
            for (int way = 0; way < Ways.Length; way++)
            {
                var along = turned.MultiplyVector(Ways[way]);
                float x = along.x, y = along.y, z = along.z, most = float.NegativeInfinity;
                int best = 0;
                for (int i = 0; i < Points.Count; i++)
                {
                    var point = Points[i];
                    float far = point.x * x + point.y * y + point.z * z;
                    if (far > most) (most, best) = (far, i);
                }
                var at = stands.MultiplyPoint3x4(Points[best]) - feet;
                if (first || Vector3.Dot(at - outermost[way], Ways[way]) > 0f) outermost[way] = at;
            }
        }
        return outermost;
    }
}
