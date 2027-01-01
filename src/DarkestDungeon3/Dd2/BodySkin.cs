using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// The points of one of a fight's bodies and the bones they follow. DD2 keeps both from scripts, but Unity says where every point is in a
/// pose (BakeMesh). So an unseen double is asked: once with every bone where it was drawn, for the points at rest, and then with three
/// bones a step aside at a time, for how much each point goes along with them. That takes a millisecond or two a question: a fight asks
/// one in a frame until all is known (<see cref="Prepare"/>), and a mark that comes earlier asks for the bones near it at once.
/// </summary>
internal sealed class BodySkin
{
    private const int Questions = 14;        // the most for one mark, three bones each
    private const int Pulls = 4;             // a point follows so many bones at most
    private const float Enough = .985f, Least = .01f;

    private static readonly Dictionary<Mesh, BodySkin> Known = new();

    /// <summary>The Flayer's bones are nobody's business: its skin has to be asked where it is in every frame.</summary>
    internal readonly bool Hidden;

    internal Vector3[] Rest { get; private set; }
    internal readonly Matrix4x4[] Binds;
    internal int[] Faces { get; private set; }
    private short[] _bone;                   // by point, four each
    private float[] _much;
    private float[] _found;                  // by point: how much of it is explained
    private readonly bool[] _asked;
    private readonly Vector3[] _drawn;       // where each bone was when the body was made
    private int _left;
    private Transform[] _bones;
    private GameObject _home;
    private SkinnedMeshRenderer _double;
    private Mesh _answer;
    private static readonly List<Vector3> Points = new();

    /// <summary>What is known of this body, or null when it keeps its secret.</summary>
    internal static BodySkin Of(SkinnedMeshRenderer body)
    {
        var mesh = body.sharedMesh;
        if (mesh == null) return null;
        if (!Known.TryGetValue(mesh, out var skin)) Known[mesh] = skin = new BodySkin(mesh, body.bones.Length == 0);
        return skin.Rest == null ? null : skin;
    }

    /// <summary>One question for the first of these bodies that is not known through and through.</summary>
    /// <returns>Whether there was anything left to ask.</returns>
    internal static bool Prepare(IEnumerable<SkinnedMeshRenderer> bodies)
    {
        foreach (var body in bodies)
        {
            if (body == null || body.sharedMesh == null) continue;
            bool met = Known.ContainsKey(body.sharedMesh);
            if (Of(body) is not { } skin) { if (met) continue; return true; }
            if (!met) return true;
            if (skin._left == 0) continue;
            skin.Learn(Enumerable.Range(0, skin._asked.Length).Where(bone => !skin._asked[bone]).Take(3).ToList());
            return true;
        }
        return false;
    }

    internal static void Forget()
    {
        foreach (var skin in Known.Values) skin.LetGo();
        Known.Clear();
    }

    private BodySkin(Mesh mesh, bool hidden)
    {
        Hidden = hidden;
        Binds = mesh.bindposes;
        if (Binds == null || Binds.Length == 0) return;
        _drawn = Binds.Select(bind => (Vector3)bind.inverse.GetColumn(3)).ToArray();
        _asked = new bool[Binds.Length];
        if (mesh.isReadable) { Read(mesh); return; }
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
        if (Points.Count == 0 || Points.Count != mesh.vertexCount) { LetGo(); return; }
        Rest = Points.ToArray();
        Faces = _answer.triangles;
        if (hidden) { LetGo(); return; }
        (_bone, _much, _found, _left) = (new short[Rest.Length * Pulls], new float[Rest.Length * Pulls], new float[Rest.Length], Binds.Length);
    }

    // A body of our own (Sir Vilhelm's) keeps no secrets.
    private void Read(Mesh mesh)
    {
        var weights = mesh.boneWeights;
        if (weights.Length != mesh.vertexCount) return;
        (_bone, _much) = (new short[weights.Length * Pulls], new float[weights.Length * Pulls]);
        for (int i = 0, k = 0; i < weights.Length; i++, k += Pulls)
        {
            (_bone[k], _much[k]) = ((short)weights[i].boneIndex0, weights[i].weight0);
            (_bone[k + 1], _much[k + 1]) = ((short)weights[i].boneIndex1, weights[i].weight1);
            (_bone[k + 2], _much[k + 2]) = ((short)weights[i].boneIndex2, weights[i].weight2);
            (_bone[k + 3], _much[k + 3]) = ((short)weights[i].boneIndex3, weights[i].weight3);
        }
        Rest = mesh.vertices;
        Faces = mesh.triangles;
    }

    private void LetGo()
    {
        if (_home != null) UnityEngine.Object.Destroy(_home);
        if (_answer != null) UnityEngine.Object.Destroy(_answer);
        (_home, _double, _answer, _bones) = (null, null, null, null);
    }

    private void Ask()
    {
        _double.BakeMesh(_answer, useScale: true);
        _answer.GetVertices(Points);
    }

    /// <summary>The bones these points follow, up to four each, and how much; null for a point whose bones were not found, and
    /// for a body that hides them.</summary>
    internal (int Bone, float Much)[][] PullsOn(IReadOnlyList<int> points)
    {
        if (Hidden) return null;
        if (_left > 0 && _double != null && points.Any(point => _found[point] < Enough))
        {
            int looks = Mathf.Min(24, points.Count);
            var some = Enumerable.Range(0, looks).Select(i => Rest[points[i * points.Count / looks]]).ToArray();
            var near = Enumerable.Range(0, _asked.Length).Where(bone => !_asked[bone])
                .OrderBy(bone => some.Min(point => (_drawn[bone] - point).sqrMagnitude)).ToList();
            for (int asked = 0; asked < Questions && asked * 3 < near.Count && points.Any(point => _found[point] < Enough); asked++)
                Learn(near.Skip(asked * 3).Take(3).ToList());
        }
        var pulls = new (int, float)[points.Count][];
        var own = new List<(int Bone, float Much)>(Pulls);
        for (int i = 0; i < pulls.Length; i++)
        {
            own.Clear();
            float all = 0f;
            for (int k = points[i] * Pulls; k < (points[i] + 1) * Pulls; k++)
            {
                if (_much[k] <= Least) continue;
                own.Add((_bone[k], _much[k]));
                all += _much[k];
            }
            if (all < .5f) continue;
            var pull = pulls[i] = new (int, float)[own.Count];
            for (int k = 0; k < pull.Length; k++) pull[k] = (own[k].Bone, own[k].Much / all);
        }
        return pulls;
    }

    // One steps to the right, one up, one ahead: the way a point goes tells the three apart.
    private void Learn(List<int> bones)
    {
        for (int axis = 0; axis < bones.Count; axis++) _bones[bones[axis]].localPosition = _drawn[bones[axis]] + Axis(axis);
        Ask();
        for (int axis = 0; axis < bones.Count; axis++)
        {
            _bones[bones[axis]].localPosition = _drawn[bones[axis]];
            _asked[bones[axis]] = true;
        }
        _left -= bones.Count;
        int right = bones[0], up = bones.Count > 1 ? bones[1] : -1, ahead = bones.Count > 2 ? bones[2] : -1;
        var rest = Rest;
        for (int i = 0; i < rest.Length; i++)
        {
            var goes = Points[i];
            float x = goes.x - rest[i].x, y = goes.y - rest[i].y, z = goes.z - rest[i].z;
            if (x > Least) Follow(i, right, x);
            if (y > Least && up >= 0) Follow(i, up, y);
            if (z > Least && ahead >= 0) Follow(i, ahead, z);
        }
        if (_left == 0) LetGo();

        static Vector3 Axis(int axis) => axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;
    }

    // The four bones that pull a point most are kept.
    private void Follow(int point, int bone, float much)
    {
        if (much <= Least) return;
        if (much > 1f) much = 1f;
        _found[point] += much;
        int least = point * Pulls;
        for (int k = least + 1; k < (point + 1) * Pulls; k++) if (_much[k] < _much[least]) least = k;
        if (_much[least] >= much) return;
        _much[least] = much;
        _bone[least] = (short)bone;
    }
}
