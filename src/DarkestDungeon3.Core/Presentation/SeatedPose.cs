using System; // woven

namespace DarkestDungeon3.Core.Presentation;

public static class SeatedPose
{
    public const float TurnDegrees = 30f, Hips = 0.56f;
    public static readonly float[] Lean = { -6f, 13f, 5f, -10f };
    public static readonly Leg Left = new(0.2125f, 0.5f, 0.1f, 10f);
    public static readonly Leg Right = new(0.25f, 0.34f, 0.16f, 14f);
    public const float KneeUp = 0.35f, HandAlong = 0.72f, HandOut = 0.035f, HandUp = 0.115f, HandBack = 0.035f;
    public const float ElbowUp = 0.1f, ElbowBack = 0.55f;

    public static (float X, float Z) Facing(bool rightOfFire)
    {
        double turn = Math.PI / 6.0;
        return (X: (float)(!rightOfFire ? 1 : (-1)) * (float)Math.Cos(turn), Z: 0f - (float)Math.Sin(turn));
    }

    public readonly struct Leg
    {
        public readonly float Out, Ahead, KneeOut, ToesOut;

        public Leg(float side, float ahead, float kneeOut, float toesOut)
        {
            Out = side;
            Ahead = ahead;
            KneeOut = kneeOut;
            ToesOut = toesOut;
        }
    }
}
