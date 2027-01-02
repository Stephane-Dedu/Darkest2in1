using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>A part of a place that is up, as it can be drawn by hand for any camera.</summary>
internal readonly struct SceneMesh
{
    public readonly Mesh Mesh;
    /// <summary>Its paint, and the one it wears in a place that stands the other way round (<see cref="PaintedBuilder.Cache"/>).</summary>
    public readonly Material Paint, Turned;
    public readonly Matrix4x4 Local;
    public readonly PaintedScenery.Part Part;
    public readonly int Index, Drawings;
    public readonly IPaintedMotion Motion;

    public SceneMesh(Mesh mesh, Material paint, Material turned, Matrix4x4 local, PaintedScenery.Part part, int index,
        int drawings, IPaintedMotion motion)
    {
        Mesh = mesh;
        Paint = paint;
        Turned = turned;
        Local = local;
        Part = part;
        Index = index;
        Drawings = drawings;
        Motion = motion;
    }
}

internal interface IPaintedMotion
{
    void Show(float seconds);
}
