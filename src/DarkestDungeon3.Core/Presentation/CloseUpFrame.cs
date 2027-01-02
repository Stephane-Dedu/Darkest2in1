using System;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// DD2 films whoever strikes and whoever is struck from so near that a man just fits into the picture. A boss stands half as high again: his
/// head was cut off, and his belly filled the screen. The camera goes back along its own line of sight until all of him is seen, and up by as
/// much as the ground needs to stay where DD2 had it.
/// </summary>
public static class CloseUpFrame
{
    /// <summary>What stays free above a head, and between the ground under the feet and the lower edge. Both in parts of half the picture.</summary>
    public const float Above = .12f, Below = .13f;
    private const float Farthest = 14f;

    /// <summary>How far the camera goes, in the arena's units. Nothing where all of the figure is seen already.</summary>
    /// <param name="slope">How high half the picture is at a distance of one: the tangent of half the angle of view.</param>
    /// <param name="feetUp">How far the feet are above the line of sight (less than 0: below it), and how far ahead of the camera.</param>
    /// <param name="headUp">The same for the top of the head.</param>
    /// <param name="above">What stays free above it.</param>
    public static (float Back, float Up) Room(float slope, float feetUp, float feetAhead, float headUp, float headAhead, float above = Above)
    {
        if (!(slope > 0f) || !(feetAhead > 0f) || !(headAhead > 0f) || !(headUp > feetUp)) return default;
        float head = 1f - above;
        float Back(float ground) => ((headUp - feetUp) / slope - head * headAhead + ground * feetAhead) / (head - ground);
        float feet = feetUp / (slope * feetAhead);
        if (!(feet < head) || !(Back(feet) is > 0f and var back)) return default;
        // DD2 has the ground almost at the picture's edge. The farther back the camera is, the more of it may be seen.
        float ground = Math.Max(feet, feet + (Below - 1f - feet) * Math.Min(1f, back));
        back = Math.Min(Farthest, Back(ground));
        return (back, feetUp - ground * slope * (feetAhead + back));
    }

    /// <summary>What stays free above one of DD2's own bodies. Whoever fits into DD2's picture is filmed as DD2 does it; the farther a head stands out of it, the more
    /// room it gets, up to what a boss has.</summary>
    public static float AboveOwn(float slope, float headUp, float headAhead)
    {
        if (!(slope > 0f) || !(headAhead > 0f)) return 0f;
        float over = headUp / (slope * headAhead) - 1f;
        return over > 0f ? Above * Math.Min(1f, over / .1f) : 0f;
    }

    /// <summary>What stays free beside whoever stands farthest out, in parts of half the picture's width.</summary>
    public const float Beside = .03f;

    /// <summary>How far it then goes to the right, so that a boss whom a hard blow pushes back is not pushed out of the picture; never so far that somebody on the
    /// other side would leave it instead.</summary>
    /// <param name="slope">How wide half the picture is at a distance of one.</param>
    /// <param name="left">How far to the right of the line of sight the left edge of the leftmost is (less than 0: to the left of it), and how far ahead.</param>
    /// <param name="right">The same for the right edge of the rightmost.</param>
    public static float Aside(float slope, float left, float leftAhead, float right, float rightAhead)
    {
        if (!(slope > 0f) || !(leftAhead > 0f) || !(rightAhead > 0f)) return 0f;
        const float free = 1f - Beside;
        float over = right - free * slope * rightAhead, room = left + free * slope * leftAhead;
        return over > 0f && room > 0f ? Math.Min(over, room) : 0f;
    }
}
