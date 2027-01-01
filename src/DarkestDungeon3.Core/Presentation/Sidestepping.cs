using System;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>What takes a body from how it stood into DD2's pose, joint after joint. Lengths are for a man of 1.9 units.</summary>
public interface IBodyMove
{
    /// <summary>How far a joint has come from how it stood to DD2's pose.</summary>
    float Comes(JointKind kind, int along, float since, float stands);
    /// <summary>How far the hips go along the way, and how far down.</summary>
    (float Away, float Down) Hips(float since);
    /// <summary>How far a joint leans along the way, in degrees. The trunk's joints share it.</summary>
    float Leans(JointKind kind, int along, float share, float since);
    /// <summary>How far a joint turns about the body's height, in degrees.</summary>
    float Turns(JointKind kind, float share, float since);
    /// <summary>Where a foot is between how it stood and DD2's pose (0 to 1), how far it goes along the way, and how high it is lifted.</summary>
    /// <param name="ahead">Of the two it is the one farther along the way.</param>
    /// <param name="far">From where it stood to where DD2 puts it.</param>
    (float Way, float Away, float Up) Foot(bool ahead, float since, float far);
}

/// <summary>
/// How somebody whom a blow misses steps out of its line, towards the player, and back. DD2 has one still pose for it. Here the foot on
/// that side goes first and the other follows, the knees give as they land, the trunk is late and then goes too far, arms and cloth
/// swing on; on the way back the other foot goes first. Until DD2 has done with them they look for their balance. Times are in seconds
/// from the moment they leap; the way is towards the player.
/// </summary>
public sealed class Sidestepping : IBodyMove
{
    /// <summary>How far they turn to the player while they are out there.</summary>
    public const float Faces = 24f;
    private const float Back = BlowRules.Leaps + BlowRules.Aside, Gathers = .40f, Sway = 1.15f;
    private readonly float _wide;
    private readonly bool _walks;

    /// <param name="wide">How far the step goes.</param>
    /// <param name="walks">It has two feet to step with. Beasts leap.</param>
    public Sidestepping(float wide, bool walks = true) => (_wide, _walks) = (Math.Max(0f, wide), walks);

    private static float Smooth(float t) { t = Math.Max(0f, Math.Min(1f, t)); return t * t * (3f - 2f * t); }
    private static float Hump(float t) => t <= 0f || t >= 1f ? 0f : (float)Math.Sin(Math.PI * t);
    private static float Out(float t) { t = 1f - Math.Max(0f, Math.Min(1f, t)); return 1f - t * t * t; }

    private static float Sways(float since, float late = 0f) =>
        .8f * Smooth((since - .5f) / .35f) * (float)Math.Sin(2.0 * Math.PI * (since - late - .5f) / Sway);

    public float Comes(JointKind kind, int along, float since, float stands)
    {
        float late = Reeling.Late(kind, along), way = Out((since - late) / BlowRules.Leaps);
        if (kind is JointKind.Arm or JointKind.Head or JointKind.Loose) way += .12f * Hump((since - late - .07f) / .2f);
        float back = kind switch { JointKind.Head => .42f, JointKind.Arm => .36f, _ => .32f };
        return way - back * Smooth((since - late - Gathers) / .55f);
    }

    public (float Away, float Down) Hips(float since) =>
        (_wide * BlowRules.Sidesteps(since) - .014f * Sways(since),
            (_walks ? .060f * Hump((since - .05f) / .22f) + .035f * Hump((since - Back - .08f) / .36f) : 0f) + .008f * Math.Abs(Sways(since)));

    // The trunk is late when they leap, and goes on when they land; the same once more, and softer, on the way back.
    private static float Trunk(float since) =>
        -9f * Hump(since / .14f) + 7f * Reeling.Swing(since - .12f, .52f, .17f) * (1f - Smooth((since - .5f) / .25f)) + 5.5f * Hump((since - Back) / .22f) - 4.5f * Hump((since - Back - .2f) / .30f);

    public float Leans(JointKind kind, int along, float share, float since)
    {
        float t = since - Reeling.Late(kind, along);
        return kind switch
        {
            JointKind.Root => .25f * Trunk(t) - .6f * Sways(since),
            JointKind.Spine => share * (.75f * Trunk(t) - 2.6f * Sways(since)),
            JointKind.Head => -.55f * Trunk(t) + 2f * Sways(since, .14f),
            JointKind.Arm => along == 0 ? 0f : (along switch { 1 => .8f, 2 => 1f, 3 => .7f, _ => .4f }) * Trunk(t - .02f) - (along == 4 ? .8f : 2f) * Sways(since, .05f + .06f * along),
            JointKind.Loose => (1f + .15f * Math.Min(along, 3)) * Trunk(t - .02f) - 1.5f * Sways(since, .12f + .05f * Math.Min(along, 4)),
            JointKind.Soft => .5f * Trunk(t),
            _ => 0f,
        };
    }

    public float Turns(JointKind kind, float share, float since)
    {
        float aside = BlowRules.Sidesteps(since - Reeling.Late(kind, 0));
        return kind switch
        {
            JointKind.Root => Faces * aside,
            JointKind.Spine => share * (.2f * Faces * aside + 1.4f * Sways(since, .3f)),
            JointKind.Head => -.6f * Faces * aside,        // the eyes stay with the enemy
            _ => 0f,
        };
    }

    public (float Way, float Away, float Up) Foot(bool ahead, float since, float far)
    {
        if (since <= 0f) return (0f, 0f, 0f);
        if (!_walks)
        {
            float aside = BlowRules.Sidesteps(since);
            return (Smooth(since / BlowRules.Leaps), _wide * aside, .05f * (Hump(since / BlowRules.Leaps) + Hump((since - Back) / BlowRules.Returns)));
        }
        var (goes, takes) = ahead ? (0f, .10f) : (.055f, .115f);
        var (comes, back) = ahead ? (Back + .15f, .19f) : (Back, .17f);
        return (Smooth((since - goes) / takes), _wide * (Smooth((since - goes) / takes) - Smooth((since - comes) / back)),
            .055f * Hump((since - goes) / takes) + .045f * Hump((since - comes) / back));
    }
}
