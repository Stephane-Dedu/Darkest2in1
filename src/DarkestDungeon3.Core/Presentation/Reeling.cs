using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>What a joint of one of DD2's bodies belongs to. Loose is what hangs on it: cloth, hair, ropes, ears, tails, tentacles.
/// Soft is what shakes on it: growths, tufts, bags.</summary>
public enum JointKind { Still, Root, Spine, Neck, Head, Arm, Leg, Loose, Soft }

/// <summary>
/// How a struck body reels. DD2 has one still pose for it, held for about a second. Here the blow goes through the body joint by joint:
/// it meets the trunk, the head comes after, arms and what they hold swing on, cloth and hair last. The feet step to where DD2 puts
/// them, and a hard blow costs a step back. An edge turns the body, a point folds it, a club throws it and bends its knees. Then they
/// gather themselves and look for their balance until DD2 lets them stand up. Times are in seconds from the moment the weapon lets go
/// of the body; angles in degrees, positive away from the striker; lengths in units, for a man of 1.9.
/// </summary>
public sealed class Reeling : IBodyMove
{
    /// <summary>A man of DD2's.</summary>
    public const float Man = 1.9f;
    /// <summary>How long DD2 takes to have them again, once it lets go of the hurt.</summary>
    public const float Takes = .34f;
    /// <summary>DD2 lets go of nobody later than this.</summary>
    public const float Longest = 2.4f;
    private const float Out = .055f, HeadLate = .045f, Hardest = 1.75f;
    private const float Gathers = .24f, Gathering = .62f, Sway = 1.15f;

    public readonly BlowKind Kind;
    /// <summary>How hard it was: 1 for a good blow that is no critical one.</summary>
    public readonly float Force;
    /// <summary>They lose their footing and take a step back.</summary>
    public readonly bool Staggers;
    /// <summary>When the blow is out of the body.</summary>
    public readonly float Ends;
    private readonly bool _dies, _walks;

    /// <param name="share">The part of its whole life that the blow took.</param>
    /// <param name="walks">It has two feet to step back with.</param>
    /// <param name="dies">They do not get up again: DD2 shows how they fall.</param>
    public Reeling(BlowKind kind, float share, bool crit, bool blocked, bool walks = true, bool dies = false)
    {
        (Kind, _walks, _dies) = (kind, walks, dies);
        float hard = Math.Max(0f, Math.Min(1f, share / .5f));
        Force = kind == BlowKind.None ? 0f : Math.Min(Hardest, (.55f + .6f * hard) * (crit ? 1.4f : 1f) * (blocked ? .45f : 1f));
        Staggers = walks && !dies && !blocked && Force >= 1.05f && kind is BlowKind.Blunt or BlowKind.Cut or BlowKind.Force;
        Ends = Staggers ? 1.05f : .85f;
    }

    // ---- What a joint is ----

    private static readonly string[] Hangs = { "cloth", "skirt", "skrt", "cloak", "ciock", "cape", "coat", "robe", "dress", "shawl", "hood", "hair", "haie", "beard", "moustache", "mustache", "rope", "chain", "strap",
        "string", "belt", "tail", "ear", "tongue", "tentacle", "tall", "turnup", "curtain", "sleeve", "cuff", "rags", "paper", "pendant", "necklace", "foliage", "grass", "branches", "gourd", "flap", "hem", "annex", "wing",
        "flag", "bag", "feather", "fringe", "banner", "bubble", "collar", "hat", "scarf", "sash", "ribbon", "petal", "leaf", "trouser", "pant", "intestines", "antenna", "growth", "sarcoma", "mushroom" };
    // On DD2's helper bones, which stand alone.
    private static readonly string[] Shakes = { "growth", "sarcoma", "mushroom", "grass", "goo", "meat", "fur", "bag", "hat", "scarf", "pendant", "necklace", "cloth", "skirt", "skrt", "hem", "flap", "sleeve", "scabbard",
        "moustache", "mustache", "facialhair", "beard", "jelly", "belly", "rope", "collar", "ribbon", "leaf" };
    private static readonly Dictionary<string, int> OnAnArm = new(StringComparer.OrdinalIgnoreCase) { ["Clavicle"] = 0, ["Shoulder"] = 1, ["Elbow"] = 2, ["Wrist"] = 3 };

    /// <summary>What stands before every bone's name in this body: some of DD2's heroes have their own ("MAA_ROOTSHJnt"), most bodies nothing.</summary>
    public static string PrefixOf(IEnumerable<string> bones)
    {
        const string root = "ROOTSHJnt";
        foreach (string bone in bones)
            if (bone != null && bone.EndsWith(root, StringComparison.Ordinal)) return bone.Substring(0, bone.Length - root.Length);
        return "";
    }

    /// <summary>What a bone is by its name in DD2 ("l_Arm_ElbowSHJnt", "cloak_b_01_02SHJnt"), and how far out it is on its limb or
    /// its chain, from 0. Soft ones are numbered so that they do not shake as one.</summary>
    /// <param name="prefix">What stands before all the names in this body (<see cref="PrefixOf"/>).</param>
    public static (JointKind Kind, int Along) JointOf(string bone, string prefix = "")
    {
        if (!string.IsNullOrEmpty(prefix) && bone?.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) == true) bone = bone.Substring(prefix.Length);
        if (string.IsNullOrEmpty(bone)) return (JointKind.Still, 0);
        string name = bone.EndsWith("SHJnt", StringComparison.Ordinal) ? bone.Substring(0, bone.Length - 5) : bone;
        if (name.Equals("ROOT", StringComparison.OrdinalIgnoreCase)) return (JointKind.Root, 0);
        bool helps = name.EndsWith("_Aux", StringComparison.OrdinalIgnoreCase);
        if (!helps)
        {
            if (Begins(name, "spine_") || Begins(name, "spline_") || Begins(name, "lower_body_")) return (JointKind.Spine, 0);
            if (Begins(name, "neck_")) return (JointKind.Neck, 0);
            if (Begins(name, "head_") && name.IndexOf("Jaw", StringComparison.OrdinalIgnoreCase) < 0 && name.IndexOf("Attachment", StringComparison.OrdinalIgnoreCase) < 0) return (JointKind.Head, 0);
        }
        int last = name.LastIndexOf('_');
        string end = last < 0 ? name : name.Substring(last + 1);
        if (!helps && (Begins(name, "l_") || Begins(name, "r_")))
        {
            if (name.IndexOf("leg_", StringComparison.OrdinalIgnoreCase) >= 0) return (JointKind.Leg, 0);
            if (Begins(name.Substring(2), "arm_") && OnAnArm.TryGetValue(end, out int along)) return (JointKind.Arm, along);
        }
        if (name.Length > 2 && Begins(name.Substring(2), "prop_")) return (JointKind.Arm, 4);       // what the hand holds
        if (helps) return Has(name, Shakes) ? (JointKind.Soft, name.Sum(letter => letter) % 4) : (JointKind.Still, 0);
        // A chain is numbered twice: which one, and how far down.
        if (name.Length > 5 && int.TryParse(end, out int down) && Has(name, Hangs)) return (JointKind.Loose, Math.Max(0, down - 1));
        return (JointKind.Still, 0);
    }

    private static bool Begins(string name, string with) => name.StartsWith(with, StringComparison.OrdinalIgnoreCase);

    private static bool Has(string name, string[] words)
    {
        foreach (string word in words)
        {
            int at = name.IndexOf(word, StringComparison.OrdinalIgnoreCase);
            // "ear" stands by itself, not in "beard" or "forearm"
            if (at >= 0 && (word.Length > 3 || at == 0 || name[at - 1] == '_')) return true;
        }
        return false;
    }

    // ---- Time ----

    /// <summary>How long after the trunk the blow comes to a joint.</summary>
    public static float Late(JointKind kind, int along) => kind switch
    {
        JointKind.Neck => .02f, JointKind.Head => HeadLate, JointKind.Arm => .008f + .02f * along, JointKind.Loose => .03f + .03f * Math.Min(along, 5), JointKind.Soft => .015f + .012f * along, _ => 0f,
    };

    /// <summary>Thrown out at once, and back in ever smaller swings: 1 at the farthest.</summary>
    /// <param name="swing">How long one whole swing takes.</param>
    /// <param name="dies">After how long only a third of it is left.</param>
    public static float Swing(float since, float swing, float dies)
    {
        if (since <= 0f) return 0f;
        if (since < Out) { float up = since / Out; return up * (2f - up); }
        float t = since - Out;
        return (float)(Math.Cos(2.0 * Math.PI * t / swing) * Math.Exp(-t / dies));
    }

    // Whatever still swings at the end is laid to rest there.
    private float Rests(float since) => 1f - Smooth((since - Ends + .25f) / .25f);
    private static float Smooth(float t) { t = Math.Max(0f, Math.Min(1f, t)); return t * t * (3f - 2f * t); }
    private static float Hump(float t) => t <= 0f || t >= 1f ? 0f : (float)Math.Sin(Math.PI * t);

    // While DD2 holds them hurt they stand unsteadily: first towards the enemy, and then back.
    private float Sways(float since, float late = 0f) =>
        _dies ? 0f : (float)Math.Sqrt(Force) * Smooth((since - .26f) / .3f) * (float)Math.Sin(2.0 * Math.PI * (since - late - .26f) / Sway);

    /// <summary>How far they have come into DD2's own movement, this long after it let them stand up: softly, from however they were seen.</summary>
    public static float Rises(float let) => Smooth(let / Takes);

    // ---- The trunk ----

    private float Lean => Force * Kind switch { BlowKind.Cut => 15f, BlowKind.Blunt => 21f, BlowKind.Stab => -13f, BlowKind.Shot => 13f, BlowKind.Thrown => 10f, BlowKind.Force => 14f, _ => 0f };
    private float Turn => Force * Kind switch { BlowKind.Cut => 24f, BlowKind.Blunt => 7f, BlowKind.Shot => 13f, BlowKind.Thrown => 8f, BlowKind.Stab => 4f, _ => 0f };

    /// <summary>How far one joint leans away from the striker, more than the joint before it.</summary>
    /// <param name="share">Of the trunk's joints: 1 through how many there are.</param>
    public float Leans(JointKind kind, int along, float share, float since)
    {
        float t = since - Late(kind, along), rest = Rests(since);
        switch (kind)
        {
            case JointKind.Root: return .16f * Lean * Swing(t, .74f, .2f) * rest - .7f * Sways(since);
            case JointKind.Spine: return share * (.54f * Lean * Swing(t, .66f, .19f) * rest - 3f * Sways(since));
            case JointKind.Neck: return .12f * Lean * Swing(t, .6f, .19f) * rest;
            // The chest is thrown from under the head: that nods towards the blow first, and is flung after it.
            case JointKind.Head: return (.34f * Lean * Swing(t, .5f, .2f) - .55f * Math.Abs(Lean) * Hump(since / .1f)) * rest + 2.4f * Sways(since, .14f);
            // Hands and what they hold stay behind, and then swing past.
            case JointKind.Arm:
                return along == 0 ? 0f : Force * (along switch { 1 => 11f, 2 => 15f, 3 => 11f, _ => 7f }) * Swing(t, .62f + .04f * along, .24f) * rest - (along == 4 ? 1f : 2.4f) * Sways(since, .05f + .06f * along);
            case JointKind.Loose: return Force * (10f + 2f * Math.Min(along, 3)) * Swing(t, .5f + .05f * Math.Min(along, 4), .32f) * rest - 1.8f * Sways(since, .12f + .05f * Math.Min(along, 4));
            case JointKind.Soft: return Force * 7f * Swing(t, .3f + .02f * along, .26f) * rest;
            default: return 0f;
        }
    }

    /// <summary>How far one joint turns about the body's height, with the blade.</summary>
    public float Turns(JointKind kind, float share, float since)
    {
        float t = since - Late(kind, 0), rest = Rests(since);
        return kind switch
        {
            JointKind.Root => .22f * Turn * Swing(t, .8f, .22f) * rest,
            JointKind.Spine => share * (.78f * Turn * Swing(t, .7f, .21f) * rest + 1.6f * Sways(since, .3f)),
            JointKind.Neck => -.12f * Turn * Swing(t, .6f, .2f) * rest,
            JointKind.Head => -.38f * Turn * Swing(t - .02f, .6f, .22f) * rest,       // the eyes stay with the enemy
            _ => 0f,
        };
    }

    /// <summary>How far the hips are thrown from the striker, and how far they sink: the feet stay, so the knees give.</summary>
    public (float Away, float Down) Hips(float since)
    {
        float rest = Rests(since), sways = Sways(since);
        float away = Force * Kind switch { BlowKind.Cut => .07f, BlowKind.Blunt => .10f, BlowKind.Stab => .11f, BlowKind.Shot => .06f, BlowKind.Force => .09f, _ => .05f };
        float down = Force * Kind switch { BlowKind.Blunt => .085f, BlowKind.Stab => .06f, BlowKind.Cut => .04f, _ => .03f };
        return ((away * Swing(since, .78f, .2f) + Step * Stepped(since, .0f, .19f, .66f, .28f)) * rest - .014f * sways, down * Math.Max(-.2f, Swing(since, .72f, .22f)) * rest + .008f * Math.Abs(sways));
    }

    // ---- The feet ----

    /// <summary>How far a step back goes.</summary>
    public float Step => Staggers ? .13f * Force : 0f;

    /// <summary>Where a foot is on its way from where it stood to where DD2 puts it (0 to 1), how far it steps back beyond that, and how
    /// high it is lifted. The hind one goes first and comes back last.</summary>
    /// <param name="far">From where it stood to where DD2 puts it.</param>
    public (float Way, float Away, float Up) Foot(bool hind, float since, float far)
    {
        if (since <= 0f) return (0f, 0f, 0f);
        if (!_walks || _dies) return (Smooth(since / .09f), 0f, 0f);
        var (goes, takes, comes, back) = hind ? (.01f, .125f, .80f, .15f) : (.10f, .13f, .66f, .15f);
        float up = Math.Min(.07f, .3f * Math.Max(0f, far - .03f)) + (Staggers ? .05f * Math.Min(1.3f, Force) : 0f);
        if (!Staggers) return (Smooth((since - goes) / takes), 0f, up * Hump((since - goes) / takes));
        return (Smooth((since - goes) / takes), Step * Stepped(since, goes, takes, comes, back), up * Hump((since - goes) / takes) + .03f * Hump((since - comes) / back));
    }

    private static float Stepped(float since, float goes, float takes, float comes, float back) => Smooth((since - goes) / takes) - Smooth((since - comes) / back);

    // ---- From how they stood to DD2's pose, and up again ----

    /// <summary>How far a joint has come from how it stood to DD2's pose of the hurt: limbs come after the trunk and go a little too far.
    /// Then they gather themselves, a good third of the way back.</summary>
    /// <param name="since">Since the touch.</param>
    /// <param name="stands">How long the weapon stays in the body.</param>
    public float Comes(JointKind kind, int along, float since, float stands)
    {
        float late = Late(kind, along), way = BlowRules.Gives(since < stands ? since : Math.Max(stands * .999f, since - late), stands);
        if (kind is JointKind.Arm or JointKind.Head or JointKind.Loose) way += .11f * Hump((since - stands - late - .05f) / .16f);
        if (_dies) return way;
        float back = kind switch { JointKind.Head => .46f, JointKind.Arm => .42f, _ => .38f };
        return way - back * Smooth((since - stands - late - Gathers) / Gathering);
    }
}
