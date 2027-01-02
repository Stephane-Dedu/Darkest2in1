using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Dd1;
using Newtonsoft.Json;

namespace DarkestDungeon3.Core.Expedition;

/// <summary>What draws a hero to a kind of curio: one of their quirks, or what their resolve has made of them.</summary>
public sealed class Urge
{
    public string HeroId;
    /// <summary>DD1's id of the quirk ("kleptomaniac") or of the affliction ("selfish").</summary>
    public string Id;
    public bool Affliction;
    /// <summary>The kind of curio, as DD1's table tags them, and the chance (0 to 1) that they give in.</summary>
    public string Tag;
    public float Chance;
    /// <summary>What they find is theirs.</summary>
    public bool KeepsLoot;

    /// <summary>DD1's name of what they say meanwhile.</summary>
    [JsonIgnore] public string Occasion => "trigger_curio_" + (Affliction ? "affliction_" : "quirk_") + Id;

    public static Urge Of(string heroId, Dd1Quirk quirk) => quirk?.CurioTag == null || quirk.CurioChance <= 0f ? null
        : new Urge { HeroId = heroId, Id = quirk.Id, Tag = quirk.CurioTag, Chance = quirk.CurioChance, KeepsLoot = quirk.KeepsLoot };

    public static Urge Of(string heroId, ResolveTrait trait) => string.IsNullOrEmpty(trait?.CurioTag) || trait.CurioChance <= 0f ? null
        : new Urge { HeroId = heroId, Id = trait.Id, Affliction = true, Tag = trait.CurioTag, Chance = trait.CurioChance, KeepsLoot = trait.KeepLoot };
}

/// <summary>
/// DD1's heroes who cannot keep their hands off a curio. The question comes up whenever the party stands before one that nobody has
/// touched, and one of them at most gives in: an afflicted hero before anybody with a quirk, and among equals chance decides. Whoever
/// has an affliction that the curio speaks to is asked about that and about nothing else.
/// </summary>
public static class Compulsion
{
    /// <summary>Who gives in, or null.</summary>
    /// <param name="party">What draws each hero to curios, in the order they have it.</param>
    /// <param name="tags">What DD1 calls the curio ("Treasure", "Body"). Nearly all of them are "All" as well.</param>
    public static Urge Decide(IEnumerable<IEnumerable<Urge>> party, IReadOnlyCollection<string> tags, Rng rng)
    {
        List<Urge> afflicted = new(), others = new();
        foreach (var hero in party)
        {
            var felt = hero.Where(u => Speaks(u, tags)).OrderBy(u => u.Affliction ? 0 : 1).ToList();
            if (felt.Count == 0) continue;
            if (felt[0].Affliction) { if (rng.Chance(felt[0].Chance)) afflicted.Add(felt[0]); }
            else if (felt.FirstOrDefault(u => rng.Chance(u.Chance)) is { } quirk) others.Add(quirk);
        }
        var drawn = afflicted.Count > 0 ? afflicted : others;
        return drawn.Count == 0 ? null : rng.Pick(drawn);
    }

    public static bool Speaks(Urge urge, IReadOnlyCollection<string> tags) => urge?.Tag != null && tags.Contains(urge.Tag, StringComparer.OrdinalIgnoreCase);

    // DD1's tags in words. Its own box prints them as they stand in the table.
    private static readonly Dictionary<string, string> Things = new(StringComparer.OrdinalIgnoreCase)
    {
        ["All"] = "anything they find", ["Treasure"] = "chests and other treasure", ["Worship"] = "altars and shrines", ["Unholy"] = "unholy things",
        ["Torture"] = "instruments of torture", ["Fountain"] = "fountains", ["Reflective"] = "whatever shows their reflection",
        ["Food"] = "food", ["Drink"] = "drink", ["Body"] = "dead bodies", ["Haunted"] = "haunted things",
    };

    /// <summary>What it means for the player.</summary>
    public static IEnumerable<string> Tell(Urge urge)
    {
        if (urge == null) yield break;
        string things = Things.TryGetValue(urge.Tag, out string known) ? known : urge.Tag.ToLowerInvariant() + " curios";
        yield return $"{Math.Round(urge.Chance * 100f, 1).ToString(System.Globalization.CultureInfo.InvariantCulture)}% chance to lay hands on {things} unasked";
        if (urge.KeepsLoot) yield return "Keeps what they find that way";
    }
}
