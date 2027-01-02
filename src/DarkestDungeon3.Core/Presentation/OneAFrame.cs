using System;
using System.Collections;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// Several things that would all come in the same frame come one a frame instead. Each asks for what it needs at once; only the next step,
/// where it is put there, waits for its turn. Nobody waits any more once nobody has to.
/// </summary>
public sealed class OneAFrame
{
    private readonly Func<int> _frame;
    private readonly Func<bool> _hidden;
    private int _last = -1;

    /// <param name="frame">Which frame this is.</param>
    /// <param name="hidden">Whether a later frame does no harm, because nobody sees them come.</param>
    public OneAFrame(Func<int> frame, Func<bool> hidden) => (_frame, _hidden) = (frame, hidden);

    public IEnumerator InTurn(IEnumerator steps)
    {
        if (!steps.MoveNext()) yield break;
        yield return steps.Current;
        while (_last == _frame() && _hidden()) yield return null;
        _last = _frame();
        while (steps.MoveNext()) yield return steps.Current;
    }
}
