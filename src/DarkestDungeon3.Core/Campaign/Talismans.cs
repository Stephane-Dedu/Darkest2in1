using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Expedition;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>
/// The Talismans of the Flame: whoever wears one does not feel the look of the Mountain's templars. The Mountain's first quest gives
/// three of them. DD1 "unlocks" them, as nobody can win the second quest without: here the estate has all three again after every
/// journey, whatever became of those who wore them.
/// </summary>
public static class Talismans
{
    public const string Unlocks = "trinket_unlock";     // the sort of the reward in DD1's files
    public const string Id = FadedMemory.TrinketPrefix + "dd_trinket";
    private const int All = 3;
    private const string From = "plot_darkest_dungeon_1";

    /// <summary>DD1: "This item is needed for a Darkest Dungeon quest."</summary>
    public static bool MaySell(string trinket) => trinket != Id;

    /// <summary>How many are missing: 0 for as long as the first quest is not won.</summary>
    public static int Missing(Estate estate, Inventory pack = null) =>
        estate.CompletedPlotQuests.Contains(From) ? System.Math.Max(0, All - estate.OwnedTrinkets(pack).Count(id => id == Id)) : 0;

    /// <summary>What is missing lies in the trunk again. How many came back.</summary>
    public static int Return(Estate estate, Inventory pack = null)
    {
        int missing = Missing(estate, pack);
        estate.Trinkets.AddRange(Enumerable.Repeat(Id, missing));
        return missing;
    }
}
