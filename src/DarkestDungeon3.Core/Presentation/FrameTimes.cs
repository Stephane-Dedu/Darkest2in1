using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>How long the frames of one activity took. They are counted, not kept, so a whole evening fits.</summary>
public sealed class FrameTimes
{
    // A quarter of a millisecond each; the last one holds every frame of a quarter of a second and longer.
    private const double Step = 0.25;
    private readonly int[] _counts = new int[1001];
    private readonly Dictionary<string, double> _parts = new();
    private readonly Dictionary<string, int> _slow = new();
    private double _total, _waiting, _worst;
    private int _cleanups, _remade;

    public int Frames { get; private set; }

    /// <summary>One frame: how long it took, how much of that only waited for the screen, the memory clean-ups in it, and how many of the
    /// pictures cameras draw on were made anew.</summary>
    public void Add(double milliseconds, double waiting, int cleanups, int remade = 0)
    {
        Frames++;
        _total += milliseconds;
        _waiting += waiting;
        _worst = Math.Max(_worst, milliseconds);
        _cleanups += cleanups;
        _remade += remade;
        _counts[Math.Max(0, Math.Min(_counts.Length - 1, (int)(milliseconds / Step)))]++;
    }

    /// <summary>What one part of the work took in the frame.</summary>
    public void Spent(string part, double milliseconds)
    {
        _parts.TryGetValue(part, out double sum);
        _parts[part] = sum + milliseconds;
    }

    /// <summary>The processor alone needs longer than this for a frame that is felt.</summary>
    public const double Felt = 16.0;

    /// <summary>A frame that was felt, by what took most of it.</summary>
    public void Slow(string most)
    {
        _slow.TryGetValue(most, out int count);
        _slow[most] = count + 1;
    }

    /// <summary>The time that this share of the frames stayed under.</summary>
    public double Under(double share)
    {
        double wanted = share * Frames, seen = 0;
        for (int i = 0; i < _counts.Length - 1; i++)
            if ((seen += _counts[i]) >= wanted) return Math.Min(_worst, (i + 1) * Step);
        return _worst;
    }

    public string Tell(string activity)
    {
        if (Frames == 0) return activity + ": no frames";
        double each = _total / Frames;
        string told = FormattableString.Invariant(
            $"{activity}: {Frames} frames, {each:0.0} ms each ({1000 / Math.Max(each, .001):0} a second), {_waiting / Frames:0.0} of it waiting for the screen; one in a hundred over {Under(.99):0}, worst {_worst:0}; {_cleanups} memory clean-ups");
        if (_remade > 0) told += FormattableString.Invariant($", {_remade} camera pictures made anew");
        var parts = _parts.Select(p => (p.Key, Each: p.Value / Frames)).Where(p => p.Each >= .05)
            .OrderByDescending(p => p.Each).ThenBy(p => p.Key, StringComparer.Ordinal).Take(12)
            .Select(p => p.Key + " " + p.Each.ToString("0.0#", CultureInfo.InvariantCulture)).ToList();
        if (parts.Count > 0) told += "\n    " + string.Join(", ", parts);
        if (_slow.Count > 0)
            told += FormattableString.Invariant($"\n    {_slow.Values.Sum()} frames over {Felt:0} ms, most of each in ")
                + string.Join(", ", _slow.OrderByDescending(s => s.Value).ThenBy(s => s.Key, StringComparer.Ordinal).Take(8).Select(s => s.Key + " " + s.Value));
        return told;
    }
}

/// <summary>The file of the last sessions' figures, the newest session last.</summary>
public static class SpeedLog
{
    private const string Mark = "== ";

    public static string With(string earlier, string title, IEnumerable<string> lines, int kept)
    {
        var sessions = new List<string>();
        foreach (string line in (earlier ?? "").Replace("\r", "").Split('\n'))
        {
            if (line.StartsWith(Mark, StringComparison.Ordinal)) sessions.Add(line);
            else if (sessions.Count > 0 && line.Length > 0) sessions[sessions.Count - 1] += "\n" + line;
        }
        sessions.Add(Mark + title + "\n" + string.Join("\n", lines));
        return string.Join("\n\n", sessions.Skip(Math.Max(0, sessions.Count - kept))) + "\n";
    }
}
