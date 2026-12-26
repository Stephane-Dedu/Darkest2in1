using System.Collections.Generic; // woven
using System.Linq; // woven
using DarkestDungeon3.Core.Presentation; // woven
using UnityEngine; // woven
using UnityEngine.Rendering; // woven

namespace DarkestDungeon3.Dd2;

internal sealed class Crow
{
    private PaintedTown.Flock _flock;
    private int _index;
    private Transform _body, _left, _right;

    internal void Move(double clock)
    {
        var(x, y, z, heading, wings) = _flock.Bird(clock, _index);
        _body.localPosition = new Vector3(x, y, z);
        _body.localRotation = Quaternion.Euler(0f, heading, 0f);
        _left.localRotation = Quaternion.Euler(0f, 0f, 0f - wings);
        _right.localRotation = Quaternion.Euler(0f, 0f, wings);
    }

    internal static List<Crow> Fly(IReadOnlyList<PaintedTown.Flock> flocks, Transform root, int layer, int queue,
        Shader veil, List<Object> owned)
    {
        var crows = new List<Crow>();
        if (flocks.Count == 0) return crows;
        var feathers = new Material(veil) { name = "Crows", color = new Color(0.03f, 0.026f, 0.034f, 0.96f),
            renderQueue = queue };
        owned.Add(feathers);
        var body = Shape("Crow body", new[] { 0f, 0.3f, 0.045f, 0.2f, 0.05f, -0.05f, 0.1f, -0.3f, 0f, -0.26f, -0.1f, -0.3f,
            -0.05f, -0.05f, -0.045f, 0.2f });
        var right = Shape("Crow right wing",
            new[] { 0.02f, 0.1f, 0.2f, 0.19f, 0.36f, 0.15f, 0.5f, 0.02f, 0.44f, 0.02f, 0.46f, -0.05f, 0.39f, -0.02f, 0.38f,
            -0.1f, 0.3f, -0.05f, 0.16f, -0.1f, 0.02f, -0.08f });
        var left = Shape("Crow left wing",
            new[] { -0.02f, 0.1f, -0.2f, 0.19f, -0.36f, 0.15f, -0.5f, 0.02f, -0.44f, 0.02f, -0.46f, -0.05f, -0.39f, -0.02f,
            -0.38f, -0.1f, -0.3f, -0.05f, -0.16f, -0.1f, -0.02f, -0.08f });
        foreach (var flock in flocks)
        {
            for (int i = 0; i < flock.Count; i++)
            {
                var crow = new Crow { _flock = flock, _index = i, _body = Piece("Crow", body, root) };
                crow._body.localScale = Vector3.one * flock.Size;
                crow._left = Piece("Left wing", left, crow._body);
                crow._right = Piece("Right wing", right, crow._body);
                crows.Add(crow);
            }
        }
        return crows;
        Transform Piece(string name, Mesh mesh, Transform parent)
        {
            var gameObject = new GameObject(name);
            gameObject.layer = layer;
            gameObject.transform.SetParent(parent, worldPositionStays: false);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var meshRenderer = gameObject.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = feathers;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            return gameObject.transform;
        }
        Mesh Shape(string name, float[] outline)
        {
            var corners = new Vector3[outline.Length / 2];
            for (int j = 0; j < corners.Length; j++) corners[j] = new Vector3(outline[j * 2], 0f, outline[j * 2 + 1]);
            var triangles = new List<int>();
            for (int k = 1; k + 1 < corners.Length; k++) triangles.AddRange(new int[] { 0, k, k + 1, 0, k + 1, k });
            var mesh = new Mesh { name = name, vertices = corners,
                colors32 = Enumerable.Repeat(new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue),
                corners.Length).ToArray(), triangles = triangles.ToArray() };
            mesh.RecalculateBounds();
            mesh.UploadMeshData(markNoLongerReadable: true);
            owned.Add(mesh);
            return mesh;
        }
    }
}
