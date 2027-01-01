using System;
using System.Collections.Generic;
using System.Linq;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// The 3D figures that are ready before a fight needs them, and those that wait for their next turn. Whom the quest may bring is made
/// while the party is on its way (<see cref="Expect"/>) and stays for the whole expedition; everybody else goes with the fight.
/// </summary>
internal static class Wardrobe
{
    private const int Places = 2;           // so many of a family wait at the most

    private static readonly Dictionary<string, Stack<BossFigure>> Waiting = new(StringComparer.Ordinal);
    private static readonly HashSet<string> Expected = new(StringComparer.Ordinal);

    /// <summary>One of this family may come. Nothing happens where it has no figure.</summary>
    internal static void Expect(string family)
    {
        if (Expected.Add(family)) Lay(family);
    }

    /// <summary>One of this family comes in this very fight: he is read while it begins.</summary>
    internal static void Lay(string family)
    {
        if ((!Waiting.TryGetValue(family, out var figures) || figures.Count == 0) && BossFigure.Begin(family) is { } figure) Put(family, figure);
    }

    /// <summary>A figure for whoever has just come, or null where there is none for this family.</summary>
    internal static BossFigure Take(string family) =>
        Waiting.TryGetValue(family, out var figures) && figures.Count > 0 ? figures.Pop() : BossFigure.Begin(family);

    /// <summary>He has gone, or has become something else.</summary>
    internal static void Give(string family, BossFigure figure)
    {
        if (Waiting.TryGetValue(family, out var figures) && figures.Count >= Places) { figure.Release(); return; }
        figure.Rest();
        Put(family, figure);
    }

    private static void Put(string family, BossFigure figure)
    {
        if (!Waiting.TryGetValue(family, out var figures)) Waiting[family] = figures = new Stack<BossFigure>();
        figures.Push(figure);
    }

    /// <summary>Every frame: one step for the first of them who is not ready.</summary>
    internal static void Tick()
    {
        foreach (var figures in Waiting.Values)
            foreach (var figure in figures)
                if (figure.Steps()) return;
    }

    internal static void FightOver()
    {
        foreach (string family in Waiting.Keys.Where(family => !Expected.Contains(family)).ToList()) Away(family);
        foreach (var figure in Waiting.Values.SelectMany(figures => figures)) figure.Undress();
        BossFigure.Forget();
    }

    /// <summary>The expedition is over: nothing of theirs stays on the card.</summary>
    internal static void Clear()
    {
        if (Waiting.Count == 0 && Expected.Count == 0) return;
        Expected.Clear();
        foreach (string family in Waiting.Keys.ToList()) Away(family);
        BossFigure.Forget();
    }

    private static void Away(string family)
    {
        foreach (var figure in Waiting[family]) figure.Release();
        Waiting.Remove(family);
    }
}
