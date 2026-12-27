using System;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// A hand laid where none of its hero's own motions takes it. Ways are his own: towards the foe, up, and out to his left;
/// the wrist is measured from the shoulder in lengths of his arm. The palm has a way of its own, because fingers that
/// point up say nothing of which side of the hand the foe sees.
/// </summary>
public readonly struct HandReach
{
    public readonly struct Way
    {
        public readonly float Ahead, Up, Out;
        public Way(float ahead, float up, float @out) => (Ahead, Up, Out) = (ahead, up, @out);
        public float Length => (float)Math.Sqrt(Ahead * Ahead + Up * Up + Out * Out);
        public static implicit operator Way((float Ahead, float Up, float Out) way) => new(way.Ahead, way.Up, way.Out);
    }

    public Way Wrist { get; }
    /// <summary>The side his elbow points to.</summary>
    public Way Elbow { get; }
    public Way Fingers { get; }
    public Way Palm { get; }
    /// <summary>0 an open hand, 1 a fist; between them a claw.</summary>
    public float Curl { get; }

    public HandReach(Way wrist, Way elbow, Way fingers, Way palm, float curl) =>
        (Wrist, Elbow, Fingers, Palm, Curl) = (wrist, elbow, fingers, palm, curl);

    /// <summary>The same reach a little nearer to him, the fingers bent anew.</summary>
    public HandReach Drawn(float back, float curl) => new(new Way(Wrist.Ahead - back, Wrist.Up + back * .5f, Wrist.Out), Elbow, Fingers, Palm, curl);

    /// <summary>Degrees the three joints of a finger are bent, the knuckle first: a claw bends in the middle, a fist everywhere.</summary>
    public static (float Knuckle, float Middle, float Tip) Bent(float curl)
    {
        curl = curl < 0 ? 0 : curl > 1 ? 1 : curl;
        return (70 * curl * curl, 95 * (float)Math.Pow(curl, .9), 60 * (float)Math.Pow(curl, .8));
    }
}
