using DarkestDungeon3.Core.Dungeon; // woven
using UnityEngine; // woven

namespace DarkestDungeon3.Dd2;

internal sealed class PaintedSparks : MonoBehaviour, IPaintedMotion
{
    private const float Size = 0.034f, Tall = 1.35f;
    private Mesh _mesh;
    private Vector3[] _corners;
    private Color32[] _colours;
    private Vector3 _foot, _reach;
    private float _shown = float.NaN;

    internal void Light(Mesh mesh, Vector3[] card, int count)
    {
        _mesh = mesh;
        var space = new Bounds(card[0], Vector3.zero);
        foreach (var corner in card) space.Encapsulate(corner);
        _foot = new Vector3(space.center.x, space.min.y, space.center.z);
        _reach = new Vector3(space.extents.x, space.size.y, 0f);
        _corners = new Vector3[count * 4];
        _colours = new Color32[count * 4];
        var triangles = new int[count * 6];
        for (int j = 0; j < count; j++)
        {
            int c = j * 4;
            int t = j * 6;
            triangles[t] = c;
            triangles[t + 1] = c + 2;
            triangles[t + 2] = c + 1;
            triangles[t + 3] = c;
            triangles[t + 4] = c + 3;
            triangles[t + 5] = c + 2;
        }
        mesh.Clear();
        mesh.MarkDynamic();
        Show(0f);
        mesh.uv = new Vector2[count * 4];
        mesh.triangles = triangles;
        mesh.bounds = space;
    }

    public void Show(float seconds)
    {
        if (seconds == _shown) return;
        _shown = seconds;
        for (int i = 0; i < _corners.Length / 4; i++)
        {
            var tuple = PaintedScenery.Spark(seconds, i);
            float x = tuple.X;
            float y = tuple.Y;
            float size = tuple.Size;
            float strength = tuple.Strength;
            var at = _foot + new Vector3(x * _reach.x, y * _reach.y, 0f);
            float half = Size * size;
            _corners[i * 4] = at + Vector3.left * half;
            _corners[i * 4 + 1] = at + Vector3.down * (half * Tall);
            _corners[i * 4 + 2] = at + Vector3.right * half;
            _corners[i * 4 + 3] = at + Vector3.up * (half * Tall);
            var colour = new Color(1f, 0.55f + 0.45f * strength, 0.35f + 0.65f * strength * strength, strength);
            for (int c = 0; c < 4; c++) _colours[i * 4 + c] = colour;
        }
        _mesh.vertices = _corners;
        _mesh.colors32 = _colours;
    }
}
