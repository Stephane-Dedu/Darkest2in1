using System;
using System.Collections.Generic;
using System.IO;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>What an animation does when it has played through.</summary>
internal enum SpineEnd { GoRound, Vanish, Stay }

/// <summary>Plays one of DD1's small skeleton animations straight into the interface, at the size it was drawn for.
/// It paints flat pictures, plain or cut into a grid; bent meshes and brightening slots need <see cref="SpineArt"/>.</summary>
internal static class SpineGui
{
    private sealed class Figure
    {
        public SpineSkeleton Skeleton;
        public SpineAtlas Atlas;
        public Texture2D Page;
    }

    private static readonly Dictionary<string, Figure> Figures = new();

    /// <summary>Draw the animation as it is at a moment, with the skeleton's origin on a point of the canvas.</summary>
    /// <param name="folder">The folder under DD1's own, which holds folder.sprite.skel, .atlas and .png.</param>
    internal static void Play(string group, string folder, string animation, float seconds, Vector2 origin, float scale = 1f, SpineEnd end = SpineEnd.GoRound)
    {
        if (Event.current.type != EventType.Repaint || Of(group, folder) is not { } figure) return;
        if (end != SpineEnd.GoRound)
        {
            float length = figure.Skeleton.Animation(animation)?.Duration ?? 0f;
            if (seconds < 0f || seconds >= length && end == SpineEnd.Vanish) return;
            seconds = Mathf.Min(seconds, length);
        }
        var matrix = GUI.matrix;
        var colour = GUI.color;
        try
        {
            foreach (var piece in figure.Skeleton.Pose(figure.Atlas, animation, seconds, loop: end == SpineEnd.GoRound))
            {
                if (piece.Positions.Length < 8) continue;
                var tint = Tint(piece.Color) * colour;
                if (tint.a <= .004f) continue;
                GUI.color = tint;
                Draw(piece, figure.Page, matrix, origin, scale);
            }
        }
        finally { GUI.matrix = matrix; GUI.color = colour; }
    }

    /// <summary>One flat picture: the page's rectangle carried onto the four corners the pose gives it.</summary>
    private static void Draw(SpineSkeleton.Piece piece, Texture2D page, Matrix4x4 canvas, Vector2 origin, float scale)
    {
        float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
        int points = piece.Positions.Length;
        for (int i = 0; i < points; i += 2)
        {
            left = Mathf.Min(left, piece.PagePixels[i]); right = Mathf.Max(right, piece.PagePixels[i]);
            top = Mathf.Min(top, piece.PagePixels[i + 1]); bottom = Mathf.Max(bottom, piece.PagePixels[i + 1]);
        }
        float w = right - left, h = bottom - top;
        if (w < 1f || h < 1f) return;
        bool square = true;
        Vector2 At(float u, float v)
        {
            float Off(int i) => Mathf.Abs(piece.PagePixels[i] - u) + Mathf.Abs(piece.PagePixels[i + 1] - v);
            int best = 0;
            for (int i = 2; i < points; i += 2)
                if (Off(i) < Off(best)) best = i;
            square &= Off(best) < 2f;
            return new Vector2(origin.x + piece.Positions[best] * scale, origin.y - piece.Positions[best + 1] * scale);
        }
        Vector2 corner = At(left, top), across = (At(right, top) - corner) / w, down = (At(left, bottom) - corner) / h;
        if (!square) return;
        var place = Matrix4x4.identity;
        place.m00 = across.x; place.m10 = across.y;
        place.m01 = down.x; place.m11 = down.y;
        place.m03 = corner.x; place.m13 = corner.y;
        GUI.matrix = canvas * place;
        float pw = piece.Page.Width > 0 ? piece.Page.Width : page.width, ph = piece.Page.Height > 0 ? piece.Page.Height : page.height;
        GUI.DrawTextureWithTexCoords(new Rect(0, 0, w, h), page, new Rect(left / pw, 1f - bottom / ph, w / pw, h / ph));
    }

    private static Color Tint(uint rgba) =>
        new((rgba >> 24) / 255f, (rgba >> 16 & 255) / 255f, (rgba >> 8 & 255) / 255f, (rgba & 255) / 255f);

    private static Figure Of(string group, string folder)
    {
        string key = group + "/" + folder;
        if (Figures.TryGetValue(key, out var known)) return known;
        if (Session.Current?.Dd1 is not { } dd1) return null;
        Figure figure = null;
        try
        {
            string stem = dd1.PathOf(group, folder, folder + ".sprite");
            figure = new Figure
            {
                Skeleton = SpineSkeleton.Load(stem + ".skel"),
                Atlas = SpineAtlas.Parse(File.ReadAllText(stem + ".atlas")),
                Page = Art.Dd1(group, folder, folder + ".sprite.png"),
            };
            if (figure.Page == null) figure = null;
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[spine] {key}: {e.Message}"); }
        return Figures[key] = figure;
    }
}
