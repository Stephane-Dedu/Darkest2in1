using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>One of DD1's quirks or diseases (shared/quirk/quirk_library.json).</summary>
public sealed class Dd1Quirk
{
    public string Id;
    public bool Positive, Disease;
    /// <summary>Nobody gets it by chance (the Shrieker's marks).</summary>
    public bool OnlyGiven;
    /// <summary>The kind of curio its bearer cannot leave alone ("All" is any), or null; how often they give in, and whether they keep
    /// what they find.</summary>
    public string CurioTag;
    public float CurioChance;
    public bool KeepsLoot;
    public IReadOnlyList<string> Buffs = Array.Empty<string>();

    public static Dd1Quirk Read(JToken q) => new()
    {
        Id = (string)q["id"],
        Positive = (bool?)q["is_positive"] ?? false,
        Disease = (bool?)q["is_disease"] ?? false,
        OnlyGiven = ((float?)q["random_chance"] ?? 1f) <= 0f,
        CurioTag = (string)q["curio_tag"] is { Length: > 0 } tag ? tag : null,
        CurioChance = (float?)q["curio_tag_chance"] ?? 0f,
        KeepsLoot = (bool?)q["keep_loot"] ?? false,
        Buffs = (q["buffs"] as JArray)?.Select(b => (string)b).ToList() ?? (IReadOnlyList<string>)Array.Empty<string>(),
    };
}
