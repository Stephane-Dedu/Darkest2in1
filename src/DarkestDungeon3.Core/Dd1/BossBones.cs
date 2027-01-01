using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Presentation;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>
/// How a boss with a skeleton moves: its own clips, in the time DD2's fights keep. It winds up while its skill is chosen and waits there,
/// the blow is there with the cut of the camera (<see cref="BossLife.Lands"/>), it goes on until the camera leaves, and then comes home.
/// Every movement begins where the last one was. The corners are worked out here, so that any camera of the fight can draw them; they
/// come out facing left (-x) as DD1's monsters do, in the figure's own measure, with their feet at 0.
/// </summary>
public sealed class BossBones : IBossLife
{
    /// <summary>How long the touch itself is held.</summary>
    private const float Stands = .07f;
    /// <summary>A pose that waits does not stand still: it goes this far back in its clip and comes again.</summary>
    private const float Sways = .14f, SwaySeconds = 2.3f;
    private const float DodgeSeconds = .66f, Dodges = .6f;

    private readonly struct Bone
    {
        public readonly int Parent;
        public readonly float[] T, R, S;
        public Bone(GltfModel.Node node) => (Parent, T, R, S) = (node.Parent, node.Translation, node.Rotation, node.Scale);
    }

    private readonly BossScore _score;
    private readonly GltfModel.Primitive _skin;
    private readonly GltfModel.Clip _idle, _death, _comes, _leaves;
    private readonly Dictionary<string, GltfModel.Clip> _clips;
    private readonly Bone[] _bones;
    private readonly int[] _order, _joints;                 // parents before their children
    private readonly float[][] _bind;
    private readonly float[] _weights, _out;                // _out: which way a corner goes for the contour, the same for all that lie in one place
    private readonly BossBend _bend;
    private readonly float _own;
    // For every bone 3 numbers for its place, 4 for its turn, 3 for its size.
    private const int Wide = 10;
    private readonly float[] _now, _from, _other, _sample = new float[4];
    private readonly float[] _world, _matrix;               // 3 rows of 4 for each bone, for each joint
    private readonly float _rx, _rz, _dx, _dz;              // the figure turned to the fight's camera and mirrored

    private string _action, _pose;
    private float _since, _letAt, _last, _blendAt, _blend, _held;
    private bool _let, _waits, _seen;

    public int Corners { get; }
    /// <summary>Wound for the way the corners come out.</summary>
    public int[] Triangles { get; }
    public float[] Uv => _skin.Uv;
    /// <summary>The normals of the last <see cref="Shape"/>.</summary>
    public float[] Normals { get; }
    /// <summary>The corners of its contour after the last <see cref="Shape"/>: the same ones, moved outwards by <see cref="Line"/>.</summary>
    public float[] Contour { get; }
    /// <summary>How thick the line round its forms is, in the arena's units.</summary>
    public const float Line = .0085f;
    public BossScore Score => _score;
    /// <summary>How long it takes to come out of what it was before, and to go into what it will be.</summary>
    public float ComesFor => _comes?.Duration ?? 0f;
    public float LeavesFor => _leaves?.Duration ?? 0f;

    /// <param name="own">From 0 to 1, another one for each of them.</param>
    public BossBones(GltfModel model, BossScore score, float own = 0f)
    {
        _score = score;
        _own = Math.Max(0f, Math.Min(1f, own));
        _bend = new BossBend(_own);
        _skin = model.Primitives.Count == 1 ? model.Primitives[0] : throw new FormatException("A boss figure is one mesh");
        Corners = _skin.VertexCount;
        if (_skin.Joints == null || _skin.Weights == null || _skin.Normals == null || _skin.Uv == null || model.Joints.Length == 0)
            throw new FormatException("A boss figure needs bones, normals and paint coordinates");
        if (_skin.Joints.Any(j => j < 0 || j >= model.Joints.Length) || _skin.Triangles.Any(i => i < 0 || i >= Corners))
            throw new FormatException("The boss figure points outside itself");
        _clips = model.Animations.GroupBy(a => a.Name).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        GltfModel.Clip Clip(string name) => _clips.TryGetValue(name, out var clip) && clip.Duration > 0f ? clip : throw new FormatException("The boss figure has no clip " + name);
        (_idle, _death) = (Clip(score.Idle), Clip(score.Death));
        (_comes, _leaves) = (score.Comes == null ? null : Clip(score.Comes), score.Leaves == null ? null : Clip(score.Leaves));
        foreach (var deed in score.Deeds.Values.Append(score.Hurt))
            if (deed.Hold > Clip(deed.Clip).Duration + .01f) throw new FormatException("moves.json goes beyond the clip " + deed.Clip);

        _bones = model.Nodes.Select(n => new Bone(n)).ToArray();
        _order = Order(_bones);
        (_joints, _bind) = (model.Joints, model.InverseBind);
        (_now, _from, _other) = (new float[_bones.Length * Wide], new float[_bones.Length * Wide], new float[_bones.Length * Wide]);
        (_world, _matrix) = (new float[_bones.Length * 12], new float[_joints.Length * 12]);
        Normals = new float[Corners * 3];
        Contour = new float[Corners * 3];
        _out = Outwards(_skin.Positions, _skin.Normals);

        _weights = new float[Corners * 4];
        for (int v = 0; v < Corners; v++)
        {
            float sum = 0f;
            for (int k = 0; k < 4; k++) sum += Math.Max(0f, _skin.Weights[v * 4 + k]);
            for (int k = 0; k < 4; k++) _weights[v * 4 + k] = sum > 0f ? Math.Max(0f, _skin.Weights[v * 4 + k]) / sum : k == 0 ? 1f : 0f;
        }
        // GltfModel turned the figure over for Unity (x mirrored). DD1's monsters look the other way than they are drawn: mirrored once more it
        // is as it was made, seen from the side its paint was laid on. Its triangles go round the other way again for that.
        double turn = -score.Turn * Math.PI / 180.0;
        (_rx, _rz, _dx, _dz) = ((float)Math.Cos(turn), -(float)Math.Sin(turn), (float)Math.Sin(turn), (float)Math.Cos(turn));
        Triangles = (int[])_skin.Triangles.Clone();
        for (int i = 0; i + 2 < Triangles.Length; i += 3) (Triangles[i + 1], Triangles[i + 2]) = (Triangles[i + 2], Triangles[i + 1]);
        Reset();
    }

    // At a hard edge several corners lie in one place, each with a normal of its own. The contour would come apart there.
    private static float[] Outwards(float[] places, float[] normals)
    {
        var sum = new Dictionary<(int, int, int), (float X, float Y, float Z)>();
        static int Round(float f) => (int)Math.Round(f * 10000f);
        (int, int, int) At(int v) => (Round(places[v * 3]), Round(places[v * 3 + 1]), Round(places[v * 3 + 2]));
        for (int v = 0; v < places.Length / 3; v++)
        {
            sum.TryGetValue(At(v), out var s);
            sum[At(v)] = (s.X + normals[v * 3], s.Y + normals[v * 3 + 1], s.Z + normals[v * 3 + 2]);
        }
        var way = new float[places.Length];
        for (int v = 0; v < places.Length / 3; v++)
        {
            var (x, y, z) = sum[At(v)];
            float length = (float)Math.Sqrt(x * x + y * y + z * z);
            if (length < 1e-3f) (x, y, z, length) = (normals[v * 3], normals[v * 3 + 1], normals[v * 3 + 2], 1f);   // a leaf: its two sides
            (way[v * 3], way[v * 3 + 1], way[v * 3 + 2]) = (x / length, y / length, z / length);
        }
        return way;
    }

    private static int[] Order(Bone[] bones)
    {
        var order = new List<int>(bones.Length);
        var done = new bool[bones.Length];
        while (order.Count < bones.Length)
        {
            int before = order.Count;
            for (int i = 0; i < bones.Length; i++)
                if (!done[i] && (bones[i].Parent < 0 || done[bones[i].Parent])) { done[i] = true; order.Add(i); }
            if (order.Count == before) throw new FormatException("The bones of the boss figure go round in a circle");
        }
        return order.ToArray();
    }

    public void Reset()
    {
        _bend.Reset();
        (_action, _pose, _let, _waits, _seen, _blend, _held) = (null, null, false, false, false, 0f, 0f);
    }

    private BossScore.Deed Deed => _action switch
    {
        "hurt" => _score.Hurt,
        "melee" or "special" or "ready_melee" or "ready_special" => _pose != null && _score.Deeds.TryGetValue(_pose, out var deed) ? deed : _score.Deeds.Values.FirstOrDefault(),
        _ => null,
    };

    /// <summary>What it does, and since when. The same again changes nothing.</summary>
    public void Act(string action, string pose, float since)
    {
        if (action switch
            {
                "hurt" or "dodge" or "death" => false,
                "comes" => _comes == null,
                "leaves" => _leaves == null,
                "ready_melee" or "ready_special" or "melee" or "special" => _score.Deeds.Count == 0,
                _ => true,
            }) action = "idle";
        if (action == _action && (action == "idle" || since == _since && pose == _pose)) return;
        bool blow = action is "melee" or "special";
        // Whoever has wound up for this very blow goes on from there.
        Blend(since, action switch { "idle" => .30f, "hurt" => .06f, "dodge" => .10f, "death" or "leaves" => .10f, "comes" => .01f, _ => blow ? .06f : .24f });
        (_action, _pose, _since, _let, _waits) = (action, pose, since, false, false);
    }

    private void Blend(float at, float seconds)
    {
        if (!_seen) return;
        Array.Copy(_now, _from, _now.Length);
        (_blendAt, _blend) = (at, seconds);
    }

    // The blow itself is always seen to its end.
    private float Over(BossScore.Deed deed) => _since + (_action == "hurt" ? HurtHits : BossLife.Lands) + Stands + deed.Hold - deed.Hit;
    private const float HurtHits = .09f;

    /// <summary>DD2's camera leaves: whoever strikes or is struck comes back to rest.</summary>
    public void LetGo(float at)
    {
        if (_let || _waits || _action is not ("melee" or "special" or "hurt") || Deed is not { } deed) return;
        (_waits, _letAt) = (true, Math.Max(at, Over(deed)));
    }

    public void Struck(float at, float units, float degrees, float stands, BlowKind kind = BlowKind.None, int round = 1) => _bend.Struck(at, units, degrees, stands, kind, round);

    /// <summary>The next picture. Everything <see cref="Shape"/> needs is ready then.</summary>
    public void Step(float now)
    {
        if (_seen && now <= _last) return;
        float passed = _seen ? now - _last : 0f;
        if (_action == null) (_action, _since) = ("idle", now);
        if (_waits && now >= _letAt) (_let, _waits) = (true, false);
        Pose(now);
        (_seen, _last) = (true, now);
        _bend.Step(now, passed, _action, _since, _let);
        Turn();
    }

    private void Pose(float now)
    {
        float t = Math.Max(0f, now - _since);
        if (_action is "death" or "comes" or "leaves") Sample(_action == "death" ? _death : _action == "comes" ? _comes : _leaves, t, _now);
        else if (Deed is { } deed) Sample(_clips[deed.Clip], Moment(deed, now, t), _now);
        else
        {
            Sample(_idle, Breath(now), _now);
            if (_action == "dodge" && t < DodgeSeconds)
            {
                Sample(_clips[_score.Hurt.Clip], _score.Hurt.Hit, _other);
                float share = t < .10f ? Smooth(t / .10f) : t < .26f ? 1f : 1f - Smooth((t - .26f) / (DodgeSeconds - .26f));
                Mix(_now, _other, share * Dodges, _now);
            }
        }
        float way = _blend <= 0f ? 1f : (now - _blendAt) / _blend;
        if (way < 1f) Mix(_from, _now, Smooth(Math.Max(0f, way)), _now);
    }

    // The clip of the idle goes round for everybody at his own moment, whatever happens in between: he comes back into it.
    private float Breath(float now) => (now + _own * _idle.Duration) % _idle.Duration;

    /// <summary>Which moment of a deed's clip is seen now.</summary>
    private float Moment(BossScore.Deed deed, float now, float t)
    {
        bool hurt = _action == "hurt";
        if (_action.StartsWith("ready", StringComparison.Ordinal)) return _held = t < deed.Wind ? deed.Wind * Out(t / deed.Wind) : deed.Wind - Sway(t - deed.Wind, deed.Wind * .3f);
        if (_let)
        {
            float end = _clips[deed.Clip].Duration, home = Math.Min(1f, (now - _letAt) / BossLife.Returns);
            return _held + (end - _held) * home;
        }
        float lands = hurt ? HurtHits : BossLife.Lands;
        if (t < lands) return _held = deed.Wind + (deed.Hit - deed.Wind) * (hurt ? Out(t / lands) : (float)Math.Pow(t / lands, 1.7));
        t -= lands;
        if (t < Stands) return _held = deed.Hit;
        t += deed.Hit - Stands;
        return _held = t < deed.Hold ? t : deed.Hold - Sway(t - deed.Hold, (deed.Hold - deed.Hit) * .6f);
    }

    private static float Sway(float t, float most) => Math.Min(Sways, most) * (.5f - .5f * (float)Math.Cos(t * 2 * Math.PI / SwaySeconds));

    private void Sample(GltfModel.Clip clip, float t, float[] into)
    {
        for (int i = 0; i < _bones.Length; i++)
        {
            int at = i * Wide;
            Array.Copy(_bones[i].T, 0, into, at, 3);
            Array.Copy(_bones[i].R, 0, into, at + 3, 4);
            Array.Copy(_bones[i].S, 0, into, at + 7, 3);
        }
        foreach (var channel in clip.Channels)
        {
            GltfModel.Sample(channel, t, _sample);
            Array.Copy(_sample, 0, into, channel.Node * Wide + (channel.Path == 't' ? 0 : channel.Path == 'r' ? 3 : 7), channel.Width);
        }
    }

    private void Mix(float[] a, float[] b, float part, float[] into)
    {
        for (int at = 0; at < into.Length; at += Wide)
        {
            float dot = 0f, length = 0f;
            for (int k = 3; k < 7; k++) dot += a[at + k] * b[at + k];
            float sign = dot < 0f ? -1f : 1f;
            for (int k = 0; k < Wide; k++)
            {
                float to = k is >= 3 and < 7 ? sign * b[at + k] : b[at + k];
                into[at + k] = a[at + k] + (to - a[at + k]) * part;
                if (k is >= 3 and < 7) length += into[at + k] * into[at + k];
            }
            length = (float)Math.Sqrt(length);
            if (length > 1e-6f) for (int k = 3; k < 7; k++) into[at + k] /= length;
        }
    }

    // From every bone's own place to one matrix for each joint.
    private void Turn()
    {
        foreach (int i in _order)
        {
            int p = i * Wide, w = i * 12;
            float x = _now[p + 3], y = _now[p + 4], z = _now[p + 5], q = _now[p + 6], sx = _now[p + 7], sy = _now[p + 8], sz = _now[p + 9];
            float m00 = (1 - 2 * (y * y + z * z)) * sx, m01 = 2 * (x * y - z * q) * sy, m02 = 2 * (x * z + y * q) * sz;
            float m10 = 2 * (x * y + z * q) * sx, m11 = (1 - 2 * (x * x + z * z)) * sy, m12 = 2 * (y * z - x * q) * sz;
            float m20 = 2 * (x * z - y * q) * sx, m21 = 2 * (y * z + x * q) * sy, m22 = (1 - 2 * (x * x + y * y)) * sz;
            float tx = _now[p], ty = _now[p + 1], tz = _now[p + 2];
            int parent = _bones[i].Parent * 12;
            for (int r = 0; r < 12; r += 4)
            {
                float a = r == 0 ? 1f : 0f, b = r == 4 ? 1f : 0f, c = r == 8 ? 1f : 0f, d = 0f;
                if (parent >= 0) (a, b, c, d) = (_world[parent + r], _world[parent + r + 1], _world[parent + r + 2], _world[parent + r + 3]);
                _world[w + r] = a * m00 + b * m10 + c * m20;
                _world[w + r + 1] = a * m01 + b * m11 + c * m21;
                _world[w + r + 2] = a * m02 + b * m12 + c * m22;
                _world[w + r + 3] = a * tx + b * ty + c * tz + d;
            }
        }
        for (int j = 0; j < _joints.Length; j++)
        {
            int w = _joints[j] * 12, m = j * 12;
            var bind = _bind[j];                                                    // column after column
            for (int r = 0; r < 12; r += 4)
                for (int c = 0; c < 4; c++)
                    _matrix[m + r + c] = _world[w + r] * bind[c * 4] + _world[w + r + 1] * bind[c * 4 + 1] + _world[w + r + 2] * bind[c * 4 + 2] + (c == 3 ? _world[w + r + 3] : 0f);
        }
    }

    public void Shape(int from, int to, float[] places)
    {
        float[] p = _skin.Positions, n = _skin.Normals;
        float tall = _score.Tall, line = Line / _score.Size;
        for (int v = from; v < to; v++)
        {
            int at = v * 3;
            float ox = _out[at], oy = _out[at + 1], oz = _out[at + 2], hx = 0f, hy = 0f, hz = 0f;
            float x = 0f, y = 0f, z = 0f, nx = 0f, ny = 0f, nz = 0f, px = p[at], py = p[at + 1], pz = p[at + 2], qx = n[at], qy = n[at + 1], qz = n[at + 2];
            for (int k = v * 4; k < v * 4 + 4; k++)
            {
                float weight = _weights[k];
                if (weight <= 0f) continue;
                int m = _skin.Joints[k] * 12;
                x += weight * (_matrix[m] * px + _matrix[m + 1] * py + _matrix[m + 2] * pz + _matrix[m + 3]);
                y += weight * (_matrix[m + 4] * px + _matrix[m + 5] * py + _matrix[m + 6] * pz + _matrix[m + 7]);
                z += weight * (_matrix[m + 8] * px + _matrix[m + 9] * py + _matrix[m + 10] * pz + _matrix[m + 11]);
                nx += weight * (_matrix[m] * qx + _matrix[m + 1] * qy + _matrix[m + 2] * qz);
                ny += weight * (_matrix[m + 4] * qx + _matrix[m + 5] * qy + _matrix[m + 6] * qz);
                nz += weight * (_matrix[m + 8] * qx + _matrix[m + 9] * qy + _matrix[m + 10] * qz);
                hx += weight * (_matrix[m] * ox + _matrix[m + 1] * oy + _matrix[m + 2] * oz);
                hy += weight * (_matrix[m + 4] * ox + _matrix[m + 5] * oy + _matrix[m + 6] * oz);
                hz += weight * (_matrix[m + 8] * ox + _matrix[m + 9] * oy + _matrix[m + 10] * oz);
            }
            float across = x * _rx - z * _rz, deep = x * _dx - z * _dz, row = BossBend.Row(y / tall);
            int high = (int)row;
            float part = row - high, sideways = nx * _rx - nz * _rz, inwards = nx * _dx - nz * _dz, beside = hx * _rx - hz * _rz, behind = hx * _dx - hz * _dz;
            if (_bend.Turns)
            {
                var (stays, goes) = _bend.Turned(high, part);
                (across, deep) = (across * stays + deep * goes, deep * stays - across * goes);
                (sideways, inwards) = (sideways * stays + inwards * goes, inwards * stays - sideways * goes);
                (beside, behind) = (beside * stays + behind * goes, behind * stays - beside * goes);
            }
            places[at] = across * _bend.Wide + (_bend.Across[high] + (_bend.Across[high + 1] - _bend.Across[high]) * part) * tall;
            places[at + 1] = y * _bend.High;
            places[at + 2] = deep * _bend.Wide + (_bend.Deep[high] + (_bend.Deep[high + 1] - _bend.Deep[high]) * part) * tall;
            float length = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
            length = length > 1e-9f ? 1f / length : 0f;
            Normals[at] = sideways * length;
            Normals[at + 1] = ny * length;
            Normals[at + 2] = inwards * length;
            length = (float)Math.Sqrt(hx * hx + hy * hy + hz * hz);
            length = length > 1e-9f ? line / length : 0f;
            Contour[at] = places[at] + beside * length;
            Contour[at + 1] = places[at + 1] + hy * length;
            Contour[at + 2] = places[at + 2] + behind * length;
        }
    }

    private static float Smooth(float t) => t * t * (3f - 2f * t);
    private static float Out(float t) { t = 1f - Math.Max(0f, Math.Min(1f, t)); return 1f - t * t * t; }
}
