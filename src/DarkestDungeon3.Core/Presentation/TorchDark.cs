using System;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// The dark round the party: how much of a picture is left in the middle of the page and far from it, and how far the light
/// reaches. DD1 lights a dungeon with such an ellipse (light_parameters in raid.lighting.darkest) and the torch shrinks it.
/// Shares are of the finished colours, as the eye sees them; measures are page units, 1920 across.
/// </summary>
public readonly struct TorchDark
{
    public const float X = 960f, Y = 430f;
    /// <summary>The share of the reach within which nothing is darker than the middle.</summary>
    public const float Clear = 0.43f;

    private TorchDark(float middle, float far, float reachX, float reachY) =>
        (Middle, Far, ReachX, ReachY) = (middle, far, reachX, reachY);

    /// <summary>What is left in the middle, and of that again beyond the reach.</summary>
    public float Middle { get; }
    public float Far { get; }
    public float ReachX { get; }
    public float ReachY { get; }

    /// <param name="light">DD1's light, 0 to 100.</param>
    /// <param name="seconds">The clock the flame flickers by.</param>
    public static TorchDark At(float light, float seconds = 0f)
    {
        float lit = Math.Min(1f, Math.Max(0f, light / 100f));
        float breath = 1f + lit * (0.011f * (float)Math.Sin(seconds * 6.3f) + 0.008f * (float)Math.Sin(seconds * 14.7f));
        // The party walks on the left of the page: even a dead torch leaves its last rank in sight.
        return new TorchDark(1f - 0.53f * (float)Math.Pow(1f - lit, 1.45), 0.01f + 0.69f * (float)Math.Pow(lit, 2.2),
            (1080f + 140f * lit) * breath, (365f + 190f * lit) * breath);
    }

    /// <summary>What is left of the picture at a point of the page.</summary>
    public float Left(float x, float y)
    {
        float across = (x - X) / ReachX, down = (y - Y) / ReachY;
        return Middle * (1f - (1f - Far) * Shape((float)Math.Sqrt(across * across + down * down)));
    }

    /// <summary>What the torch never takes from who stands in a fight (DD1: raid.lighting.darkest, shade_character, torch_min 0.4).</summary>
    public const float FiguresKeep = 0.4f;

    /// <summary>What is left of a fighter at a point of the page. The place round them goes dark first, so that the last rank can be told from the wall.</summary>
    public float OnFigures(float x, float y) => FiguresKeep + (1f - FiguresKeep) * Left(x, y);

    /// <summary>The alpha of black that does this to a picture still made of light, as a camera's is: one veil before the fighters and the scene…</summary>
    public float VeilOnFigures(float x, float y) => 1f - (float)Math.Pow(OnFigures(x, y), 2.2);

    /// <summary>…and one between them, which takes the rest from the scene.</summary>
    public float VeilOnScene(float x, float y) => 1f - (float)Math.Pow(Left(x, y) / OnFigures(x, y), 2.2);

    /// <summary>How much of the far dark lies at this share of the reach.</summary>
    public static float Shape(float reach)
    {
        float t = Math.Min(1f, Math.Max(0f, (reach - Clear) / (1f - Clear)));
        return t * t * (3f - 2f * t);
    }
}
