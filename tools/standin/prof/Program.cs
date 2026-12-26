// prof.dll <trace.nettrace> alloc|cpu <from s> <to s> [frames] : what the mod's own code costs in a run of the stand-in.
// alloc: bytes by the nearest method of the mod, without what the stand-in's engine allocates; cpu: samples the same way.
using Microsoft.Diagnostics.Tracing; using Microsoft.Diagnostics.Tracing.Etlx; using Microsoft.Diagnostics.Tracing.Parsers.Clr;
var log = TraceLog.CreateFromEventPipeDataFile(args[0]); using var trace = new TraceLog(log); bool alloc = args[1] == "alloc"; double from = double.Parse(args[2]) * 1000, to = double.Parse(args[3]) * 1000; double frames = args.Length > 4 ? double.Parse(args[4]) : 1;
var near = new Dictionary<string, double>(); var top = new Dictionary<string, double>(); var kinds = new Dictionary<string, double>(); double total = 0, engine = 0, other = 0;
void Add(Dictionary<string, double> d, string k, double v) { d.TryGetValue(k, out var o); d[k] = o + v; }
foreach (var e in trace.Events)
{
    if (e.TimeStampRelativeMSec < from || e.TimeStampRelativeMSec > to) continue; double size; string type = "";
    if (alloc) { if (e is not GCAllocationTickTraceData a) continue; size = a.AllocationAmount64; type = a.TypeName; } else { if (e.EventName != "Thread/Sample") continue; size = 1; }
    var s = e.CallStack(); string first = null, mod = null, outer = null; bool sim = false;
    for (int i = 0; s != null; s = s.Caller, i++)
    {
        string m = s.CodeAddress.ModuleName, f = s.CodeAddress.FullMethodName; if (string.IsNullOrEmpty(f)) continue; first ??= f;
        if (mod == null && (m == "SimNative" || m == "SimGame" || m == "run")) { sim = true; if (alloc) break; }
        if (m is "DarkestDungeon3" or "DarkestDungeon3.Core") { mod ??= f; outer = f; }
    }
    total += size; if (sim) { engine += size; if (alloc) continue; } if (mod == null) { other += size; continue; }
    Add(near, mod, size); Add(top, outer, size); Add(kinds, mod + "  " + type, size);
}
string N(double v) => alloc ? $"{v / 1024 / frames,9:0.00} KB" : $"{v / frames,9:0.000}"; string Cut(string f) { int p = f.IndexOf('('); return (p > 0 ? f[..p] : f).Replace("DarkestDungeon3.", ""); }
Console.WriteLine($"{args[1]} a frame: all {N(total)}, the stand-in's engine {N(engine)}, elsewhere {N(other)}, the mod {N(near.Values.Sum())}");
Console.WriteLine("-- entered through"); foreach (var (k, v) in top.OrderByDescending(x => x.Value).Take(14)) Console.WriteLine(N(v) + "  " + Cut(k));
Console.WriteLine("-- nearest method"); foreach (var (k, v) in near.OrderByDescending(x => x.Value).Take(45)) Console.WriteLine(N(v) + "  " + Cut(k));
if (alloc) { Console.WriteLine("-- with the type"); foreach (var (k, v) in kinds.OrderByDescending(x => x.Value).Take(40)) { int p = k.LastIndexOf("  "); Console.WriteLine(N(v) + "  " + Cut(k[..p]) + " :: " + k[(p + 2)..]); } }
