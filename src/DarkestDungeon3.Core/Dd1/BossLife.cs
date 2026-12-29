using System;
using System.Collections.Generic;
using DarkestDungeon3.Core.Presentation;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>
/// How a boss mesh moves between its thirteen poses. It keeps the time DD2's own enemies keep: they wind up while their skill is
/// chosen, the blow is there with the cut of the camera, and whoever is struck stays bent until the camera lets go. Every movement
/// begins where the last one was. What moves farthest (hands, heads, hems) moves a little later than the body it hangs on, and a
/// blow throws the whole of it by <see cref="BlowRules"/>. Times are in seconds, places in the mesh's own measure: it is 1 tall and
/// looks to -x.
/// </summary>
public sealed class BossLife
{
    private const int Poses = 13, Past = 160, Lags = 12, Heights = 12, MostHits = 4;
    private const float Tall = 1.3f;
    /// <summary>How long it takes to come back to rest once DD2 lets go.</summary>
    public const float Returns = .72f;
    /// <summary>When a blow that nobody lets go of is over.</summary>
    public const float Longest = 2.4f;
    /// <summary>When its own weapon is in the body.</summary>
    public const float Lands = .08f;

    private enum Ease { Even, In, Out, Both, Over }

    // The way to a mix of two poses, or only a part of the way there.
    private readonly struct Leg
    {
        public readonly float Long, Mix, Part;
        public readonly int A, B;
        public readonly Ease Way;
        public Leg(float seconds, int pose, Ease way, int with = 0, float mix = 0f, float part = 1f) =>
            (Long, A, Way, B, Mix, Part) = (seconds, pose, way, with, mix, part);
    }

    private sealed class Track
    {
        public Leg[] Goes, Back = Array.Empty<Leg>();
        public int Drifts;              // while it is held it is not quite still
        public float By, Lag;           // how far, and how late the loose parts are
    }

    private static readonly Dictionary<string, Track> Tracks = new(StringComparer.Ordinal)
    {
        ["idle"] = new Track { Goes = new Leg[] { new(.38f, 0, Ease.Both) }, Lag = .16f },
        ["ready_melee"] = new Track { Goes = new Leg[] { new(.34f, 2, Ease.Over) }, Drifts = 1, By = .10f, Lag = .10f },
        ["ready_special"] = new Track { Goes = new Leg[] { new(.38f, 6, Ease.Over) }, Drifts = 1, By = .10f, Lag = .10f },
        ["melee"] = new Track
        {
            Goes = new Leg[] { new(.05f, 3, Ease.In), new(.03f, 4, Ease.Even), new(.09f, 4, Ease.Even), new(.13f, 5, Ease.Over), new(.24f, 5, Ease.Both, 4, .12f) },
            Back = new Leg[] { new(.26f, 2, Ease.Both, 0, .62f), new(.46f, 0, Ease.Over) }, Drifts = 4, By = .16f, Lag = .03f,
        },
        ["special"] = new Track
        {
            Goes = new Leg[] { new(.04f, 6, Ease.In, 7, .5f), new(.04f, 7, Ease.Even), new(.09f, 7, Ease.Even), new(.30f, 7, Ease.Over, 8, .14f) },
            Back = new Leg[] { new(.28f, 8, Ease.Both), new(.44f, 0, Ease.Over) }, Drifts = 6, By = .14f, Lag = .04f,
        },
        ["hurt"] = new Track
        {
            Goes = new Leg[] { new(.02f, 9, Ease.Even, part: .20f), new(.07f, 9, Ease.Even, part: .06f), new(.08f, 9, Ease.Out), new(.26f, 9, Ease.Over, 10, .42f) },
            Back = new Leg[] { new(.24f, 10, Ease.Both, 0, .45f), new(.48f, 0, Ease.Over) }, Drifts = 10, By = .22f, Lag = .08f,
        },
        ["dodge"] = new Track
        {
            Goes = new Leg[] { new(.10f, 9, Ease.Out, 0, .45f), new(.16f, 9, Ease.Both, 0, .52f), new(.40f, 0, Ease.Over) }, Drifts = 0, By = 0f, Lag = .10f,
        },
        ["death"] = new Track
        {
            Goes = new Leg[] { new(.02f, 9, Ease.Even, part: .20f), new(.09f, 9, Ease.Even, part: .06f), new(.08f, 9, Ease.Out), new(.20f, 10, Ease.Out),
                new(.52f, 11, Ease.In), new(.36f, 12, Ease.In), new(.09f, 12, Ease.Out, 11, .07f), new(.16f, 12, Ease.Both) },
            Lag = .09f,
        },
    };

    private struct Hit { public float At, Units, Lean, Stands; }

    private readonly BossMotion _motion;
    private readonly float[] _loose, _height;       // for every corner: its row in the table of lags, and in the table of heights
    private readonly float _floor, _own;            // _own: no two of them breathe together
    private readonly float[] _from = new float[Poses], _now = new float[Poses], _start = new float[Poses];
    private readonly float[] _past = new float[Past * Poses], _times = new float[Past];
    private readonly float[] _rows = new float[Lags * Poses], _active = new float[Lags * Poses];
    private readonly float[] _across = new float[Heights], _deep = new float[Heights];
    private readonly int[] _used = new int[Poses];
    private readonly List<Hit> _hits = new();
    private int _count, _last = -1, _many;
    private float _wide = 1f, _high = 1f, _lag = .16f, _bent;
    private string _action;
    private float _since;
    private bool _let, _waits;
    private float _letAt;

    /// <param name="own">From 0 to 1, another one for each of them.</param>
    public BossLife(BossMotion motion, float own = 0f)
    {
        _motion = motion;
        _own = Math.Max(0f, Math.Min(1f, own));
        int corners = motion.UV.Length / 2;
        (_loose, _height) = (new float[corners], new float[corners]);
        var rest = motion.Poses[0];
        var sample = new List<float>();
        for (int i = 0; i < corners; i++)
        {
            float far = 0f;
            int x = i * 3;
            for (int k = 2; k <= 10; k++)
            {
                var p = motion.Poses[k];
                float a = p[x] - rest[x], b = p[x + 1] - rest[x + 1], c = p[x + 2] - rest[x + 2];
                far = Math.Max(far, a * a + b * b + c * c);
            }
            _loose[i] = far = (float)Math.Sqrt(far);
            if (i % 5 == 0 || corners < 500) sample.Add(far);
        }
        sample.Sort();
        float most = Math.Max(1e-4f, sample[(int)((sample.Count - 1) * .96f + .5f)]);
        for (int i = 0; i < corners; i++)
        {
            _loose[i] = Math.Min(1f, _loose[i] / most) * (Lags - 1.001f);
            _height[i] = Math.Max(0f, Math.Min(1f, rest[i * 3 + 1] / Tall)) * (Heights - 1.001f);
        }
        float floor = 0f;
        foreach (var pose in motion.Poses)
            for (int i = 1; i < pose.Length; i += 3) floor = Math.Min(floor, pose[i]);
        _floor = floor;
        Reset();
    }

    /// <summary>It stands at rest, as if it had never moved.</summary>
    public void Reset()
    {
        Array.Clear(_now, 0, Poses);
        Array.Clear(_from, 0, Poses);
        _now[0] = _from[0] = 1f;
        _hits.Clear();
        (_count, _last, _action, _let, _waits, _lag, _bent) = (0, -1, null, false, false, .16f, 0f);
    }

    /// <summary>What it does, and since when. The same again changes nothing.</summary>
    public void Act(string action, float since)
    {
        if (!Tracks.ContainsKey(action)) action = "idle";
        if (action == _action && since == _since) return;
        // Whether it was idle since this moment or that one makes no difference.
        if (action == "idle" && _action == "idle") return;
        (_action, _since, _let, _waits) = (action, since, false, false);
        Array.Copy(_now, _from, Poses);
    }

    /// <summary>DD2's camera leaves: whoever strikes or is struck comes back to rest.</summary>
    public void LetGo(float at)
    {
        if (_let || _waits || _action == null || Tracks[_action].Back.Length == 0) return;
        float over = 0f;
        foreach (var leg in Tracks[_action].Goes) over += leg.Long;
        (_waits, _letAt) = (true, Math.Max(at, _since + over));       // the blow itself is always seen to its end
    }

    private void Release(float at)
    {
        (_let, _letAt, _waits) = (true, at, false);
        Array.Copy(_now, _from, Poses);
    }

    /// <summary>A blow has met it.</summary>
    /// <param name="units">How far it is thrown, in its own heights.</param>
    /// <param name="degrees">How far its top leans away.</param>
    /// <param name="stands">How long everything stands still at the touch.</param>
    public void Struck(float at, float units, float degrees, float stands)
    {
        if (_hits.Count == MostHits) _hits.RemoveAt(0);
        _hits.Add(new Hit { At = at, Units = units, Lean = degrees * (float)Math.PI / 180f, Stands = stands });
    }

    /// <summary>The next picture. Everything <see cref="Shape"/> needs is ready then.</summary>
    public void Step(float now)
    {
        if (_count > 0 && now <= _times[_last]) return;
        float passed = _count > 0 ? now - _times[_last] : 0f;
        if (_action == null) (_action, _since) = ("idle", now);
        if (_waits && now >= _letAt) Release(_letAt);
        Weigh(now);
        _last = (_last + 1) % Past;
        _count = Math.Min(Past, _count + 1);
        _times[_last] = now;
        Array.Copy(_now, 0, _past, _last * Poses, Poses);

        float lag = Tracks[_action].Lag;
        _lag += (lag - _lag) * (1f - (float)Math.Exp((lag < _lag ? -45f : -9f) * passed));    // a blow does not wait for the hand
        for (int row = 0; row < Lags; row++) Then(now - _lag * row / (Lags - 1), row * Poses);
        // Only the poses that have a say.
        _many = 0;
        for (int k = 0; k < Poses; k++)
            for (int row = 0; row < Lags; row++)
                if (Math.Abs(_rows[row * Poses + k]) > 1e-4f) { _used[_many++] = k; break; }
        for (int row = 0; row < Lags; row++)
            for (int k = 0; k < _many; k++) _active[row * _many + k] = _rows[row * Poses + _used[k]];
        Bend(now, passed);
    }

    // The mix of poses as it was at an earlier moment.
    private void Then(float when, int into)
    {
        int newer = _last;
        for (int back = 1; back < _count; back++)
        {
            int older = (_last - back + Past) % Past;
            if (_times[older] > when) { newer = older; continue; }
            float span = _times[newer] - _times[older], part = span <= 1e-6f ? 0f : Math.Min(1f, (when - _times[older]) / span);
            for (int k = 0; k < Poses; k++)
            {
                float a = _past[older * Poses + k], b = _past[newer * Poses + k];
                _rows[into + k] = a + (b - a) * part;
            }
            return;
        }
        Array.Copy(_past, newer * Poses, _rows, into, Poses);
    }

    private void Weigh(float now)
    {
        var track = Tracks[_action];
        float t = Math.Max(0f, now - (_let ? _letAt : _since));
        Array.Copy(_from, _start, Poses);
        foreach (var leg in _let ? track.Back : track.Goes)
        {
            float way = t >= leg.Long ? 1f : Along(leg.Way, t / leg.Long);
            for (int k = 0; k < Poses; k++)
            {
                float to = _start[k] + (((k == leg.A ? 1f - leg.Mix : 0f) + (k == leg.B ? leg.Mix : 0f)) - _start[k]) * leg.Part;
                _now[k] = _start[k] + (to - _start[k]) * way;
            }
            if (t < leg.Long) return;
            t -= leg.Long;
            Array.Copy(_now, _start, Poses);
        }
        if (_let) return;
        if (_action == "idle") { Breathe(t); return; }
        if (track.By <= 0f) return;
        float drift = track.By * (.5f - .5f * (float)Math.Cos(t * 2 * Math.PI / 1.9));
        for (int k = 0; k < Poses; k++) _now[k] = _start[k] * (1f - drift);
        _now[track.Drifts] += drift;
    }

    // In faster than out, and now and then a stir of what it will do next.
    private void Breathe(float t)
    {
        t -= _own * 1.3f;
        if (t <= 0f) return;
        float long_ = 3f + .7f * _own, part = t % long_ / long_;
        float air = part < .42f ? Smooth(part / .42f) : 1f - Smooth((part - .42f) / .58f);
        float every = 8.5f + 3f * _own, stir = t % every - (every - 2.4f), much = 0f;
        if (stir > 0f) { much = (float)Math.Sin(stir / 2.4 * Math.PI); much *= much * .13f; }
        int with = (int)(t / every) % 2 == 0 ? 6 : 2;
        for (int k = 0; k < Poses; k++) _now[k] = 0f;
        _now[1] = air * (1f - much);
        _now[with] += much;
        _now[0] = 1f - _now[1] - _now[with];
    }

    // What is not in the poses: the throw of a blow, which runs up through the body, a tremble, and the weight that shifts from foot to foot.
    private void Bend(float now, float passed)
    {
        float most = 0f, shudder = 0f;
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (now - _hits[i].At > Longest + 1f) _hits.RemoveAt(i);
        foreach (var hit in _hits)
        {
            most = Math.Max(most, BlowRules.Thrown(now - hit.At - hit.Stands) * Math.Min(1f, hit.Lean / .16f));
            shudder += .006f * BlowRules.Shudders(now - hit.At, hit.Stands);
        }
        bool falls = _action == "death";
        float winds = _action.StartsWith("ready", StringComparison.Ordinal) ? Math.Min(1f, Math.Max(0f, now - _since - .2f) / .4f) : 0f;
        // Whoever is hurt stays a little bent for as long as DD2 looks at them.
        float bent = _action == "hurt" && !_let && _hits.Count > 0 && now - _since > .1f ? .42f * _hits[_hits.Count - 1].Lean : 0f;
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
            (_across[row], _deep[row]) = (across, deep);
        }
        (_high, _wide) = (1f - .05f * most, 1f + .035f * most);
    }

    /// <summary>Where these corners are now. Several parts may be asked for at the same time.</summary>
    public void Shape(int from, int to, float[] places)
    {
        for (int i = from; i < to; i++)
        {
            int at = i * 3, row = (int)_loose[i];
            float part = _loose[i] - row, x = 0f, y = 0f, z = 0f;
            int a = row * _many, b = a + _many;
            for (int k = 0; k < _many; k++)
            {
                float weight = _active[a + k] + (_active[b + k] - _active[a + k]) * part;
                var pose = _motion.Poses[_used[k]];
                x += pose[at] * weight;
                y += pose[at + 1] * weight;
                z += pose[at + 2] * weight;
            }
            int high = (int)_height[i];
            part = _height[i] - high;
            places[at] = x * _wide + _across[high] + (_across[high + 1] - _across[high]) * part;
            places[at + 1] = Math.Max(_floor, y * _high);
            places[at + 2] = z * _wide + _deep[high] + (_deep[high + 1] - _deep[high]) * part;
        }
    }

    /// <summary>How far it steps into its own blow (0 to 1): there with the weapon, until DD2 lets go.</summary>
    public static float Steps(float age, float? let)
    {
        if (age <= 0f) return 0f;
        if (age < Lands) return (float)Math.Pow(age / Lands, 1.7);
        return let is { } since && since > 0f ? 1f - Smooth(Math.Min(1f, since / .5f)) : 1f;
    }

    private static float Smooth(float t) => t * t * (3f - 2f * t);

    private static float Along(Ease way, float t)
    {
        float left = 1f - t;
        return way switch
        {
            Ease.In => (float)Math.Pow(t, 1.8),
            Ease.Out => 1f - left * left * left,
            Ease.Both => Smooth(t),
            Ease.Over => 1f - 2.15f * left * left * left + 1.15f * left * left,     // a little past it, and home
            _ => t,
        };
    }
}
