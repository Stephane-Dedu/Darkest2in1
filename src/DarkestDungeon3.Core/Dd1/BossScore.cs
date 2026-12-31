using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>
/// Which of a boss figure's clips stands for which of DD1's poses, and the moments in it that a fight waits for. It lies beside the
/// figure as <c>moves.json</c>, so another boss needs no other mod.
/// </summary>
public sealed class BossScore
{
    /// <summary>A clip with its moments, in seconds from its start: so far it winds up, there it hits, and until there it goes on
    /// while DD2's camera looks. What comes after that brings it home.</summary>
    public sealed class Deed
    {
        public string Clip;
        public float Wind, Hit, Hold;
    }

    /// <summary>The model's file, how tall it stands at rest (in its own measure), how large one of its units is in the arena,
    /// and from how many degrees beside its face the fight sees it.</summary>
    public string Model { get; private set; }
    public float Tall { get; private set; }
    public float Size { get; private set; }
    public float Turn { get; private set; }
    /// <summary>So far behind its place it stands, for whatever it holds out before it not to hang over the one in front of it.</summary>
    public float Back { get; private set; }
    public string Idle { get; private set; }
    public string Death { get; private set; }
    /// <summary>For how long its fall is shown.</summary>
    public float Falls { get; private set; }
    public Deed Hurt { get; private set; }
    /// <summary>The clip it comes with when it takes the place of what it was before, and the one it goes with when it becomes something else. Null where it has none.</summary>
    public string Comes { get; private set; }
    public string Leaves { get; private set; }
    /// <summary>By DD1's pose (attack_melee ...).</summary>
    public IReadOnlyDictionary<string, Deed> Deeds { get; private set; }

    public static BossScore Parse(string json)
    {
        var root = JObject.Parse(json);
        string Text(string name) => (string)root[name] is { Length: > 0 } text ? text : throw new FormatException("moves.json has no " + name);
        float Number(JToken at, string name, float least, float most)
        {
            if (at?[name] is not JValue { Type: JTokenType.Integer or JTokenType.Float } value) throw new FormatException("moves.json has no number " + name);
            float number = (float)value;
            return number >= least && number <= most ? number : throw new FormatException($"moves.json: {name} is {number}");
        }
        Deed Read(JToken at, string what)
        {
            var deed = new Deed { Clip = (string)at?["clip"], Wind = Number(at, "wind", 0f, 20f), Hit = Number(at, "hit", 0f, 20f), Hold = Number(at, "hold", 0f, 20f) };
            if (string.IsNullOrEmpty(deed.Clip) || deed.Wind > deed.Hit || deed.Hit > deed.Hold) throw new FormatException("moves.json: the moments of " + what + " are not in order");
            return deed;
        }
        var deeds = (root["deeds"] as JObject ?? throw new FormatException("moves.json has no deeds")).Properties().ToDictionary(p => p.Name, p => Read(p.Value, p.Name), StringComparer.Ordinal);
        string model = Text("model");
        if (model.IndexOfAny(new[] { '/', '\\', ':' }) >= 0) throw new FormatException("moves.json: the model lies beside it");
        return new BossScore
        {
            Model = model, Tall = Number(root, "tall", .1f, 20f), Size = Number(root, "size", .01f, 20f), Turn = Number(root, "turn", -180f, 180f), Back = root["back"] == null ? 0f : Number(root, "back", 0f, 2f),
            Idle = Text("idle"), Death = Text("death"), Falls = Number(root, "falls", .5f, 8f), Hurt = Read(root["hurt"], "hurt"), Deeds = deeds,
            Comes = root["comes"] == null ? null : Text("comes"), Leaves = root["leaves"] == null ? null : Text("leaves"),
        };
    }
}
