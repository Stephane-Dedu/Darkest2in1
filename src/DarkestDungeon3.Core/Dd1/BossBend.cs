using System;
using System.Collections.Generic;
using DarkestDungeon3.Core.Presentation;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>
/// What a boss does beside its poses or clips: a blow throws the whole of it (<see cref="BlowRules"/>) and runs through its body, a
/// tremble while it winds up, and the weight that shifts from foot to foot. It bends more the higher up a place lies. The figure is
/// about 1 tall and looks to -x.
/// </summary>
public sealed class BossBend
{
    /// <summary>So many heights are told apart, up to <see cref="Tall"/>.</summary>
    public const int Heights = 12;
    public const float Tall = 1.3f;
    private const int MostHits = 4;

    private struct Hit { public float At, Units, Lean, Stands; public BlowKind Kind; public int Round; }

    private readonly List<Hit> _hits = new();
    private readonly float _own;
    private float _bent;

    /// <summary>How far each height is moved across and into the picture, and what the blow leaves of its width and height.</summary>
    public readonly float[] Across = new float[Heights], Deep = new float[Heights];
    /// <summary>How far each height is turned round the upright, in radians.</summary>
    public readonly float[] Turn = new float[Heights];
    /// <summary>Whether it is turned at all now.</summary>
    public bool Turns { get; private set; }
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

    /// <param name="kind">What struck it. With None it is thrown as one piece.</param>
    /// <param name="round">Which way round the blow takes its shoulders along: 1 or -1.</param>
    public void Struck(float at, float units, float degrees, float stands, BlowKind kind = BlowKind.None, int round = 1)
    {
        if (_hits.Count == MostHits) _hits.RemoveAt(0);
        _hits.Add(new Hit { At = at, Units = units, Lean = degrees * (float)Math.PI / 180f, Stands = stands, Kind = kind, Round = round < 0 ? -1 : 1 });
    }

    // ---- What runs through it ----

    private const float MostTurn = .5f, Breast = .58f, Sway = 1.15f;

    // How much of the head's way a height takes part in, and of the shoulders'.
    private static float Heads(float high) => Math.Max(0f, Math.Min(1.3f, (high - .68f) / .26f));
    private static float Shoulders(float high) => Smooth((high - .28f) / .36f);
    private static float Smooth(float t) { t = Math.Max(0f, Math.Min(1f, t)); return t * t * (3f - 2f * t); }
    private static float Hump(float t) => t <= 0f || t >= 1f ? 0f : (float)Math.Sin(Math.PI * t);

    /// <summary>How far a height gives beside the throw, in parts of the lean: the breast goes first, the head stays behind for a moment and
    /// then whips after it. Over a point they double up.</summary>
    private static float Gives(BlowKind kind, float high, float since)
    {
        var (breast, stays, whips) = kind switch
        {
            BlowKind.Cut => (.55f, .40f, .80f), BlowKind.Blunt => (.85f, .55f, 1.05f), BlowKind.Stab => (1f, 0f, -1.1f),
            BlowKind.Shot => (.50f, .30f, .70f), BlowKind.Thrown => (.50f, .30f, .60f), BlowKind.Force => (.20f, .20f, .75f), _ => (0f, 0f, 0f),
        };
        if (breast == 0f || since <= 0f) return 0f;
        float from = (high - (kind == BlowKind.Stab ? Breast - .1f : Breast)) / .2f, head = Heads(high);
        float gives = breast * (float)Math.Exp(-from * from) * Reeling.Swing(since, .46f, .15f);
        return head <= 0f ? gives : gives + head * (whips * Reeling.Swing(since - .045f, .42f, .18f) - stays * Hump(since / .09f));
    }

    /// <summary>How far a height is turned, in parts of the lean: the shoulders go with the edge, the head a little later and farther.</summary>
    private static float Twists(BlowKind kind, float high, float since)
    {
        float most = kind switch { BlowKind.Cut => 2f, BlowKind.Shot => 1.6f, BlowKind.Thrown => 1.1f, BlowKind.Blunt => .7f, BlowKind.Stab => .4f, BlowKind.Force => .3f, _ => 0f };
        float head = Heads(high);
        return most == 0f ? 0f : most * Shoulders(high) * (1f + .25f * head) * Reeling.Swing(since - .01f - .045f * head, .56f, .19f);
    }

    /// <summary>How far a place between two heights is turned: what is left of its way, and what goes over into the other.</summary>
    public (float Stays, float Goes) Turned(int row, float part)
    {
        float turn = Turn[row] + (Turn[row + 1] - Turn[row]) * part, twice = turn * turn;
        return (1f - twice * (.5f - twice / 24f), turn * (1f - twice / 6f));       // cosine and sine, near enough below MostTurn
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
        // For as long as DD2 holds them hurt they do not stand quite still.
        float sways = 0f;
        if (_hits.Count > 0 && _hits[_hits.Count - 1] is { Kind: not BlowKind.None } last)
            sways = .5f * Smooth((now - last.At - .35f) / .3f) * (float)Math.Sin(2.0 * Math.PI * (now - last.At - .35f) / Sway);
        Turns = false;
        for (int row = 0; row < Heights; row++)
        {
            float high = Tall * row / (Heights - 1), across = shudder, deep = 0f, turn = 0f;
            foreach (var hit in _hits)
            {
                float gone = now - hit.At - hit.Stands, thrown = BlowRules.Thrown(gone - .03f * high);
                across += thrown * (hit.Units + hit.Lean * high);
                if (hit.Kind == BlowKind.None) continue;
                across += hit.Lean * Gives(hit.Kind, high, gone);
                turn += hit.Round * hit.Lean * Twists(hit.Kind, high, gone);
            }
            across += _bent * high * (1f + sways);
            Turn[row] = Math.Max(-MostTurn, Math.Min(MostTurn, turn));
            Turns |= Math.Abs(turn) > 1e-4f;
            if (!falls)
            {
                float own = now + _own * 20f;
                across += .009f * high * high * (float)Math.Sin(own * 1.7f - high * 1.2f) + winds * .0035f * high * (float)Math.Sin(now * 58f);
                deep = .012f * high * high * (float)Math.Sin(own * 1.15f - high * .9f);
            }
            (Across[row], Deep[row]) = (across, deep);
        }
        (High, Wide) = (1f - .05f * most, 1f + .035f * most);
    }
}
