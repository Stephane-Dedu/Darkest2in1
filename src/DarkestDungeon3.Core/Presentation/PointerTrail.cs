using System;
using System.Collections.Generic;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// When the mouse has come onto a button and a sound should say so. The page names every button under the mouse
/// (<see cref="Over"/>) and asks once a picture (<see cref="CameOntoOne"/>). A button that was there a picture ago is not
/// new, even if it has moved a little; one that came up under a mouse at rest is silent; and a mouse that sweeps down
/// a list is heard now and then, and where it stops.
/// </summary>
public sealed class PointerTrail
{
    public const float Pause = .07f;
    private const float SameSize = 2f;

    private struct Area
    {
        public object What;
        public float X, Y, Width, Height;

        public bool Is(in Area other)
        {
            if (What != null || other.What != null) return Equals(What, other.What);
            return Math.Abs(Width - other.Width) < SameSize && Math.Abs(Height - other.Height) < SameSize
                && Math.Abs(X - other.X) < Width / 2f && Math.Abs(Y - other.Y) < Height / 2f;
        }
    }

    private List<Area> _under = new(), _before = new();
    private Area? _owed;
    private float _mouseX, _mouseY, _lastHeard = float.NegativeInfinity;

    /// <summary>A button under the mouse. Give <paramref name="what"/> for one whose place moves with the mouse.</summary>
    public void Over(float x, float y, float width, float height, object what = null) =>
        _under.Add(new Area { What = what, X = x, Y = y, Width = width, Height = height });

    /// <summary>Once a picture, after the page has named its buttons.</summary>
    public bool CameOntoOne(float mouseX, float mouseY, float now)
    {
        bool moved = mouseX != _mouseX || mouseY != _mouseY;
        (_mouseX, _mouseY) = (mouseX, mouseY);
        if (_owed is { } left && !Holds(_under, left)) _owed = null;
        if (moved)
            foreach (var area in _under)
                if (!Holds(_before, area)) _owed = area;
        (_under, _before) = (_before, _under);
        _under.Clear();
        if (_owed == null || now - _lastHeard < Pause) return false;
        _owed = null;
        _lastHeard = now;
        return true;
    }

    private static bool Holds(List<Area> areas, in Area wanted)
    {
        foreach (var area in areas)
            if (area.Is(wanted)) return true;
        return false;
    }
}
