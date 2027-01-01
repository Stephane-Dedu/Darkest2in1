using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;

namespace DarkestDungeon3.Core.Expedition;

/// <summary>
/// A corridor the party walks again. DD1 rolls once as the party steps into it, for a fight, for hunger and for a trap,
/// and lays whatever comes up on a square of its own. Squares the party has never stood on keep what they hold, so the
/// map stays true to what scouting showed. The square before a door stays free: the party comes in there while the view is black.
/// </summary>
public static class WalkedHall
{
    /// <param name="trap">The kind of trap this region sets, or null when it sets none.</param>
    public static void Refill(DungeonMap map, Corridor hall, CrawlRules rules, float light, Rng rng, string trap)
    {
        if (!hall.Tiles.Any(t => t.Visited)) return;
        var squares = map.Inner(hall).ToList();
        Lay(squares, HallContent.Battle, null, rules.ReturnBattle.At(light), rng);
        Lay(squares, HallContent.Hunger, null, rules.ReturnHunger.At(light), rng);
        if (trap != null) Lay(squares, HallContent.Trap, trap, rules.ReturnTrap.At(light), rng);
    }

    private static void Lay(List<HallTile> squares, HallContent content, string id, float chance, Rng rng)
    {
        if (!rng.Chance(chance)) return;
        var free = squares.Where(Free).ToList();
        if (free.Count == 0) return;
        var tile = rng.Pick(free);
        tile.Content = content;
        tile.ContentId = id;
        tile.MashName = null;
        tile.Resolved = tile.Scouted = false;
        tile.Fresh = true;
    }

    /// <summary>Walked, and with nothing left on it: neither something waiting, nor a quest's goal, nor a secret door. An
    /// opened curio stays where the party left it.</summary>
    private static bool Free(HallTile tile) =>
        tile.Visited && (tile.Content == HallContent.Empty || tile.Resolved && tile.Content != HallContent.Curio)
        && !tile.IsQuestGoal && tile.SecretRoomId < 0 && tile.Visitor == null;
}
