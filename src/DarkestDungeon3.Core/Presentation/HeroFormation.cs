using System;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>One set of screen-space anchors for the native party, its bars and pointer targets.</summary>
public static class HeroFormation
{
    public const float FireX = 960;
    // Where DD2's fight shows its four ranks (its Team 0 before its camera, 16:9), so that a fight begins with the party
    // standing where it stood. DD1's own start_pos and spacing, 788 and 168, are 50 px off at the front and 36 at the back.
    private static readonly float[] Corridor = { 840, 648, 448, 248 };
    private static readonly float[] Camp = { 1250, 1450, 670, 470 };

    public static float X(int rank, bool camping)
    {
        if (rank < 0 || rank >= Corridor.Length) throw new ArgumentOutOfRangeException(nameof(rank));
        return (camping ? Camp : Corridor)[rank];
    }

    public static bool FacesLeft(int rank, bool camping) => camping && X(rank, true) > FireX;
}
