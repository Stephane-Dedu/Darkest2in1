using System;
using System.Collections.Generic;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// The eye over the valley. It flies from one view to the next in an arc, starting and landing softly, and can turn off
/// toward another view at any moment without a jolt.
/// </summary>
public sealed class EstateCamera
{
    // Eye and what it looks at: x, y, z each.
    private const int Numbers = 6, Height = 1;

    private readonly float[] _from = new float[Numbers], _speed = new float[Numbers], _to = new float[Numbers];
    private readonly float[] _at = new float[Numbers], _pace = new float[Numbers];
    private readonly Dictionary<string, (float From, float Now)> _near = new(StringComparer.Ordinal);
    private float _time, _length, _lift;
    private bool _placed;

    /// <summary>The region it is at or on its way to, or null for the whole valley.</summary>
    public string Location { get; private set; }

    public PaintedEstate.View View => new(new HamletLayout.Point(_at[0], _at[1], _at[2]), new HamletLayout.Point(_at[3], _at[4], _at[5]));

    /// <summary>How close it is to a region: 0 from everywhere else, 1 at its close view.</summary>
    public float Near(string location) => location != null && _near.TryGetValue(location, out var near) ? near.Now : 0;

    /// <summary>Comes down to the whole valley from farther away.</summary>
    public void Enter()
    {
        Set(EstateViews.Approach, _at);
        Array.Clear(_pace, 0, Numbers);
        _near.Clear();
        _placed = true;
        Location = null;
        Set(EstateViews.Valley, _to);
        Begin();
    }

    public void Fly(string location)
    {
        if (_placed && location == Location) return;
        Location = location;
        Set(EstateViews.Of(location), _to);
        if (location != null && !_near.ContainsKey(location)) _near.Add(location, default);
        if (_placed) { Begin(); return; }
        _placed = true;
        Settle();
    }

    /// <summary>Is there at once.</summary>
    public void Settle()
    {
        _time = _length;
        Array.Copy(_to, _at, Numbers);
        Array.Clear(_pace, 0, Numbers);
        foreach (string location in new List<string>(_near.Keys)) _near[location] = (0, location == Location ? 1 : 0);
    }

    public void Reset()
    {
        _placed = false;
        Location = null;
        _near.Clear();
    }

    public void Step(float seconds)
    {
        if (!(seconds > 0) || float.IsInfinity(seconds) || _time >= _length) return;
        _time = Math.Min(_time + Math.Min(seconds, .1f), _length);
        float s = _time / _length, left = 1 - s;
        // Quintic curves: how far along the way, and what is left of the speed it had when it turned off.
        float way = s * s * s * (10 - 15 * s + 6 * s * s), wayPace = 30 * s * s * left * left / _length;
        float drift = _length * (s - 6 * s * s * s + 8 * s * s * s * s - 3 * s * s * s * s * s);
        float driftPace = 1 - 18 * s * s + 32 * s * s * s - 15 * s * s * s * s;
        for (int i = 0; i < Numbers; i++)
        {
            _at[i] = _from[i] + (_to[i] - _from[i]) * way + _speed[i] * drift;
            _pace[i] = (_to[i] - _from[i]) * wayPace + _speed[i] * driftPace;
        }
        _at[Height] += _lift * 16 * s * s * left * left;
        _pace[Height] += _lift * 32 * s * left * (1 - 2 * s) / _length;
        foreach (string location in new List<string>(_near.Keys))
        {
            float start = _near[location].From;
            _near[location] = (start, start + ((location == Location ? 1 : 0) - start) * way);
        }
    }

    private void Begin()
    {
        Array.Copy(_at, _from, Numbers);
        Array.Copy(_pace, _speed, Numbers);
        foreach (string location in new List<string>(_near.Keys)) _near[location] = (_near[location].Now, _near[location].Now);
        float x = _to[0] - _from[0], y = _to[1] - _from[1], z = _to[2] - _from[2];
        float across = (float)Math.Sqrt(x * x + z * z);
        _length = .8f + (float)Math.Sqrt(across * across + y * y) / 240;
        // From one region to the next it rises over the roofs between them. Down from the hill it needs no arc.
        _lift = .22f * across * Math.Max(0, 1 - Math.Abs(y) / 60);
        _time = 0;
    }

    private static void Set(in PaintedEstate.View view, float[] to)
    {
        (to[0], to[1], to[2]) = (view.Eye.X, view.Eye.Y, view.Eye.Z);
        (to[3], to[4], to[5]) = (view.Look.X, view.Look.Y, view.Look.Z);
    }
}
