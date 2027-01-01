using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using DarkestDungeon3.Core.Presentation;

namespace DarkestDungeon3.Runtime;

/// <summary>What the mod itself spent the last few frames on, by name.</summary>
internal static class FrameTally
{
    internal const int Kept = 3;

    private static readonly Dictionary<string, (int Count, double Milliseconds)>[] Frames = Enumerable.Range(0, Kept + 1)
        .Select(_ => new Dictionary<string, (int, double)>()).ToArray();

    public static void Next()
    {
        var oldest = Frames[Kept];
        Array.Copy(Frames, 0, Frames, 1, Kept);
        Frames[0] = oldest;
        oldest.Clear();
    }

    public static Timed Time(string what) => new Timed(what);

    /// <summary>What the frame before this one spent on each, into an activity's figures.</summary>
    public static void Into(FrameTimes times)
    {
        foreach (var entry in Frames[1]) times.Spent(entry.Key, entry.Value.Milliseconds);
    }

    public static void Add(string what, long ticks)
    {
        Frames[0].TryGetValue(what, out (int Count, double Milliseconds) sum);
        Frames[0][what] = (sum.Count + 1, sum.Milliseconds + ticks * 1000.0 / Stopwatch.Frequency);
    }

    /// <summary>Something that happened in this frame, without its time.</summary>
    public static void Note(string what)
    {
        Frames[0].TryGetValue(what, out (int Count, double Milliseconds) sum);
        Frames[0][what] = (sum.Count + 1, 0);
    }

    /// <summary>What the mod knows by name of a frame's longest work, if anything took that long.</summary>
    public static string Most(int before, double least)
    {
        string most = null;
        foreach (var entry in Frames[before])
            if (entry.Value.Milliseconds >= least) (most, least) = (entry.Key, entry.Value.Milliseconds);
        return most;
    }

    public static string Of(int before) =>
        string.Join("", Frames[before].Where(entry => entry.Value.Milliseconds is 0 or >= 1.0)
            .OrderByDescending(entry => entry.Value.Milliseconds)
            .Select(entry => entry.Value.Milliseconds > 0 ? $", {entry.Key} {entry.Value.Count} in {entry.Value.Milliseconds:0} ms"
                : $", {entry.Key}" + (entry.Value.Count > 1 ? $" ({entry.Value.Count} times)" : "")));

    internal readonly struct Timed : IDisposable
    {
        private readonly string _what;
        private readonly long _since;

        public Timed(string what)
        {
            _what = what;
            _since = Stopwatch.GetTimestamp();
        }

        public void Dispose() => Add(_what, Stopwatch.GetTimestamp() - _since);
    }
}
