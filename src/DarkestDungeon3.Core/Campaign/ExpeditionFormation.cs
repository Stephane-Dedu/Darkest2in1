using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Core.Campaign;

/// <summary>
/// The embark screen's four places, front rank first. A hero stays where they were put, as in DD1, even with empty
/// places in front of them; the party closes ranks only when it sets out (<see cref="Heroes"/>).
/// </summary>
public sealed class ExpeditionFormation
{
    public const int Places = 4;
    private readonly string[] _places = new string[Places];

    /// <summary>The hero at a rank, or null.</summary>
    public string this[int rank] => rank >= 0 && rank < Places ? _places[rank] : null;

    /// <summary>The chosen heroes, front to back, without the empty places.</summary>
    public IReadOnlyList<string> Heroes => _places.Where(id => id != null).ToList();

    public int Count => _places.Count(id => id != null);

    public bool Contains(string heroId) => RankOf(heroId) >= 0;

    /// <summary>A hero dropped on a rank: a new one takes it (whoever held it goes back), one already chosen moves
    /// there and changes places with whoever holds it.</summary>
    public bool Drop(string heroId, int rank)
    {
        if (string.IsNullOrEmpty(heroId) || rank < 0 || rank >= Places) return false;
        int from = RankOf(heroId);
        if (from >= 0) _places[from] = _places[rank];
        _places[rank] = heroId;
        return true;
    }

    /// <summary>A clicked hero takes the first free place from the front.</summary>
    public bool Add(string heroId)
    {
        int free = Array.IndexOf(_places, null);
        return free >= 0 && !Contains(heroId) && Drop(heroId, free);
    }

    public bool Remove(string heroId)
    {
        int rank = RankOf(heroId);
        if (rank < 0) return false;
        _places[rank] = null;
        return true;
    }

    public void RemoveAll(Predicate<string> leaves)
    {
        for (int i = 0; i < Places; i++) if (_places[i] != null && leaves(_places[i])) _places[i] = null;
    }

    public void Clear() => Array.Clear(_places, 0, Places);

    private int RankOf(string heroId) => string.IsNullOrEmpty(heroId) ? -1 : Array.IndexOf(_places, heroId);
}
