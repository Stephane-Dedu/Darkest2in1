using System;
using System.Collections.Generic;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// How the fires of a place are heard from where the camera stands: a brazier grows louder as the party comes up to it,
/// and from the side it stands on. The burning streets on the horizon are a murmur that is always there. Candles are
/// not heard.
/// </summary>
public static class FireSound
{
    /// <summary>One fire in the scenery's own units: across, into the picture, and how high it burns.</summary>
    public readonly struct Fire
    {
        public readonly float X, Depth, Size;

        public Fire(float x, float depth, float size)
        {
            X = x;
            Depth = depth;
            Size = size;
        }
    }

    private const float Candle = .8f, Brazier = 2f, Near = 6f;

    /// <summary>0 to 1, and -1 to 1. <paramref name="reach"/> is half of what the camera sees at the party's depth.</summary>
    public static (float Loudness, float Pan) Heard(IReadOnlyList<Fire> fires, float x, float reach)
    {
        float sum = 0f, side = 0f;
        for (int i = 0; i < fires.Count; i++)
        {
            var fire = fires[i];
            if (fire.Size < Candle) continue;
            float away = fire.X - x;
            float share = Math.Min(1f, fire.Size / Brazier) / (1f + (away * away + fire.Depth * fire.Depth) / (Near * Near));
            sum += share;
            side += share * Math.Max(-1f, Math.Min(1f, away / reach));
        }
        return sum <= 0f ? (0f, 0f) : (Math.Min(1f, sum), .8f * side / sum);
    }
}
