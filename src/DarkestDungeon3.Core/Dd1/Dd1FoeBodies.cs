using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>The DD2 enemy a DD1 monster looks and moves like.</summary>
public sealed class Dd1FoeBody
{
    /// <summary>DD2's enemy class: its figure, voice and corpse.</summary>
    public string Of { get; private set; }
    /// <summary>How large the figure stands against DD2's own.</summary>
    public float Scale { get; private set; }
    /// <summary>What the figure's colours are multiplied by (red, green, blue), or null for DD2's own.</summary>
    public IReadOnlyList<float> Tint { get; private set; }
    /// <summary>How much of its colours is left: 0 makes it stone.</summary>
    public float Saturation { get; private set; }
    /// <summary>The DD2 class whose figure its corpse has: null for the body's own, empty when nothing is left of it.</summary>
    public string Corpse { get; private set; }
    /// <summary>DD2 has nothing like it: DD1's own drawing stands in the fight, and the body moves unseen and unheard.</summary>
    public bool Drawn { get; private set; }
    /// <summary>It cries out with the voice DD1 gave it. Its blows keep the body's sounds, which fit the body's gestures.</summary>
    public bool Voice { get; private set; }
    /// <summary>How far behind its place the drawing stands, in DD2's units: DD1 drew some wider than DD2's ranks.</summary>
    public float Back { get; private set; }
    /// <summary>How much of DD1's life and of the harm its blows do it keeps: DD2's heroes are not DD1's in everything.</summary>
    public float Life { get; private set; }
    public float Harm { get; private set; }
    /// <summary>DD2's enemy is the monster already: it is used as it is, with DD2's numbers.</summary>
    public bool AsItIs { get; private set; }
    /// <summary>DD2's figure is this very monster, and not only one that suits it: nothing of DD1's has to take its place.</summary>
    public bool Itself { get; private set; }
    /// <summary>DD1 skill → the DD2 skill whose gesture, camera and sounds it has.</summary>
    public IReadOnlyDictionary<string, string> Skills { get; private set; }

    internal static Dd1FoeBody Parse(JToken entry)
    {
        string own = (string)entry["as"];
        return new Dd1FoeBody
        {
            Of = own ?? (string)entry["body"],
            AsItIs = own != null,
            Itself = own != null || ((bool?)entry["itself"] ?? false),
            Drawn = (bool?)entry["drawn"] ?? false,
            Voice = (bool?)entry["voice"] ?? false,
            Back = (float?)entry["back"] ?? 0f,
            Life = (float?)entry["life"] ?? 1f,
            Harm = (float?)entry["harm"] ?? 1f,
            Corpse = (string)entry["corpse"],
            Scale = (float?)entry["scale"] ?? 1f,
            Tint = entry["tint"]?.Select(v => (float)v).ToList(),
            Saturation = (float?)entry["saturation"] ?? 1f,
            Skills = (entry["skills"] as JObject)?.Properties().ToDictionary(p => p.Name, p => (string)p.Value)
                ?? new Dictionary<string, string>(),
        };
    }
}

/// <summary>
/// Which body every DD1 monster has in DD2's regions (<c>data/foes.json</c>, shipped with the mod): DD1 gives its life,
/// its skills and its mind (<see cref="Dd1Foe"/>), DD2 the figure on the stage.
/// </summary>
public sealed class Dd1FoeBodies
{
    private readonly Dictionary<string, Dd1FoeBody> _bodies = new();
    private readonly Dictionary<string, string> _same = new();

    public IReadOnlyDictionary<string, Dd1FoeBody> All => _bodies;

    public static Dd1FoeBodies Load(string path) => File.Exists(path) ? Parse(File.ReadAllText(path)) : new Dd1FoeBodies();

    public static Dd1FoeBodies Parse(string json)
    {
        var table = new Dd1FoeBodies();
        if (JObject.Parse(json)["foes"] is JObject foes)
            foreach (var foe in foes.Properties())
                if ((string)foe.Value["same"] is { } same) table._same[foe.Name] = same;
                else table._bodies[foe.Name] = Dd1FoeBody.Parse(foe.Value);
        return table;
    }

    /// <summary>The family a monster belongs to: DD1's groups call a few otherwise than their files do.</summary>
    public string Family(string family) => family != null && _same.TryGetValue(family, out var same) ? same : family;

    /// <summary>The body of a DD1 monster family ("skeleton_common"), or null when it has none.</summary>
    public Dd1FoeBody Of(string family) => family != null && _bodies.TryGetValue(family, out var body) ? body : null;
}
