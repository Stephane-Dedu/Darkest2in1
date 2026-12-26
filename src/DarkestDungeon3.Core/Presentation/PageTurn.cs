using System;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// One page giving way to the next through black: the page darkens, the change happens once black has been on screen,
/// and the new page brightens. A long frame counts as a short one, so a page that was slow to appear still brightens.
/// </summary>
public sealed class PageTurn
{
    public const float Darken = .2f, Brighten = .4f, LongestStep = .05f;

    private float _dark;
    private bool _blackShown;
    private Action _change;

    /// <summary>0: the page is plain to see. 1: black.</summary>
    public float Dark => _dark * _dark * (3f - 2f * _dark);

    /// <summary>The page is on its way out: what the player clicks on it no longer counts.</summary>
    public bool Leaving => _change != null;

    /// <summary>Darken this page, then make the change. A second request while a page is leaving is ignored.</summary>
    public void To(Action change)
    {
        if (_change != null || change == null) return;
        _change = change;
        _blackShown = false;
    }

    /// <summary>The page changed by itself: the new one comes up from black.</summary>
    public void FromBlack()
    {
        if (_change == null) _dark = 1f;
    }

    /// <summary>Once per frame.</summary>
    public void Advance(float seconds)
    {
        float step = Math.Min(Math.Max(0f, seconds), LongestStep);
        if (_change == null)
        {
            _dark = Math.Max(0f, _dark - step / Brighten);
            return;
        }
        if (_dark < 1f)
        {
            _dark = Math.Min(1f, _dark + step / Darken);
            return;
        }
        // The change can take a while (loading): black must be on screen before it starts.
        if (!_blackShown) { _blackShown = true; return; }
        var change = _change;
        _change = null;
        change();
    }
}
