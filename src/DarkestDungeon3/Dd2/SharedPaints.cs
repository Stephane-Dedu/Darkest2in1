using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// Every page of paint once on the graphics card, however many places wear it. The packs name a page after its content,
/// and a region's ground, lamps and flames are in all of its places: seven copies of them used to be read and kept.
/// Each place holds the pages it wears; a page goes with the last hold.
/// </summary>
internal static class SharedPaints
{
    private static readonly Dictionary<string, Page> Pages = new(StringComparer.Ordinal);
    private static readonly Dictionary<int, Page> Shown = new();      // by the texture
    private static readonly ConcurrentQueue<Page> Returned = new();    // by readers whose place is not wanted any more
    private static int _home;

    /// <summary>Unity's own thread, every frame: pages that readers gave back go here.</summary>
    internal static void Tick()
    {
        _home = Thread.CurrentThread.ManagedThreadId;
        while (Returned.TryDequeue(out var page)) page.Release();
    }

    internal sealed class Page
    {
        private readonly string _name;
        private PaintedPicture _picture;
        private Texture2D _texture;
        private bool _shown;
        internal int Holds;

        internal Page(string name) => _name = name;

        internal int Bytes { get; private set; }

        /// <summary>On a reader's thread: the first who needs it reads it, and whoever comes meanwhile waits for that. True for the first.</summary>
        internal bool Read(string file)
        {
            lock (this)
            {
                if (_picture != null || _shown) return false;
                _picture = PaintedPicture.Load(file);
                Bytes = _picture.Blocks.Length;
                return true;
            }
        }

        /// <summary>The page on the graphics card.</summary>
        /// <param name="brought">It was not there yet: that was work enough for one frame.</param>
        internal Texture2D Show(out bool brought)
        {
            lock (this)
            {
                brought = !_shown;
                if (_shown) return _texture;
                _texture = Pictures.Show(_picture, _name);
                Shown[_texture.GetInstanceID()] = this;
                (_shown, _picture) = (true, null);
                return _texture;
            }
        }

        /// <summary>One place less that wears it. On any thread.</summary>
        internal void Release()
        {
            if (Thread.CurrentThread.ManagedThreadId != _home) { Returned.Enqueue(this); return; }
            lock (Pages)
            {
                if (--Holds > 0) return;
                if (Pages.TryGetValue(_name, out var known) && known == this) Pages.Remove(_name);
            }
            lock (this)
            {
                _picture?.Dispose();
                _picture = null;
                if (_texture is null) return;
                Shown.Remove(_texture.GetInstanceID());
                UnityEngine.Object.Destroy(_texture);
                _texture = null;
            }
        }
    }

    /// <summary>The page of this file, held for the caller. On any thread.</summary>
    internal static Page Hold(string file)
    {
        string name = Path.GetFileName(file);
        lock (Pages)
        {
            if (!Pages.TryGetValue(name, out var page)) Pages[name] = page = new Page(name);
            page.Holds++;
            return page;
        }
    }

    /// <summary>What a place owned goes: its own things for good, the pages it wore with their last wearer.</summary>
    internal static void Discard(List<UnityEngine.Object> owned)
    {
        foreach (var thing in owned)
            if (thing is Texture2D && Shown.TryGetValue(thing.GetInstanceID(), out var page)) page.Release();
            else if (thing != null) UnityEngine.Object.Destroy(thing);
        owned.Clear();
    }
}
