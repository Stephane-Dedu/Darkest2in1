using System;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>A close-up second by second: where its camera is, and what it leaves of the light and of the page.</summary>
public interface ICloseUp
{
    float Ends { get; }

    /// <summary>How near the camera is: 0 the road's own view, 1 there.</summary>
    float Near(float t);

    /// <summary>How much larger than on the road a hero stands once the camera is there.</summary>
    float Size(float t);

    /// <summary>What the place and those who only look on lose of their light.</summary>
    float Dark(float t);

    /// <summary>What shows of the page round the scene, and of the torch above it.</summary>
    float Page(float t);
    float Torch(float t);

    /// <summary>The picture's shudder in page units.</summary>
    (float X, float Y) Shudder(float t);

    /// <summary>Where a click takes it.</summary>
    float Next(float t);
}

/// <summary>
/// DD1's close-up of a tested resolve (scripts/timescript/overstressed_*.times): two seconds of "…'s Resolve is Tested…"
/// while the page grows dark, then in a tenth of a second the camera is at the hero, who shows what it made of them and
/// says it. Every time is in seconds from the beginning.
/// </summary>
public sealed class CloseUp : ICloseUp
{
    public const float Words = 2f, In = .12f, Out = .3f;
    private const float TopOut = .4f, Creep = .07f, Shudders = 2.25f, Dusk = .5f, Night = .72f;
    private const float LineAfter = .7f, PerLetter = .03f, LineStays = 1f, PerLetterRead = .045f, LineFades = .2f;

    private readonly int _letters;
    private readonly float _shudder, _lineEnds;

    /// <param name="virtue">DD1 shakes the picture three times as hard for an affliction.</param>
    /// <param name="letters">How long the hero's own line is; 0 for a hero who says nothing.</param>
    public CloseUp(bool virtue, int letters)
    {
        _letters = Math.Max(0, letters);
        _shudder = virtue ? 1f : 3f;
        _lineEnds = _letters == 0 ? 0f : LineAt + _letters * (PerLetter + PerLetterRead) + LineStays;
        Leaves = Math.Max(Words + Shudders, _lineEnds);
    }

    /// <summary>The hero's line begins.</summary>
    public static float LineAt => Words + LineAfter;

    /// <summary>The camera goes back.</summary>
    public float Leaves { get; }
    public float Ends => Leaves + Out;

    /// <summary>How near the camera is: 0 the road's own view, 1 at the hero. It creeps in while the words stand.</summary>
    public float Near(float t) => t < Words ? Creep * Smooth(t / Words)
        : t < Leaves ? Creep + (1f - Creep) * Fast((t - Words) / In) : 1f - Smooth((t - Leaves) / Out);

    /// <summary>How much larger than on the road the hero stands once the camera is there: it never quite rests.</summary>
    public float Size(float t) => 2f + .25f * Share((t - Words) / (Leaves - Words));

    /// <summary>What the place loses of its light. DD1 leaves a fifth of it, but blurs it as well.</summary>
    public float Dark(float t) => t < Words ? Dusk * Smooth(t / Words)
        : t < Leaves ? Dusk + (Night - Dusk) * Share((t - Words) / In) : Night * (1f - Smooth((t - Leaves) / Out));

    /// <summary>How far the colours have gone over to those of the verdict (DD1's affliction_ and virtue_colour_grade).</summary>
    public float Graded(float t) => t < Words ? 0f : t < Leaves ? Fast((t - Words) / In) : 1f - Smooth((t - Leaves) / Out);

    /// <summary>How much of their colour is left while the words stand. DD1 keeps half.</summary>
    public float Coloured(float t) => 1f - (t < Words ? .5f * Smooth(t / Words) : t < Leaves ? .5f : .5f * (1f - Smooth((t - Leaves) / Out)));

    /// <summary>What shows of the page round the scene: party, map and pack stay until the camera goes in.</summary>
    public float Page(float t) => t < Leaves ? 1f - Share((t - Words) / In) : Smooth((t - Leaves) / Out);

    /// <summary>What shows of the torch: the words stand in its place.</summary>
    public float Torch(float t) => t < Leaves ? 1f - Share(t / TopOut) : Smooth((t - Leaves) / Out);

    /// <summary>The picture's shudder in page units.</summary>
    public (float X, float Y) Shudder(float t)
    {
        float left = t < Words ? 0f : _shudder * (1f - Share((t - Words) / Shudders));
        return left <= 0f ? (0f, 0f)
            : (left * (float)Math.Sin(t * 71f), left * (float)Math.Sin(t * 93f + 1.3f));
    }

    public float WordsShown(float t) => Math.Min(Share(t / .3f), Share((Words - t) / .1f));

    /// <summary>The verdict's letters: how much of them shows and how much larger than at rest they are.</summary>
    public (float Shown, float Larger) Verdict(float t) => t < Words ? (0f, 1f)
        : (Math.Min(Share((t - Words) / .08f), Share((Ends - t) / .2f)), 1f + .35f * (1f - Fast((t - Words) / .16f)));

    /// <summary>The hero's line: how many letters stand and how much of the balloon shows.</summary>
    public (int Letters, float Shown) Line(float t) => _letters == 0 || t < LineAt || t >= _lineEnds ? (0, 0f)
        : (Math.Min(_letters, 1 + (int)((t - LineAt) / PerLetter)), Math.Min(Share((t - LineAt) / .12f), Share((_lineEnds - t) / LineFades)));

    /// <summary>Where a click takes it: from the words to the verdict, and from there back to the road.</summary>
    public float Next(float t) => t < Words - In ? Words - In : t > Words + .4f && t < Leaves ? Leaves : t;

    /// <summary>Where the scene's picture lies on the page: its own strip on the road, the whole page at the hero.</summary>
    public static (float X, float Y, float Width, float Height) Picture(float near) => (-480f * near, 0f, 1920f + 960f * near, 720f + 360f * near);

    /// <summary>Where the close camera shows the hero's chest, and how high above the ground that is in units of 100 of the
    /// road's pixels.</summary>
    public const float ChestX = 960f, ChestY = 570f, Chest = 1.62f;

    private static float Share(float x) => Math.Max(0f, Math.Min(1f, x));
    private static float Smooth(float x) { x = Share(x); return x * x * (3f - 2f * x); }
    private static float Fast(float x) { x = 1f - Share(x); return 1f - x * x * x; }
}
