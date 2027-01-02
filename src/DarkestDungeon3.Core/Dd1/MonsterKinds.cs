using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>
/// DD1's kinds of monsters, which its trinkets hunt. Its own monsters name theirs; DD2's enemies get them here, from what
/// DD2 says of them and from what their like is in DD1: the fishfolk of the Cove are eldritch there, and its armed swine are
/// beasts that carry themselves like men. The bloodsuckers are none of these, as in DD1, and neither is a thing without life.
/// </summary>
public static class MonsterKinds
{
    public static readonly IReadOnlyList<string> Hunted = new[] { "man", "beast", "unholy", "eldritch" };

    private static readonly Dictionary<string, string> Names = new(StringComparer.Ordinal)
    {
        ["man"] = "Human", ["beast"] = "Beast", ["unholy"] = "Unholy", ["eldritch"] = "Eldritch", ["stonework"] = "Stonework",
        ["thatchery"] = "Thatchery", ["carpentry"] = "Carpentry", ["ironwork"] = "Ironwork", ["cauldron"] = "Crockery", ["cosmic"] = "Cosmic",
    };

    // Who in this campaign is of a kind, for the box that explains a trinket.
    private static readonly Dictionary<string, string> Who = new(StringComparer.Ordinal)
    {
        ["man"] = "the zealots of the Sprawl, the feasting gentry of the Foetor, brigands and witches",
        ["beast"] = "dogs, spiders, swine, livestock and carrion eaters",
        ["unholy"] = "the dead soldiers of the Tangle, lost souls, ghouls and whoever an altar calls back",
        ["eldritch"] = "the drowned crews of the Shroud, cultists and what they worship",
    };

    /// <summary>The mark a monster of this kind carries among DD2's own.</summary>
    public static string Tag(string kind) => "dd1_" + kind;

    /// <summary>DD1's word for a kind, or null when it has none for the player.</summary>
    public static string Name(string kind) => kind != null && Names.TryGetValue(kind, out string name) ? name : null;

    /// <summary>One line that says who is of this kind, or null.</summary>
    public static string Note(string kind) => kind != null && Who.TryGetValue(kind, out string who) ? $"{Names[kind]}: {who}." : null;

    private static readonly string[] Lifeless = { "corpse", "cover", "prop", "inanimate", "cauldron", "cocoon", "meat", "meat_post" };
    private static readonly string[] Eldritch = { "cosmic", "cultist", "coastal", "ectoplasm_any", "necrotic_fungus", "collector_head", "shared_collector" };
    private static readonly string[] Dead = { "gaunt", "ghoul", "cadaver" };
    private static readonly string[] Beasts = { "animal", "swine", "beastmen", "carrion", "dog", "vermin" };
    private static readonly string[] Men = { "fanatic", "pillager", "military", "gentry", "coven" };
    private static readonly string[] HalfMen = { "swine", "beastmen", "shared_collector" };

    /// <summary>The kinds of one of DD2's own enemies, by its class and what DD2 calls it (its tags).</summary>
    public static IReadOnlyList<string> Of(string classId, IReadOnlyCollection<string> tags)
    {
        bool any(string[] of) => of.Any(tags.Contains);
        var kinds = new List<string>();
        if (!tags.Contains("monster") || any(Lifeless)) return kinds;
        bool animal = tags.Contains("animal");
        if (!animal && any(Men) || any(HalfMen)) kinds.Add("man");
        if (any(Beasts) && !tags.Contains("ectoplasm_any")) kinds.Add("beast");
        if (!animal && any(Dead) || classId == "shared_death") kinds.Add("unholy");
        if (any(Eldritch)) kinds.Add("eldritch");
        return kinds;
    }
}
