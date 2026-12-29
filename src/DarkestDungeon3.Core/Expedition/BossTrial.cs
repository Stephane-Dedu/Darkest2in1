using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Dungeon;

namespace DarkestDungeon3.Core.Expedition;

/// <summary>
/// Testing: a fight with any region's boss, wherever the party stands in one of DD2's regions. The boss comes with the group,
/// the strength and the battle its own quest of this difficulty would give it. The expedition does not count the fight
/// (<see cref="Crawl.EndTrial"/>). Only on estates made for tests.
/// </summary>
public sealed class BossTrial
{
    public readonly string Zone;
    public readonly LairBoss Boss;

    private BossTrial(string zone, LairBoss boss) => (Zone, Boss) = (zone, boss);

    /// <summary>The estates whose expeditions may be used for it. The others are somebody's campaign.</summary>
    private static readonly HashSet<string> TestEstates = new(StringComparer.OrdinalIgnoreCase) { "estate_2.json", "estate_9.json", "estate_10.json" };

    public static bool Allowed(string savePath) => !string.IsNullOrEmpty(savePath) && TestEstates.Contains(Path.GetFileName(savePath));

    /// <summary>DD1's bosses (whom an altar calls back) or DD2's own, region by region in the order they come.</summary>
    public static IReadOnlyList<BossTrial> All(ZoneEncounters zones, bool dd1s) =>
        zones.Zones.Where(ZoneBase.IsExtra).SelectMany(zone => ZoneBase.BossesOf(zone).Where(b => b.Altar == dd1s).Select(b => new BossTrial(zone, b))).ToList();

    /// <summary>The bosses behind DD2's five confessions, in the order of the Mountain's quests.</summary>
    public static IReadOnlyList<BossTrial> Confessions { get; } =
        Campaign.Confessions.All.Select(c => new BossTrial(Campaign.QuestBoard.DarkestDungeon, new LairBoss(c.Id, null))).ToList();

    public FightPlan Plan(ZoneEncounters zones, int difficulty, Rng rng) => zones.Plan(Zone, difficulty, FightKind.Boss, rng, Boss.Key);

    /// <summary>One of DD1's with whoever stands by it; null for DD2's own, whose battle says who fights.</summary>
    public List<string> Monsters(BattleLoot battles, int difficulty, Rng rng) =>
        Boss.Altar ? battles?.BossEncounter(Zone, difficulty, Boss.Monster, rng) : null;
}
