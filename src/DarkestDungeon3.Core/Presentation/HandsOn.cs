using System;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// DD1's close-up of a hero who lays hands on something (scripts/timescript/investigate_*.times, disarm_*.times) or whom
/// a trap catches (trap.times). In a tenth of a second the camera is with them and the page is gone; the deed is done,
/// hero and thing draw closer together, and what comes of it may shake them. DD1 blurs the place behind them;
/// here it only loses some of its light. DD1 looks on for a second, and for another where it hurts; to the owner that was
/// far too long (30 December 2026), so all of it takes less than half as long. Every time is in seconds from the beginning.
/// </summary>
public sealed class HandsOn : ICloseUp
{
    public enum Outcome
    {
        /// <summary>The hero has yet to do it.</summary>
        Pending,
        /// <summary>It came to nothing.</summary>
        Idle,
        Well,
        /// <summary>It harms whoever did it (DD1's investigate_emphasis).</summary>
        Badly,
        /// <summary>A trap goes off.</summary>
        Sprung,
    }

    public const float In = .1f, Drift = .35f, Out = .15f;
    private const float Upset = .45f, Struck = .8f, UpsetShakes = 4f, TrapShakes = 7f;
    private const float Large = 1.7f, Dusk = .3f, Night = .5f, Brighter = .4f, Rests = .25f, Jolt = .25f;

    /// <summary>DD1 shows whom a trap has caught twice as large.</summary>
    public const float Largest = 2f;

    private readonly float _size, _stays;
    private float _since;

    /// <param name="size">How large it shows them, where the thing needs more room than usual.</param>
    /// <param name="labour">Seconds of work before it is done. A chest opens at once; a trap or a heap of rubble takes its
    /// time, and rattles meanwhile.</param>
    public HandsOn(float size = Large, float labour = 0f)
    {
        _size = size;
        _since = Opens = In + labour;
        _stays = labour > 0f ? Rests : Drift;
    }

    public Outcome Result { get; private set; }

    /// <summary>When the hero does it.</summary>
    public float Opens { get; }

    /// <summary>What the deed led to, as soon as that is known.</summary>
    public void Turns(Outcome result, float at)
    {
        Result = result;
        _since = Math.Max(Opens, at);
    }

    /// <summary>When a hero who is glad of it shows it: at once, or nobody would see it.</summary>
    public float Cheers => _since;

    /// <summary>When it shows what the deed did to the hero: the moment of looking passes first.</summary>
    public float Tells => Result == Outcome.Sprung ? _since : _since + _stays;

    /// <summary>The camera goes back.</summary>
    public float Leaves => Result switch
    {
        Outcome.Pending => float.MaxValue,
        Outcome.Sprung => _since + Struck,
        Outcome.Badly => Tells + Upset,
        _ => Tells,
    };

    public float Ends => Result == Outcome.Pending ? float.MaxValue : Leaves + Out;

    public float Near(float t) => t < Leaves ? Fast(t / In) : 1f - Smooth((t - Leaves) / Out);

    /// <summary>It never quite rests, and jumps nearer to somebody a trap has caught.</summary>
    public float Size(float t) => _size * (1f + .03f * Closer(t)) + (Math.Max(_size, Largest) - _size) * Trapped(t);

    public float Dark(float t) => (Dusk + (Night - Dusk) * Trapped(t)) * Near(t);

    /// <summary>How far a trap has changed the picture: from the first moment, or once it goes off in somebody's hands.</summary>
    private float Trapped(float t) => Result != Outcome.Sprung ? 0f : _since > In ? Fast((t - _since) / In) : 1f;

    /// <summary>Whether the hero had to work at it.</summary>
    private bool Laboured => Opens > In;

    /// <summary>How much brighter than on the road the hero and the thing are.</summary>
    public float Lit(float t) => 1f + Brighter * Near(t);

    /// <summary>How far the two have drawn together.</summary>
    public float Closer(float t) => Smooth((t - In) / Drift);

    /// <summary>How far the thing swells upward as it opens, breaks or goes off: DD1's things move, these are of one piece.
    /// What the hero works at rattles, harder and harder.</summary>
    public float Swell(float t) => Result == Outcome.Pending || t < _since
        ? Laboured ? .022f * Share((t - In) / (Opens - In)) * (float)Math.Sin(58f * t) : 0f
        : .11f * (float)(Math.Exp(-7f * (t - _since)) * Math.Sin(24f * (t - _since)));

    public float Page(float t) => t < Leaves ? 1f - Share(t / In) : Smooth((t - Leaves) / Out);
    public float Torch(float t) => Page(t);

    public (float X, float Y) Shudder(float t)
    {
        var (strength, lasts, wild) = Result switch
        {
            Outcome.Badly => (UpsetShakes, Upset, 63f),
            Outcome.Sprung => (TrapShakes, Struck, 94f),
            Outcome.Pending => (0f, 1f, 0f),
            _ => (Laboured ? UpsetShakes : 0f, Jolt, 63f),   // it gives way
        };
        float from = Result is Outcome.Badly ? Tells : _since, left = t < from ? 0f : strength * (1f - Share((t - from) / lasts));
        return left <= 0f ? (0f, 0f) : (left * (float)Math.Sin(t * wild), .55f * left * (float)Math.Sin(t * wild * 1.31f + 1.3f));
    }

    /// <summary>A click goes on to what came of it, and from there back to the road.</summary>
    public float Next(float t) => Result == Outcome.Pending || t >= Leaves ? t : Result == Outcome.Badly && t < Tells ? Tells : Leaves;

    // ---- where everybody stands ----

    private const float Pixels = 100f, Reach = 62f, Elbow = 110f, Room = 1500f, Apart = 172f, Drawn = 26f, Above = 6.1f;

    /// <summary>How much lower on the page than in a resolve's close-up the heroes stand: whatever they work at may be taller
    /// than they are, and the ground ends a little way before their feet.</summary>
    public const float Lower = 70f;

    /// <summary>How a hero and a thing share the picture, in the road's pixels and in how much larger than there.</summary>
    public readonly struct Shot
    {
        public readonly float Hero, Middle, Size;
        public Shot(float hero, float middle, float size) { Hero = hero; Middle = middle; Size = size; }

        /// <summary>The hero's place while the two draw together.</summary>
        public float At(float closer) => Hero - Drawn * (1f - closer);

        /// <summary>Where somebody waits who stood at <paramref name="place"/>: behind the hero, <paramref name="number"/>th.</summary>
        public float Behind(float place, int number) => Math.Min(place, Hero - Drawn - Apart * (number + 1));
    }

    /// <param name="thing">Where the thing's foot is.</param>
    /// <param name="left">How far it reaches from there to the left (below 0), to the right and up, in units.</param>
    public static Shot Beside(float thing, float left, float right, float high)
    {
        float hero = thing + left * Pixels - Reach, from = hero - Elbow, to = thing + right * Pixels + Elbow * .3f;
        float size = Math.Min(Large, Room / (to - from));
        if (high > CloseUp.Chest) size = Math.Min(size, Above / (high - CloseUp.Chest));
        return new Shot(hero, (from + to) / 2f, Math.Max(1.2f, size));
    }

    /// <summary>The hero in the middle of a trap.</summary>
    public static Shot Caught(float trap) => new(trap + Drawn, trap, Largest);

    private static float Share(float x) => Math.Max(0f, Math.Min(1f, x));
    private static float Smooth(float x) { x = Share(x); return x * x * (3f - 2f * x); }
    private static float Fast(float x) { x = 1f - Share(x); return 1f - x * x * x; }
}
