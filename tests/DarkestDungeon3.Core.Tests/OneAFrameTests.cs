using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class OneAFrameTests
{
    private int _frame;
    private bool _hidden = true;
    private readonly List<(string What, int Frame)> _seen = new();

    // As DD2 does it: one step asks for the model, the next puts it there, and a third may follow.
    private IEnumerator Fighter(string name, bool there = false)
    {
        if (there) yield break;
        _seen.Add((name + " asked for", _frame));
        yield return name;
        _seen.Add((name + " stands", _frame));
        yield return null;
        _seen.Add((name + " painted", _frame));
    }

    private void Play(int frames, params IEnumerator[] all)
    {
        var running = all.ToList();
        for (int i = 0; i < frames && running.Count > 0; i++, _frame++) running.RemoveAll(one => !one.MoveNext());
        Assert.Empty(running);
    }

    private int When(string what) => _seen.Single(s => s.What == what).Frame;

    [Fact]
    public void EverybodyIsAskedForAtOnceAndComesAlone()
    {
        var turns = new OneAFrame(() => _frame, () => _hidden);
        Play(20, "abcde".Select(c => turns.InTurn(Fighter(c.ToString()))).ToArray());
        Assert.All("abcde", c => Assert.Equal(0, When(c + " asked for")));
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, "abcde".Select(c => When(c + " stands")));
        Assert.All("abcde", c => Assert.Equal(When(c + " stands") + 1, When(c + " painted")));     // and is finished without waiting again
    }

    [Fact]
    public void NobodyWaitsOnceTheyAreSeen()
    {
        var turns = new OneAFrame(() => _frame, () => _hidden && _frame < 2);
        Play(20, "abcd".Select(c => turns.InTurn(Fighter(c.ToString()))).ToArray());
        Assert.Equal(new[] { 1, 2, 2, 2 }, "abcd".Select(c => When(c + " stands")));
    }

    [Fact]
    public void WhoeverIsThereAlreadyTakesNoTurn()
    {
        var turns = new OneAFrame(() => _frame, () => _hidden);
        Play(20, turns.InTurn(Fighter("a", there: true)), turns.InTurn(Fighter("b")));
        Assert.Equal(1, When("b stands"));
    }

    [Fact]
    public void WhatTheStepsGiveIsHandedOn()
    {
        var steps = new OneAFrame(() => _frame, () => _hidden).InTurn(Fighter("a"));
        Assert.True(steps.MoveNext());
        Assert.Equal("a", steps.Current);                          // Unity runs what it is given here, and comes back after it
    }
}
