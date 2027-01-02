using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Presentation;
using static DarkestDungeon3.Core.Presentation.Curves;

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
    // For each corner up to four joints that hold it (where their matrices begin) and how much each does, the first ones first; how many
    // there are; which way it goes for the contour, the same for all that lie in one place; and whether that is the way of its normal.
    private readonly int[] _holds;
    private readonly float[] _weights, _out;
    private readonly byte[] _many, _straight;
    private readonly BossBend _bend;
    private readonly float _own;
    // For every bone 3 numbers for its place, 4 for its turn, 3 for its size.
    private const int Wide = 10;
    private readonly float[] _now, _from, _other, _sample = new float[4];
    private readonly float[] _world, _matrix;               // 3 rows of 4 for each bone, for each joint: turned to the fight's camera and mirrored
    private readonly float[] _slices = BossBend.Table();
    private readonly float _rx, _rz, _dx, _dz;

    private string _action, _pose;
    private float _since, _letAt, _last, _blendAt, _blend, _held;
    private bool _let, _waits, _seen, _twisted;

    public int Corners { get; }
    /// <summary>Wound for the way the corners come out.</summary>
    public int[] Triangles { get; }
    public float[] Uv => _skin.Uv;
    /// <summary>How thick the line round its forms is, in the arena's units.</summary>
    public const float Line = .0085f;
    public BossScore Score => _score;
    /// <summary>All its corners come out moved by this.</summary>
    public (float X, float Y, float Z) Moved { get; set; }
    /// <summary>DD2's camera looks at whoever dies for a second. By then it lies on the ground, however long its clip takes to get there.</summary>
    public const float DownBy = .95f;
    private const float Lies = 1.15f;
    private readonly float _falls = 1f;                     // so many times as fast as its clip it falls
    /// <summary>For how long its fall is shown.</summary>
    public float Falls { get; }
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
        _out = Outwards(_skin.Positions, _skin.Normals);
        (_holds, _weights, _many, _straight) = (new int[Corners * 4], new float[Corners * 4], new byte[Corners], new byte[Corners]);
        for (int v = 0; v < Corners; v++)
        {
            Hold(v);
            _straight[v] = GoesWithNormal(v) ? (byte)1 : (byte)0;
        }
        // GltfModel turned the figure over for Unity (x mirrored). DD1's monsters look the other way than they are drawn: mirrored once more it
        // is as it was made, seen from the side its paint was laid on. Its triangles go round the other way again for that.
        double turn = -score.Turn * Math.PI / 180.0;
        (_rx, _rz, _dx, _dz) = ((float)Math.Cos(turn), -(float)Math.Sin(turn), (float)Math.Sin(turn), (float)Math.Cos(turn));
        Triangles = (int[])_skin.Triangles.Clone();
        for (int i = 0; i + 2 < Triangles.Length; i += 3) (Triangles[i + 1], Triangles[i + 2]) = (Triangles[i + 2], Triangles[i + 1]);
        float down = Down();
        _falls = Math.Max(1f, down / DownBy);
        Falls = Math.Min(score.Falls, down / _falls + Lies);
        Reset();
    }

    // When it lies on the ground in the clip of its death: from then on its joints, taken together, come down no farther.
    private float Down()
    {
        const float every = 1f / 30f;
        int moments = (int)(_death.Duration / every) + 1;
        var high = new float[moments + 1];
        for (int i = 0; i <= moments; i++)
        {
            Sample(_death, Math.Min(i * every, _death.Duration), _now);
            Turn();
            foreach (int joint in _joints) high[i] += _world[joint * 12 + 7] / _joints.Length;
        }
        float last = high[moments], still = Math.Abs(high[0] - last) * .08f;
        int at = moments;
        while (at > 0 && Math.Abs(high[at - 1] - last) <= still) at--;
        return at * every;
    }

    /// <summary>How far it reaches towards whoever stands before it, how far to the other side, and how high, at a moment of what it does, in the arena's units.
    /// All that it did before is forgotten.</summary>
    public unsafe (float Reach, float Behind, float High) Extent(string action, string pose, float at)
    {
        Reset();
        Act("idle", null, 0f);
        Step(0f);
        Act(action, pose, 0f);
        Step(at);
        float[] places = new float[Corners * 3], normals = new float[Corners * 3], contour = new float[Corners * 3];
        fixed (float* p = places, n = normals, c = contour) Shape(0, Corners, p, n, c);
        float before = float.MaxValue, behind = float.MinValue, top = float.MinValue;
        for (int i = 0; i < places.Length; i += 3)
        {
            (before, behind) = (Math.Min(before, places[i]), Math.Max(behind, places[i]));
            top = Math.Max(top, places[i + 1]);
        }
        Reset();
        return ((Moved.X - before) * _score.Size, (behind - Moved.X) * _score.Size, (top - Moved.Y) * _score.Size);
    }

    private void Hold(int corner)
    {
        float sum = 0f;
        for (int k = corner * 4; k < corner * 4 + 4; k++) sum += Math.Max(0f, _skin.Weights[k]);
        int at = corner * 4, many = 0;
        for (int k = corner * 4; k < corner * 4 + 4; k++)
            if (_skin.Weights[k] > 0f) (_holds[at + many], _weights[at + many++]) = (_skin.Joints[k] * 12, _skin.Weights[k] / sum);
        if (many == 0) (_holds[at], _weights[at], many) = (_skin.Joints[at] * 12, 1f, 1);
        _many[corner] = (byte)many;
    }

    private bool GoesWithNormal(int corner)
    {
        float[] n = _skin.Normals;
        int at = corner * 3;
        float length = (float)Math.Sqrt(n[at] * n[at] + n[at + 1] * n[at + 1] + n[at + 2] * n[at + 2]);
        return Math.Abs(n[at] - _out[at] * length) + Math.Abs(n[at + 1] - _out[at + 1] * length) + Math.Abs(n[at + 2] - _out[at + 2] * length) < 2e-3f * length;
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
        _twisted = _bend.Tabulate(_slices, _score.Tall);
        Turn();
    }

    private void Pose(float now)
    {
        float t = Math.Max(0f, now - _since);
        if (_action is "death" or "comes" or "leaves") Sample(_action == "death" ? _death : _action == "comes" ? _comes : _leaves, _action == "death" ? t * _falls : t, _now);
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
            for (int c = m; c < m + 4; c++)
            {
                float x = _matrix[c], z = _matrix[c + 8];
                (_matrix[c], _matrix[c + 8]) = (x * _rx - z * _rz, x * _dx - z * _dz);
            }
        }
    }

    /// <summary>Everything a picture needs of these corners. Plain numbers, without a method or a small struct for each step: Unity's Mono takes ten times as
    /// long for those, and there are up to eighty thousand corners in every picture of a fight.</summary>
    public unsafe void Shape(int from, int to, float* places, float* normals, float* contour)
    {
        float tall = _score.Tall, wide = _bend.Wide, high = _bend.High, line = Line / _score.Size, toRow = BossBend.LastRow / (tall * BossBend.Tall), top = BossBend.Tall * tall;
        float near = BossBend.Lever * tall;
        var (right, above, behind) = Moved;
        bool twisted = _twisted;
        float* mixed = stackalloc float[12];
        fixed (float* matrices = _matrix, slices = _slices, allPlaces = _skin.Positions, allNormals = _skin.Normals, allWays = _out, allWeights = _weights)
        fixed (int* allHolds = _holds)
        fixed (byte* many = _many, straight = _straight)
            for (int v = from; v < to; v++)
            {
                // The matrices of the joints that hold it, mixed.
                int* holds = allHolds + v * 4;
                float* m = matrices + holds[0];
                int count = many[v];
                if (count > 1)
                {
                    float* weights = allWeights + v * 4, n = matrices + holds[1];
                    float a = weights[0], b = weights[1];
                    for (int i = 0; i < 12; i += 4)
                    {
                        mixed[i] = a * m[i] + b * n[i];
                        mixed[i + 1] = a * m[i + 1] + b * n[i + 1];
                        mixed[i + 2] = a * m[i + 2] + b * n[i + 2];
                        mixed[i + 3] = a * m[i + 3] + b * n[i + 3];
                    }
                    for (int k = 2; k < count; k++)
                    {
                        a = weights[k];
                        n = matrices + holds[k];
                        for (int i = 0; i < 12; i += 4)
                        {
                            mixed[i] += a * n[i];
                            mixed[i + 1] += a * n[i + 1];
                            mixed[i + 2] += a * n[i + 2];
                            mixed[i + 3] += a * n[i + 3];
                        }
                    }
                    m = mixed;
                }
                float* from3 = allPlaces + v * 3;
                float px = from3[0], py = from3[1], pz = from3[2];
                float across = (m[0] * px + m[1] * py + m[2] * pz + m[3]) * wide, y = m[4] * px + m[5] * py + m[6] * pz + m[7], deep = (m[8] * px + m[9] * py + m[10] * pz + m[11]) * wide;
                from3 = allNormals + v * 3;
                (px, py, pz) = (from3[0], from3[1], from3[2]);
                float nx = m[0] * px + m[1] * py + m[2] * pz, ny = m[4] * px + m[5] * py + m[6] * pz, nz = m[8] * px + m[9] * py + m[10] * pz;

                // The slice of its height (BossBend.Slice): turned round the upright, tipped, and moved with the back.
                float row = y * toRow, up = 0f;
                if (row < 0f) (row, up) = (0f, y);
                else if (row > BossBend.LastRow) (row, up) = (BossBend.LastRow, y - top);
                int low = (int)row;
                float* slice = slices + low * BossBend.Numbers;
                row -= low;
                float level = slice[3] + (slice[11] - slice[3]) * row, tips = slice[4] + (slice[12] - slice[4]) * row, stays = 1f, goes = 0f;
                if (twisted)
                {
                    stays = slice[5] + (slice[13] - slice[5]) * row;
                    goes = slice[6] + (slice[14] - slice[6]) * row;
                    float was = across;
                    across = was * stays + deep * goes;
                    deep = deep * stays - was * goes;
                    was = nx;
                    nx = was * stays + nz * goes;
                    nz = nz * stays - was * goes;
                }
                float lever = across;
                if (across > near) lever = near + (across - near) * BossBend.BeyondLever;
                else if (across < -near) lever = (across + near) * BossBend.BeyondLever - near;
                float x = slice[0] + (slice[8] - slice[0]) * row + across * level + up * tips + right;
                y = (slice[1] + (slice[9] - slice[1]) * row + up * level - lever * tips) * high + above;
                deep += slice[2] + (slice[10] - slice[2]) * row + behind;
                float* into = places + v * 3;
                into[0] = x;
                into[1] = y;
                into[2] = deep;
                float ox = nx * level + ny * tips, oy = ny * level - nx * tips, length = ox * ox + oy * oy + nz * nz;
                length = length > 1e-18f ? 1f / (float)Math.Sqrt(length) : 0f;
                into = normals + v * 3;
                into[0] = ox *= length;
                into[1] = oy *= length;
                into[2] = nz *= length;

                // The line round it goes the way of the normal, but not at a hard edge.
                if (straight[v] == 0)
                {
                    from3 = allWays + v * 3;
                    (px, py, pz) = (from3[0], from3[1], from3[2]);
                    nx = m[0] * px + m[1] * py + m[2] * pz;
                    ny = m[4] * px + m[5] * py + m[6] * pz;
                    nz = m[8] * px + m[9] * py + m[10] * pz;
                    if (twisted)
                    {
                        float was = nx;
                        nx = was * stays + nz * goes;
                        nz = nz * stays - was * goes;
                    }
                    ox = nx * level + ny * tips;
                    oy = ny * level - nx * tips;
                    length = ox * ox + oy * oy + nz * nz;
                    length = length > 1e-18f ? 1f / (float)Math.Sqrt(length) : 0f;
                    ox *= length;
                    oy *= length;
                    nz *= length;
                }
                into = contour + v * 3;
                into[0] = x + ox * line;
                into[1] = y + oy * line;
                into[2] = deep + nz * line;
            }
    }

    private static float Smooth(float t) => t * t * (3f - 2f * t);
}
