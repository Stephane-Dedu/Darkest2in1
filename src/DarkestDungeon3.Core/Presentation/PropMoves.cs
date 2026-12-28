using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>One part of an object that moves by itself, as the art kit wrote it down (tools/artkit/bake.py).</summary>
public sealed class PropLimb
{
    public enum Sort { Arm = 1, Eye = 2, UpperLid = 3, LowerLid = 4, Flame = 5 }

    internal const int Bytes = 8 * 4;

    public Sort Kind { get; }
    /// <summary>Its root, its wick, or the middle of the eye it is or belongs to.</summary>
    public float X { get; }
    public float Y { get; }
    public float Z { get; }
    /// <summary>How long an arm is; how many degrees a lid stands open in the file.</summary>
    public float Size { get; }
    /// <summary>How freely an arm sways (1; one that holds on to something: less), or how many seconds after the eyes a flame catches;
    /// and where in its sway it begins.</summary>
    public float Sway { get; }
    public float Phase { get; }
    /// <summary>The number of the eye it is or belongs to.</summary>
    public int Eye { get; }

    internal PropLimb(float[] numbers, int at)
    {
        Kind = (Sort)(int)numbers[at];
        (X, Y, Z, Size) = (numbers[at + 1], numbers[at + 2], numbers[at + 3], numbers[at + 4]);
        (Sway, Phase, Eye) = (numbers[at + 5], numbers[at + 6], (int)numbers[at + 7]);
        if (Kind is < Sort.Arm or > Sort.Flame || Eye is < 0 or > 7) throw new System.IO.InvalidDataException("Baked object has a limb of no known kind");
        for (int i = 1; i < 7; i++) if (float.IsNaN(numbers[at + i]) || Math.Abs(numbers[at + i]) > 360f) throw new System.IO.InvalidDataException("Baked object is out of bounds");
    }
}

/// <summary>Where an eye looks (degrees to the viewer's right, and up) and how far it is open: 0 shut, 1 as drawn, more when it stares.</summary>
public struct PropGaze
{
    public float Aside, Up, Open;
}

/// <summary>
/// The living parts of an object at a moment: its arms sway from their roots, each in its own time and the tips last; its eyes
/// turn, and the lids follow them; its candles light up and flicker. The points that do not move are never touched.
/// </summary>
public sealed class PropMoves
{
    private const int Steps = 16;                    // an arm is worked out at so many places, and between them its points follow

    private readonly SceneProp _prop;
    private readonly PropLimb[] _limbs;
    private readonly int[] _points;
    private readonly float[] _bend;                  // for every limb and step: how far it is from where it was drawn
    private readonly float[] _turn;                  // for every limb: the turn of an eye or a lid, the size and lean of a flame (nine numbers)

    /// <summary>The numbers of the points that move.</summary>
    public IReadOnlyList<int> Points => _points;
    /// <summary>x, y, z of each of <see cref="Points"/> after <see cref="Pose"/>.</summary>
    public float[] Now { get; }

    public PropMoves(SceneProp prop)
    {
        (_prop, _limbs) = (prop, prop.Limbs.ToArray());
        _points = Enumerable.Range(0, prop.LimbOf.Length).Where(i => prop.LimbOf[i] > 0).ToArray();
        Now = new float[_points.Length * 3];
        _bend = new float[_limbs.Length * (Steps + 1) * 3];
        _turn = new float[_limbs.Length * 9];
    }

    /// <param name="clock">Runs on for as long as it lives, faster when it is roused.</param>
    /// <param name="much">How far the arms swing: 1 at rest.</param>
    /// <param name="gazes">Of each eye, by its number.</param>
    /// <param name="awake">For how many seconds it has been awake: its candles catch fire then.</param>
    public void Pose(float clock, float much, IReadOnlyList<PropGaze> gazes, float awake = 1000f)
    {
        for (int k = 0; k < _limbs.Length; k++)
            if (_limbs[k].Kind == PropLimb.Sort.Arm) Bend(k, clock, much);
            else if (_limbs[k].Kind == PropLimb.Sort.Flame) Burn(k, clock, awake);
            else Turn(k, gazes[Math.Min(_limbs[k].Eye, gazes.Count - 1)]);
        var (from, along, limbOf) = (_prop.Points, _prop.Along, _prop.LimbOf);
        for (int i = 0; i < _points.Length; i++)
        {
            int p = _points[i] * 3, k = limbOf[_points[i]] - 1, to = i * 3;
            float x = from[p], y = from[p + 1], z = from[p + 2];
            var limb = _limbs[k];
            if (limb.Kind == PropLimb.Sort.Arm)
            {
                float far = along[_points[i]] * (Steps / 255f);
                int step = Math.Min(Steps - 1, (int)far), at = (k * (Steps + 1) + step) * 3;
                far -= step;
                Now[to] = x + _bend[at] + (_bend[at + 3] - _bend[at]) * far;
                Now[to + 1] = y + _bend[at + 1] + (_bend[at + 4] - _bend[at + 1]) * far;
                Now[to + 2] = z + _bend[at + 2] + (_bend[at + 5] - _bend[at + 2]) * far;
            }
            else
            {
                int at = k * 9;
                x -= limb.X; y -= limb.Y; z -= limb.Z;
                Now[to] = limb.X + _turn[at] * x + _turn[at + 1] * y + _turn[at + 2] * z;
                Now[to + 1] = limb.Y + _turn[at + 3] * x + _turn[at + 4] * y + _turn[at + 5] * z;
                Now[to + 2] = limb.Z + _turn[at + 6] * x + _turn[at + 7] * y + _turn[at + 8] * z;
            }
        }
    }

    private void Bend(int k, float clock, float much)
    {
        var limb = _limbs[k];
        double t = clock, phase = limb.Phase;
        float reach = limb.Size * limb.Sway * much;
        for (int step = 0; step <= Steps; step++)
        {
            double far = step / (double)Steps, swing = .050 * Math.Pow(far, 1.7) * reach, crawl = .010 * far * reach;
            int at = (k * (Steps + 1) + step) * 3;
            _bend[at] = (float)(swing * Math.Sin(t + phase - 2.4 * far) + crawl * Math.Sin(2.9 * t - 7 * far + phase));
            _bend[at + 1] = (float)(swing * .45 * Math.Sin(.83 * t + 1.7 * phase - 2 * far) + crawl * Math.Cos(2.6 * t - 6 * far + phase));
            _bend[at + 2] = (float)(swing * .60 * Math.Cos(.71 * t + 2.3 * phase - 2.2 * far));
        }
    }

    /// <summary>A flame stands on its wick: it shoots up when it catches, then it licks and leans, never twice alike.</summary>
    private void Burn(int k, float clock, float awake)
    {
        var limb = _limbs[k];
        double since = (awake - limb.Sway) / .22, t = clock * 7.3 + limb.Phase * 5;
        double lit = since <= 0 ? 0 : since < 1 ? 1.45 * since : 1 + .45 * Math.Exp(1 - since);
        double tall = 1 + .13 * Math.Sin(t) + .09 * Math.Sin(1.93 * t + 1.1) + .06 * Math.Sin(3.71 * t + 2.3);
        double lean = .11 * Math.Sin(.61 * t + limb.Phase) + .07 * Math.Sin(1.37 * t);
        int at = k * 9;
        Array.Clear(_turn, at, 9);
        _turn[at] = (float)(lit * (1.5 - .5 * tall));
        _turn[at + 1] = (float)(lit * lean);
        _turn[at + 4] = (float)(lit * tall);
        _turn[at + 8] = (float)Math.Min(1, lit);
    }

    private void Turn(int k, PropGaze gaze)
    {
        var limb = _limbs[k];
        double aside = 0, up;
        switch (limb.Kind)
        {
            case PropLimb.Sort.Eye: (aside, up) = (gaze.Aside, gaze.Up); break;
            // A lid turns about the line through the corners of the eye, and goes a little with it.
            case PropLimb.Sort.UpperLid: up = (gaze.Open - 1) * (limb.Size + 2) + .3 * gaze.Up * Math.Min(1f, gaze.Open); break;
            default: up = (1 - gaze.Open) * (limb.Size + 2) + .3 * gaze.Up * Math.Min(1f, gaze.Open); break;
        }
        double a = aside * Math.PI / 180, b = up * Math.PI / 180;
        double sinA = Math.Sin(a), cosA = Math.Cos(a), sinB = Math.Sin(b), cosB = Math.Cos(b);
        // First up, then aside. The eye looks toward the viewer, against z.
        int at = k * 9;
        _turn[at] = (float)cosA; _turn[at + 1] = (float)(-sinA * sinB); _turn[at + 2] = (float)(-sinA * cosB);
        _turn[at + 3] = 0f; _turn[at + 4] = (float)cosB; _turn[at + 5] = (float)-sinB;
        _turn[at + 6] = (float)sinA; _turn[at + 7] = (float)(cosA * sinB); _turn[at + 8] = (float)(cosA * cosB);
    }
}
