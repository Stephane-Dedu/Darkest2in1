namespace DarkestDungeon3;

/// <summary>Which of the mod's two builds this is (docs/adr/0006). They share every file, setting and estate; either can take the other's place at any time.</summary>
internal static class Edition
{
    /// <summary>Only the Hamlet can be played: DD2's menu offers none of its own campaigns. Built with <c>-p:HamletOnly=true</c>.</summary>
    internal static readonly bool HamletOnly =
#if HAMLET_ONLY
        true;
#else
        false;
#endif
}
