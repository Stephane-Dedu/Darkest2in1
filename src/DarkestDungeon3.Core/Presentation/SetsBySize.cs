using System;
using System.Collections.Generic;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>A set of something for each size that is asked for. One that nobody has asked for in a while is given away.</summary>
public sealed class SetsBySize<T> where T : class
{
    private sealed class Kept
    {
        public (int Width, int Height, int Kind) Size;
        public T Set;
        public double Asked;
    }

    private readonly List<Kept> _kept = new();
    private readonly double _patience;

    /// <param name="patience">How many seconds a set waits for the next one who needs it.</param>
    public SetsBySize(double patience) => _patience = patience;

    public int Count => _kept.Count;

    public T Of(int width, int height, int kind, double now, Func<T> make)
    {
        var size = (width, height, kind);
        foreach (var one in _kept)
            if (one.Size == size)
            {
                one.Asked = now;
                return one.Set;
            }
        var made = new Kept { Size = size, Set = make(), Asked = now };
        _kept.Add(made);
        return made.Set;
    }

    /// <summary>Takes out a set that has waited too long, or null when there is none.</summary>
    public T Forgotten(double now)
    {
        int at = _kept.FindIndex(one => now - one.Asked > _patience);
        if (at < 0) return null;
        var set = _kept[at].Set;
        _kept.RemoveAt(at);
        return set;
    }
}
