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

/// <summary>The road's camera goes in on a hero: their resolve is tested, or they lay hands on a thing of the place. What the page asks for
/// (<see cref="CloseView"/>) comes from here to the camera, to the colours of the picture and to all that gives light.</summary>
internal sealed class CloseUpShot
{
    // How much of the light of a resolve's close-up falls on a hero at work: many of them wear black.
    private const float WorkLight = .45f;

    private readonly CloseColours _colours = new();
    private CloseView _view;
    private int _asked = -10;
    private bool _wasOn;

    /// <summary>The page asks for it in every frame.</summary>
    internal bool On => Time.frameCount - _asked <= 2;

    /// <summary>What it asked for last.</summary>
    internal ref readonly CloseView View => ref _view;

    internal void Show(in CloseView view)
    {
        _view = view;
        _asked = Time.frameCount;
    }

    /// <summary>What is left of the place's light. DD1 darkens finished colours, a camera's picture is still made of light.</summary>
    internal float Light => On ? Mathf.Pow(1f - _view.Dark, 2.2f) : 1f;

    /// <summary>The camera's hero steps into the light, the others lose theirs with the place.</summary>
    internal HeroLight LightFor(uint hero, in HeroLight light)
    {
        if (!On) return light;
        if (hero != _view.Hero) return light.Dimmed(Light);
        var seen = _view.Grade == CloseColours.Grade.Virtue ? HeroLight.Exalted : HeroLight.Seen;
        if (_view.Lit <= 0f) return HeroLight.Mix(in light, in seen, _view.Near);
        var brighter = light.Scaled(_view.Lit);
        return HeroLight.Mix(in brighter, in seen, WorkLight * _view.Near);
    }

    /// <summary>The colour table of the party's picture: DD2's, or its way over to one of DD1's.</summary>
    internal Texture Table(Texture plain) => !On ? plain : _colours.Between(_view.Grade, _view.Coloured, _view.Graded) ?? plain;

    /// <summary>The thing the hero lays hands on, which shares their light.</summary>
    internal bool IsAtHand(in SceneStand stand) => On && _view.Lit > 0f && stand.Spot == _view.Spot;

    /// <summary>The road's camera leaves the fight's place for a hero, and comes back to it.</summary>
    internal bool InFight(Driver driver) => driver is { Phase: Phase.Fighting } && (On || _wasOn);

    /// <summary>What the close-up asks of this frame's pictures. True: they must be drawn anew.</summary>
    internal bool Tick(Texture plain)
    {
        _colours.Prepare(plain);
        bool now = On, moved = now || _wasOn;
        _wasOn = now;
        return moved;
    }

    /// <summary>The road's camera on its way to the hero: lower, nearer and with a wider lens, so that the place opens up
    /// behind them.</summary>
    internal void Aim(ExpeditionViewPack.Scene scene, float x, ref Vector3 eye, ref Vector3 aim, ref float width,
        ref float horizontal, ref float vertical)
    {
        if (!On || _view.Near <= 0f) return;
        const float Away = 13f, Height = 2.1f;
        float unit = scene.Width / 19.2f, near = _view.Near;
        var hero = ExpeditionViewStage.Origin + Vector3.right * (x + (_view.X - scene.AnchorX) / 1920f * scene.Width);
        eye = Vector3.Lerp(eye, hero + new Vector3(0f, Height, -Away) * unit, near);
        aim = Vector3.Lerp(aim, hero + Vector3.up * (CloseUp.Chest * unit), near);
        width = Mathf.Lerp(width, 28.8f / (_view.Size * Away) * ExpeditionViewStage.Near, near);
        horizontal = Mathf.Lerp(horizontal, .5f, near);
        vertical = Mathf.Lerp(vertical, 1f - (CloseUp.ChestY + _view.Lower) / 1080f, near);
    }

    internal void Dispose() => _colours.Dispose();
}
