using System;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>The ways a movement goes from 0 to 1. What lies outside counts as the nearer end.</summary>
public static class Curves
{
    public static float Clamp(float t) => Math.Max(0f, Math.Min(1f, t));

    /// <summary>It sets off slowly and arrives slowly.</summary>
    public static float Smooth(float t) { t = Clamp(t); return t * t * (3f - 2f * t); }

    /// <summary>The same for a value on its way from one number to another.</summary>
    public static float Smooth(float from, float to, float value) => Smooth((value - from) / (to - from));

    /// <summary>It sets off at once and comes to rest.</summary>
    public static float Out(float t) { t = 1f - Clamp(t); return 1f - t * t * t; }

    /// <summary>Up and down again: 0 at both ends, 1 in the middle.</summary>
    public static float Hump(float t) => t <= 0f || t >= 1f ? 0f : (float)Math.Sin(Math.PI * t);
}
