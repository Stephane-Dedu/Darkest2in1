using System; // woven
using System.Collections.Concurrent; // woven
using System.Collections.Generic; // woven
using System.IO; // woven
using System.Text; // woven
using Newtonsoft.Json.Linq; // woven

namespace DarkestDungeon3.Core.Presentation;

public static class PackFiles
{
    public const int HeaderBytes = 16, MaxIndexBytes = 1048576;
    private static readonly ConcurrentDictionary<string, Volumes> Known = new(StringComparer.OrdinalIgnoreCase);

    private sealed class Volumes
    {
        public string Base;
        public DateTime Written;
        public long FirstLength, VolumeBytes, DataStart;
        public readonly Dictionary<string, (long Offset, long Length)> Files = new(StringComparer.OrdinalIgnoreCase);
    }

    public static bool Exists(string path)
    {
        long offset;
        long length;
        if (!File.Exists(path)) return Find(path, out offset, out length) != null;
        return true;
    }

    public static long Length(string path)
    {
        var loose = new FileInfo(path);
        if (!loose.Exists)
        {
            if (Find(path, out var _, out var length) == null) return -1L;
            return length;
        }
        return loose.Length;
    }

    public static Stream OpenRead(string path)
    {
        if (File.Exists(path)) return File.OpenRead(path);
        long offset;
        long length;
        var volumes = Find(path, out offset, out length);
        if (volumes != null) return new Section(volumes.Base, volumes.VolumeBytes, volumes.DataStart + offset, length);
        throw new FileNotFoundException("The pack has no such file", path);
    }

    public static byte[] ReadAllBytes(string path)
    {
        if (File.Exists(path)) return File.ReadAllBytes(path);
        using var file = OpenRead(path);
        var bytes = new byte[file.Length];
        Fill(file, bytes);
        return bytes;
    }

    public static string ReadAllText(string path)
    {
        if (File.Exists(path)) return File.ReadAllText(path);
        using var read = new StreamReader(OpenRead(path), Encoding.UTF8);
        return read.ReadToEnd();
    }

    private static Volumes Find(string path, out long offset, out long length)
    {
        offset = (length = 0L);
        string folder = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(folder)) return null;
        var first = new FileInfo(Volume(folder, 0L));
        if (!first.Exists) return null;
        if (!Known.TryGetValue(folder, out var volumes) || volumes.Written != first.LastWriteTimeUtc
            || volumes.FirstLength != first.Length)
            volumes = (Known[folder] = ReadIndex(folder, first));
        if (!volumes.Files.TryGetValue(Path.GetFileName(path), out (long, long) place)) return null;
        (offset, length) = place;
        return volumes;
    }

    private static string Volume(string folder, long number) => folder + "." + number.ToString("000");

    private static Volumes ReadIndex(string folder, FileInfo first)
    {
        using var file = first.OpenRead();
        var head = new byte[16];
        Fill(file, head);
        int indexBytes = BitConverter.ToInt32(head, 8);
        int volumeBytes = BitConverter.ToInt32(head, 12);
        if (head[0] != 68 || head[1] != 68 || head[2] != 51 || head[3] != 86 || BitConverter.ToInt32(head, 4) != 1
            || indexBytes < 2 || indexBytes > MaxIndexBytes || volumeBytes < 16 + indexBytes)
            throw new InvalidDataException("Not a scenery pack volume: " + first.Name);
        var index = new byte[indexBytes];
        Fill(file, index);
        var volumes = new Volumes { Base = folder, Written = first.LastWriteTimeUtc, FirstLength = first.Length,
            VolumeBytes = volumeBytes, DataStart = 16 + indexBytes };
        foreach (var item in JArray.Parse(Encoding.UTF8.GetString(index)))
        {
            string name = (string)item[0];
            long offset = (long)item[1];
            long length = (long)item[2];
            if (string.IsNullOrEmpty(name) || Path.GetFileName(name) != name || offset < 0 || length < 0
                || volumes.Files.ContainsKey(name))
                throw new InvalidDataException("Scenery pack volume has a bad index: " + first.Name);
            volumes.Files.Add(name, (offset, length));
        }
        return volumes;
    }

    private static void Fill(Stream from, byte[] to)
    {
        int read;
        for (int at = 0; at < to.Length; at += read)
        {
            read = from.Read(to, at, to.Length - at);
            if (read <= 0) throw new EndOfStreamException("A scenery pack file ends early");
        }
    }

    private sealed class Section : Stream
    {
        private readonly string _folder;
        private readonly long _volumeBytes, _start;
        private long _at;
        private FileStream _volume;
        private long _number = -1L;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length { get; }

        public override long Position
        {
            get => _at;
            set => throw new NotSupportedException();
        }

        public Section(string folder, long volumeBytes, long start, long length)
        {
            _folder = folder;
            _volumeBytes = volumeBytes;
            _start = start;
            Length = length;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            count = (int)Math.Min(count, Length - _at);
            if (count <= 0) return 0;
            long num = _start + _at;
            long number = num / _volumeBytes;
            long inside = num % _volumeBytes;
            if (number != _number)
            {
                _volume?.Dispose();
                _volume = new FileStream(Volume(_folder, number), FileMode.Open, FileAccess.Read, FileShare.Read);
                _number = number;
            }
            if (_volume.Position != inside) _volume.Position = inside;
            int read = _volume.Read(buffer, offset, (int)Math.Min(count, _volumeBytes - inside));
            if (read <= 0)
                throw new EndOfStreamException("A scenery pack volume ends early: " + Path.GetFileName(_volume.Name));
            _at += read;
            return read;
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing) _volume?.Dispose();
            base.Dispose(disposing);
        }
    }
}
