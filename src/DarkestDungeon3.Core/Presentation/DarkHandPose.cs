using System;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// Sir Vilhelm's left arm while he uses the Dark Hand. His own motions only know the sword, so the arm is laid over the
/// clip that leaves it free: drawn back to his hip while he waits, thrust at the foe with the whole body behind it, held
/// there while the life is drained, and taken back. For the shield it is raised before his chest instead.
/// Lengths are parts of his arm's, measured from the left shoulder; the step is in parts of his arm's length too.
/// </summary>
public readonly struct DarkHandPose
{
    public float Ahead { get; }
    public float Up { get; }
    public float Out { get; }
    /// <summary>How far the arm follows this pose and not the clip, 0 to 1.</summary>
    public float Weight { get; }
    /// <summary>Degrees his chest is turned: the left shoulder forward is positive.</summary>
    public float Twist { get; }
    public float Step { get; }
    /// <summary>The black flame in his hand, 0 to 1.</summary>
    public float Fire { get; }

    private DarkHandPose(float ahead, float up, float @out, float weight, float twist, float step, float fire) =>
        (Ahead, Up, Out, Weight, Twist, Step, Fire) = (ahead, up, @out, weight, twist, step, fire);

    private static readonly DarkHandPose Drawn = new(-.12f, -.66f, .34f, 1, -24, -.12f, .8f), Thrust = new(.97f, .04f, .02f, 1, 26, 1.1f, 1);
    private static readonly DarkHandPose Guard = new(.42f, -.22f, -.16f, 1, -8, 0, .7f), Shield = new(.80f, .02f, -.10f, 1, 14, .18f, 1);

    private const float Away = .45f;   // seconds to take the arm back

    /// <summary>The arm for a skill of the hand; no weight at all for any other. While he waits for the player,
    /// <paramref name="since"/> counts from the moment he took the skill up, afterwards from the blow, in a skill DD2 shows
    /// for <paramref name="total"/> seconds.</summary>
    public static DarkHandPose Of(string skill, bool struck, float since, float total)
    {
        if (skill is not ("hand" or "ward")) return default;
        var (waits, blow) = skill == "hand" ? (Drawn, Thrust) : (Guard, Shield);
        if (!struck)
        {
            float raised = Ease(since / .35f), tremble = (float)Math.Sin(since * 11) * .012f;
            return new DarkHandPose(waits.Ahead + tremble, waits.Up + tremble, waits.Out, raised, waits.Twist * raised, waits.Step * raised, waits.Fire * Ease(since / .7f));
        }
        float there = Ease(since / .09f), home = Ease((since - (total - 1.35f)) / Away), left = 1 - home;
        // What he holds pulls at him: the hand gives way a little and comes back.
        float pull = skill == "hand" ? there * left * .07f * (float)(1 - Math.Cos(since * 7)) / 2 : 0;
        return new DarkHandPose(Mix(waits.Ahead, blow.Ahead) - pull, Mix(waits.Up, blow.Up) + pull * .5f, Mix(waits.Out, blow.Out), left,
            Mix(waits.Twist, blow.Twist) * left, Mix(waits.Step, blow.Step) * left, Mix(waits.Fire, blow.Fire) * (1 - Ease((since - (total - 1.35f)) / .25f)));
        float Mix(float a, float b) => a + (b - a) * there;
    }

    private static float Ease(float x) => x <= 0 ? 0 : x >= 1 ? 1 : x * x * (3 - 2 * x);
}
