using System.Collections.Generic;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>A quest on the Hamlet's quest board.</summary>
public sealed class QuestOffer
{
    public string Id;
    public string Dungeon;          // zone id: crypts, weald, warrens, cove (or a toggled-in DD2 zone)
    public string Type;             // explore, cleanse, gather, activate, inventory_activate, kill_boss
    public int Length;              // 1 short, 2 medium, 3 long
    public int Difficulty;          // 1 apprentice, 3 veteran, 5 champion (DD1 values)
    public int MapSeed;
    public bool IsPlot;             // boss / Darkest Dungeon quests
    public string PlotId;
    public string BossId;           // for kill_boss: DD1 boss monster class (e.g. "necromancer_A")
    public string Tale;             // a boss of DD1's called back by an altar: DD1's quest for it, whose story the Ancestor tells
    public string GoalId;           // DD1 quest goal id (gather_holy_relic, kill_hag_B ...)
    public int ResolveXp;           // 0 = by length
    public bool CanRetreat = true;  // DD1 plot quests: the Darkest Dungeon's last part can't be abandoned
    public int RetreatKillCount;    // heroes who die covering a retreat (Darkest Dungeon: 1)
    public bool RetreatEnds;        // to run from a fight is to go home (the Shrieker's perch)
    public bool SurpriseEnabled = true, ScoutingEnabled = true;   // the Darkest Dungeon has neither
    public bool TorchBurns = true;  // the Mountain's last part has no torch, and no dark that could close in
    public bool ClearsRosterStress; // a Darkest Dungeon win clears the whole roster's stress
    public List<string> RosterBuffsOnFailure = new();   // a seasoned party's failure inspires the roster (DD1)
    public int RosterBuffMinResolve;
    public string MapName;          // DD1's hand-made map (the Darkest Dungeon), else null: generated
    public List<Reward> Rewards = new();
    /// <summary>The Shrieker's perch: the lost trinkets that wait there (<see cref="Shrieker"/>).</summary>
    public List<string> Stolen = new();

    public string Size => Length switch { 1 => "short", 2 => "medium", _ => "long" };

    public string DifficultyName => Difficulty switch { 1 => "Apprentice", 3 => "Veteran", 5 => "Champion", 6 => "Darkest", _ => "Level " + Difficulty };

    public override string ToString() => $"{DifficultyName} {Size} {Type} in {Dungeon}";
}

public sealed class Reward
{
    public string Type;             // gold, bust, portrait, deed, crest, trinket
    public string Id;               // trinket rarity or id
    public int Amount;

    public Reward() { }
    public Reward(string type, int amount, string id = null) { Type = type; Amount = amount; Id = id; }

    public override string ToString() => Id == null ? $"{Amount} {Type}" : $"{Amount} {Type} ({Id})";
}
