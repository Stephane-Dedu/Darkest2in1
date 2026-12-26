using System;

namespace DarkestDungeon3.Core.Presentation;

public sealed class HumanoidGait
{
    public const float WalkPace = 1.9f, RunPace = 3.1f;
    private readonly HumanoidWalk _owned;
    private const float HipSide = 0.12f, Sole = 0.165f, Instep = 0.125f;

    private static readonly Stride Runner =
        new() { Thigh = new Curve((0f, 26f), (0.08f, 21f), (0.17f, 8f), (0.26f, -10f), (0.33f, -22f), (0.4f, -25f),
        (0.5f, -14f), (0.6f, 8f), (0.7f, 29f), (0.8f, 41f), (0.89f, 40f), (0.95f, 34f)),
        Knee = new Curve((0f, 16f), (0.07f, 31f), (0.14f, 40f), (0.22f, 33f), (0.29f, 24f), (0.33f, 21f), (0.4f, 42f),
        (0.49f, 76f), (0.58f, 95f), (0.68f, 86f), (0.78f, 54f), (0.87f, 22f), (0.94f, 12f)),
        Tilt = new Curve((0f, -11f), (0.05f, -2f), (0.16f, 0f), (0.21f, 8f), (0.27f, 30f), (0.33f, 54f), (0.4f, 70f),
        (0.49f, 82f), (0.58f, 72f), (0.68f, 48f), (0.78f, 16f), (0.87f, -10f), (0.94f, -15f)), Stance = 0.33f,
        Cover = 0.98f, Landing = 0.27f, Height = 0.93f, Bounce = 0.03f, Highest = 0.415f, Lean = 9f, Sway = 0.012f,
        Yaw = 5f, Roll = 3.5f, Shoulders = 9f, Forward = 0.85f };

    private static readonly Stride Walking =
        new() { Thigh = new Curve((0f, 24f), (0.1f, 22f), (0.2f, 14f), (0.3f, 5f), (0.4f, -5f), (0.5f, -14f), (0.56f, -16f),
        (0.62f, -12f), (0.7f, 3f), (0.8f, 18f), (0.88f, 26f), (0.95f, 27f)),
        Knee = new Curve((0f, 5f), (0.08f, 14f), (0.15f, 19f), (0.25f, 14f), (0.4f, 6f), (0.5f, 12f), (0.56f, 24f),
        (0.62f, 40f), (0.71f, 61f), (0.8f, 44f), (0.9f, 13f), (0.96f, 4f)),
        Tilt = new Curve((0f, -20f), (0.08f, 0f), (0.38f, 0f), (0.48f, 11f), (0.56f, 32f), (0.62f, 55f), (0.7f, 50f),
        (0.8f, 15f), (0.88f, -7f), (0.95f, -18f)), Stance = 0.62f, Cover = 1.01f, Landing = 0.34f, Height = 0.94f,
        Bounce = 0.016f, Highest = 0.31f, Lean = 2f, Sway = 0.022f, Yaw = 4f, Roll = 3f, Shoulders = 5f, Forward = 0.95f };

    public HumanoidGait(HumanoidWalk owned = null) => _owned = owned;
    public float LeftHipSide => _owned?.LeftHipSide ?? (-HipSide);
    public float RightHipSide => _owned?.RightHipSide ?? HipSide;
    private static float Sane(float pace) => float.IsNaN(pace) ? 0f : Math.Min(12f, Math.Abs(pace));

    public static float Running(float pace)
    {
        float t = Math.Max(0f, Math.Min(1f, (Sane(pace) - WalkPace) / 1.1999999f));
        return t * t * (3f - 2f * t);
    }

    /// <summary>The pace of the legs, in leg lengths a second. They take up the party's speed at once but let it out over a
    /// few steps: a foot put down in a run and lifted in a walk would stay on the ground far behind its hero.</summary>
    public static float Follow(float pace, float speed, float deltaTime)
    {
        float time = float.IsNaN(deltaTime) ? 0f : Math.Max(0f, deltaTime);
        return speed > pace ? Math.Min(speed, pace + 24f * time) : Math.Max(speed, pace - 5f * time);
    }

    /// <summary>How far the hips go down for a foot on the ground to stay within the leg's reach. All in leg lengths:
    /// <paramref name="aside"/> how far the foot is from under the hip, <paramref name="below"/> how far down. It is
    /// never more than a deep step: a foot still further off comes up from the ground instead.</summary>
    public static float Sink(float aside, float below)
    {
        double reach = Math.Sqrt(Math.Max(0.0, 0.9604 - (double)aside * aside));
        return (float)Math.Max(0.0, Math.Min(DeepStep, below - reach));
    }

    private const double DeepStep = 0.12;

    public float StrideLength(float pace)
    {
        var(cover, stance) = Contact(pace);
        return cover / stance;
    }

    public float Arms(float phase) => HumanoidWalk.Wrap(phase + (_owned?.Start(0) ?? 0f));

    public int Landing(float phase, float advance, float pace)
    {
        if (advance == 0f || float.IsNaN(advance) || float.IsInfinity(advance)) return -1;
        for (int side = 0; side < 2; side++)
        {
            float own = HumanoidWalk.Wrap(phase + (float)side * 0.5f);
            float way = HumanoidWalk.Wrap(advance > 0f ? -own : (own - Contact(pace).Stance));
            if (way > 0f && way <= Math.Abs(advance)) return side;
        }
        return -1;
    }

    private (float Cover, float Stance) Contact(float pace)
    {
        float run = Running(pace);
        float walkStance = Walking.Stance;
        float walkCover = Walking.Cover;
        if (_owned != null)
        {
            walkStance = (_owned.Stance(0) + _owned.Stance(1)) / 2f;
            walkCover = walkStance * _owned.DistancePerCycle / _owned.LegLength;
        }
        return (Cover: Lerp(walkCover, Runner.Cover, run), Stance: Lerp(walkStance, RunStance(pace), run));
    }

    private static float RunStance(float pace) =>
        Runner.Cover / Math.Max(2.5f, Math.Min(4.4f, 2.96f + 0.4f * (Sane(pace) - 4.2f)));

    public HumanoidWalk.Pose Sample(float phase, float pace)
    {
        phase = HumanoidWalk.Wrap(phase);
        float run = Running(pace);
        float stance = Contact(pace).Stance;
        var walk = run >= 1f ? default(HumanoidWalk.Pose)
            : (_owned != null ? Owned(phase, stance) : Walking.Pose(phase, stance, 1f, HipSide));
        if (run <= 0f) return walk;
        var fast = Runner.Pose(phase, stance, 0.8f + 0.2f * Math.Max(1f, Math.Min(2f, Sane(pace) / 4.2f)), RightHipSide);
        if (!(run >= 1f)) return Blend(in walk, in fast, run);
        return fast;
    }

    private HumanoidWalk.Pose Owned(float phase, float stance)
    {
        var body = _owned.Sample(_owned.Start(0) + phase);
        body.Left = At(0);
        body.Right = At(1);
        return body;
        HumanoidWalk.Foot At(int side)
        {
            float at = HumanoidWalk.Wrap(phase + (float)side * 0.5f);
            float own = _owned.Stance(side);
            float mapped = at < stance ? (at / stance * own) : (own + (at - stance) / (1f - stance) * (1f - own));
            var pose = _owned.Sample(_owned.Start(side) + mapped);
            var foot = side == 0 ? pose.Left : pose.Right;
            Mark(ref foot, at, stance);
            return foot;
        }
    }

    private static void Mark(ref HumanoidWalk.Foot foot, float at, float stance)
    {
        foot.Planted = at < stance;
        foot.ContactLength = stance;
        foot.ContactProgress = at / stance;
        foot.SwingProgress = foot.Planted ? 0f : ((at - stance) / (1f - stance));
    }

    private static HumanoidWalk.Pose Blend(in HumanoidWalk.Pose a, in HumanoidWalk.Pose b, float t)
    {
        return new HumanoidWalk.Pose { Hips = HumanoidWalk.Vector3.Lerp(a.Hips, b.Hips, t),
            Pelvis = HumanoidWalk.Quaternion.Slerp(a.Pelvis, b.Pelvis, t),
            Spine = HumanoidWalk.Quaternion.Slerp(a.Spine, b.Spine, t),
            Chest = HumanoidWalk.Quaternion.Slerp(a.Chest, b.Chest, t),
            Head = HumanoidWalk.Quaternion.Slerp(a.Head, b.Head, t), Left = Foot(a.Left, b.Left),
            Right = Foot(a.Right, b.Right) };
        HumanoidWalk.Foot Foot(HumanoidWalk.Foot x, HumanoidWalk.Foot y) =>
            new HumanoidWalk.Foot { Position = HumanoidWalk.Vector3.Lerp(x.Position, y.Position, t),
                Knee = HumanoidWalk.Vector3.Lerp(x.Knee, y.Knee, t), Toe = HumanoidWalk.Vector3.Lerp(x.Toe, y.Toe, t),
                Rotation = HumanoidWalk.Quaternion.Slerp(x.Rotation, y.Rotation, t),
                Clearance = Lerp(x.Clearance, y.Clearance, t), ToePivot = t < 0.5f ? x.ToePivot
                : y.ToePivot, Planted = y.Planted, ContactLength = y.ContactLength, ContactProgress = y.ContactProgress,
                SwingProgress = y.SwingProgress };
    }

    private sealed class Stride
    {
        public Curve Thigh, Knee, Tilt;
        public float Stance, Cover, Landing, Height, Bounce, Highest, Lean, Sway, Yaw, Roll, Shoulders, Forward;

        public HumanoidWalk.Pose Pose(float phase, float stance, float drive, float hipSide)
        {
            float ahead = Turn(Forward);
            float over = Turn(stance / 2f);
            float lean = Lean * drive;
            return new HumanoidWalk.Pose { Hips = new HumanoidWalk.Vector3((-Sway) * over, Hip(phase, stance), 0f),
                Pelvis = Rotation(lean * 0.55f, Yaw * ahead, (-Roll) * over),
                Spine = Rotation(lean * 0.6f, Yaw * 0.3f * ahead, 0f),
                Chest = Rotation(lean * 1.1f, (Yaw * 0.3f - Shoulders) * ahead, 0f),
                Head = Rotation(lean * 0.15f, (Yaw * 0.3f - Shoulders + 5f) * ahead, 0f),
                Left = Foot(phase, stance, -hipSide), Right = Foot(HumanoidWalk.Wrap(phase + 0.5f), stance, hipSide) };
            float Turn(float from) => (float)Math.Cos(Math.PI * 2.0 * (double)(phase - from));
        }

        private float Hip(float at, float stance)
        {
            float highest = Highest + (stance - Stance) / 2f;
            return Height + Bounce * (float)Math.Cos(Math.PI * 4.0 * (double)(at - highest));
        }

        private float Own(float at, float stance)
        {
            if (!(at < stance)) return Stance + (at - stance) / (1f - stance) * (1f - Stance);
            return at / stance * Stance;
        }

        private static (float Forward, float Up) Rolled(float tilt)
        {
            double a = (double)tilt * Math.PI / 180.0;
            return (Forward: (float)(0.16500000655651093 * (1.0 - Math.Cos(a)) + 0.125 * Math.Sin(a)),
                Up: (float)(0.16500000655651093 * Math.Sin(a) - 0.125 * (1.0 - Math.Cos(a))));
        }

        private (float Forward, float Up, float KneeForward, float KneeUp) Bent(float own)
        {
            double thigh = (double)Thigh.At(own) * Math.PI / 180.0;
            double shin = (double)(Thigh.At(own) - Knee.At(own)) * Math.PI / 180.0;
            double kneeForward = 0.5 * Math.Sin(thigh);
            double kneeUp = -0.5 * Math.Cos(thigh);
            return (Forward: (float)(kneeForward + 0.5 * Math.Sin(shin)), Up: (float)(kneeUp - 0.5 * Math.Cos(shin)),
                KneeForward: (float)kneeForward, KneeUp: (float)kneeUp);
        }

        private HumanoidWalk.Foot Foot(float at, float stance, float side)
        {
            float own = Own(at, stance);
            float tilt = Tilt.At(own);
            var tuple = Bent(own);
            float kneeForward = tuple.KneeForward;
            float kneeUp = tuple.KneeUp;
            var last = Rolled(Tilt.At(Stance));
            var ball = Rolled(tilt);
            var rolled = tilt > 0f ? ball : default((float, float));
            float forward;
            float up;
            if (at < stance)
            {
                forward = Landing - Cover * at / stance + rolled.Item1;
                up = rolled.Item2;
            }
            else
            {
                float t = (at - stance) / (1f - stance);
                float late = t * t * (3f - 2f * t);
                var here = Bent(own);
                var left = Bent(Stance);
                var next = Bent(1f);
                forward = here.Item1 + (Landing - Cover + last.Item1 - left.Item1) * (1f - late) + (Landing - next.Item1)
                    * late;
                up = Math.Max(rolled.Item2, Hip(at, stance) + here.Item2 + (last.Item2 - Hip(stance, stance) - left.Item2)
                    * (1f - late) + (-Hip(1f, stance) - next.Item2) * late);
            }
            var foot = new HumanoidWalk.Foot { Position = new HumanoidWalk.Vector3(side, up, forward),
                Toe = new HumanoidWalk.Vector3(side, up - ball.Item2, forward - ball.Item1 + Sole),
                Knee = new HumanoidWalk.Vector3(side * 1.25f, Hip(at, stance) + kneeUp, kneeForward),
                Rotation = Rotation(tilt, 0f, 0f), ToePivot = tilt > 0f, Clearance = at < stance ? 0f
                : (up - rolled.Item2) };
            Mark(ref foot, at, stance);
            return foot;
        }
    }

    private static HumanoidWalk.Quaternion Rotation(float pitch, float yaw, float roll)
    {
        return HumanoidWalk.Quaternion.Normalize(About(0f, 1f, 0f, yaw) * About(0f, 0f, 1f, roll)
            * About(1f, 0f, 0f, pitch));
        static HumanoidWalk.Quaternion About(float x, float y, float z, float degrees)
        {
            double half = (double)degrees * Math.PI / 360.0;
            float s = (float)Math.Sin(half);
            return new HumanoidWalk.Quaternion(x * s, y * s, z * s, (float)Math.Cos(half));
        }
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private sealed class Curve
    {
        private readonly float[] _x, _y, _slope;

        public Curve(params (float X, float Y)[] points)
        {
            int n = points.Length;
            _x = new float[n + 1];
            _y = new float[n + 1];
            _slope = new float[n + 1];
            for (int i = 0; i < n; i++) (_x[i], _y[i]) = points[i];
            (_x[n], _y[n]) = (1f, _y[0]);
            for (int j = 0; j < n; j++)
            {
                int before = (j + n - 1) % n;
                float w0 = (j == 0 ? 1f : _x[j]) - _x[before];
                float w1 = _x[j + 1] - _x[j];
                _slope[j] = ((_y[j + 1] - _y[j]) / w1 * w0 + (_y[j] - _y[before]) / w0 * w1) / (w0 + w1);
            }
            _slope[n] = _slope[0];
        }

        public float At(float x)
        {
            int i;
            for (i = 0; i < _x.Length - 2 && _x[i + 1] <= x; i++)
            {
            }
            float w = _x[i + 1] - _x[i];
            float t = Math.Max(0f, Math.Min(1f, (x - _x[i]) / w));
            float t2 = t * t;
            float t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * _y[i] + (t3 - 2f * t2 + t) * w * _slope[i] + (3f * t2 - 2f * t3) * _y[i + 1]
                + (t3 - t2) * w * _slope[i + 1];
        }
    }
}
