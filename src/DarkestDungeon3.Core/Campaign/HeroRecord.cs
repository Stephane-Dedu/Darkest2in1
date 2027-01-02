using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>
/// A hero as the Hamlet remembers it between expeditions. DD1 rules (resolve level, guild and blacksmith ranks,
/// town activities) wrapped around a DD2 class. At embark it becomes a DD2 actor; afterwards the results are
/// copied back here.
/// </summary>
public sealed class HeroRecord
{
    public string Id;
    /// <summary>DD2 ActorDataClass id, e.g. "highwayman".</summary>
    public string ClassId;
    public string Name;

    // DD1 progression.
    public int ResolveLevel;
    public int ResolveXp;
    public int WeaponRank;      // blacksmith, 0..4
    public int ArmorRank;       // blacksmith, 0..4
    public Dictionary<string, int> SkillRanks = new();   // guild, per DD2 skill id
    /// <summary>How many skills an experienced recruit knows beyond a newcomer, until their training is written down; null from then on,
    /// and for everybody else (<see cref="Town.Hamlet.WriteDownTraining"/>).</summary>
    public int? SkillsToTell;

    // DD2 loadout.
    public string PathId;                                  // null = class default
    public List<string> EquippedSkills = new();            // empty = DD2 default kit
    public List<string> Trinkets = new();                  // DD2 ids in left/right slots; null marks an empty left slot
    [Newtonsoft.Json.JsonIgnore]
    public IEnumerable<string> WornTrinkets => Trinkets.Where(t => !string.IsNullOrEmpty(t));
    public string TrinketAt(int slot) => slot >= 0 && slot < Trinkets.Count ? Trinkets[slot] : null;
    public void SetTrinket(int slot, string id)
    {
        while (Trinkets.Count <= slot) Trinkets.Add(null);
        Trinkets[slot] = id;
        while (Trinkets.Count > 0 && string.IsNullOrEmpty(Trinkets[Trinkets.Count - 1])) Trinkets.RemoveAt(Trinkets.Count - 1);
    }
    public List<string> CampingSkills = new();             // DD1-style camp skills (ours)
    public List<string> CampingBrought;                    // the ones they take along (CampingKit); null = the first they learned
    public List<string> LearnedSkills = new();             // DD2 combat skills learned at the Guild (were locked)
    public List<string> MasteredSkills = new();            // DD2 combat skills upgraded at the Guild (base ids)

    // Condition carried between expeditions.
    public float Stress;                                   // compatible native units: 10 = 100 DD1 stress, 20 = heart attack
    public Expedition.ResolveState Resolve;
    public List<string> Quirks = new();                    // DD2 quirk ids, positive, negative and diseases
    public List<string> LockedQuirks = new();
    /// <summary>For how many quests they have had each of their quirks (<see cref="AfterQuest"/>).</summary>
    public Dictionary<string, int> QuirkAges = new();

    // Town.
    public string Activity;                                // e.g. "abbey.prayer"; null = idle
    public string ActivityTarget;                          // sanitarium: the quirk being treated
    public Reward ActivityPayment;                         // exact cancellable payment; null for older saves
    public bool ActivityLocked;                            // DD1 side effect: refuses to leave next week
    public List<string> PendingBuffs = new();              // DD1 town buffs (hangover...) for the next expedition
    public int MissingWeeks;                               // "went missing" side effect
    public string MissingFrom;                             // the activity they vanished from
    public int WeekRecruited;

    // Death.
    public bool IsDead;
    /// <summary>Offered at the stagecoach by DD1's "From Beyond" event: a fallen hero who can return (only one).</summary>
    public bool FromGraveyard;
    public string CauseOfDeath;
    public int WeekDied;

    public bool IsAvailable => !IsDead && MissingWeeks == 0 && Activity == null;

    /// <summary>The building of the current activity ("abbey"); null when idle.</summary>
    [Newtonsoft.Json.JsonIgnore]
    public string BusyIn
    {
        get
        {
            if (!ReferenceEquals(_activity, Activity)) _building = (_activity = Activity)?.Split('.')[0];
            return _building;
        }
    }
    private string _activity, _building;

    public override string ToString() => $"{Name} ({ClassId}, resolve {ResolveLevel}, stress {Stress})";
}
