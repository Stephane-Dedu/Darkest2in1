using System;
using System.Collections.Generic;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Dd1;
using static DarkestDungeon3.Core.Presentation.Curves;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>How a blow meets a body. Thrown: something leaves the hand and flies there. Force: nothing is seen to touch them (a curse, a shout, light, what
/// comes out of the ground); DD2 draws that itself.</summary>
public enum BlowKind { None, Cut, Stab, Blunt, Shot, Thrown, Force }

/// <summary>What stays where a body was hit.</summary>
public enum MarkKind { Cut, Stab, Bruise, Hole, Burn, Blight }

/// <summary>What is seen of one skill.</summary>
public readonly struct Blow
{
    public readonly BlowKind Kind;
    /// <summary>What flies (a picture of data/blows), null for what does not.</summary>
    public readonly string Flies;
    /// <summary>How many of them, and how far apart they strike.</summary>
    public readonly int Count;
    public readonly float Apart;
    /// <summary>It is a fist, a foot or a claw, whatever they hold in their hands.</summary>
    public readonly bool Bare;
    /// <summary>What it leaves on a body, null for what its kind leaves.</summary>
    public readonly MarkKind[] Leaves;

    public Blow(BlowKind kind, string flies = null, int count = 1, float apart = 0f, bool bare = false, MarkKind[] leaves = null) =>
        (Kind, Flies, Count, Apart, Bare, Leaves) = (kind, flies, count, apart, bare, leaves);
}

/// <summary>
/// What is seen of a blow. DD2's strike has no way there: the click ends the hero's wind-up, and its first frame is the blow.
/// So the weapon gets a moment to arrive, or the ball to fly; the target stands untouched until then. At the touch both stand
/// still for a breath, and the body goes the way the weapon went. Every time is in seconds from DD2's first frame.
/// </summary>
public static class BlowRules
{
    /// <summary>How long a blade is under way.</summary>
    public const float Swing = .06f;
    /// <summary>How long a pistol takes to come down on its target. Then it fires.</summary>
    public const float Levels = .045f;
    /// <summary>How long a body takes to swing back.</summary>
    public const float Recovers = .42f;
    private const float Leaves = .05f, BallSpeed = 34f, ThrownSpeed = 25f;

    private static readonly Blow Cut = new(BlowKind.Cut), Stab = new(BlowKind.Stab), Blunt = new(BlowKind.Blunt), Ball = new(BlowKind.Shot, "ball"), Claws = new(BlowKind.Cut, bare: true),
        Fist = new(BlowKind.Blunt, bare: true), Knife = new(BlowKind.Thrown, "dagger"), Force = new(BlowKind.Force, leaves: Array.Empty<MarkKind>()), Hammer = new(BlowKind.Force, leaves: new[] { MarkKind.Bruise }),
        Light = new(BlowKind.Force, leaves: new[] { MarkKind.Burn }), Flask = new(BlowKind.Thrown, "flask", leaves: Array.Empty<MarkKind>()), Brand = new(BlowKind.Thrown, "brand", leaves: Array.Empty<MarkKind>());

    // DD2's skills against an enemy by their ordinary names. The Highwayman was the pilot (28 December 2026), the others followed two days later. Left out: what only marks, lures or prepares.
    private static readonly Dictionary<string, Blow> Skills = new(StringComparer.Ordinal)
    {
        ["hwm_wicked_slice"] = Cut, ["hwm_open_vein"] = Cut, ["hwm_double_cross"] = Cut, ["hwm_act_out_enemy"] = Cut,
        ["hwm_highway_robbery"] = Stab, ["hwm_duelists_advance"] = Stab, ["hwm_riposte"] = Stab,
        ["hwm_pistol_shot"] = Ball, ["hwm_double_tap"] = Ball, ["hwm_tracking_shot"] = Ball,
        ["hwm_point_blank_shot"] = new(BlowKind.Shot, "ball", 3, .16f), ["hwm_grapeshot_blast"] = new(BlowKind.Shot, "ball", 5, .34f),

        ["gr_pick_to_the_face"] = Stab, ["gr_lunge"] = Stab, ["gr_act_out_enemy"] = Stab,
        ["gr_thrown_dagger"] = Knife, ["gr_glint_in_the_dark"] = Knife, ["gr_flashing_daggers"] = new(BlowKind.Thrown, "dagger", 4, .26f), ["gr_pirouette"] = new(BlowKind.Thrown, "dagger", 4, .30f),
        ["gr_poison_dart"] = new(BlowKind.Thrown, "dart"),

        ["pd_incision"] = Cut, ["pd_act_out_enemy"] = Cut,
        ["pd_noxious_blast"] = Flask, ["pd_plague_grenade"] = Flask, ["pd_blinding_gas"] = Flask, ["pd_disorienting_blast"] = Flask, ["pd_magnesium_rain"] = Flask,

        ["maa_crush"] = Blunt, ["maa_rampart"] = Blunt, ["maa_hold_the_line"] = Blunt, ["maa_courageous_abandon"] = Blunt, ["maa_strategic_withdrawal"] = Blunt, ["maa_riposte"] = Blunt,
        ["maa_act_out_enemy"] = Blunt, ["maa_bellow"] = Force,

        ["hel_wicked_hack"] = Cut, ["hel_breakthrough"] = Cut, ["hel_bleed_out"] = Cut, ["hel_toe_to_toe"] = Cut, ["hel_howling_end"] = Cut, ["hel_act_out_enemy"] = Cut,
        ["hel_iron_swan"] = Stab, ["hel_if_it_bleeds"] = Stab, ["hel_barbaric_yawp"] = Force,

        ["lep_chop"] = Cut, ["lep_hew"] = Cut, ["lep_purge"] = Cut, ["lep_act_out_enemy"] = Cut, ["lep_intimidate"] = Blunt, ["lep_break"] = Blunt, ["lep_stagger"] = Blunt,

        ["occ_sacrificial_stab"] = Stab, ["occ_anamnesis"] = Stab, ["occ_act_out_enemy"] = Stab, ["occ_abyssal_artillery"] = Hammer, ["occ_daemons_pull"] = Hammer, ["occ_binding_shadows"] = Hammer,
        ["occ_the_burning_stars"] = Light, ["occ_weakening_curse"] = Force, ["occ_vulnerability_hex"] = Force, ["occ_withering_malediction"] = Force,

        ["run_searing_strike"] = Blunt, ["run_ransack"] = Blunt, ["run_act_out_enemy"] = Blunt, ["run_firefly"] = Brand, ["run_dragonfly"] = Brand,

        ["jes_razors_wit"] = Cut, ["jes_fade_to_black"] = Cut, ["jes_harvest"] = Cut, ["jes_slice_off"] = Cut, ["jes_finale"] = Cut, ["jes_act_out_enemy"] = Cut,

        ["ves_mace_bash"] = Blunt, ["ves_hand_of_light"] = Blunt, ["ves_act_out_enemy"] = Blunt, ["ves_judgement"] = Light, ["ves_illumination"] = Force,

        ["flg_punish"] = Cut, ["flg_exsanguinate"] = Cut, ["flg_act_out_enemy"] = Cut, ["flg_necrosis"] = Force, ["flg_rain_of_sorrows"] = new(BlowKind.Force, leaves: new[] { MarkKind.Cut }),

        ["cru_smite"] = Cut, ["cru_reap"] = Cut, ["cru_act_out_enemy"] = Cut, ["cru_stunning_blow"] = Blunt, ["cru_holy_lance"] = Stab, ["cru_zealous_accusation"] = Light,

        ["dul_thrust"] = Stab, ["dul_feint"] = Stab, ["dul_disengage"] = Stab, ["dul_fleche"] = Stab, ["dul_riposte"] = Stab, ["dul_act_out_enemy"] = Stab, ["dul_flick"] = Cut, ["dul_the_boot"] = Fist, ["dul_pistol"] = Ball,

        ["abm_manacles"] = Blunt, ["abm_cuff"] = Blunt, ["abm_act_out_enemy"] = Blunt, ["abm_beasts_bile"] = Force, ["abm_spit"] = Force,
        ["abm_rake"] = Claws, ["abm_maul"] = Claws, ["abm_act_out_enemy_beast"] = Claws, ["abm_rage"] = Fist, ["abm_slam"] = Fist, ["abm_howl"] = Force,

        ["bh_collect_bounty"] = Cut, ["bh_finish_him"] = Cut, ["bh_uppercut"] = Fist, ["bh_hurlbat"] = new(BlowKind.Thrown, "hatchet", leaves: new[] { MarkKind.Cut }), ["bh_come_hither"] = new(BlowKind.Thrown, "hook"),
        ["bh_flashbang"] = new(BlowKind.Thrown, "bomb", leaves: Array.Empty<MarkKind>()),
    };

    public static IEnumerable<KeyValuePair<string, Blow>> All => Skills;

    /// <summary>What is seen of a skill, whatever its path and training. Kind None for what is not shown this way. A skill of our own is seen as the one whose
    /// gesture it borrows (Sir Vilhelm's, from the Crusader); the Shieldbreaker has only her spear.</summary>
    public static Blow Of(string skillId)
    {
        if (Dd1SkillToDd2.BaseOf(skillId) is { } borrowed)
        {
            var seen = Of(borrowed);
            return seen.Kind != BlowKind.None && Dd1SkillToDd2.Dd1SkillOf(skillId, RecruitClasses.Shieldbreaker) != null ? Stab : seen;
        }
        for (string id = skillId; !string.IsNullOrEmpty(id);)
        {
            if (Skills.TryGetValue(id, out var blow)) return blow;
            int tail = id.LastIndexOf('_');
            // "_u" is DD2's mastered version, "_p1" to "_p3" those of the paths.
            if (tail < 0 || !(id.Length - tail == 2 && id[tail + 1] == 'u' || id.Length - tail == 3 && id[tail + 1] == 'p')) return default;
            id = id.Substring(0, tail);
        }
        return default;
    }

    public static BlowKind KindOf(string skillId) => Of(skillId).Kind;

    /// <summary>Something is under way to them.</summary>
    public static bool Flies(BlowKind kind) => kind is BlowKind.Shot or BlowKind.Thrown;

    /// <summary>What misses them and sticks in the wall, or takes a chip out of it.</summary>
    public static bool Scars(string flies) => flies is "ball" or "dagger" or "dart" or "hatchet";

    /// <summary>How what is thrown is seen, larger than life: how high its picture is (a man is 1.9 tall), how many times as long, how fast it turns over (degrees a second, then it is
    /// square), and whether it is a light of its own.</summary>
    public static (float Size, float Long, float Turns, bool Glows) Looks(string flies) => flies switch
    {
        "dagger" => (.095f, 4f, 0f, false), "dart" => (.062f, 4f, 0f, false), "hook" => (.17f, 2f, 0f, false), "brand" => (.18f, 2f, 0f, true),
        "hatchet" => (.36f, 0f, 1500f, false), "bomb" => (.23f, 0f, 620f, false), _ => (.27f, 0f, 780f, false),
    };

    private static readonly string[] Weapons = { "blade", "sword", "rapier", "dagger", "knife", "pickaxe", "glaive", "sickle", "mace", "shield", "poker", "spear", "axe", "hook", "flail", "shackles" };

    /// <summary>Whether a mesh of DD2's heroes is something they strike with. A pistol, a bottle, a book, a banner and what hangs on them is not.</summary>
    public static bool IsWeapon(string mesh) => Names(mesh, Weapons, mesh?.IndexOf("_wpn_", StringComparison.OrdinalIgnoreCase) ?? -1);

    private static readonly string[] Hands = { "_Wrist", "_Hand_", "_Finger_" }, Feet = { "_Ankle", "_Ball", "_Toe", "_Foot" };

    /// <summary>Whether a bone of DD2's heroes is one of a hand, or of a foot.</summary>
    public static bool IsLimb(string bone, bool hands = false) => Names(bone, Hands) || !hands && Names(bone, Feet);

    private static bool Names(string whole, string[] parts, int from = 0)
    {
        if (whole == null || from < 0) return false;
        foreach (string part in parts)
            if (whole.IndexOf(part, from, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    /// <summary>How long a ball flies, or what is thrown: the longer the farther it goes, but never so long that the fight waits for it.</summary>
    public static float Flies(float distance, BlowKind kind = BlowKind.Shot) =>
        Math.Max(.05f, Math.Min(kind == BlowKind.Thrown ? .14f : .12f, distance / (kind == BlowKind.Thrown ? ThrownSpeed : BallSpeed)));

    private static readonly (BlowKind Kind, string[] Words)[] Monsters =
    {
        (BlowKind.Shot, new[] { "shot", "crossbow", "cannon", "blunderbuss", "bolt", "arrow", "volley" }),
        (BlowKind.Blunt, new[] { "club", "cudgel", "smack", "bash", "crush", "pound", "slam", "slap", "backhand", "tenderize", "ball_and_chain", "bull_rush", "shamble", "anchor", "fist", "toss", "head_butt", "stomp" }),
        (BlowKind.Stab, new[] { "stab", "jab", "spear", "impale", "thrust", "bite", "peck", "harpoon", "pincer", "sting", "goring", "the_pinch", "pierce", "skewer" }),
        (BlowKind.Cut, new[] { "claw", "axe", "slice", "swipe", "rend", "cutlass", "sword", "whip", "cut", "chomp", "munch", "nibble", "obliterate", "devour", "slash", "cleave", "melee", "rabid_rush", "weaken_prey" }),
    };

    /// <summary>How a monster's skill strikes, by what DD1 calls it. Spores, curses and screams have no edge: they only shove.</summary>
    public static BlowKind OfMonster(string skill)
    {
        if (!string.IsNullOrEmpty(skill))
            foreach (var (kind, words) in Monsters)
                foreach (string word in words)
                    if (skill.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0) return kind;
        return BlowKind.Force;
    }

    /// <summary>When a blow is there, where nobody looks how far it has to go.</summary>
    public static float Reaches(BlowKind kind) => kind == BlowKind.Shot ? Levels + .08f : kind == BlowKind.Thrown ? Levels + .11f : Swing;

    /// <summary>How long both stand still at the touch.</summary>
    public static float Stands(BlowKind kind, bool crit, bool kill) =>
        (kind switch { BlowKind.Shot => .035f, BlowKind.Thrown => .045f, BlowKind.Force => .05f, _ => .07f }) * (crit || kill ? 1.7f : 1f);

    private const float Through = .07f, Dent = .18f;

    /// <summary>How far the striker has come from winding up to the pose of the blow. A blade speeds up until it meets the body, rests in
    /// it and goes through; one that meets nobody is not stopped. A pistol comes to bear, an arm throws, a hand is raised to curse.</summary>
    /// <param name="meets">The part of the way on which the blade is in the body.</param>
    public static float Strikes(BlowKind kind, float clock, float arrives, float stands, bool lands, float meets = .8f)
    {
        if (clock <= 0f) return 0f;
        if (Flies(kind) || kind == BlowKind.Force) return Out(clock / Levels);
        if (!lands) return clock >= arrives ? 1f : Rush(clock / arrives);
        if (clock < arrives) return meets * Rush(clock / arrives);
        return clock < arrives + stands ? meets : meets + (1f - meets) * Out((clock - arrives - stands) / Through);
    }

    /// <summary>How much of a step into the blow is seen: it is there with the blade, stays while that is in the body, and is taken back.</summary>
    public static float Steps(float clock, float arrives, float stands)
    {
        if (clock <= 0f) return 0f;
        if (clock < arrives) return Rush(clock / arrives);
        float t = Math.Min(1f, Math.Max(0f, clock - arrives - stands) / .34f);
        return 1f - t * t * (3f - 2f * t);
    }

    /// <summary>How far whoever is struck has come from how they stood to DD2's pose of the hurt, this long after the touch: they give a
    /// little, stand still with the weapon in them, and then go.</summary>
    public static float Gives(float since, float stands) =>
        since < 0f ? 0f : since < stands ? Dent : Dent + (1f - Dent) * Out((since - stands) / Through);

    /// <summary>The shudder of a body with a weapon in it, from -1 to 1.</summary>
    public static float Shudders(float since, float stands) =>
        since <= 0f || since >= stands ? 0f : (float)Math.Sin(since * 210f) * (1f - .5f * since / stands);

    private static float Rush(float t) => (float)Math.Pow(Math.Max(0f, Math.Min(1f, t)), 1.7);

    /// <summary>How far a body is thrown (in units, a man is 1.9 tall) and how far it leans.</summary>
    /// <param name="share">The part of its whole life that the blow took.</param>
    public static (float Units, float Degrees) Throw(BlowKind kind, float share, bool crit, bool blocked)
    {
        if (kind == BlowKind.None) return (0f, 0f);
        float weight = kind switch { BlowKind.Blunt => 1.35f, BlowKind.Stab => .8f, BlowKind.Shot => .9f, BlowKind.Thrown => .7f, BlowKind.Force => .8f, _ => 1f } * (crit ? 1.35f : 1f) * (blocked ? .45f : 1f);
        float hard = Math.Max(0f, Math.Min(1f, share / .5f));
        return ((.09f + .20f * hard) * weight, (3.5f + 8.5f * hard) * weight);
    }

    private const float Man = 1.9f;

    /// <summary>The same for a boss. A good blow takes a tenth of his life and no more: measured like a man he hardly stirred, while DD2's camera had gone in to show
    /// just that. He leans less than a man does, for there is more of him to lean, and not even the hardest blow throws him over.</summary>
    /// <param name="tall">How tall he is, in units.</param>
    /// <returns>How far he is thrown, in parts of his own height, and how far he leans.</returns>
    public static (float Heights, float Degrees) ThrowBoss(BlowKind kind, float share, bool crit, bool blocked, float tall)
    {
        const float farthest = .2f, steepest = 12f;
        var (units, degrees) = Throw(kind, Math.Min(.5f, share * 3f), crit, blocked);
        float large = Math.Max(0f, Math.Min(1f, (tall / Man - 1f) / .35f));
        return (farthest * (float)Math.Tanh(units * 1.2f / Math.Max(1f, tall) / farthest), steepest * (float)Math.Tanh(degrees * (.85f - .2f * large) / steepest));
    }

    /// <summary>How much of the throw is seen this long after the touch: at once out, then home, a little past it, and still.</summary>
    public static float Thrown(float since)
    {
        if (since <= 0f || since >= Leaves + Recovers) return 0f;
        if (since < Leaves) { float up = since / Leaves; return up * (2f - up); }
        float t = (since - Leaves) / Recovers;
        return (float)(Math.Cos(t * Math.PI * 1.5) * Math.Pow(1f - t, 1.6));
    }

    /// <summary>A sidestep: how long the leap takes, how long they stay out there, and how long the way back is.</summary>
    public const float Leaps = .085f, Aside = .20f, Returns = .36f;
    /// <summary>When a sidestep is over.</summary>
    public const float SidestepEnds = Leaps + Aside + Returns;

    /// <summary>How far whoever is missed has stepped out of the line, towards the player (from 0 to 1): a leap, a moment there, and back.</summary>
    public static float Sidesteps(float since)
    {
        if (since <= 0f || since >= SidestepEnds) return 0f;
        if (since < Leaps) return Out(since / Leaps);
        float t = Math.Max(0f, since - Leaps - Aside) / Returns;
        return 1f - t * t * (3f - 2f * t);
    }

    /// <summary>How wide that step is (in units, a man is 1.9 tall). What is large moves less.</summary>
    public static float Sidestep(float tall) => .62f * Math.Max(.35f, Math.Min(1f, 2.1f / Math.Max(.1f, tall)));

    /// <summary>What a blow leaves on a body.</summary>
    /// <param name="hurts">It cost them life. What only shoves or blinds leaves no wound.</param>
    public static IEnumerable<MarkKind> Marks(Blow blow, bool burns, bool blights, bool hurts = true)
    {
        if (blow.Kind == BlowKind.None) yield break;
        if (burns) yield return MarkKind.Burn;
        if (blights) yield return MarkKind.Blight;
        if (!hurts) yield break;
        if (blow.Leaves == null)
            yield return blow.Kind switch { BlowKind.Cut => MarkKind.Cut, BlowKind.Stab or BlowKind.Thrown => MarkKind.Stab, BlowKind.Shot => MarkKind.Hole, _ => MarkKind.Bruise };
        else
            foreach (var mark in blow.Leaves)
                if (!(burns && mark == MarkKind.Burn) && !(blights && mark == MarkKind.Blight)) yield return mark;
    }

    /// <summary>How large a mark is (long, wide) on a body this tall. A deep wound gapes.</summary>
    public static (float Long, float Wide) Size(MarkKind mark, float share, bool crit)
    {
        float deep = 1f + .5f * Math.Max(0f, Math.Min(1f, share / .5f)) + (crit ? .25f : 0f);
        return mark switch
        {
            MarkKind.Cut => (.48f * deep, .20f * deep), MarkKind.Stab => (.29f * deep, .20f * deep), MarkKind.Hole => (.25f * deep, .25f * deep),
            MarkKind.Bruise => (.42f * deep, .33f * deep), MarkKind.Burn => (.62f * deep, .62f * deep), _ => (.56f * deep, .56f * deep),
        };
    }

    /// <summary>How many marks a body keeps: with more, the oldest goes.</summary>
    public const int Most = 9;
}
