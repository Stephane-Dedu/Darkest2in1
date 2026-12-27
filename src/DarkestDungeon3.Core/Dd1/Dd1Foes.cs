using System;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Expedition;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>DD1's monsters as foes of DD2's fights. Each is made when it is first asked for and kept.</summary>
public sealed class Dd1Foes
{
    private readonly Dd1Install _dd1;
    private readonly Dd1FoeBodies _bodies;
    private readonly Func<string, DarkestRecord> _effects;
    private readonly Func<string, Dd1Buff> _buffs;
    private readonly Func<string, string, string> _dd2;
    private readonly Dd1Lore _lore;
    private readonly IReadOnlyDictionary<string, Dd1Brain> _brains;
    private readonly Dictionary<string, Dd1Foe> _made = new(), _byClass = new();

    /// <param name="effects">DD1's effects by name.</param>
    /// <param name="buffs">DD1's buffs by id.</param>
    /// <param name="dd2">DD2's own text of an entry by its sort and id, or null.</param>
    /// <param name="lore">DD1's names, or null.</param>
    /// <param name="brains">DD1's monster brains (<see cref="Dd1Brain.Load"/>).</param>
    public Dd1Foes(Dd1Install dd1, Dd1FoeBodies bodies, Func<string, DarkestRecord> effects, Func<string, Dd1Buff> buffs, Func<string, string, string> dd2,
        Dd1Lore lore, IReadOnlyDictionary<string, Dd1Brain> brains)
        => (_dd1, _bodies, _effects, _buffs, _dd2, _lore, _brains) = (dd1, bodies, effects, buffs, dd2, lore, brains);

    /// <summary>The DD2 class a DD1 monster fights as: one of its own, DD2's where DD2 has the same monster, or null.</summary>
    public string ClassOf(string monster)
    {
        var (family, tier) = Dd1Bestiary.Split(monster);
        family = _bodies.Family(family);
        return _bodies.Of(family) is not { } body ? null : body.AsItIs ? body.Of : Dd1Foe.IdOf(family + "_" + tier);
    }

    /// <summary>The body a DD1 monster has in DD2, or null.</summary>
    public Dd1FoeBody BodyOf(string monster) => _bodies.Of(_bodies.Family(Dd1Bestiary.Split(monster).Family));

    /// <summary>The foe a DD1 monster ("skeleton_common_A") becomes, or null when it has no body or is DD2's own.</summary>
    public Dd1Foe Of(string monster)
    {
        if (monster == null) return null;
        if (_made.TryGetValue(monster, out var foe)) return foe;
        var (family, tier) = Dd1Bestiary.Split(monster);
        family = _bodies.Family(family);
        if (_bodies.Of(family) is { AsItIs: false } body && Dd1EnemyKit.Read(_dd1, family, tier) is { } kit)
            foe = Dd1Foe.Make(kit, body, _effects, _buffs, _dd2, ClassOf, _lore);
        return _made[monster] = foe;
    }

    /// <summary>The foe behind a DD2 class of these, alive or as its corpse, or null for any other class.</summary>
    public Dd1Foe OfClass(string id)
    {
        if (id == null || !id.StartsWith(Dd1Foe.Prefix, StringComparison.Ordinal)) return null;
        return _byClass.TryGetValue(id, out var foe) ? foe : _byClass[id] = Of(Dd1Foe.MonsterOf(id));
    }

    /// <summary>A DD1 group as DD2 classes in the same order, or null when one of them has no body.</summary>
    public List<string> Group(IReadOnlyList<string> monsters)
    {
        var group = monsters.Select(ClassOf).ToList();
        return group.Count == 0 || group.Contains(null) ? null : group;
    }

    /// <summary>A foe as it steps into a fight, with a mind of its own.</summary>
    public Dd1FoeInAction Enter(Dd1Foe foe) =>
        new(foe, new Dd1Mind(_brains != null && _brains.TryGetValue(foe.Brain ?? "", out var brain) ? brain : null));
}
