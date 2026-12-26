namespace DarkestDungeon3.Core.Expedition;

/// <summary>
/// DD2 frees everything unused at every change between its road and a fight, which stops the game for up to half a
/// second at each fight's end. A fight where the party stands brings next to nothing of its own, and its enemies stay
/// loaded for the whole quest anyway: the clean-up waits for the quest's end, unless the game has grown too much.
/// </summary>
public static class FightMemory
{
    /// <summary>How much more memory than after the last clean-up may be in use between two fights, in bytes.</summary>
    public const long Headroom = 600L << 20;

    public static bool NeedsCleanUp(long inUse, long afterLast) => inUse - afterLast > Headroom;
}
