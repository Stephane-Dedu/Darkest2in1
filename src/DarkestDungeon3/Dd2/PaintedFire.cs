using DarkestDungeon3.Core.Dungeon; // woven
using UnityEngine; // woven

namespace DarkestDungeon3.Dd2;

internal sealed class PaintedFire : MonoBehaviour, IPaintedMotion
{
    private Mesh _mesh;
    private PaintedScenery.Part _part;
    private Vector2[] _cards, _shown;
    private int _step;

    internal void Light(Mesh mesh, Vector2[] cards, PaintedScenery.Part part)
    {
        _mesh = mesh;
        _part = part;
        _cards = cards;
        _shown = new Vector2[cards.Length];
        _step = -1;
        mesh.MarkDynamic();
        Show(0f);
    }

    public void Show(float seconds)
    {
        int step = PaintedScenery.Step(seconds, _part.Clump, in _part.Sheet);
        if (step != _step)
        {
            _step = step;
            for (int i = 0; i < _cards.Length; i++)
            {
                var(u, v) = _part.Sheet.Corner(_cards[i].x, _cards[i].y, step);
                _shown[i] = new Vector2(u, v);
            }
            _mesh.uv = _shown;
        }
    }
}
