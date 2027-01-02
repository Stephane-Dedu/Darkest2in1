namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// The lower right of the road's page shows the map or the pack. A page that takes something out of the pack or puts something into it opens
/// the pack by itself, as in DD1. Once that page is gone the map is back, if it was there before.
/// </summary>
public sealed class MapOrPack
{
    private object _for;
    private bool _mapAfter;

    /// <summary>The pack is shown, not the map.</summary>
    public bool Pack { get; private set; }

    /// <summary>The player turns to one of them, and there it stays.</summary>
    public void Choose(bool pack) => (Pack, _mapAfter) = (pack, false);

    /// <summary>What is open now that has to do with the pack. Null: nothing.</summary>
    public void Needs(object page)
    {
        if (Equals(page, _for)) return;
        _for = page;
        if (page != null)
        {
            if (!Pack) (Pack, _mapAfter) = (true, true);
            return;
        }
        if (_mapAfter) Pack = false;
        _mapAfter = false;
    }
}
