// A stand-in for FMOD's core: banks "open" a moment after they are asked for, channels keep time by the stand-in's clock,
// and everything heard is written down so that a run's sound can be mixed afterwards (FMODLOG=file).
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text; using FMOD;
namespace Sim
{
    public static class Snd
    {
        public class Smp { public string Name, File; public long Data; public int Rate, Ch, Mode; public long N; }
        public class Snd1 { public string File; public long Off; public MODE How; public double OpenAt; public Smp S; public int Index; public bool Gone; public Snd1 Parent; }
        public class Chan { public Snd1 Of; public double Start; public double From; public float Vol = 1, Pan, Clear = 1; public bool Paused, Stopped; public int Id; public bool Round => (Of.How & MODE.LOOP_NORMAL) != 0; public double Len => Of.S.N / (double)Of.S.Rate - From;
            public bool On => !Stopped && (Paused || Round || Clock.Unscaled < Start + Len); }
        public static readonly List<Snd1> Sounds = new(); public static readonly List<Chan> Chans = new(); static readonly Dictionary<(string, long), List<Smp>> Banks = new();
        static StreamWriter _log; public static void Log(string s) { if (_log == null) { var f = Environment.GetEnvironmentVariable("FMODLOG"); if (f == null) return; _log = new StreamWriter(f) { AutoFlush = true }; } _log.WriteLine($"{Clock.Unscaled:0.0000}\t{s}"); }
        static readonly int[] Rates = { 4000, 8000, 11000, 11025, 16000, 22050, 24000, 32000, 44100, 48000, 96000 };
        public static List<Smp> Bank(string file, long at)
        {
            if (Banks.TryGetValue((file, at), out var l)) return l; l = new(); using var f = File.OpenRead(file); var h = new byte[60]; f.Position = at; f.ReadExactly(h); uint U(byte[] b, int p) => BitConverter.ToUInt32(b, p);
            int num = (int)U(h, 8), hs = (int)U(h, 12), ns = (int)U(h, 16), mode = (int)U(h, 24); var d = new byte[hs + ns]; f.ReadExactly(d); int p = 0;
            for (int i = 0; i < num; i++) { ulong v = BitConverter.ToUInt64(d, p); p += 8; bool nx = (v & 1) != 0; int r = Rates[Math.Min(10, (int)((v >> 1) & 15))]; int ch = (int)((v >> 5) & 1) + 1; long off = (long)((v >> 6) & 0xfffffff) * 16, n = (long)((v >> 34) & 0x3fffffff);
                while (nx) { uint w = U(d, p); p += 4; nx = (w & 1) != 0; int sz = (int)((w >> 1) & 0xffffff), ty = (int)((w >> 25) & 0x7f); if (ty == 1) ch = d[p]; if (ty == 2) r = (int)U(d, p); p += sz; }
                int o = hs + (int)U(d, hs + 4 * i), e = o; while (d[e] != 0) e++; l.Add(new Smp { Name = Encoding.Latin1.GetString(d, o, e - o), File = file, Data = at + 60 + hs + ns + off, Rate = r, Ch = ch, N = n, Mode = mode }); }
            return Banks[(file, at)] = l;
        }
        public static Snd1 S(IntPtr h) => Sounds[(int)h - 1]; public static Chan C(IntPtr h) => (int)h <= 0 || (int)h > Chans.Count ? null : Chans[(int)h - 1];
        public static IntPtr Keep(Snd1 s) { Sounds.Add(s); return (IntPtr)Sounds.Count; }
    }
}
namespace N
{
    using Sim;
    public static class FMOD_System
    {
        public static RESULT createSound(ref FMOD.System s, string name, MODE mode, ref CREATESOUNDEXINFO x, out Sound sound)
        {
            sound = default; if (!File.Exists(name)) return RESULT.ERR_FILE_NOTFOUND; bool wait = (mode & MODE.NONBLOCKING) != 0;
            sound.handle = Snd.Keep(new Snd.Snd1 { File = name, Off = x.fileoffset, How = mode, OpenAt = Clock.Unscaled + (wait ? .06 : 0), Index = x.initialsubsound }); return RESULT.OK;
        }
        public static RESULT createSound(ref FMOD.System s, string name, MODE mode, out Sound sound) { sound = default; return RESULT.ERR_FILE_NOTFOUND; }
        public static RESULT playSound(ref FMOD.System s, Sound sound, ChannelGroup g, bool paused, out Channel ch)
        {
            ch = default; var o = Snd.S(sound.handle); if (o.S == null || o.Gone) return RESULT.ERR_INVALID_HANDLE; var c = new Snd.Chan { Of = o, Paused = paused, Start = Clock.Unscaled, Id = Snd.Chans.Count + 1 }; Snd.Chans.Add(c); ch.handle = (IntPtr)c.Id;
            Snd.Log($"play\t{c.Id}\t{o.S.Name}\t{(c.Round ? "round" : "once")}\t{o.S.N / (double)o.S.Rate:0.000}"); if (!paused) Snd.Log($"go\t{c.Id}\t{c.Start:0.0000}\t0"); return RESULT.OK;
        }
        public static RESULT getMasterChannelGroup(ref FMOD.System s, out ChannelGroup g) { g = default; g.handle = (IntPtr)1; return RESULT.OK; }
        public static RESULT getSoftwareFormat(ref FMOD.System s, out int rate, out SPEAKERMODE m, out int n) { rate = 48000; m = SPEAKERMODE.STEREO; n = 2; return RESULT.OK; }
    }
    public static class FMOD_Sound
    {
        public static RESULT getSubSound(ref Sound s, int index, out Sound sub) { sub = default; var o = Snd.S(s.handle); var l = Snd.Bank(o.File, o.Off); if (index < 0 || index >= l.Count) return RESULT.ERR_INVALID_PARAM; sub.handle = Snd.Keep(new Snd.Snd1 { File = o.File, Off = o.Off, How = o.How, S = l[index], Parent = o, OpenAt = Clock.Unscaled + (((o.How & MODE.NONBLOCKING) != 0) && index != o.Index ? .05 : 0) }); return RESULT.OK; }
        public static RESULT getOpenState(ref Sound s, out OPENSTATE st, out uint p, out bool a, out bool b) { p = 100; a = b = false; var o = Snd.S(s.handle); st = o.Gone ? OPENSTATE.ERROR : Clock.Unscaled >= o.OpenAt ? OPENSTATE.READY : OPENSTATE.LOADING; return st == OPENSTATE.LOADING ? RESULT.OK : RESULT.OK; }
        public static RESULT setMode(ref Sound s, MODE m) { var o = Snd.S(s.handle); o.How = (o.How & ~(MODE.LOOP_NORMAL | MODE.LOOP_OFF)) | m; return RESULT.OK; }
        public static RESULT setLoopCount(ref Sound s, int n) => RESULT.OK;
        public static RESULT getLength(ref Sound s, out uint l, TIMEUNIT u) { var x = Snd.S(s.handle).S; l = x == null ? 0 : u == TIMEUNIT.PCM ? (uint)x.N : (uint)(x.N * 1000 / x.Rate); return RESULT.OK; }
        public static RESULT getDefaults(ref Sound s, out float f, out int p) { f = Snd.S(s.handle).S?.Rate ?? 0; p = 128; return RESULT.OK; }
        public static RESULT release(ref Sound s) { if (s.handle != IntPtr.Zero) { var o = Snd.S(s.handle); o.Gone = true; foreach (var c in Snd.Chans.Where(c => c.On && c.Of.Parent == o)) { c.Stopped = true; Snd.Log($"stop\t{c.Id}\treleased"); } } return RESULT.OK; }
    }
    public static class FMOD_Channel
    {
        static RESULT Do(Channel c, Action<Snd.Chan> what) { var x = Snd.C(c.handle); if (x == null || !x.On) return RESULT.ERR_INVALID_HANDLE; what(x); return RESULT.OK; }
        public static RESULT setVolume(ref Channel c, float v) => Do(c, x => { if (Math.Abs(x.Vol - v) > .0005f) { x.Vol = v; Snd.Log($"vol\t{x.Id}\t{v:0.0000}"); } });
        public static RESULT setPan(ref Channel c, float v) => Do(c, x => { x.Pan = v; Snd.Log($"pan\t{x.Id}\t{v:0.00}"); });
        public static RESULT setLowPassGain(ref Channel c, float v) => Do(c, x => { x.Clear = v; Snd.Log($"clear\t{x.Id}\t{v:0.00}"); });
        public static RESULT setPitch(ref Channel c, float v) => Do(c, x => Snd.Log($"pitch\t{x.Id}\t{v:0.0000}"));
        public static RESULT setDelay(ref Channel c, ulong a, ulong b, bool stop) => Do(c, x => x.Start = a / 48000.0);
        public static RESULT setPosition(ref Channel c, uint p, TIMEUNIT u) => Do(c, x => x.From = p / 1000.0);
        public static RESULT getPosition(ref Channel c, out uint p, TIMEUNIT u) { p = 0; var x = Snd.C(c.handle); if (x == null || !x.On) return RESULT.ERR_INVALID_HANDLE; double t = Math.Max(0, Clock.Unscaled - x.Start) + x.From, l = x.Of.S.N / (double)x.Of.S.Rate; p = (uint)((x.Round ? t % l : t) * 1000); return RESULT.OK; }
        public static RESULT setPaused(ref Channel c, bool on) => Do(c, x => { if (x.Paused && !on) { x.Start = Math.Max(x.Start, Clock.Unscaled); Snd.Log($"go\t{x.Id}\t{x.Start:0.0000}\t{x.From:0.000}"); } x.Paused = on; });
        public static RESULT isPlaying(ref Channel c, out bool on) { var x = Snd.C(c.handle); on = x != null && x.On; return x == null ? RESULT.ERR_INVALID_HANDLE : RESULT.OK; }
        public static RESULT stop(ref Channel c) => Do(c, x => { x.Stopped = true; Snd.Log($"stop\t{x.Id}\tasked"); });
        public static RESULT getDSPClock(ref Channel c, out ulong own, out ulong parent) { own = parent = (ulong)(Clock.Unscaled * 48000); return RESULT.OK; }
    }
    public static class FMOD_Studio_VCA { public static bool isValid(ref FMOD.Studio.VCA v) => false; }
    public static class FMOD_Studio_System { public static RESULT lookupID(ref FMOD.Studio.System s, string path, out FMOD.GUID id) { id = default; return RESULT.ERR_EVENT_NOTFOUND; } }
}
