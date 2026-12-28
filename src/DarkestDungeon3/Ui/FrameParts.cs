using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.LowLevel;

namespace DarkestDungeon3.Ui;

/// <summary>Stands between the parts of Unity's own loop and times each of them.</summary>
internal static class FrameParts
{
    private static string[] _names;
    private static long[][] _frames;
    private static int _open = -1, _first, _frame;
    private static long _since;
    private static readonly int[] Collections = new int[4];     // how often memory had been cleaned up when each frame began

    public static void Begin()
    {
        if (_names != null) return;
        var loop = PlayerLoop.GetCurrentPlayerLoop();
        if (loop.subSystemList == null) return;
        var names = new List<string>();
        var groups = (PlayerLoopSystem[])loop.subSystemList.Clone();
        for (int g = 0; g < groups.Length; g++)
        {
            var parts = groups[g].subSystemList;
            if (parts == null || parts.Length <= 0) continue;
            var marked = new List<PlayerLoopSystem>();
            var array = parts;
            for (int i = 0; i < array.Length; i++)
            {
                var part = array[i];
                int index = names.Count;
                names.Add(groups[g].type?.Name + "." + part.type?.Name);
                marked.Add(new PlayerLoopSystem { type = typeof(FrameParts), updateDelegate = delegate { Mark(index); } });
                marked.Add(part);
            }
            groups[g].subSystemList = marked.ToArray();
        }
        if (names.Count != 0)
        {
            _frames = Enumerable.Range(0, 4).Select(_ => new long[names.Count]).ToArray();
            _names = names.ToArray();
            _first = names[0].StartsWith("TimeUpdate", StringComparison.Ordinal) ? 1 : 0;
            loop.subSystemList = groups;
            PlayerLoop.SetPlayerLoop(loop);
        }
    }

    private static void Mark(int index)
    {
        long now = Stopwatch.GetTimestamp();
        if (_open >= 0) _frames[0][_open] += now - _since;
        if (index == _first)
        {
            var oldest = _frames[3];
            Array.Copy(_frames, 0, _frames, 1, 3);
            Array.Clear(oldest, 0, oldest.Length);
            _frames[0] = oldest;
            Array.Copy(Collections, 0, Collections, 1, 3);
            Collections[0] = GC.CollectionCount(0);
            _frame = Time.frameCount;
            FrameTally.Next();
        }
        _open = index;
        _since = now;
    }

    /// <summary>The frame before this one: its waiting for the screen and graphics card, and its parts into the tally.</summary>
    public static double Waited(FrameTimes tally)
    {
        if (_names == null || Time.frameCount - _frame > 1) return 0;
        const double least = .02;
        double all = 0, most = 0;
        int longest = _first;
        for (int i = _first; i < _names.Length; i++)
        {
            double ms = _frames[1][i] * 1000.0 / Stopwatch.Frequency;
            if (ms >= least) tally.Spent(_names[i], ms);
            all += ms;
            if (ms > most) (most, longest) = (ms, i);
        }
        if (all >= FrameTimes.Felt) tally.Slow(FrameTally.Most(1, most / 2) ?? _names[longest]);
        return _first == 0 ? 0 : _frames[1][0] * 1000.0 / Stopwatch.Frequency;
    }

    public static string Last
    {
        get
        {
            if (_names == null || Time.frameCount - _frame > 1) return "";
            int longest = Enumerable.Range(1, 3).OrderByDescending(frame => _frames[frame].Sum()).First();
            return $", {Milliseconds(_frames[longest].Sum()):0} ms by the processor's clock, {longest} back"
                + (Collections[longest - 1] != Collections[longest] ? ", with a memory clean-up" : "")
                + string.Join("", Enumerable.Range(0, _names.Length).Where(i => Ms(i) >= 20.0).OrderByDescending(Ms).Take(3)
                .Select(i => $", {_names[i]} {Ms(i):0} ms")) + FrameTally.Of(longest);
            static double Milliseconds(long ticks) => (double)ticks * 1000.0 / (double)Stopwatch.Frequency;
            double Ms(int i) => Milliseconds(_frames[longest][i]);
        }
    }
}
