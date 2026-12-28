using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// The points of one of DD2's bodies and the bones they follow. DD2 keeps both from scripts, but Unity says where every point is in a
/// pose (BakeMesh). So an unseen double is asked: once with every bone where it was drawn, for the points at rest, and then with three
/// bones a step aside at a time, for how much each point goes along with them. Only the bones near a mark are asked about.
/// </summary>
internal sealed class BodySkin
{
    private const int Questions = 14;        // the most for one mark, three bones each
    private const float Enough = .985f;

    private static readonly Dictionary<Mesh, BodySkin> Known = new();

    internal readonly Vector3[] Rest;
    internal readonly Matrix4x4[] Binds;
    internal readonly int[] Faces;
    private readonly float[][] _pulls;       // by bone: how much each point follows it, once asked
    private readonly float[] _found;         // by point: how much of it is explained
    private readonly Transform[] _bones;
    private readonly GameObject _home;
    private readonly SkinnedMeshRenderer _double;
    private readonly Mesh _answer;
    private readonly List<Vector3> _points = new();

    /// <summary>What is known of this body, or null when it keeps its secret.</summary>
    internal static BodySkin Of(SkinnedMeshRenderer body)
    {
        var mesh = body.sharedMesh;
        if (mesh == null) return null;
        if (!Known.TryGetValue(mesh, out var skin)) Known[mesh] = skin = new BodySkin(mesh);
        return skin.Rest == null || skin._double == null ? null : skin;
    }

    internal static void Forget()
    {
        foreach (var skin in Known.Values)
        {
            if (skin._home != null) UnityEngine.Object.Destroy(skin._home);
            if (skin._answer != null) UnityEngine.Object.Destroy(skin._answer);
        }
        Known.Clear();
    }

    private BodySkin(Mesh mesh)
    {
        Binds = mesh.bindposes;
        if (Binds == null || Binds.Length == 0) return;
        _home = new GameObject("DD3 body double") { hideFlags = HideFlags.HideAndDontSave };
        _bones = new Transform[Binds.Length];
        for (int i = 0; i < _bones.Length; i++)
        {
            var drawn = Binds[i].inverse;
            _bones[i] = new GameObject("bone").transform;
            _bones[i].SetParent(_home.transform, false);
            _bones[i].localPosition = drawn.GetColumn(3);
            _bones[i].localRotation = drawn.rotation;
            _bones[i].localScale = drawn.lossyScale;
        }
        _double = _home.AddComponent<SkinnedMeshRenderer>();
        _double.forceRenderingOff = true;
        _double.sharedMesh = mesh;
        _double.bones = _bones;
        _double.rootBone = _home.transform;
        _answer = new Mesh { name = "DD3 body double", hideFlags = HideFlags.HideAndDontSave };
        Ask();
        if (_points.Count == 0 || _points.Count != mesh.vertexCount) return;
        Rest = _points.ToArray();
        Faces = _answer.triangles;
        _pulls = new float[Binds.Length][];
        _found = new float[Rest.Length];
    }

    private void Ask()
    {
        _double.BakeMesh(_answer, useScale: true);
        _answer.GetVertices(_points);
    }

    /// <summary>The bones these points follow, up to four each, and how much; null for a point whose bones were not found.</summary>
    internal (int Bone, float Much)[][] PullsOn(IReadOnlyList<int> points)
    {
        var some = Enumerable.Range(0, Mathf.Min(24, points.Count)).Select(i => Rest[points[i * points.Count / Mathf.Min(24, points.Count)]]).ToArray();
        var near = Enumerable.Range(0, _bones.Length).Where(bone => _pulls[bone] == null)
            .OrderBy(bone => some.Min(point => (_bones[bone].localPosition - point).sqrMagnitude)).ToList();
        for (int asked = 0; asked < Questions && asked * 3 < near.Count && points.Any(point => _found[point] < Enough); asked++)
            Learn(near.Skip(asked * 3).Take(3).ToList());
        var bones = Enumerable.Range(0, _bones.Length).Where(bone => _pulls[bone] != null).ToList();
        var pulls = new (int, float)[points.Count][];
        for (int i = 0; i < pulls.Length; i++)
        {
            var own = bones.Select(bone => (Bone: bone, Much: _pulls[bone][points[i]])).Where(pull => pull.Much > .01f)
                .OrderByDescending(pull => pull.Much).Take(4).ToArray();
            float all = own.Sum(pull => pull.Much);
            if (all < .5f) continue;
            pulls[i] = own.Select(pull => (pull.Bone, pull.Much / all)).ToArray();
        }
        return pulls;
    }

    // One steps to the right, one up, one ahead: the way a point goes tells the three apart.
    private void Learn(List<int> bones)
    {
        for (int axis = 0; axis < bones.Count; axis++) _bones[bones[axis]].localPosition += Axis(axis);
        Ask();
        for (int axis = 0; axis < bones.Count; axis++)
        {
            _bones[bones[axis]].localPosition -= Axis(axis);
            var pull = _pulls[bones[axis]] = new float[Rest.Length];
            for (int i = 0; i < pull.Length; i++)
            {
                pull[i] = Mathf.Clamp01(_points[i][axis] - Rest[i][axis]);
                _found[i] += pull[i];
            }
        }

        static Vector3 Axis(int axis) => axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;
    }
}
