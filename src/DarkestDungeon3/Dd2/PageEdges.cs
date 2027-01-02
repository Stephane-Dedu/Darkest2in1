using System;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// The scene behind a fight is a strip of the page, as wide as the screen and two thirds as high. DD2's close-ups look past its edges. Above it the place
/// goes on (<see cref="ExpeditionViewStage.AboveFight"/>), and where it was not drawn that high the strip does, mirrored; the torch does not reach far up
/// there. Below it lies DD2's bar at other times, and the page is black; in the close-up that is gone, and the floor goes on (<see cref="FloorAhead"/>).
/// </summary>
internal static class PageEdges
{
    private const float Wide = FightBackdropLayout.CanvasWidth, Scene = FightBackdropLayout.SceneHeight;

    private static Material _paint;
    private static Mesh _above, _floor;
    private static (Rect Strip, bool Drawn) _aboveOf;
    private static Rect _floorOf;

    /// <summary>Draw both onto the page, whose picture is being drawn.</summary>
    /// <param name="over">So many rows of the page's picture lie above the scene.</param>
    /// <param name="closeUp">How much of DD2's close-up is left.</param>
    internal static void Lay(Texture snapshot, float over, float closeUp)
    {
        if (_paint == null)
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            _paint = new Material(shader) { name = "DD3 beyond the page", hideFlags = HideFlags.HideAndDontSave };
        }
        // What is drawn at once is written as it is, unless it is told that the page holds sRGB.
        bool encodes = GL.sRGBWrite;
        GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
        try
        {
            var strip = FightBackdropLayout.SceneStrip(snapshot.width, snapshot.height);
            if (over > 0f)
            {
                var place = ExpeditionViewStage.Instance?.AboveFight;
                if (_above == null || _aboveOf != (strip, place != null)) (_aboveOf, _above) = ((strip, place != null), Above(_above, strip, place != null));
                Draw(_above, place != null ? place : snapshot, over, 1f);
            }
            if (closeUp <= 0f) return;
            if (_floor == null || _floorOf != strip) (_floorOf, _floor) = (strip, Floor(_floor, strip));
            Draw(_floor, snapshot, over + Scene, closeUp);
        }
        finally { GL.sRGBWrite = encodes; }
    }

    private static void Draw(Mesh sheet, Texture picture, float down, float seen)
    {
        _paint.mainTexture = picture;
        _paint.color = new Color(1f, 1f, 1f, seen);
        if (_paint.SetPass(0)) Graphics.DrawMeshNow(sheet, Matrix4x4.Translate(new Vector3(0f, down, 0f)));
    }

    private static Mesh Above(Mesh old, Rect strip, bool drawn)
    {
        const float over = FightBackdropLayout.Over;
        var part = drawn ? FightBackdropLayout.AboveScene : new Rect(strip.x, strip.yMax, strip.width, -strip.height * over / Scene);
        return Sheet(old, 1, 18, over, (x, down) =>
        {
            float up = (over - down) / over;
            return (new Vector3(x * Wide, down - over, 0f), new Vector2(part.x + part.width * x, part.y + part.height * up), FloorAhead.LightAbove(over - down));
        });
    }

    private static Mesh Floor(Mesh old, Rect strip) => Sheet(old, 16, 24, FloorAhead.Deep, (x, below) =>
    {
        var (above, wider) = FloorAhead.At(below);
        return (new Vector3(x * Wide, below, 0f), new Vector2(strip.x + strip.width * (.5f + (x - .5f) / wider), strip.y + strip.height * above / Scene), FloorAhead.Light(below));
    });

    // A sheet of so many squares: where each corner lies on the page, where in the picture, and how light it is there.
    private static Mesh Sheet(Mesh old, int across, int down, float high, Func<float, float, (Vector3 At, Vector2 Place, float Light)> corner)
    {
        var corners = new Vector3[(across + 1) * (down + 1)];
        var places = new Vector2[corners.Length];
        var light = new Color[corners.Length];
        var faces = new int[across * down * 6];
        for (int row = 0, at = 0, face = 0; row <= down; row++)
            for (int column = 0; column <= across; column++, at++)
            {
                float lit;
                (corners[at], places[at], lit) = corner(column / (float)across, high * row / down);
                light[at] = new Color(lit, lit, lit, 1f);
                if (row == down || column == across) continue;
                int next = at + across + 1;
                (faces[face++], faces[face++], faces[face++], faces[face++], faces[face++], faces[face++]) = (at, at + 1, next + 1, next + 1, next, at);
            }
        if (old != null) UnityEngine.Object.Destroy(old);
        return new Mesh { name = "DD3 beyond the page", hideFlags = HideFlags.HideAndDontSave, vertices = corners, uv = places, colors = light, triangles = faces };
    }
}
