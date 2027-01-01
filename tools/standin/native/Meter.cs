using System; using System.Collections.Generic; using System.Diagnostics; using System.Globalization; using System.IO; using System.Linq;
namespace Sim
{
    /// <summary>What the mod's own methods use, method by method: memory and time, without the engine's share. patch.dll meter puts the calls in, meter.sh runs it.</summary>
    public static class Meter
    {
        private struct Call { public int Id; public long Bytes, Ticks, BytesInside, TicksInside; }
        private sealed class Sums { public long[] Count = new long[1], Bytes = new long[1], Ticks = new long[1], BytesAll = new long[1], TicksAll = new long[1]; public int[] Open = new int[1]; public int Thread; }
        private static readonly List<Sums> All = new(); [ThreadStatic] private static Call[] _stack; [ThreadStatic] private static int _depth; [ThreadStatic] private static Sums _sums;
        private static readonly string[] Names = Environment.GetEnvironmentVariable("METER") is { } file && File.Exists(file) ? File.ReadAllLines(file) : null; private static readonly int Main = Environment.CurrentManagedThreadId; private static int _since;

        public static void Enter(int id)
        {
            if (Names == null) return;
            if (_stack == null) { _stack = new Call[4096]; _sums = new Sums { Thread = Environment.CurrentManagedThreadId, Count = new long[Names.Length], Bytes = new long[Names.Length], Ticks = new long[Names.Length], BytesAll = new long[Names.Length], TicksAll = new long[Names.Length], Open = new int[Names.Length] }; lock (All) All.Add(_sums); }
            ref var c = ref _stack[_depth++]; c.Id = id; c.BytesInside = c.TicksInside = 0; _sums.Open[id]++; c.Bytes = GC.GetAllocatedBytesForCurrentThread(); c.Ticks = Stopwatch.GetTimestamp();
        }

        public static void Leave(int id)
        {
            if (Names == null || _stack == null || _depth == 0) return;
            long ticks = Stopwatch.GetTimestamp(), bytes = GC.GetAllocatedBytesForCurrentThread(); ref var c = ref _stack[--_depth]; ticks -= c.Ticks; bytes -= c.Bytes;
            _sums.Count[id]++; _sums.Bytes[id] += bytes - c.BytesInside; _sums.Ticks[id] += ticks - c.TicksInside; if (--_sums.Open[id] == 0) { _sums.BytesAll[id] += bytes; _sums.TicksAll[id] += ticks; }
            if (_depth > 0) { ref var outer = ref _stack[_depth - 1]; outer.BytesInside += bytes; outer.TicksInside += ticks; }
        }

        public static void Reset() { lock (All) foreach (var s in All) foreach (var a in new[] { s.Count, s.Bytes, s.Ticks, s.BytesAll, s.TicksAll }) Array.Clear(a, 0, a.Length); _since = Clock.Frame; }

        /// <summary>What was used since the last time, a frame: the main thread's, then the others' in all.</summary>
        public static void Tell(string what, int lines)
        {
            if (Names == null) { Console.WriteLine("meter: run it with meter.sh"); return; }
            int frames = Math.Max(1, Clock.Frame - _since); string N(double v, string f) => v.ToString(f, CultureInfo.InvariantCulture); double ms = 1000.0 / Stopwatch.Frequency;
            lock (All)
            {
                long[] Sum(Func<Sums, long[]> of, bool main) { var sum = new long[Names.Length]; foreach (var s in All) if (s.Thread == Main == main) { var a = of(s); for (int i = 0; i < a.Length; i++) sum[i] += a[i]; } return sum; }
                foreach (bool main in new[] { true, false })
                {
                    var count = Sum(s => s.Count, main); var bytes = Sum(s => s.Bytes, main); var ticks = Sum(s => s.Ticks, main); var bytesAll = Sum(s => s.BytesAll, main); var ticksAll = Sum(s => s.TicksAll, main); double per = main ? frames : 1;
                    Console.WriteLine($"meter {what} {(main ? $"main thread, {frames} frames, a frame" : "other threads, in all")}: the mod {N(bytes.Skip(1).Sum() / 1024.0 / per, "0.00")} KB and {N(ticks.Skip(1).Sum() * ms / per, "0.000")} ms; the engine {N(bytes[0] / 1024.0 / per, "0.0")} KB {N(ticks[0] * ms / per, "0.0")} ms");
                    foreach (var (title, order) in new[] { ("memory", bytes), ("time", ticks) })
                        foreach (int i in Enumerable.Range(1, Names.Length - 1).Where(i => order[i] > 0).OrderByDescending(i => order[i]).Take(lines))
                            Console.WriteLine($"  {title,-6} {N(bytes[i] / 1024.0 / per, "0.000"),10} KB {N(ticks[i] * ms / per, "0.0000"),9} ms  (with what it calls {N(bytesAll[i] / 1024.0 / per, "0.0"),8} KB {N(ticksAll[i] * ms / per, "0.000"),8} ms)  {N(count[i] / per, "0.0"),8}x  {Names[i]}");
                }
            }
            Reset();
        }
    }
}
