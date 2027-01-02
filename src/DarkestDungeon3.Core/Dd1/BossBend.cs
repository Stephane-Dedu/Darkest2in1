using System;
using System.Collections.Generic;
using DarkestDungeon3.Core.Presentation;
using static DarkestDungeon3.Core.Presentation.Curves;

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
    /// <summary>What stands out farther than this to either side goes up and down with the back by only a part of the rest.</summary>
    internal const float Lever = .3f, BeyondLever = .2f;
    private const int MostHits = 4;

    private struct Hit { public float At, Units, Lean, Stands; public BlowKind Kind; public int Round; }

    private readonly List<Hit> _hits = new();
    private readonly float _own;
    private float _bent, _back;

    /// <summary>How far each height is moved across and into the picture, and what the blow leaves of its width and height.</summary>
    public readonly float[] Across = new float[Heights], Deep = new float[Heights];
    // How high each height comes to lie in a back that is bent, and how far it is tipped there (the sine).
    private readonly float[] _rise = new float[Heights], _tips = new float[Heights], _slopes = new float[Heights];
    /// <summary>How far each height is turned round the upright, in radians.</summary>
    public readonly float[] Turn = new float[Heights];
    public float Wide { get; private set; } = 1f;
    public float High { get; private set; } = 1f;

    /// <param name="own">From 0 to 1, another one for each figure: no two of them sway together.</param>
    public BossBend(float own) => _own = own;

    public void Reset()
    {
        _hits.Clear();
        _bent = _back = 0f;
    }

    /// <param name="kind">What struck it. With None it is thrown as one piece.</param>
    /// <param name="round">Which way round the blow takes its shoulders along: 1 or -1.</param>
    public void Struck(float at, float units, float degrees, float stands, BlowKind kind = BlowKind.None, int round = 1)
    {
        if (_hits.Count == MostHits) _hits.RemoveAt(0);
        _hits.Add(new Hit { At = at, Units = units, Lean = degrees * (float)Math.PI / 180f, Stands = stands, Kind = kind, Round = round < 0 ? -1 : 1 });
    }

    // ---- What runs through it ----

    private const float MostTurn = .5f, Breast = .58f, Sway = 1.15f, MostWave = .22f, Apart = Tall / (Heights - 1), Steepest = .75f;

    // However hard the blow, a body gives only so much: what is a figure must not be drawn out.
    private static float Wave(float lean) => MostWave * (float)Math.Tanh(lean / MostWave);

    // How much of the head's way a height takes part in, and of the shoulders'.
    private static float Heads(float high) => Math.Max(0f, Math.Min(1f, (high - .68f) / .26f));
    private static float Shoulders(float high) => Smooth((high - .28f) / .36f);

    /// <summary>How far a height gives beside the throw, in parts of the lean: the breast goes first, the head stays behind for a moment and
    /// then whips after it. Over a point they double up.</summary>
    private static float Gives(BlowKind kind, float high, float since)
    {
        var (breast, stays, whips) = kind switch
        {
            BlowKind.Cut => (.40f, .20f, .70f), BlowKind.Blunt => (.50f, .25f, .85f), BlowKind.Stab => (.80f, 0f, -1.1f),
            BlowKind.Shot => (.35f, .15f, .65f), BlowKind.Thrown => (.35f, .15f, .55f), BlowKind.Force => (.15f, .10f, .65f), _ => (0f, 0f, 0f),
        };
        if (breast == 0f || since <= 0f) return 0f;
        float from = (high - (kind == BlowKind.Stab ? Breast - .1f : Breast)) / .27f, head = Heads(high);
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

    /// <summary>How one height of it stands now: whatever is on it is turned and tipped alike.</summary>
    public readonly struct Slice
    {
        public readonly float Across, Rise, Deep;
        private readonly float _stays, _goes, _level, _tips;

        internal Slice(float across, float rise, float deep, float turn, float tips)
        {
            (Across, Rise, Deep, _tips, _level) = (across, rise, deep, tips, (float)Math.Sqrt(1f - tips * tips));
            float twice = turn * turn;
            (_stays, _goes) = (1f - twice * (.5f - twice / 24f), turn * (1f - twice / 6f));      // cosine and sine, near enough below MostTurn
        }

        internal void Tell(out float level, out float tips, out float stays, out float goes) => (level, tips, stays, goes) = (_level, _tips, _stays, _goes);

        /// <summary>A direction: a normal, or a way outwards.</summary>
        public void Turn(ref float across, ref float up, ref float deep)
        {
            (across, deep) = (across * _stays + deep * _goes, deep * _stays - across * _goes);
            (across, up) = (across * _level + up * _tips, up * _level - across * _tips);
        }

        /// <summary>A place, from the back at this height. What is held far out is not flung up and down with the back.</summary>
        /// <param name="tall">How tall the figure is in the measure of these.</param>
        public void Place(ref float across, ref float up, ref float deep, float tall = 1f)
        {
            (across, deep) = (across * _stays + deep * _goes, deep * _stays - across * _goes);
            float near = Lever * tall, lever = across > near ? near + (across - near) * BeyondLever : across < -near ? (across + near) * BeyondLever - near : across;
            (across, up) = (Across * tall + across * _level + up * _tips, Rise * tall + up * _level - lever * _tips);
            deep += Deep * tall;
        }
    }

    /// <param name="row">From 0 to <see cref="Heights"/> - 1.</param>
    public Slice At(float row)
    {
        int low = Math.Min((int)row, Heights - 2);
        float part = row - low;
        float Between(float[] table) => table[low] + (table[low + 1] - table[low]) * part;
        return new Slice(Between(Across), Between(_rise), Between(Deep), Between(Turn), Between(_tips));
    }

    private const int Between = 93;                     // rows of the table from one of the Heights to the next: where the back bends there is a row

    /// <summary>The highest place in a table of <see cref="Tabulate"/>, just below its last row, and how many numbers each row has.</summary>
    public const float LastRow = (Heights - 1.001f) * Between;
    public const int Numbers = 8;

    /// <summary>A table for <see cref="Tabulate"/>: one row more than there are, so that the last has a next one as well.</summary>
    public static float[] Table() => new float[((Heights - 1) * Between + 1) * Numbers];

    /// <summary>A height's row in such a table, with its part of the way to the next one.</summary>
    public static float FineRow(float height) => Math.Max(0f, Math.Min(1f, height / Tall)) * LastRow;

    /// <summary>
    /// Every slice in plain numbers, for whoever has tens of thousands of corners to place: across, rise and deep in the figure's own
    /// measure, then the cosine and sine of its tip, and those of its turn. <see cref="Slice"/> says what is done with them.
    /// </summary>
    /// <returns>Whether any height is turned at all.</returns>
    public bool Tabulate(float[] table, float tall = 1f)
    {
        bool turned = false;
        foreach (float turn in Turn) turned |= turn != 0f;
        for (int row = 0, at = 0; at < table.Length; row++, at += Numbers)
        {
            var slice = At(row / (float)Between);
            (table[at], table[at + 1], table[at + 2]) = (slice.Across * tall, slice.Rise * tall, slice.Deep * tall);
            slice.Tell(out table[at + 3], out table[at + 4], out table[at + 5], out table[at + 6]);
        }
        return turned;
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
        // Whoever is hurt stays a little bent, and a little way back, for as long as DD2 looks at them.
        var (bent, back) = action == "hurt" && !let && _hits.Count > 0 && now - since > .1f ? (.42f * _hits[_hits.Count - 1].Lean, .4f * _hits[_hits.Count - 1].Units) : (0f, 0f);
        _bent += (bent - _bent) * (1f - (float)Math.Exp((bent > _bent ? -11f : -6f) * passed));
        _back += (back - _back) * (1f - (float)Math.Exp((back > _back ? -11f : -6f) * passed));
        // For as long as DD2 holds them hurt they do not stand quite still.
        float sways = 0f;
        if (_hits.Count > 0 && _hits[_hits.Count - 1] is { Kind: not BlowKind.None } last)
            sways = .5f * Smooth((now - last.At - .35f) / .3f) * (float)Math.Sin(2.0 * Math.PI * (now - last.At - .35f) / Sway);
        for (int row = 0; row < Heights; row++)
        {
            float high = Tall * row / (Heights - 1), across = shudder, deep = 0f, turn = 0f;
            foreach (var hit in _hits)
            {
                float gone = now - hit.At - hit.Stands, thrown = BlowRules.Thrown(gone - .03f * high);
                across += thrown * (hit.Units + hit.Lean * high);
                if (hit.Kind == BlowKind.None) continue;
                across += Wave(hit.Lean) * Gives(hit.Kind, high, gone);
                turn += hit.Round * hit.Lean * Twists(hit.Kind, high, gone);
            }
            across += _back + _bent * high * (1f + sways);
            Turn[row] = Math.Max(-MostTurn, Math.Min(MostTurn, turn));
            if (!falls)
            {
                float own = now + _own * 20f;
                across += .009f * high * high * (float)Math.Sin(own * 1.7f - high * 1.2f) + winds * .0035f * high * (float)Math.Sin(now * 58f);
                deep = .012f * high * high * (float)Math.Sin(own * 1.15f - high * .9f);
            }
            (Across[row], Deep[row]) = (across, deep);
        }
        (High, Wide) = (1f - .05f * most, 1f + .035f * most);
        // A back is as long bent as straight. What sits on it is tipped with it, and not drawn out sideways.
        float below = Across[0];
        for (int row = 1; row < Heights; row++)
        {
            float slope = Math.Max(-Steepest, Math.Min(Steepest, (Across[row] - below) / Apart));
            below = Across[row];
            Across[row] = Across[row - 1] + slope * Apart;
            _slopes[row] = slope * Smooth((row * Apart - .15f) / .35f);        // what stands on the ground stays flat on it
            _rise[row] = _rise[row - 1] + Apart * (float)Math.Sqrt(1f - _slopes[row] * _slopes[row]);
        }
        for (int row = 1; row < Heights; row++) _tips[row] = row + 1 < Heights ? (_slopes[row] + _slopes[row + 1]) * .5f : _slopes[row];
    }
}
