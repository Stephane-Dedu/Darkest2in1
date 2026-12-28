using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>A close-up as the page asks for it, frame by frame.</summary>
internal struct CloseView
{
    /// <summary>The hero, and where the road's own view shows them.</summary>
    public uint Hero;
    public float X;
    /// <summary>How near the camera is, 0 to 1, and how much larger than on the road the hero stands there.</summary>
    public float Near, Size;
    /// <summary>How much lower on the page than <see cref="CloseUp.ChestY"/> it shows a hero's chest.</summary>
    public float Lower;
    /// <summary>What the place and the others lose of their light.</summary>
    public float Dark;
    /// <summary>What is left of the colours, and how far they have gone over to <see cref="Grade"/>.</summary>
    public float Coloured, Graded;
    public CloseColours.Grade Grade;
    /// <summary>A hero at work: how much brighter than on the road they and the thing on this square are (0: a tested
    /// resolve, which has a light of its own), and how far the thing swells as it gives way.</summary>
    public float Lit, Swell;
    public int Spot;
}

internal sealed partial class ExpeditionViewStage
{
    private readonly CloseColours _closeColours = new();
    private CloseView _close;
    private int _closeAsked = -10;
    private bool _closed;

    // How much of the light of a resolve's close-up falls on a hero at work: many of them wear black.
    private const float WorkLight = .45f;

    private bool Closing => Time.frameCount - _closeAsked <= 2;

    /// <summary>The camera goes in on a hero while the page asks for it in every frame.</summary>
    internal void CloseOn(in CloseView view)
    {
        _close = view;
        _closeAsked = Time.frameCount;
    }

    /// <summary>How near the camera was when it drew the party's last picture.</summary>
    internal float NearShown { get; private set; }

    /// <summary>The party's last picture, also while no new one comes for a moment.</summary>
    internal Texture ClosePicture => _partyTarget != null && _partyTarget.IsCreated() ? _partyTarget : null;

    /// <summary>The camera's hero steps into the light, the others lose theirs with the place.</summary>
    internal HeroLight LightFor(uint hero, in HeroLight light)
    {
        if (!Closing) return light;
        if (hero != _close.Hero) return light.Dimmed(CloseLight);
        var seen = _close.Grade == CloseColours.Grade.Virtue ? HeroLight.Exalted : HeroLight.Seen;
        if (_close.Lit <= 0f) return HeroLight.Mix(in light, in seen, _close.Near);
        var brighter = light.Scaled(_close.Lit);
        return HeroLight.Mix(in brighter, in seen, WorkLight * _close.Near);
    }

    /// <summary>The colour table of the party's picture: DD2's, or its way over to one of DD1's.</summary>
    internal Texture PartyTable => !Closing ? ColourTable
        : _closeColours.Between(_close.Grade, _close.Coloured, _close.Graded) ?? ColourTable;

    /// <summary>What is left of the place's light. DD1 darkens finished colours, a camera's picture is still made of light.</summary>
    private float CloseLight => Closing ? Mathf.Pow(1f - _close.Dark, 2.2f) : 1f;

    /// <summary>The thing the hero lays hands on, which shares their light.</summary>
    private bool IsAtHand(in SceneStand stand) => Closing && _close.Lit > 0f && stand.Spot == _close.Spot;

    /// <summary>Where the thing on this square (-1: in this room) stands on the road's strip, and how far it reaches from there
    /// to the left (below 0), to the right and up. Null when the place does not show it.</summary>
    internal (float X, float Left, float Right, float High)? ThingAt(int spot)
    {
        if (_choice == null || !Shows(spot) || !TryStand(spot, out var stand) || stand.Place != _choice
            || PropIndex?.TryGet(stand.Name, out var size) != true) return null;
        return (_choice.AnchorX + (stand.X - _viewX) * 1920f / _choice.Width, size.Left, size.Right, size.High);
    }

    /// <summary>The road's camera leaves the fight's place for a hero, and comes back to it.</summary>
    private bool ClosesInFight(Driver driver) => driver is { Phase: Phase.Fighting } && (Closing || _closed);

    /// <summary>What the close-up asks of this frame's pictures. True: they must be drawn anew.</summary>
    private bool TickCloseUp()
    {
        _closeColours.Prepare(ColourTable);
        bool now = Closing, moved = now || _closed;
        _closed = now;
        return moved;
    }

    /// <summary>The road's camera on its way to the hero: lower, nearer and with a wider lens, so that the place opens up
    /// behind them.</summary>
    private void CloseCamera(ExpeditionViewPack.Scene scene, float x, ref Vector3 eye, ref Vector3 aim, ref float width,
        ref float horizontal, ref float vertical)
    {
        if (!Closing || _close.Near <= 0f) return;
        const float Away = 13f, Height = 2.1f;
        float unit = scene.Width / 19.2f, near = _close.Near;
        var hero = Origin + Vector3.right * (x + (_close.X - scene.AnchorX) / 1920f * scene.Width);
        eye = Vector3.Lerp(eye, hero + new Vector3(0f, Height, -Away) * unit, near);
        aim = Vector3.Lerp(aim, hero + Vector3.up * (CloseUp.Chest * unit), near);
        width = Mathf.Lerp(width, 28.8f / (_close.Size * Away) * Near, near);
        horizontal = Mathf.Lerp(horizontal, .5f, near);
        vertical = Mathf.Lerp(vertical, 1f - (CloseUp.ChestY + _close.Lower) / 1080f, near);
    }
}
