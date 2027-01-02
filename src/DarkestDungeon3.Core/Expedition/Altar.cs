using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;

namespace DarkestDungeon3.Core.Expedition;

/// <summary>
/// The altar of the past. It stands in the last room of a quest for one of DD1's old bosses. Nobody else is there: the party
/// may look at it, walk away and come back. Whoever lays a hand on it calls the old boss, and then there is only the fight.
/// A party that runs from him finds the altar as it was.
/// </summary>
public static class Altar
{
    public const string CurioId = "altar_of_the_past";

    /// <summary>The old boss whom the altar of this quest calls back, or null.</summary>
    public static LairBoss Boss(QuestOffer quest) => ZoneBase.BossOf(quest) is { Altar: true } boss ? boss : null;

    /// <summary>
    /// Whether the old boss and whoever comes with him stand there as DD1 drew them. DD2's design is how DD1's bosses look
    /// everywhere, so that is only for one who has no finished <paramref name="figure"/> and whom DD2 lends somebody else's
    /// body. All of a fight look alike: beside a painted boss the others wear DD2's bodies.
    /// </summary>
    public static bool AsItWas(LairBoss boss, Dd1FoeBodies bodies, bool figure) =>
        boss is { Altar: true } && !figure && bodies?.Of(bodies.Family(boss.Monster)) is not { Itself: true };

    /// <summary>It stands in this room, and nobody has touched it.</summary>
    public static bool Sleeps(Room room) => room is { CurioId: CurioId, CurioTaken: false, Cleared: false };

    /// <summary>Puts it into the last room of a quest that needs one.</summary>
    internal static void Place(DungeonMap map, QuestOffer quest)
    {
        if (map.BossRoomId >= 0 && Boss(quest) != null) map.Room(map.BossRoomId).CurioId = CurioId;
    }
}
