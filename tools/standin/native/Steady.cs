using System; using System.Diagnostics; using System.Threading; using System.Threading.Tasks;
namespace Sim
{
    /// <summary>
    /// STEADY=1: a run is the same each time, so that two builds of the mod can be compared (same.sh). The dice start where they always start, names
    /// come in one order, no time passes for whoever measures his own work, and what the mod gives to the background is done at once.
    /// patch.dll lets the mod ask here (wire); without STEADY it gets what the system says.
    /// </summary>
    public static class Steady
    {
        public static readonly bool On = Environment.GetEnvironmentVariable("STEADY") != null;
        private static int _main; private static readonly Random Names = new(5); private static int _ticks = 1000;

        /// <summary>The thread that says so is the game's own.</summary>
        public static void Begin() => _main = Environment.CurrentManagedThreadId;

        public static int TickCount() => On ? Interlocked.Add(ref _ticks, 17) : Environment.TickCount;
        public static Guid NewGuid() { if (!On || Environment.CurrentManagedThreadId != _main) return Guid.NewGuid(); var b = new byte[16]; Names.NextBytes(b); return new Guid(b); }
        public static long Timestamp() => On ? 0 : Stopwatch.GetTimestamp();
        public static TimeSpan Elapsed(Stopwatch w) => On ? TimeSpan.Zero : w.Elapsed;
        public static long ElapsedMilliseconds(Stopwatch w) => On ? 0 : w.ElapsedMilliseconds;

        public static Task Run(Action work) { if (!On) return Task.Run(work); try { work(); return Task.CompletedTask; } catch (Exception e) { return Task.FromException(e); } }
        public static Task<T> Run<T>(Func<T> work) { if (!On) return Task.Run(work); try { return Task.FromResult(work()); } catch (Exception e) { return Task.FromException<T>(e); } }
        public static Task<T> RunOn<T>(Func<Task<T>> work) { if (!On) return Task.Run(work); try { return work(); } catch (Exception e) { return Task.FromException<T>(e); } }

        /// <summary>Waits until nothing is at work in the background, twice in a row: what one of them finishes may start another.</summary>
        public static void Settle()
        {
            if (!On) return; var patience = Stopwatch.StartNew(); int quiet = 0;
            while (quiet < 2 && patience.ElapsedMilliseconds < 8000)
            {
                ThreadPool.GetMaxThreads(out int all, out _); ThreadPool.GetAvailableThreads(out int free, out _);
                if (free == all && ThreadPool.PendingWorkItemCount == 0) { quiet++; Thread.Yield(); } else { quiet = 0; Thread.Sleep(1); }
            }
            if (quiet < 2) Console.WriteLine("steady: something in the background did not end");
        }
    }
}
