using System;
using System.Collections.Generic;
using DarkestDungeon3.Core.Presentation;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>
/// What a boss does beside its poses or clips: a blow throws the whole of it (<see cref="BlowRules"/>), a tremble while it winds up, and
/// the weight that shifts from foot to foot. It bends more the higher up a place lies. The figure is about 1 tall and looks to -x.
/// </summary>
public sealed class BossBend
{
    /// <summary>So many heights are told apart, up to <see cref="Tall"/>.</summary>
    public const int Heights = 12;
    public const float Tall = 1.3f;
    private const int MostHits = 4;

    private struct Hit { public float At, Units, Lean, Stands; }

    private readonly List<Hit> _hits = new();
    private readonly float _own;
    private float _bent;

    /// <summary>How far each height is moved across and into the picture, and what the blow leaves of its width and height.</summary>
    public readonly float[] Across = new float[Heights], Deep = new float[Heights];
    public float Wide { get; private set; } = 1f;
    public float High { get; private set; } = 1f;

    /// <param name="own">From 0 to 1, another one for each figure: no two of them sway together.</param>
    public BossBend(float own) => _own = own;

    public void Reset()
    {
        _hits.Clear();
        _bent = 0f;
    }

    /// <summary>The row of the tables a height belongs to, and how far on the way to the next one (after the point).</summary>
    public static float Row(float height) => Math.Max(0f, Math.Min(1f, height / Tall)) * (Heights - 1.001f);

    public void Struck(float at, float units, float degrees, float stands)
    {
        if (_hits.Count == MostHits) _hits.RemoveAt(0);
        _hits.Add(new Hit { At = at, Units = units, Lean = degrees * (float)Math.PI / 180f, Stands = stands });
    }

    /// <param name="action">What it does, and since when.</param>
    /// <param name="let">DD2's camera has left it.</param>
    /// <param name="passed">Since the last picture.</param>
    public void Step(float now, float passed, string action, float since, bool let)
    {
        float most = 0f, shudder = 0f;
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (now - _hits[i].At > BossLife.Longest + 1f) _hits.RemoveAt(i);
        foreach (var hit in _hits)
        {
            most = Math.Max(most, BlowRules.Thrown(now - hit.At - hit.Stands) * Math.Min(1f, hit.Lean / .16f));
            shudder += .006f * BlowRules.Shudders(now - hit.At, hit.Stands);
        }
        bool falls = action == "death";
        float winds = action.StartsWith("ready", StringComparison.Ordinal) ? Math.Min(1f, Math.Max(0f, now - since - .2f) / .4f) : 0f;
        // Whoever is hurt stays a little bent for as long as DD2 looks at them.
        float bent = action == "hurt" && !let && _hits.Count > 0 && now - since > .1f ? .42f * _hits[_hits.Count - 1].Lean : 0f;
        _bent += (bent - _bent) * (1f - (float)Math.Exp((bent > _bent ? -11f : -6f) * passed));
        for (int row = 0; row < Heights; row++)
        {
            float high = Tall * row / (Heights - 1), across = shudder, deep = 0f;
            foreach (var hit in _hits)
            {
                float thrown = BlowRules.Thrown(now - hit.At - hit.Stands - .03f * high);
                across += thrown * (hit.Units + hit.Lean * high);
            }
            across += _bent * high;
            if (!falls)
            {
                float turn = now + _own * 20f;
                across += .009f * high * high * (float)Math.Sin(turn * 1.7f - high * 1.2f) + winds * .0035f * high * (float)Math.Sin(now * 58f);
                deep = .012f * high * high * (float)Math.Sin(turn * 1.15f - high * .9f);
            }
            (Across[row], Deep[row]) = (across, deep);
        }
        (High, Wide) = (1f - .05f * most, 1f + .035f * most);
    }
}
