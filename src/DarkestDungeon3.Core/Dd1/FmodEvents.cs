using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>One of DD1's sound events: what it plays, and the marks its composer left on it.</summary>
public sealed class FmodEvent
{
    /// <summary>One thing it plays.</summary>
    public sealed class Layer
    {
        /// <summary>Its recordings, by sample name. DD1 plays one of them.</summary>
        public IReadOnlyList<string> Samples;
        /// <summary>Seconds after the event begins.</summary>
        public float At;
        /// <summary>How loud its composer set it against the other sounds: 1 is the recording as it is.</summary>
        public float Loudness = 1f;
        /// <summary>How much faster it runs, and so how much higher it sounds, than it was recorded.</summary>
        public float Speed = 1f;
        /// <summary>It goes round until the event ends.</summary>
        public bool Round;
        /// <summary>The values it wants (DD1's "item_index", "result_category"): all of them, or it stays silent.</summary>
        public IReadOnlyList<(string Parameter, float From, float To)> Wants = Array.Empty<(string, float, float)>();
    }

    public IReadOnlyList<Layer> Layers = Array.Empty<Layer>();
    /// <summary>All its recordings.</summary>
    public IEnumerable<string> Samples => Layers.SelectMany(l => l.Samples);
    /// <summary>Seconds from the start, in order. The Ancestor's subtitles turn to their next part at these.</summary>
    public IReadOnlyList<float> Marks = Array.Empty<float>();

    /// <summary>What sounds with these values. A parameter nobody names is 0.</summary>
    public IEnumerable<Layer> Sounding(params (string Parameter, float Value)[] values) => Layers.Where(l => l.Wants.All(want =>
    {
        float value = values.Where(v => v.Parameter == want.Parameter).Select(v => v.Value).FirstOrDefault();
        return value >= want.From && value <= want.To;
    }));
}

/// <summary>
/// DD1's sound events by name ("/vo/bad/trap_01"). DD2's FMOD Studio can't load DD1's banks, but each bank lists its
/// events in plain records before the recordings: an event names its timeline, the timeline holds instruments and marks,
/// an instrument names a recording, or another event. A parameter's sheet says for which of its values an instrument
/// sounds, and an instrument's own level and those of the buses it runs through say how loud. The names of the events are
/// kept apart, in the master strings bank.
/// </summary>
public static class FmodEvents
{
    /// <summary>What the mod plays from. The heroes' own banks are here for their camp skills, the monsters' for the Shrieker, the
    /// Cultist Witch and the old bosses' voices.</summary>
    private static readonly string[] Wanted =
    {
        "music", "ambience", "general", "ui_dungeon", "ui_shared", "ui_town", "raid_screen", "town",
        "props_shared", "props_crypts", "props_weald", "props_warrens", "props_cove", "props_darkestdungeon",
        "en_crypts", "en_weald", "en_warrens", "en_cove", "en_darkestdungeon", "en_town", "en_shared",
        "hero_abomination", "hero_antiquarian", "hero_arbalest", "hero_bounty_hunter", "hero_crusader", "hero_grave_robber", "hero_hellion",
        "hero_highwayman", "hero_houndmaster", "hero_jester", "hero_leper", "hero_man_at_arms", "hero_occultist", "hero_plague_doctor", "hero_vestal",
    };

    /// <summary>The names of DD1's events, for all of its banks and those of its DLCs.</summary>
    public static string StringsBank(Dd1Install dd1) => dd1.PathOf("audio", "master_banks", "master_bank.strings.bank");

    /// <summary>The banks the mod plays from, and those of the DLC heroes there are (Flagellant, Shieldbreaker, Musketeer, Runaway, Duelist).</summary>
    public static List<string> Banks(Dd1Install dd1)
    {
        var banks = Wanted.Select(b => dd1.PathOf("audio", "secondary_banks", b + ".bank")).Where(File.Exists).ToList();
        string dlc = dd1.PathOf("dlc");
        if (Directory.Exists(dlc))
            banks.AddRange(Directory.GetFiles(dlc, "hero_*.bank", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal)
                .GroupBy(Path.GetFileName).Select(same => same.First()));   // the Butcher's Circus has some of them again
        return banks;
    }

    private const float Rate = 48000f;   // timelines count in 48 kHz samples, whatever the recordings are

    /// <summary>The events of these banks; <paramref name="recordings"/> is their index. An event that several banks hold
    /// is taken from the first of them.</summary>
    public static Dictionary<string, FmodEvent> Load(string stringsBank, IEnumerable<string> banks, Fsb5Index recordings)
    {
        var events = new Dictionary<string, FmodEvent>(StringComparer.Ordinal);
        if (!File.Exists(stringsBank)) return events;
        var names = Names(File.ReadAllBytes(stringsBank));
        foreach (string bank in banks)
            foreach (var found in Read(bank, names, recordings))
                if (!events.ContainsKey(found.Key)) events.Add(found.Key, found.Value);
        return events;
    }

    private static Dictionary<string, FmodEvent> Read(string bank, Dictionary<Guid, string> names, Fsb5Index recordings)
    {
        var events = new Dictionary<string, FmodEvent>(StringComparer.Ordinal);
        var chunk = recordings.Chunks.FirstOrDefault(c => c.File == bank);
        if (chunk == null) return events;
        var head = new byte[chunk.Offset];
        using (var stream = File.OpenRead(bank))
            for (int at = 0; at < head.Length;)
            {
                int read = stream.Read(head, at, head.Length - at);
                if (read <= 0) return events;
                at += read;
            }

        var waves = new Dictionary<Guid, string>();
        var players = new Dictionary<Guid, List<Guid>>();      // instrument → waves, or the instruments it chooses from
        var nested = new Dictionary<Guid, Guid>();             // instrument → the event it plays
        var parameters = new Dictionary<Guid, string>();
        var sheets = new List<(Guid Event, Guid Parameter, List<(Guid Instrument, float From, float Length)> Boxes)>();
        var timelines = new Dictionary<Guid, (List<(Guid Instrument, float At)> Instruments, List<float> Marks)>();
        var found = new List<(Guid Event, Guid Timeline)>();
        var levels = new Dictionary<Guid, (float Decibels, Guid Bus)>();   // of an instrument, or of a bus: and the bus it runs into
        var speeds = new Dictionary<Guid, float>();
        var round = new HashSet<Guid>();
        Guid instrument = Guid.Empty, bus = Guid.Empty, output = Guid.Empty;
        foreach (var (kind, start, _) in Records(head))
        {
            var record = new Record(head, start);
            switch (kind)
            {
                case "WAV ":
                    var wave = record.Id();
                    record.Skip(6);
                    int number = record.Int();
                    if (number >= 0 && number < chunk.Names.Count) waves[wave] = chunk.Names[number];
                    break;
                case "WAIB": players[instrument = record.Id()] = new List<Guid> { record.Id() }; break;
                case "MUIB": instrument = record.Id(); break;
                case "PLST":
                    record.Skip(8);
                    players[instrument] = record.List().Select(choice => choice.Id()).ToList();
                    break;
                case "EVIB": nested[instrument = record.Id()] = record.Id(); break;
                case "INST":   // what every instrument has, right after it
                    record.Skip(16);
                    float decibels = record.Float(), semitones = record.Float();
                    if (semitones != 0f) speeds[instrument] = (float)Math.Pow(2d, semitones / 12d);
                    record.Skip(4);   // how often it would go round
                    if (record.Byte() == 1) round.Add(instrument);
                    record.Skip(54);
                    levels[instrument] = (decibels, record.Id());
                    break;
                case "MBSB" or "GBSB" or "IBSB" or "RBSB":
                    bus = record.Id();
                    record.Skip(2);
                    output = record.Id();
                    break;
                case "BUS ":   // and every bus
                    record.Skip(5);
                    record.List();
                    record.List();
                    record.Skip(2);
                    levels[bus] = (record.Float(), output);
                    break;
                case "PRMB":
                    var parameter = record.Id();
                    record.Skip(5);
                    int length = record.Short();
                    parameters[parameter] = Encoding.ASCII.GetString(head, record.At, length);
                    break;
                case "PMLB":
                    record.Skip(16);
                    var measured = record.Id();
                    sheets.Add((record.Id(), measured, record.List().Select(box => (box.Id(), box.Float(), box.Float())).ToList()));
                    break;
                case "TLNB":
                    var timeline = record.Id();
                    record.Skip(16);
                    var boxes = record.List().Concat(record.List()).Select(box => (box.Id(), box.Int() / Rate)).ToList();
                    record.List();
                    var marks = record.List().Select(mark => { mark.Skip(16); return mark.Int() / Rate; }).OrderBy(t => t).ToList();
                    timelines[timeline] = (boxes, marks);
                    break;
                case "EVTB":
                    var id = record.Id();
                    record.Skip(16);
                    found.Add((id, record.Id()));
                    break;
            }
        }
        var lines = new Dictionary<Guid, Guid>();
        foreach (var (id, line) in found) lines[id] = line;
        var wants = sheets.SelectMany(s => s.Boxes.Select(b => (Key: (s.Event, b.Instrument),
                Want: (parameters.TryGetValue(s.Parameter, out string called) ? called : "", b.From, b.From + b.Length))))
            .ToLookup(w => w.Key, w => w.Want);
        foreach (var (id, line) in found)
            if (names.TryGetValue(id, out string name) && timelines.TryGetValue(line, out var timeline))
                events[name] = new FmodEvent { Layers = Layers(id, 0).ToList(), Marks = timeline.Marks };
        return events;

        IEnumerable<FmodEvent.Layer> Layers(Guid id, int depth)
        {
            if (depth > 4 || !lines.TryGetValue(id, out var line) || !timelines.TryGetValue(line, out var timeline)) yield break;
            foreach (var (player, at) in timeline.Instruments)
            {
                var asked = wants[(id, player)].ToList();
                float loudness = Loudness(player), speed = speeds.TryGetValue(player, out float set) ? set : 1f;
                if (nested.TryGetValue(player, out var inner))
                    foreach (var layer in Layers(inner, depth + 1))
                        yield return new FmodEvent.Layer { Samples = layer.Samples, At = at + layer.At, Loudness = loudness * layer.Loudness,
                            Speed = speed * layer.Speed, Round = layer.Round || round.Contains(player), Wants = asked.Concat(layer.Wants).ToList() };
                else if (Played(player, 0).ToList() is { Count: > 0 } samples)
                    yield return new FmodEvent.Layer { Samples = samples, At = at, Loudness = loudness, Speed = speed,
                        Round = round.Contains(player), Wants = asked };
            }
        }

        // Up to the event's own bus; the mixer beyond it is in the master bank, and nearly flat.
        float Loudness(Guid player)
        {
            float sum = 0f;
            for (int steps = 0; steps < 8 && levels.TryGetValue(player, out var level); steps++, player = level.Bus) sum += level.Decibels;
            return (float)Math.Pow(10d, sum / 20d);
        }

        IEnumerable<string> Played(Guid player, int depth) => waves.TryGetValue(player, out string sample) ? new[] { sample }
            : depth < 4 && players.TryGetValue(player, out var next) ? next.SelectMany(n => Played(n, depth + 1)) : Enumerable.Empty<string>();
    }

    /// <summary>The names of the strings bank: a tree of shared beginnings, whose leaves are the events.</summary>
    private static Dictionary<Guid, string> Names(byte[] bank)
    {
        var names = new Dictionary<Guid, string>();
        var (_, start, length) = Records(bank).FirstOrDefault(r => r.Kind == "STDT");
        if (length < 8) return names;
        var table = new Record(bank, start);
        if (table.Int() != 1) return names;   // DD1's table counts in three bytes; another kind would be read wrong
        const int none = 0xffffff;
        var nodes = table.List().Select(node => node.Three()).ToArray();
        var ids = table.List().Select(id => id.Id()).ToArray();
        int size = table.Short(), text = table.At;
        table.Skip(size);
        var leaves = table.Threes();
        var parents = table.Threes();
        var parts = new Stack<string>();
        for (int i = 0; i < ids.Length && i < leaves.Length; i++)
        {
            parts.Clear();
            for (int node = leaves[i]; node != none && node < nodes.Length && node < parents.Length && parts.Count < 64; node = parents[node])
                parts.Push(nodes[node] == none ? "" : Text(bank, text + nodes[node]));
            string name = string.Concat(parts);
            if (name.StartsWith("event:", StringComparison.Ordinal)) names[ids[i]] = name.Substring(6);
        }
        return names;
    }

    private static string Text(byte[] bytes, int at)
    {
        int end = Array.IndexOf(bytes, (byte)0, at);
        return Encoding.ASCII.GetString(bytes, at, (end < 0 ? bytes.Length : end) - at);
    }

    /// <summary>Every record of a bank with where its content lies. Banks are RIFF files: lists hold lists and records.</summary>
    private static IEnumerable<(string Kind, int Start, int Length)> Records(byte[] bank)
    {
        var lists = new Stack<(int At, int End)>();
        lists.Push((0, bank.Length));
        while (lists.Count > 0)
        {
            var (at, end) = lists.Pop();
            while (at + 8 <= end)
            {
                string kind = Encoding.ASCII.GetString(bank, at, 4);
                long next = at + 8L + BitConverter.ToUInt32(bank, at + 4);
                int stop = (int)Math.Min(end, next);
                next += next & 1;
                if (kind is "RIFF" or "LIST")
                {
                    if (next < end) lists.Push(((int)next, end));
                    at += 12;
                    end = stop;
                    continue;
                }
                yield return (kind, at + 8, stop - at - 8);
                if (next >= end) break;
                at = (int)next;
            }
        }
    }

    /// <summary>Reads one record from front to back.</summary>
    private struct Record
    {
        private readonly byte[] _bytes;
        public int At;

        public Record(byte[] bytes, int start)
        {
            _bytes = bytes;
            At = start;
        }

        public void Skip(int bytes) => At += bytes;
        public int Byte() => _bytes[At++];
        public int Int() { At += 4; return BitConverter.ToInt32(_bytes, At - 4); }
        public float Float() { At += 4; return BitConverter.ToSingle(_bytes, At - 4); }
        public int Short() { At += 2; return BitConverter.ToUInt16(_bytes, At - 2); }
        public int Three() { At += 3; return _bytes[At - 3] | _bytes[At - 2] << 8 | _bytes[At - 1] << 16; }

        public Guid Id()
        {
            var id = new byte[16];
            Buffer.BlockCopy(_bytes, At, id, 0, 16);
            At += 16;
            return new Guid(id);
        }

        public int[] Threes()
        {
            var numbers = new int[Short()];
            for (int i = 0; i < numbers.Length; i++) numbers[i] = Three();
            return numbers;
        }

        /// <summary>A list says how many it holds, and in its lowest bit whether all are of one size.</summary>
        public List<Record> List()
        {
            int header = Short(), count = header >> 1;
            bool even = (header & 1) != 0;
            int size = even && count > 0 ? Short() : 0;
            var items = new List<Record>(count);
            for (int i = 0; i < count; i++)
            {
                if (!even) size = Short();
                items.Add(new Record(_bytes, At));
                At += size;
            }
            return items;
        }
    }
}
