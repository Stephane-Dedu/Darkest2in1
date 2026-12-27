using System;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// Sir Vilhelm's left arm while he uses the Dark Hand. His own motions only know the sword, so the arm is laid over the
/// clip that leaves it free. He holds the black flame before him in an open palm while he waits, turns the palm on the foe
/// with the whole body behind it, holds it there while the life is drained, closes his fist on what he has taken and
/// draws it home. For the shield the palm is raised against the foe instead.
/// </summary>
public readonly struct DarkHandPose
{
    /// <summary>The hand while he waits.</summary>
    public HandReach Holds { get; }
    public HandReach Strikes { get; }
    /// <summary>The fist that takes the life home.</summary>
    public HandReach Takes { get; }
    /// <summary>How far the strike has taken the waiting hand's place, 0 to 1.</summary>
    public float There { get; }
    /// <summary>How far the fist has taken the strike's place, 0 to 1.</summary>
    public float Taken { get; }
    /// <summary>How far the arm follows these and not the clip, 0 to 1.</summary>
    public float Weight { get; }
    /// <summary>Degrees his chest is turned: the left shoulder forward is positive.</summary>
    public float Twist { get; }
    /// <summary>His step towards the foe, in lengths of his arm.</summary>
    public float Step { get; }
    /// <summary>The black flame in his hand, 0 to 1.</summary>
    public float Fire { get; }

    private DarkHandPose(HandReach holds, HandReach strikes, HandReach takes, float there, float taken, float weight, float twist, float step, float fire) =>
        (Holds, Strikes, Takes, There, Taken, Weight, Twist, Step, Fire) = (holds, strikes, takes, there, taken, weight, twist, step, fire);

    private static readonly HandReach Flame = new((.52f, -.32f, -.22f), (-.4f, -1, .3f), (.86f, .22f, -.46f), (-.33f, .92f, -.18f), .24f);
    private static readonly HandReach Thrust = new((.97f, .04f, .02f), (-.3f, -.6f, 1), (.5f, .87f, 0), (.87f, -.5f, 0), .40f);
    private static readonly HandReach Fist = new((.74f, -.06f, -.06f), (-.3f, -.8f, .8f), (.94f, .34f, 0), (.34f, -.94f, 0), 1);
    private static readonly HandReach Shield = new((.78f, .10f, -.08f), (-.3f, -1, .5f), (.34f, .94f, 0), (.94f, -.34f, 0), .16f);

    private const float Waits = -14, Thrown = 26, Stands = 14;   // his chest
    private const float Away = .45f;   // seconds to take the arm back

    /// <summary>The arm for a skill of the hand; no weight at all for any other. While he waits for the player,
    /// <paramref name="since"/> counts from the moment he took the skill up, afterwards from the blow, in a skill DD2 shows
    /// for <paramref name="total"/> seconds.</summary>
    public static DarkHandPose Of(string skill, bool struck, float since, float total)
    {
        if (skill is not ("hand" or "ward")) return default;
        bool takes = skill == "hand";
        var blow = takes ? Thrust : Shield;
        if (!struck)
        {
            float raised = Ease(since / .35f), tremble = (float)Math.Sin(since * 11) * .012f, breath = (float)Math.Sin(since * 2.1) * .05f;
            return new DarkHandPose(Flame.Drawn(tremble, Flame.Curl + breath), blow, Fist, 0, 0, raised, Waits * raised, 0, .8f * Ease(since / .7f));
        }
        float leaves = total - 1.35f, there = Ease(since / .09f), left = 1 - Ease((since - leaves) / Away);
        // What he holds pulls at him: the hand gives way a little and comes back, and the fingers close on it by and by.
        float pull = takes ? there * left * .07f * (float)(1 - Math.Cos(since * 7)) / 2 : 0;
        float curl = blow.Curl + (takes ? .2f * Ease(since / Math.Max(.5f, leaves)) + pull : 0);
        float taken = takes ? Ease((since - Math.Max(.3f, leaves - .3f)) / .16f) : 0;
        float fire = (.8f + .2f * there) * (1 - .6f * taken) * (1 - Ease((since - leaves) / .25f));
        return new DarkHandPose(Flame, blow.Drawn(pull, curl), Fist, there, taken, left,
            (Waits + ((takes ? Thrown : Stands) - Waits) * there) * left, (takes ? 1.1f : .18f) * there * left, fire);
    }

    private static float Ease(float x) => x <= 0 ? 0 : x >= 1 ? 1 : x * x * (3 - 2 * x);
}
