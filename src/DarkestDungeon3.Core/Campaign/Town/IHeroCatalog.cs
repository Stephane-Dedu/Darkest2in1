using System.Collections.Generic;

namespace DarkestDungeon3.Core.Campaign.Town;

/// <summary>
/// What the Hamlet needs to know about DD2's heroes, quirks and trinkets. The plugin implements this from
/// DD2's own data; tests use a fake.
/// </summary>
public interface IHeroCatalog
{
    /// <summary>DD2 class ids the Stagecoach can offer.</summary>
    IReadOnlyList<string> RecruitableClasses { get; }

    string RandomName(string classId, Rng rng);

    /// <summary>Starting DD2 quirks for a new recruit.</summary>
    IReadOnlyList<string> StartingQuirks(string classId, Rng rng, int positives, int negatives);

    /// <summary>What a DD1 quirk is called here: one of DD1's own that lives on under its name (<see cref="CampaignQuirks"/>), DD2's of the
    /// same name, or the one of DD2's that stands in for it. Null if none fits.</summary>
    /// <param name="classId">Whose it is to be: some classes never have some quirks. Null asks for nobody in particular.</param>
    string MapDd1Quirk(string dd1QuirkId, string classId = null);

    /// <summary>A quirk a hero of this class can bring home from a quest beside those they <paramref name="held"/>, or null.</summary>
    string QuirkFromQuest(bool positive, bool disease, string classId, IReadOnlyCollection<string> held, Rng rng);

    bool IsDisease(string quirkId);
    bool IsPositive(string quirkId);

    /// <summary>A random DD2 trinket of a DD1 rarity (very_common .. very_rare), or null. Hero-only trinkets are
    /// left out unless <paramref name="forClass"/> names their class.</summary>
    string RandomTrinket(string rarity, Rng rng, string forClass = null);

    int TrinketPrice(string trinketId);

    /// <summary>DD1's rarity of a trinket of either game.</summary>
    string TrinketRarity(string trinketId);

    /// <summary>Can a hero of this class wear the trinket (DD2's hero-only trinkets fit one class)?</summary>
    bool TrinketFits(string trinketId, string classId);
    /// <summary>Maximum identical copies worn by one hero, zero for unlimited.</summary>
    int TrinketEquipLimit(string trinketId);
}
