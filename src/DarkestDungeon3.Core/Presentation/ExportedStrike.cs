using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// One of a hero's own motions laid under a skill of DD2. DD2 deals its blow on the first picture of a skill's action;
/// everything before it is the stance the hero holds while the player still chooses a target. So the motion is drawn back
/// to <see cref="Loaded"/> and held there, the action enters just short of <see cref="Blow"/>, and the low guard after it
/// (<see cref="Rest"/> to <see cref="Back"/>) lasts as long as DD2 leaves room before the way home.
/// </summary>
public sealed class ExportedStrike
{
    /// <summary>The clip that draws back, the moment it begins at and the one it is held at.</summary>
    public string Windup { get; }
    public float Opens { get; }
    public float Loaded { get; }

    /// <summary>The clip that strikes: seconds at which it enters, lands, settles, turns back and is home.</summary>
    public string Clip { get; }
    public float From { get; }
    public float Blow { get; }
    public float Rest { get; }
    public float Back { get; }
    public float End { get; }

    private const float Rush = 1.5f;             // the last stretch to the blow, faster than it was made
    private const float Breath = 2.6f, Sway = .035f;   // the held stance is alive

    public ExportedStrike(string windup, float loaded, string clip, float from, float blow, float rest, float back, float end, float opens = 0)
    {
        if (opens < 0 || loaded < opens || from < 0 || blow < from || rest < blow || back < rest || end < back)
            throw new ArgumentOutOfRangeException(nameof(from), "The moments of a strike must follow each other");
        (Windup, Opens, Loaded, Clip, From, Blow, Rest, Back, End) = (windup, opens, loaded, clip, from, blow, rest, back, end);
    }

    /// <summary>How long after DD2's blow the motion's own lands.</summary>
    public float Lag => (Blow - From) / Rush;

    /// <summary>The wind-up, <paramref name="since"/> seconds after the player took up the skill.</summary>
    public (string Clip, float Time) Drawn(float since)
    {
        if (!(since > 0)) return (Windup, Opens);
        if (Opens + since <= Loaded) return (Windup, Opens + since);
        double breath = (1 - Math.Cos((Opens + since - Loaded) * 2 * Math.PI / Breath)) / 2;
        return (Windup, Math.Max(0, Loaded - Sway * (float)breath));
    }

    /// <summary>The strike, <paramref name="since"/> seconds after DD2's blow, in a skill that DD2 shows for
    /// <paramref name="total"/> seconds.</summary>
    public (string Clip, float Time) Struck(float since, float total)
    {
        if (!(since > 0)) return (Clip, From);
        if (since < Lag) return (Clip, From + since * Rush);
        float settled = Lag + Rest - Blow;
        if (since < settled) return (Clip, Blow + since - Lag);
        float leaves = Math.Max(settled, total - (End - Back));
        if (since >= leaves) return (Clip, Math.Min(End, Back + since - leaves));
        return (Clip, Rest + (Back - Rest) * (since - settled) / (leaves - settled));
    }
}

/// <summary>Sir Vilhelm's own motions, measured on the sword's tip: where it is fully drawn back, passes in front of him,
/// comes to rest and starts for his shoulder again.</summary>
public static class VilhelmMoves
{
    public const string Stance = "a002_000000", Struck = "a000_005002", Falls = "a000_017002";
    public const string Kneels = "a000_042003", Prays = "a000_042103", Rises = "a000_042303";
    private const string Slash = "a025_030000", Sweep = "a025_030010", Kick = "a025_030100", Ignite = "a245_038700";

    private static readonly Dictionary<string, ExportedStrike> Moves = new()
    {
        ["slash"] = new(Slash, .36f, Slash, .50f, .60f, .80f, 1.36f, 2.60f),
        // His combination: the sweep starts from the low guard, where the slash's wind-up takes him as well.
        ["sweep"] = new(Slash, .36f, Sweep, .43f, .53f, .80f, 1.27f, 2.40f),
        ["advance"] = new(Kick, .16f, Kick, .40f, .53f, .60f, .70f, 1.667f),
        ["blackflame"] = new(Ignite, .60f, Ignite, .70f, .87f, 1.07f, 2.00f, 3.067f),
        // The flame leaves the blade where it strikes the ground.
        ["serpent"] = new(Slash, .36f, Slash, .50f, .60f, .80f, 1.36f, 2.60f),
        // The sword is out of the way, low behind him, for the left hand (DarkHandPose).
        ["hand"] = new(Ignite, 1.10f, Ignite, 1.10f, 1.10f, 1.40f, 2.00f, 3.067f, opens: .80f),
        ["ward"] = new(Ignite, 1.10f, Ignite, 1.10f, 1.10f, 1.40f, 2.00f, 3.067f, opens: .80f),
    };

    public static ExportedStrike Of(string skill) => skill != null && Moves.TryGetValue(skill, out var move) ? move : null;

    /// <summary>Every clip the hero needs besides his walk.</summary>
    public static IEnumerable<string> Clips
    {
        get
        {
            foreach (var clip in new[] { Stance, Struck, Falls, Kneels, Prays, Rises }) yield return clip;
            foreach (string clip in Moves.Values.Select(m => m.Clip).Distinct()) yield return clip;
        }
    }

    /// <summary>The black flame leaps up while the sword comes down, <paramref name="time"/> seconds into the skill's clip.</summary>
    public static bool Ignites(string skill, float time) => skill == "blackflame" ? time > .62f && time <= 1.4f : skill == "serpent" && time > .48f && time <= 1.1f;
}
