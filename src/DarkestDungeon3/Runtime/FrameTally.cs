using System; // woven
using System.Collections.Generic; // woven
using System.Diagnostics; // woven
using System.Linq; // woven

namespace DarkestDungeon3.Runtime;

internal static class FrameTally
{
    internal const int Kept = 3;

    private static readonly Dictionary<string, (int Count, double Milliseconds)>[] Frames = Enumerable.Range(0, 4)
        .Select(_ => new Dictionary<string, (int, double)>()).ToArray();

    public static void Next()
    {
        var oldest = Frames[3];
        Array.Copy(Frames, 0, Frames, 1, 3);
        Frames[0] = oldest;
        oldest.Clear();
    }

    public static Timed Time(string what) => new Timed(what);

    public static string Of(int before) =>
        string.Join("", Frames[before].Where(entry => entry.Value.Milliseconds >= 1.0)
            .OrderByDescending(entry => entry.Value.Milliseconds)
            .Select(entry => $", {entry.Key} {entry.Value.Count} in {entry.Value.Milliseconds:0} ms"));

    internal readonly struct Timed : IDisposable
    {
        private readonly string _what;
        private readonly long _since;

        public Timed(string what)
        {
            _what = what;
            _since = Stopwatch.GetTimestamp();
        }

        public void Dispose()
        {
            Frames[0].TryGetValue(_what, out (int, double) sum);
            Frames[0][_what] = (sum.Item1 + 1, sum.Item2 + (double)(Stopwatch.GetTimestamp() - _since)
                * 1000.0 / (double)Stopwatch.Frequency);
        }
    }
}
