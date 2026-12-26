using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>One of DD1's sound events: what it plays, and the marks its composer left on it.</summary>
public sealed class FmodEvent
{
    /// <summary>Its recordings, by sample name. DD1 plays one of them.</summary>
    public IReadOnlyList<string> Samples = Array.Empty<string>();
    /// <summary>Seconds from the start, in order. The Ancestor's subtitles turn to their next part at these.</summary>
    public IReadOnlyList<float> Marks = Array.Empty<float>();
}

/// <summary>
/// DD1's sound events by name ("/vo/bad/trap_01"). DD2's FMOD Studio can't load DD1's banks, but each bank lists its
/// events in plain records before the recordings: an event names its timeline, the timeline holds instruments and marks,
/// an instrument names a recording. The names of the events are kept apart, in the master strings bank.
/// </summary>
public static class FmodEvents
{
    private const float Rate = 48000f;   // timelines count in 48 kHz samples, whatever the recordings are

    /// <summary>The events of one bank. <paramref name="recordings"/> is that bank's own index.</summary>
    public static Dictionary<string, FmodEvent> Load(string stringsBank, string bank, Fsb5Index recordings)
    {
        var events = new Dictionary<string, FmodEvent>(StringComparer.Ordinal);
        var chunk = recordings.Chunks.FirstOrDefault(c => c.File == bank);
        if (chunk == null || !File.Exists(stringsBank)) return events;
        var names = Names(File.ReadAllBytes(stringsBank));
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
        var timelines = new Dictionary<Guid, (List<Guid> Instruments, List<float> Marks)>();
        var found = new List<(Guid Event, Guid Timeline)>();
        var chooser = Guid.Empty;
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
                case "WAIB": players[record.Id()] = new List<Guid> { record.Id() }; break;
                case "MUIB": chooser = record.Id(); break;
                case "PLST":
                    record.Skip(8);
                    players[chooser] = record.List().Select(choice => choice.Id()).ToList();
                    break;
                case "TLNB":
                    var timeline = record.Id();
                    record.Skip(16);
                    var instruments = record.List().Concat(record.List()).Select(box => box.Id()).ToList();
                    record.List();
                    var marks = record.List().Select(mark => { mark.Skip(16); return mark.Int() / Rate; }).OrderBy(t => t).ToList();
                    timelines[timeline] = (instruments, marks);
                    break;
                case "EVTB":
                    var id = record.Id();
                    record.Skip(16);
                    found.Add((id, record.Id()));
                    break;
            }
        }
        foreach (var (id, line) in found)
            if (names.TryGetValue(id, out string name) && timelines.TryGetValue(line, out var timeline))
                events[name] = new FmodEvent { Samples = timeline.Instruments.SelectMany(i => Played(i, 0)).ToList(), Marks = timeline.Marks };
        return events;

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
        public int Int() { At += 4; return BitConverter.ToInt32(_bytes, At - 4); }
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
