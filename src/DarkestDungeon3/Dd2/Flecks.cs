using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

/// <summary>What flies about when a blow lands: the ball, smoke, sparks, drops, splinters of stone. Each is a painted square turned to the
/// camera, before all bodies unless it goes by behind them; those with the same picture are one sheet.</summary>
internal sealed class Flecks
{
    private const float Before = 2.6f;      // nearer than any body, at the same place on the picture
    private const int Most = 96;

    internal struct Fleck
    {
        public Vector3 At, Moves;
        public float Size, Grows, Long, Turn, Turns, Falls, Slows, Lives, Waits;
        public Color Paint;
        /// <summary>It is lit by the place like a thing, not a light of its own.</summary>
        public bool Lit;
        /// <summary>It stays as it is until its last fifth, instead of fading all along.</summary>
        public bool Stays;
        /// <summary>A body before it hides it.</summary>
        public bool Behind;
        internal float Age;
    }

    private sealed class Sheet
    {
        public Material Paint;
        public Mesh Mesh;
        public readonly List<Fleck> Flecks = new();
        public readonly Vector3[] Corners = new Vector3[Most * 4];
        public readonly Color[] Colours = new Color[Most * 4];
    }

    private static readonly int Colour = Shader.PropertyToID("_Color");
    private readonly Dictionary<string, Sheet> _sheets = new();
    private readonly MaterialPropertyBlock _shine = new();

    internal bool Any { get; private set; }

    internal void Add(string picture, Fleck fleck, int queue = 3004)
    {
        string key = picture + queue;
        if (!_sheets.TryGetValue(key, out var sheet))
        {
            if (BodyMarks.Paint(picture, queue) is not { } paint) return;
            _sheets[key] = sheet = new Sheet { Paint = paint, Mesh = Squares(picture) };
        }
        if (sheet.Flecks.Count >= Most) sheet.Flecks.RemoveAt(0);
        sheet.Flecks.Add(fleck);
        Any = true;
    }

    internal void Clear()
    {
        foreach (var sheet in _sheets.Values) UnityEngine.Object.Destroy(sheet.Mesh);
        _sheets.Clear();
        Any = false;
    }

    internal void Tick(float seconds)
    {
        if (!Any) return;
        Any = false;
        foreach (var sheet in _sheets.Values)
            for (int i = sheet.Flecks.Count - 1; i >= 0; i--)
            {
                var fleck = sheet.Flecks[i];
                float step = seconds;
                if (fleck.Waits > 0f) { step = Mathf.Max(0f, seconds - fleck.Waits); fleck.Waits -= seconds; }
                fleck.Age += step;
                if (fleck.Age >= fleck.Lives) { sheet.Flecks.RemoveAt(i); continue; }
                fleck.Moves += Vector3.down * (fleck.Falls * step);
                fleck.Moves *= Mathf.Exp(-fleck.Slows * step);
                fleck.At += fleck.Moves * step;
                fleck.Size += fleck.Grows * step;
                fleck.Turn += fleck.Turns * step;
                sheet.Flecks[i] = fleck;
                Any = true;
            }
    }

    /// <param name="by">The camera that draws them, where that is another one than the one they are turned to.</param>
    internal void Draw(Camera camera, int layer, Color light, Camera by = null)
    {
        if (!Any) return;
        var view = camera.transform;
        Vector3 eye = view.position, right = view.right, up = view.up, ahead = view.forward;
        float picture = Mathf.Pow(2f, -FightEffects.RestExposure);
        _shine.SetColor(Colour, new Color(picture, picture, picture, 1f));
        foreach (var sheet in _sheets.Values)
        {
            if (sheet.Flecks.Count == 0) continue;
            for (int i = 0; i < Most; i++)
            {
                bool there = i < sheet.Flecks.Count && sheet.Flecks[i].Waits <= 0f;
                var fleck = there ? sheet.Flecks[i] : default;
                Vector3 at = eye + ahead, wide = Vector3.zero, high = Vector3.zero;
                var paint = Color.clear;
                if (there)
                {
                    var from = fleck.At - eye;
                    float deep = Mathf.Max(.1f, Vector3.Dot(from, ahead)), nearer = fleck.Behind ? 1f : Mathf.Max(camera.nearClipPlane * 1.6f, deep - Before) / deep;
                    at = eye + from * nearer;
                    float size = fleck.Size * nearer / 2f, length = size;
                    var along = Quaternion.AngleAxis(fleck.Turn, ahead) * right;
                    if (fleck.Long > 0f)
                    {
                        var goes = Vector3.ProjectOnPlane(fleck.Moves, ahead);
                        if (goes.sqrMagnitude > 1e-5f) along = goes.normalized;
                        length = size * fleck.Long;
                    }
                    wide = along * length;
                    high = Vector3.Cross(ahead, along) * size;
                    float left = 1f - fleck.Age / fleck.Lives;
                    paint = fleck.Paint * (fleck.Lit ? light : Color.white);
                    paint.a = fleck.Paint.a * (fleck.Stays ? Mathf.Clamp01(left * 5f) : left);
                }
                int c = i * 4;
                sheet.Corners[c] = at - wide - high;
                sheet.Corners[c + 1] = at - wide + high;
                sheet.Corners[c + 2] = at + wide + high;
                sheet.Corners[c + 3] = at + wide - high;
                for (int k = 0; k < 4; k++) sheet.Colours[c + k] = paint;
            }
            sheet.Mesh.vertices = sheet.Corners;
            sheet.Mesh.colors = sheet.Colours;
            sheet.Mesh.bounds = new Bounds(eye + ahead * 3f, Vector3.one * 60f);
            Graphics.DrawMesh(sheet.Mesh, Matrix4x4.identity, sheet.Paint, layer, by != null ? by : camera, 0, _shine, ShadowCastingMode.Off, receiveShadows: false);
        }
    }

    private static Mesh Squares(string picture)
    {
        var places = new Vector2[Most * 4];
        var faces = new int[Most * 6];
        for (int i = 0; i < Most; i++)
        {
            int c = i * 4, f = i * 6;
            (places[c], places[c + 1], places[c + 2], places[c + 3]) = (Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            (faces[f], faces[f + 1], faces[f + 2], faces[f + 3], faces[f + 4], faces[f + 5]) = (c, c + 1, c + 2, c, c + 2, c + 3);
        }
        var mesh = new Mesh { name = "DD3 flecks " + picture, hideFlags = HideFlags.HideAndDontSave, vertices = new Vector3[Most * 4], uv = places, triangles = faces };
        mesh.MarkDynamic();
        return mesh;
    }
}
