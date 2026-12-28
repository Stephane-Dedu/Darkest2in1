using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>What a foe does with its turn.</summary>
public sealed class Dd1FoeDeed
{
    public Dd1FoeSkill Skill { get; internal set; }
    /// <summary>The skill's id in DD2, one of its <see cref="Dd1FoeSkill.Ways"/>.</summary>
    public string Id { get; internal set; }
    /// <summary>Everyone it strikes.</summary>
    public IReadOnlyList<uint> Targets { get; internal set; }
}

/// <summary>
/// One foe through one fight: its mind, what it has made up its mind to this turn, and the turn DD1 gives some at a round's
/// end, when a corpse lies there for them to raise. DD2 asks more than once in a turn what it may do; the answer stays the
/// same as long as it can still be done.
/// </summary>
public sealed class Dd1FoeInAction
{
    private readonly Dd1Mind _mind;
    private string _last;       // the skill of the turn it has been given at the round's end
    private bool _given, _done; // it has had that turn in this round; it has acted in this turn

    internal Dd1FoeInAction(Dd1Foe foe, Dd1Mind mind) => (Foe, _mind) = (foe, mind);

    public Dd1Foe Foe { get; }
    /// <summary>What it does this turn, once it has decided.</summary>
    public Dd1FoeDeed Deed { get; private set; }

    /// <summary>A new round.</summary>
    public void RoundStarts()
    {
        _given = false;
        _mind.RoundStarts();
    }

    /// <summary>The round is over for everybody else: whether it acts once more, at most once in a round.</summary>
    public bool TakesTheLastTurn(Dd1Fighter self, IReadOnlyList<Dd1Fighter> fighters)
    {
        if (_given || (_last = _mind.AtTheRoundsEnd(self, fighters.Where(f => !f.Fallen).ToList())) == null) return false;
        return _given = true;
    }

    /// <summary>Its turn has come.</summary>
    public void TurnStarts()
    {
        (Deed, _done) = (null, false);
        if (_last == null) _mind.Begin();
    }

    /// <summary>What it does now, or null when it lets the turn pass.</summary>
    /// <param name="fighters">Everyone in the fight, itself and the corpses too.</param>
    /// <param name="reach">Whom DD2 lets one of its skills reach at this moment, by the skill's id in DD2.</param>
    public Dd1FoeDeed Decide(IReadOnlyList<Dd1Fighter> fighters, Func<string, IReadOnlyCollection<uint>> reach, Rng rng)
    {
        if (_done) return Deed;
        if (Deed != null)
        {
            var still = new HashSet<uint>(Reached(Deed.Skill, fighters, reach).Select(f => f.Id));
            var left = Deed.Targets.Where(still.Contains).ToList();
            if (left.Count == Deed.Targets.Count) return Deed;
            Deed = left.Count == 0 ? null : new Dd1FoeDeed { Skill = Deed.Skill, Id = Deed.Id, Targets = left };
            if (Deed != null) return Deed;
        }
        var open = Foe.Skills.Where(s => _last != null ? s.Dd1.Id == _last : !_mind.KeepsForLast(s.Dd1.Id))
            .Select(s => (Skill: s, Targets: Reached(s, fighters, reach))).Where(s => s.Targets.Count > 0).ToList();
        // DD1's minds know nothing of dead heroes: they see the living, and them alone.
        var standing = fighters.Where(f => !f.Fallen).ToList();
        var ready = open.Select(s => (s.Skill, Targets: s.Targets.Where(t => !t.Fallen).ToList())).Where(s => s.Targets.Count > 0).ToList();
        if (ready.Count == 0) return Deed = AgainstTheFallen(open, rng);
        if (_mind.Choose(standing, ready.Select(s => (s.Skill.Dd1, (IReadOnlyList<Dd1Fighter>)s.Targets)).ToList(),
                skill => ready.First(s => s.Skill.Dd1 == skill).Skill.HarderOnTheMarked, rng) is not { } choice) return null;
        var (chosen, targets) = ready.First(s => s.Skill.Dd1 == choice.Skill);
        // A blow at everybody strikes those who lie there with the others.
        if (chosen.Dd1.AllTargets) targets = open.First(s => s.Skill == chosen).Targets;
        return Deed = new Dd1FoeDeed { Skill = chosen, Id = Way(chosen, rng), Targets = Struck(chosen.Dd1, choice.Target, targets, rng) };
    }

    // Nobody it could strike is alive: it clears the way to those behind.
    private static Dd1FoeDeed AgainstTheFallen(List<(Dd1FoeSkill Skill, List<Dd1Fighter> Targets)> open, Rng rng)
    {
        if (open.Where(s => s.Skill.Dd1.DamageMax > 0).ToList() is not { Count: > 0 } blows) return null;
        var (skill, bodies) = rng.Pick(blows);
        return new Dd1FoeDeed { Skill = skill, Id = Way(skill, rng), Targets = Struck(skill.Dd1, rng.Pick(bodies), bodies, rng) };
    }

    /// <summary>It has done it: nothing that happens now changes its mind any more.</summary>
    public void Acts() => _done = Deed != null;

    /// <summary>Its turn is over.</summary>
    public void TurnEnds()
    {
        if (_done) _mind.Used(Deed.Skill.Dd1.Id, atTheRoundsEnd: _last != null);
        (Deed, _done, _last) = (null, false, null);
    }

    private static List<Dd1Fighter> Reached(Dd1FoeSkill skill, IReadOnlyList<Dd1Fighter> fighters, Func<string, IReadOnlyCollection<uint>> reach)
    {
        var known = new HashSet<uint>(skill.Ways.SelectMany(w => reach(w.Id)));
        // DD2 draws the two such a skill may strike before anyone is asked. The mind has all of them to choose from, unless
        // one of the two draws every blow to himself.
        if (known.Count > 0 && !skill.Dd1.AllTargets && skill.Dd1.ExtraTargets > 0 && !fighters.Any(f => f.Taunting && known.Contains(f.Id)))
            known.UnionWith(fighters.Where(f => f.Hero && !f.Fallen && !f.Hidden && skill.Dd1.TargetRanks.Contains(f.Rank)).Select(f => f.Id));
        return fighters.Where(f => known.Contains(f.Id)).ToList();
    }

    private static List<uint> Struck(SkillShape skill, Dd1Fighter meant, List<Dd1Fighter> targets, Rng rng)
    {
        if (skill.AllTargets) return targets.Select(t => t.Id).ToList();
        var struck = new List<uint> { meant.Id };
        var others = targets.Where(t => t != meant).ToList();
        for (int i = 0; i < skill.ExtraTargets && others.Count > 0 && rng.NextDouble() < skill.ExtraTargetsChance; i++)
        {
            var another = rng.Pick(others);
            others.Remove(another);
            struck.Add(another.Id);
        }
        return struck;
    }

    private static string Way(Dd1FoeSkill skill, Rng rng)
    {
        double at = rng.NextDouble() * skill.Ways.Sum(w => w.Share);
        foreach (var (id, share) in skill.Ways)
            if ((at -= share) < 0) return id;
        return skill.Ways[skill.Ways.Count - 1].Id;
    }
}
