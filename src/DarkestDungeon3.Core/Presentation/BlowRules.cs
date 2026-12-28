using System;
using System.Collections.Generic;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>How a blow meets a body.</summary>
public enum BlowKind { None, Cut, Stab, Blunt, Shot }

/// <summary>What stays where a body was hit.</summary>
public enum MarkKind { Cut, Stab, Bruise, Hole, Burn, Blight }

/// <summary>
/// What is seen of a blow. DD2's strike has no way there: the click ends the hero's wind-up, and its first frame is the blow.
/// So the weapon gets a moment to arrive, or the ball to fly; the target stands untouched until then. At the touch both stand
/// still for a breath, and the body goes the way the weapon went. Every time is in seconds from DD2's first frame.
/// </summary>
public static class BlowRules
{
    /// <summary>How long a blade is under way.</summary>
    public const float Swing = .06f;
    /// <summary>How long a pistol takes to come down on its target. Then it fires.</summary>
    public const float Levels = .045f;
    /// <summary>How long a body takes to swing back.</summary>
    public const float Recovers = .42f;
    private const float Leaves = .05f, BallSpeed = 34f;

    // The pilot: the Highwayman's skills by their ordinary names.
    private static readonly Dictionary<string, BlowKind> Kinds = new(StringComparer.Ordinal)
    {
        ["hwm_wicked_slice"] = BlowKind.Cut, ["hwm_open_vein"] = BlowKind.Cut, ["hwm_double_cross"] = BlowKind.Cut,
        ["hwm_highway_robbery"] = BlowKind.Stab, ["hwm_duelists_advance"] = BlowKind.Stab, ["hwm_riposte"] = BlowKind.Stab,
        ["hwm_pistol_shot"] = BlowKind.Shot, ["hwm_double_tap"] = BlowKind.Shot, ["hwm_tracking_shot"] = BlowKind.Shot,
        ["hwm_point_blank_shot"] = BlowKind.Shot, ["hwm_grapeshot_blast"] = BlowKind.Shot,
    };

    /// <summary>How a skill strikes, whatever its path and training. None for what is not shown this way yet.</summary>
    public static BlowKind KindOf(string skillId)
    {
        for (string id = skillId; !string.IsNullOrEmpty(id);)
        {
            if (Kinds.TryGetValue(id, out var kind)) return kind;
            int tail = id.LastIndexOf('_');
            // "_u" is DD2's mastered version, "_p1" to "_p3" those of the paths.
            if (tail < 0 || !(id.Length - tail == 2 && id[tail + 1] == 'u' || id.Length - tail == 3 && id[tail + 1] == 'p')) return BlowKind.None;
            id = id.Substring(0, tail);
        }
        return BlowKind.None;
    }

    /// <summary>How many balls a shot sends, and how far apart they strike.</summary>
    public static (int Balls, float Apart) Load(string skillId) => skillId != null && skillId.StartsWith("hwm_grapeshot", StringComparison.Ordinal) ? (5, .34f)
        : skillId != null && skillId.StartsWith("hwm_point_blank", StringComparison.Ordinal) ? (3, .16f) : (1, 0f);

    /// <summary>How long a ball flies: the longer the farther it goes, but never so long that the fight waits for it.</summary>
    public static float Flies(float distance) => Math.Max(.05f, Math.Min(.12f, distance / BallSpeed));

    /// <summary>How long both stand still at the touch.</summary>
    public static float Stands(BlowKind kind, bool crit, bool kill) => (kind == BlowKind.Shot ? .035f : .07f) * (crit || kill ? 1.7f : 1f);

    private const float Through = .07f, Dent = .18f;

    /// <summary>How far the striker has come from winding up to the pose of the blow. A blade speeds up until it meets the body, rests in
    /// it and goes through; one that meets nobody is not stopped. A pistol comes to bear.</summary>
    /// <param name="meets">The part of the way on which the blade is in the body.</param>
    public static float Strikes(BlowKind kind, float clock, float arrives, float stands, bool lands, float meets = .8f)
    {
        if (clock <= 0f) return 0f;
        if (kind == BlowKind.Shot) return Out(clock / Levels);
        if (!lands) return clock >= arrives ? 1f : Rush(clock / arrives);
        if (clock < arrives) return meets * Rush(clock / arrives);
        return clock < arrives + stands ? meets : meets + (1f - meets) * Out((clock - arrives - stands) / Through);
    }

    /// <summary>How much of a step into the blow is seen: it is there with the blade, stays while that is in the body, and is taken back.</summary>
    public static float Steps(float clock, float arrives, float stands)
    {
        if (clock <= 0f) return 0f;
        if (clock < arrives) return Rush(clock / arrives);
        float t = Math.Min(1f, Math.Max(0f, clock - arrives - stands) / .34f);
        return 1f - t * t * (3f - 2f * t);
    }

    /// <summary>How far whoever is struck has come from how they stood to DD2's pose of the hurt, this long after the touch: they give a
    /// little, stand still with the weapon in them, and then go.</summary>
    public static float Gives(float since, float stands) =>
        since < 0f ? 0f : since < stands ? Dent : Dent + (1f - Dent) * Out((since - stands) / Through);

    /// <summary>The shudder of a body with a weapon in it, from -1 to 1.</summary>
    public static float Shudders(float since, float stands) =>
        since <= 0f || since >= stands ? 0f : (float)Math.Sin(since * 210f) * (1f - .5f * since / stands);

    private static float Rush(float t) => (float)Math.Pow(Math.Max(0f, Math.Min(1f, t)), 1.7);
    private static float Out(float t) { t = 1f - Math.Max(0f, Math.Min(1f, t)); return 1f - t * t * t; }

    /// <summary>How far a body is thrown (in units, a man is 1.9 tall) and how far it leans.</summary>
    /// <param name="share">The part of its whole life that the blow took.</param>
    public static (float Units, float Degrees) Throw(BlowKind kind, float share, bool crit, bool blocked)
    {
        if (kind == BlowKind.None) return (0f, 0f);
        float weight = kind switch { BlowKind.Blunt => 1.35f, BlowKind.Stab => .8f, BlowKind.Shot => .9f, _ => 1f } * (crit ? 1.35f : 1f) * (blocked ? .45f : 1f);
        float hard = Math.Max(0f, Math.Min(1f, share / .5f));
        return ((.09f + .20f * hard) * weight, (3.5f + 8.5f * hard) * weight);
    }

    /// <summary>How much of the throw is seen this long after the touch: at once out, then home, a little past it, and still.</summary>
    public static float Thrown(float since)
    {
        if (since <= 0f || since >= Leaves + Recovers) return 0f;
        if (since < Leaves) { float up = since / Leaves; return up * (2f - up); }
        float t = (since - Leaves) / Recovers;
        return (float)(Math.Cos(t * Math.PI * 1.5) * Math.Pow(1f - t, 1.6));
    }

    private const float Leaps = .085f, Aside = .20f, Returns = .36f;
    /// <summary>When a sidestep is over.</summary>
    public const float SidestepEnds = Leaps + Aside + Returns;

    /// <summary>How far whoever is missed has stepped out of the line, towards the player (from 0 to 1): a leap, a moment there, and back.</summary>
    public static float Sidesteps(float since)
    {
        if (since <= 0f || since >= SidestepEnds) return 0f;
        if (since < Leaps) return Out(since / Leaps);
        float t = Math.Max(0f, since - Leaps - Aside) / Returns;
        return 1f - t * t * (3f - 2f * t);
    }

    /// <summary>How wide that step is (in units, a man is 1.9 tall). What is large moves less.</summary>
    public static float Sidestep(float tall) => .62f * Math.Max(.35f, Math.Min(1f, 2.1f / Math.Max(.1f, tall)));

    /// <summary>What a blow leaves on a body that it hurt.</summary>
    public static IEnumerable<MarkKind> Marks(BlowKind kind, bool burns, bool blights)
    {
        if (kind == BlowKind.None) yield break;
        if (burns) yield return MarkKind.Burn;
        if (blights) yield return MarkKind.Blight;
        yield return kind switch { BlowKind.Cut => MarkKind.Cut, BlowKind.Stab => MarkKind.Stab, BlowKind.Shot => MarkKind.Hole, _ => MarkKind.Bruise };
    }

    /// <summary>How large a mark is (long, wide) on a body this tall. A deep wound gapes.</summary>
    public static (float Long, float Wide) Size(MarkKind mark, float share, bool crit)
    {
        float deep = 1f + .5f * Math.Max(0f, Math.Min(1f, share / .5f)) + (crit ? .25f : 0f);
        return mark switch
        {
            MarkKind.Cut => (.48f * deep, .20f * deep), MarkKind.Stab => (.29f * deep, .20f * deep), MarkKind.Hole => (.25f * deep, .25f * deep),
            MarkKind.Bruise => (.42f * deep, .33f * deep), MarkKind.Burn => (.62f * deep, .62f * deep), _ => (.56f * deep, .56f * deep),
        };
    }

    /// <summary>How many marks a body keeps: with more, the oldest goes.</summary>
    public const int Most = 9;
}
