using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>What a DD1 monster knows of one fighter when it makes up its mind.</summary>
public sealed class Dd1Fighter
{
    public uint Id;
    public bool Hero;
    /// <summary>DD1's class of a hero ("jester") or family of a monster ("swinetaur", "corpse", "corpse_large").</summary>
    public string Class = "";
    /// <summary>Where it stands, 1 in front, and how many ranks it takes.</summary>
    public int Rank = 1, Size = 1;
    /// <summary>The share of its life it has left.</summary>
    public float Life = 1f;
    /// <summary>Stress in DD1's points.</summary>
    public float Stress;
    public bool Marked, Stunned, Guarded, Guarding, Hidden, Taunting, Afflicted, Virtuous, AtDeathsDoor;
    /// <summary>A hero whom a song has taken. DD1 leads them over to the monsters while it lasts, where they take up a rank.</summary>
    public bool Enthralled;
    /// <summary>A hero in a rank somebody has aimed at.</summary>
    public bool Aimed;
    /// <summary>A pot with nobody in it.</summary>
    public bool CanHold;
    /// <summary>Somebody's blow hurt it in the turn that has just passed.</summary>
    public bool JustHurt;
    /// <summary>A hero's body. DD1 leaves none; DD2 lets it lie for some rounds, and it takes up its rank.</summary>
    public bool Fallen;
    /// <summary>Its resistance to one of DD1's kinds of harm ("bleed", "poison", "stun", "move", "disease").</summary>
    public Func<string, float> Resists = _ => 0f;

    public bool Corpse => !Hero && Class.StartsWith("corpse", StringComparison.Ordinal);
}

/// <summary>When DD1 asks whether a monster acts besides the turns of its speed: before anybody else in a round, after
/// somebody's turn, after the last of a round.</summary>
public enum Dd1Moment { RoundStarts, TurnOver, RoundOver }

/// <summary>A turn DD1 gives a monster besides those of its speed.</summary>
public sealed class Dd1ExtraTurn
{
    /// <summary>The number of the wish it comes from.</summary>
    internal int Wish;
    /// <summary>It may have it again in the same round: whenever its friend is hurt, not just once at the end.</summary>
    public bool Again { get; internal set; }
    /// <summary>The one skill it is for, or empty: as it likes.</summary>
    public string Skill { get; internal set; }
}

/// <summary>
/// How a DD1 monster chooses (raid/ai/*.monster_brains.json). It weighs its skills by what it wishes for in this moment: a
/// stun while somebody still stands, the mark on its first turn, a heal for a badly hurt friend. It then weighs whom the
/// skill can reach in the same way: the marked, the most stressed, the one who bleeds easiest. Both are drawn by weight.
/// </summary>
public sealed class Dd1Brain
{
    private readonly List<JObject> _skills, _targets, _bonus;

    public string Id { get; }
    /// <summary>How many of its own turns a skill has to rest once it was used.</summary>
    public IReadOnlyDictionary<string, int> Rests { get; }
    /// <summary>The skills it uses in its extra turns alone (<see cref="Extra"/>).</summary>
    public IReadOnlyCollection<string> Kept { get; }

    private Dd1Brain(JObject brain)
    {
        Id = (string)brain["id"];
        _skills = Wishes(brain, "skill_selection_desires");
        _targets = Wishes(brain, "target_selection_desires");
        _bonus = Wishes(brain, "bonus_initiative_desires");
        Rests = (brain["skill_cooldowns"] as JArray ?? new JArray()).Where(c => (string)c["combat_skill_id"] != null)
            .GroupBy(c => (string)c["combat_skill_id"]).ToDictionary(g => g.Key, g => (int?)g.First()["amount"] ?? 0);
        var wished = new HashSet<string>(_skills.Where(w => Flag(w, "is_valid_when_corpse_enabled", true)).Select(w => (string)w["combat_skill_id"]).Where(s => s != null));
        Kept = new HashSet<string>(_bonus.Select(w => (string)w["combat_skill_id_override"]).Where(s => !string.IsNullOrEmpty(s) && !wished.Contains(s)));
    }

    // One flat object each: its sort stands beside its numbers.
    private static List<JObject> Wishes(JObject brain, string kind) => (brain[kind] as JArray ?? new JArray()).OfType<JObject>().Select(w =>
    {
        var wish = new JObject(w["data"] as JObject ?? new JObject());
        if (kind == "bonus_initiative_desires" && wish["ally_actor_class_count"] is JObject deeper) wish.Merge(deeper);
        wish["type"] = w["type"];
        return wish;
    }).ToList();

    /// <summary>All of DD1's brains by id ("skeleton_bearer_A").</summary>
    public static Dictionary<string, Dd1Brain> Load(Dd1Install dd1)
    {
        var brains = new Dictionary<string, Dd1Brain>();
        string folder = dd1.PathOf("raid", "ai");
        if (Directory.Exists(folder))
            foreach (string file in Directory.GetFiles(folder, "*.monster_brains.json").OrderBy(f => f, StringComparer.Ordinal))
                foreach (var brain in (JObject.Parse(File.ReadAllText(file))["monster_brains"] as JArray ?? new JArray()).OfType<JObject>())
                    if ((string)brain["id"] is { } id && !brains.ContainsKey(id)) brains[id] = new Dd1Brain(brain);
        return brains;
    }

    /// <summary>The skill it uses now.</summary>
    /// <param name="fighters">Everyone in the fight, itself and the corpses of its own side too.</param>
    /// <param name="usable">Those of its skills that reach somebody and need no rest.</param>
    /// <param name="turn">Its first, second, … turn in this fight.</param>
    /// <param name="opens">Whether it is its first in this round.</param>
    public SkillShape Skill(IReadOnlyList<Dd1Fighter> fighters, IReadOnlyList<SkillShape> usable, Func<SkillShape, bool> harderOnTheMarked, int turn, bool opens, Rng rng)
    {
        var now = _skills.Where(w => Holds(w, fighters) && turn >= Whole(w, "performing_turn_min", 0) && (opens || !Flag(w, "first_initiative_only", false))).ToList();
        var weights = usable.Select(skill => now.Where(w => Wants(w, skill, fighters, harderOnTheMarked, turn)).Sum(w => Chance(w, turn))).ToList();
        int chosen = Draw(weights, rng);
        return chosen < 0 ? null : usable[chosen];
    }

    /// <summary>Whom of those the skill can reach it is meant for.</summary>
    public Dd1Fighter Target(SkillShape skill, IReadOnlyList<Dd1Fighter> reachable, Rng rng)
    {
        var wishes = _targets.Where(w => Flag(w, skill.Friendly ? "is_friendly_target_desire" : "is_enemy_target_desire", true)
            && ((string)w["specific_combat_skill_id"] is not { Length: > 0 } only || only == skill.Id)).ToList();
        // A wish that decides alone: nobody else counts once it has found someone.
        foreach (var wish in wishes.Where(w => Flag(w, "is_exclusive_desire", false)))
            if (Liked(wish, reachable).ToList() is { Count: > 0 } only) return rng.Pick(only);
        var weights = reachable.Select(_ => 0f).ToList();
        foreach (var wish in wishes)
            foreach (var one in Liked(wish, reachable))
                weights[Index(reachable, one)] += Chance(wish);
        int chosen = Draw(weights, rng);
        return chosen < 0 ? null : reachable[chosen];
    }

    /// <summary>The turn it gets at this moment besides those of its speed, or null.</summary>
    /// <param name="skill">The skill of the turn that has just passed, when it was a monster's.</param>
    /// <param name="had">The wishes DD1 has granted it in this round for good.</param>
    /// <param name="ready">Whether a skill needs no rest.</param>
    public Dd1ExtraTurn Extra(Dd1Moment moment, Dd1Fighter self, IReadOnlyList<Dd1Fighter> fighters, string skill, ICollection<int> had, Func<string, bool> ready)
    {
        string when = moment switch { Dd1Moment.RoundStarts => "is_round_start", Dd1Moment.TurnOver => "is_round_in_progress", _ => "is_round_finish" };
        for (int i = 0; i < _bonus.Count; i++)
        {
            var w = _bonus[i];
            string only = (string)w["combat_skill_id_override"] ?? "";
            if (had.Contains(i) || !Flag(w, when, false) || self.Stunned && Flag(w, "ignore_if_stun", false)) continue;
            if (Earned(w, self, fighters, skill) && Holds(w, fighters) && (only == "" || ready(only)))
                return new Dd1ExtraTurn { Wish = i, Skill = only, Again = Flag(w, "is_round_in_progress", false) };
        }
        return null;
    }

    // What DD1 rewards with a turn.
    private static bool Earned(JObject w, Dd1Fighter self, IReadOnlyList<Dd1Fighter> fighters, string skill)
    {
        string friend = (string)w["ally_base_class_id"];
        switch ((string)w["type"])
        {
            case "guaranteed": return true;
            case "ally_last_damaged": return fighters.Any(f => !f.Hero && f.Class == friend && f.JustHurt);
            case "last_skill": return skill != null && skill == (string)w["last_combat_skill_id"];
            case "hp_ratio_threshold": return self.Life <= ((float?)w["health_ratio_threshold"] ?? 0f) == Flag(w, "is_under_threshold", true);
            case "ally_actor_class_count":
                int count = fighters.Count(f => !f.Hero && f.Class == friend);
                return count >= Whole(w, "ally_count_min", 1) && count <= Whole(w, "ally_count_max", int.MaxValue);
            default: return false;
        }
    }

    // What has to be true of the fight for a wish to count at all.
    private static bool Holds(JObject w, IReadOnlyList<Dd1Fighter> fighters)
    {
        int Heroes(Func<Dd1Fighter, bool> which) => fighters.Count(f => f.Hero && !f.Enthralled && which(f));
        int guarded = fighters.Count(f => !f.Hero && !f.Corpse && f.Guarded), taken = fighters.Count(f => f.Hero && f.Enthralled);
        int ranks = fighters.Where(f => !f.Hero && !f.Corpse).Sum(f => f.Size) + taken;
        return Within(w, "marked_heroes", Heroes(f => f.Marked)) && Within(w, "non_marked_heroes", Heroes(f => !f.Marked))
            && Within(w, "virtued_heroes", Heroes(f => f.Virtuous)) && Within(w, "non_stunned_heroes", Heroes(f => !f.Stunned))
            && Within(w, "guarded_monsters", guarded) && Within(w, "monsters_size", ranks)
            && Within(w, "monsters", fighters.Count(f => !f.Hero && !f.Corpse)) && Within(w, "heroes", Heroes(_ => true))
            && Within(w, "non_deaths_door_heroes", Heroes(f => !f.AtDeathsDoor)) && Within(w, "control_count", taken)
            && ranks <= Whole(w, "monsters_size_limit", int.MaxValue)
            // DD1 keeps such a wish for players who have switched corpses off.
            && Flag(w, "is_valid_when_corpse_enabled", true);
    }

    private static bool Wants(JObject w, SkillShape skill, IReadOnlyList<Dd1Fighter> fighters, Func<SkillShape, bool> harderOnTheMarked, int turn)
    {
        bool named = (string)w["combat_skill_id"] == skill.Id;
        bool Lives(JToken family) => fighters.Any(f => !f.Hero && !f.Corpse && f.Class == (string)family);
        return (string)w["type"] switch
        {
            "specific_skill" or "stun_skill" => named && (w["hp_ratio_threshold"] is not { } hurt || fighters.Any(f => !f.Hero && !f.Corpse && f.Life <= (float)hurt)),
            "performing_turn_skill" => named && Whole(w, "performing_turn", 0) == turn,
            "ally_alive_skill" => named && Lives(w["ally_base_class_id"]),
            "ally_dead_skill" => named && !Lives(w["ally_base_class_id"]),
            "heal_skill" => skill.HealMax > 0 && fighters.Any(f => !f.Hero && !f.Corpse && f.Life <= ((float?)w["hp_ratio_threshold"] ?? 1f)),
            "effect_key_status_skill" => (string)w["effect_key_status"] == "tagged" && harderOnTheMarked(skill)
                && fighters.Any(f => f.Hero && f.Marked && skill.TargetRanks.Contains(f.Rank)),
            "random_skill" => true,
            // Its friend can hold a hero and holds none: a wish for the skill that puts one there, while there is somebody to put.
            "fill_ally_captor_empty_skill" => skill.Captures && fighters.Any(f => f.CanHold)
                && (Flag(w, "can_target_last_hero", true) || fighters.Count(f => f.Hero && !f.Fallen) > 1)
                && fighters.Any(f => f.Hero && !f.Fallen && (Flag(w, "can_target_deaths_door", true) || !f.AtDeathsDoor)),
            _ => false,
        };
    }

    // Those of the reachable a wish for a target speaks of.
    private static IEnumerable<Dd1Fighter> Liked(JObject w, IReadOnlyList<Dd1Fighter> reachable)
    {
        bool most = Flag(w, "is_greater_comparison", false);
        var open = reachable.Where(f => (Flag(w, "can_target_stunned", true) || !f.Stunned) && (Flag(w, "can_target_afflicted", true) || !f.Afflicted)
            && (Flag(w, "can_target_virtued", true) || !f.Virtuous) && (Flag(w, "can_target_not_overstressed", true) || f.Afflicted || f.Virtuous)
            && (Flag(w, "can_target_deaths_door", true) || !f.AtDeathsDoor)).ToList();
        IEnumerable<Dd1Fighter> Best(Func<Dd1Fighter, float> of) =>
            open.Count == 0 || reachable.Count == 1 && !Flag(w, "can_target_last_hero", true) ? Enumerable.Empty<Dd1Fighter>()
            : new[] { (most ? open.OrderByDescending(of) : open.OrderBy(of)).First() };
        switch ((string)w["type"])
        {
            case "random_target": return reachable.Where(f => Same(w, "is_guarded", f.Guarded) && Same(w, "is_guarding", f.Guarding));
            case "marked_target": return reachable.Where(f => f.Marked);
            case "rank_target": return reachable.Where(f => f.Aimed);
            case "fill_ally_captor_empty_target": return open;
            case "stunned_target": return reachable.Where(f => f.Stunned);
            case "resistance_target": string kind = (string)w["resistance_type_id"]; return Best(f => f.Resists(kind));
            case "stress_target": return Best(f => f.Stress);
            case "health_target": return Best(f => f.Life);
            case "ally_class_target": return reachable.Where(f => f.Class == (string)w["ally_base_class_id"]);
            default: return Enumerable.Empty<Dd1Fighter>();
        }
    }

    // DD1 forbids with a large negative weight. Where nothing is left to wish for, it is all the same to the monster.
    private static int Draw(IReadOnlyList<float> weights, Rng rng)
    {
        if (weights.Count == 0) return -1;
        double all = weights.Sum(w => (double)Math.Max(0f, w));
        if (all <= 0)
        {
            var free = Enumerable.Range(0, weights.Count).Where(i => weights[i] >= 0).ToList();
            return free.Count > 0 ? rng.Pick(free) : rng.Next(weights.Count);
        }
        double at = rng.NextDouble() * all;
        int last = -1;
        for (int i = 0; i < weights.Count; i++)
        {
            if (weights[i] <= 0) continue;
            last = i;
            if ((at -= weights[i]) < 0) return i;
        }
        return last;
    }

    private static int Index(IReadOnlyList<Dd1Fighter> all, Dd1Fighter one)
    {
        for (int i = 0; i < all.Count; i++) if (ReferenceEquals(all[i], one)) return i;
        return -1;
    }

    private static float Chance(JObject w) => (float?)w["base_chance"] ?? 0f;
    // Some wishes grow with every turn it has had (the white cell's to be rid of the party).
    private static float Chance(JObject w, int turn) => Chance(w) + ((float?)w["per_round_chance"] ?? 0f) * (turn - 1);
    private static int Whole(JObject w, string key, int otherwise) => (int?)w[key] ?? otherwise;
    private static bool Flag(JObject w, string key, bool otherwise) => (bool?)w[key] ?? otherwise;
    private static bool Same(JObject w, string key, bool value) => (bool?)w[key] is not { } asked || asked == value;
    private static bool Within(JObject w, string key, int count) => count >= Whole(w, key + "_min", int.MinValue) && count <= Whole(w, key + "_max", int.MaxValue);
}

/// <summary>One DD1 monster's mind through one fight: how often it has acted and which of its skills rest.</summary>
public sealed class Dd1Mind
{
    private readonly Dd1Brain _brain;
    private readonly Dictionary<string, int> _readyAt = new();
    private int _turn, _ofRound;

    public Dd1Mind(Dd1Brain brain) => _brain = brain;

    /// <summary>A new round.</summary>
    public void RoundStarts() => _ofRound = 0;

    /// <summary>Its turn has come.</summary>
    public void Begin()
    {
        _turn++;
        _ofRound++;
    }

    /// <summary>Whether a skill needs no rest.</summary>
    public bool Ready(string skill) => !_readyAt.TryGetValue(skill, out int turn) || _turn >= turn;

    /// <summary>It has used a skill, which now rests for as many of its turns as DD1 says.</summary>
    /// <param name="extra">In a turn it had besides its own: its next turn is already rest.</param>
    public void Used(string skill, bool extra = false)
    {
        if (_brain != null && _brain.Rests.TryGetValue(skill, out int rest) && rest > 0) _readyAt[skill] = _turn + rest + (extra ? 0 : 1);
    }

    /// <summary>What it does now and to whom: the skill, and the fighter it is meant for.</summary>
    /// <param name="reach">Whom each of its skills can reach at this moment.</param>
    public (SkillShape Skill, Dd1Fighter Target)? Choose(IReadOnlyList<Dd1Fighter> fighters, IReadOnlyList<(SkillShape Skill, IReadOnlyList<Dd1Fighter> Targets)> reach,
        Func<SkillShape, bool> harderOnTheMarked, Rng rng)
    {
        var usable = reach.Where(r => r.Targets.Count > 0).ToList();
        var rested = usable.Where(r => Ready(r.Skill.Id)).ToList();
        if (rested.Count > 0) usable = rested;   // better a skill that should rest than none
        if (usable.Count == 0) return null;
        var skill = _brain?.Skill(fighters, usable.Select(r => r.Skill).ToList(), harderOnTheMarked, Math.Max(1, _turn), _ofRound <= 1, rng) ?? rng.Pick(usable).Skill;
        var targets = usable.First(r => r.Skill == skill).Targets;
        return (skill, _brain?.Target(skill, targets, rng) ?? rng.Pick(targets));
    }

    /// <summary>The turn it gets at this moment besides its own, or null.</summary>
    public Dd1ExtraTurn Extra(Dd1Moment moment, Dd1Fighter self, IReadOnlyList<Dd1Fighter> fighters, string lastSkill, ICollection<int> had) =>
        _brain?.Extra(moment, self, fighters, lastSkill, had, Ready);

    /// <summary>Whether it keeps a skill for such turns.</summary>
    public bool Keeps(string skill) => _brain?.Kept.Contains(skill) == true;
}
