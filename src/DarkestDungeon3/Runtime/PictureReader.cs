using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;

namespace DarkestDungeon3.Runtime;

/// <summary>
/// Reads DD1's pictures from the disk and unpacks them beside the game, a few at a time; Unity's own thread only hands them to the
/// graphics card, for some milliseconds a frame. Each reader uses the same memory again and again.
/// </summary>
internal sealed class PictureReader
{
    private const long Handful = 131072;        // so many bytes of small files are read in one go

    private readonly Queue<(string Path, long Bytes)> _line = new();
    private readonly Queue<string> _first = new();
    private readonly Dictionary<string, Worker> _waiting = new(StringComparer.Ordinal);      // who is at it, or null while it stands in line
    private readonly Worker[] _workers;
    private readonly Func<IntPtr, int, int, string, Texture2D> _show;
    private readonly Action<string, Texture2D, string> _done;

    private sealed class Worker
    {
        public readonly List<string> Paths = new();
        public readonly List<(int Width, int Height, string Error)> Read = new();
        public readonly List<NativeBytes> Rooms = new();
        public Task Work;
        private byte[] _file = Array.Empty<byte>();

        /// <summary>On a thread of its own.</summary>
        public void Run()
        {
            for (int i = 0; i < Paths.Count; i++)
            {
                try
                {
                    int length = Bring(Paths[i]), room = i;
                    var (width, height) = PngImage.Unpack(_file, length, topDown: false, bytes =>
                    {
                        if (Rooms.Count <= room) Rooms.Add(null);
                        return (Rooms[room] = NativeBytes.AtLeast(Rooms[room], bytes)).Address;
                    });
                    Read.Add((width, height, null));
                }
                catch (Exception ex)
                {
                    if (Rooms.Count <= i) Rooms.Add(null);
                    Read.Add((0, 0, ex.Message));
                }
            }
        }

        private int Bring(string path)
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1);
            int length = (int)Math.Min(file.Length, int.MaxValue);
            if (_file.Length < length) _file = new byte[Math.Max(length, (int)Handful)];
            for (int at = 0, n; at < length; at += n)
                if ((n = file.Read(_file, at, length - at)) <= 0) throw new EndOfStreamException("The file ends early");
            return length;
        }

        public void Rest()
        {
            foreach (var room in Rooms) room?.Dispose();
            Rooms.Clear();
            _file = Array.Empty<byte>();
        }
    }

    /// <param name="show">Brings a picture of four bytes a point, the lowest line first, to the card: where it lies, its width and height, its name.</param>
    /// <param name="done">Is told of every picture that was asked for: its texture, or why there is none.</param>
    internal PictureReader(int workers, Func<IntPtr, int, int, string, Texture2D> show, Action<string, Texture2D, string> done)
    {
        _workers = Enumerable.Range(0, Math.Max(1, workers)).Select(_ => new Worker()).ToArray();
        (_show, _done) = (show, done);
    }

    /// <summary>So many pictures are still on their way.</summary>
    internal int Left => _waiting.Count;

    internal bool Waits(string path) => _waiting.ContainsKey(path);

    /// <summary>It will be wanted some time.</summary>
    internal void Ask(string path, long bytes)
    {
        if (_waiting.ContainsKey(path)) return;
        _waiting.Add(path, null);
        _line.Enqueue((path, bytes));
    }

    /// <summary>It will be wanted soon: before all those, also when it is one of them.</summary>
    internal void AskFirst(string path)
    {
        if (_waiting.TryGetValue(path, out var at) && at != null) return;
        _waiting[path] = null;
        _first.Enqueue(path);
    }

    /// <summary>It is wanted now. Where somebody is at it already, he is waited for; otherwise it is the caller's to read, and nobody else's.</summary>
    internal void Want(string path)
    {
        if (!_waiting.TryGetValue(path, out var at)) return;
        if (at == null) { _waiting.Remove(path); return; }        // it still stands in line: whoever comes to it leaves it out
        using var _ = FrameTally.Time("pictures waited for");
        Hand(at);
    }

    /// <summary>Every frame. At least one reader's work goes to the card, if any is ready; the others have to wait once the time is up.</summary>
    internal void Tick(double milliseconds)
    {
        if (_waiting.Count == 0 && _line.Count == 0 && _first.Count == 0) return;
        var spent = Stopwatch.StartNew();
        foreach (var worker in _workers)
        {
            if (worker.Work is { IsCompleted: true } && spent.Elapsed.TotalMilliseconds < milliseconds) Hand(worker);
            if (worker.Work == null) Next(worker);
        }
        if (_workers.All(worker => worker.Work == null))
            foreach (var worker in _workers) worker.Rest();
    }

    private void Next(Worker worker)
    {
        long bytes = 0L;
        while (worker.Paths.Count == 0 && _first.Count > 0) Take(worker, _first.Dequeue());
        if (worker.Paths.Count == 0)
            while (_line.Count > 0 && (worker.Paths.Count == 0 || bytes + _line.Peek().Bytes <= Handful))
                if (_line.Dequeue() is var next && Take(worker, next.Path)) bytes += next.Bytes;
        if (worker.Paths.Count == 0) return;
        worker.Read.Clear();
        worker.Work = Task.Run(worker.Run);
    }

    private bool Take(Worker worker, string path)
    {
        if (!_waiting.TryGetValue(path, out var at) || at != null) return false;
        _waiting[path] = worker;
        worker.Paths.Add(path);
        return true;
    }

    private void Hand(Worker worker)
    {
        worker.Work.GetAwaiter().GetResult();
        for (int i = 0; i < worker.Paths.Count; i++)
        {
            string path = worker.Paths[i];
            _waiting.Remove(path);
            var (width, height, error) = worker.Read[i];
            Texture2D texture = null;
            try { if (error == null) texture = _show(worker.Rooms[i].Address, width, height, "DD1 " + Path.GetFileName(path)); }
            catch (Exception ex) { error = ex.Message; }
            _done(path, texture, error);
        }
        worker.Paths.Clear();
        worker.Work = null;
    }
}
