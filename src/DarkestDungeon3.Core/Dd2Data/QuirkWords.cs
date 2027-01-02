using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Dd2Data;

/// <summary>What a player is told of a quirk or a disease: what it does, what the rarer words in that mean, and DD2's line on the
/// hero who has it.</summary>
public sealed class QuirkWords
{
    public string Effects { get; private set; }
    public string Note { get; private set; }
    public string Story { get; private set; }
    /// <summary>Everything DD2's files say it does is in <see cref="Effects"/>.</summary>
    public bool Complete { get; private set; }

    // What DD2 does behind the player's back: its own box is silent on it.
    private static readonly Dictionary<string, string> Hidden = new()
    {
        ["quirk_hypochondria_neg"] = "Gain On Hit: Disease (5%)",
        ["disease_brittle_bones"] = "Combat Start: -5% Max HP until the quest ends",
        ["disease_typhoid"] = "Combat Start: -1% Max HP until the quest ends",
    };

    // The kinds of enemies DD2's quirks name, and where they are met.
    private static readonly (string Tag, string Who)[] Kinds =
    {
        ("gentry", "the feasting lords, maids and butchers of the Foetor"),
        ("fanatic", "the fire worshippers of the Sprawl"),
        ("coastal", "the drowned crews of the Shroud"),
        ("cadaver", "the dead soldiers of the Tangle"),
        ("gaunt", "the lost souls that wander every road"),
        ("pillager", "the brigands met on every road"),
        ("swine", "the pigs under the earth"),
        ("cosmic", "cultists, and what they worship"),
        ("animal", "dogs, swine, spiders, carrion eaters and livestock"),
        ("corpse", "what is left of an enemy"),
    };

    // Tokens that only a quirk hands out, whose names alone say nothing.
    private static readonly Dictionary<string, string> Rare = new()
    {
        ["medic_salve"] = "treats a wound with Healing Salve before the turn",
        ["pyro_bomb"] = "spends the whole turn throwing a Fire Bomb",
        ["barnacle"] = "Bleed 1 when the hero moves; they stay with the rank",
    };

    /// <summary>The words for a quirk that is not DD2's.</summary>
    internal static QuirkWords Told(string effects, string note, string story) => new() { Effects = effects, Note = note, Story = story, Complete = true };

    public static QuirkWords Of(TrinketDescriptions files, string id, Func<string, string> localize = null)
    {
        string told = files.Quirk(id, out bool complete, localize);
        var effects = new List<string>();
        if (Hidden.TryGetValue(id, out string hidden)) { effects.Add(hidden); complete = true; }
        if (told != null) effects.Insert(0, told);
        string all = effects.Count == 0 ? null : string.Join("\n", effects);

        var notes = new List<string>();
        foreach (var (tag, who) in Kinds)
            if (all != null && TrinketDescriptions.Plain(files.Text("tag_" + tag, localize)) is { } kind
                && all.Split('\n').Any(line => line.StartsWith("vs " + kind + ":", StringComparison.Ordinal) || line.Contains(kind + " present:")))
                notes.Add($"{kind}: {who}.");
        if (all != null && all.Contains("Execution 2")) notes.Add("Execution 2: a killing blow goes through 2 Death Armor.");
        foreach (string token in files.QuirkTokens(id).Where(Rare.ContainsKey))
            if (TrinketDescriptions.Plain(files.Text("token_name_" + token, localize)) is { } name) notes.Add($"{name}: {Rare[token]}.");
        return new QuirkWords
        {
            Effects = all, Complete = complete, Note = notes.Count == 0 ? null : string.Join("\n", notes),
            Story = TrinketDescriptions.Plain(files.Text(id + "_verbose_description", localize)),
        };
    }
}
