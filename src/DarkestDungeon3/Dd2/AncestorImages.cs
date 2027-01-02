using System.Collections.Generic;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// The Ancestor's image, which stands three times in the Mountain's last hall and wants to be heard (DD1's obstacle "ancestor"): DD1's own figure
/// of him, in its own motion. He comes out of the dark when the party is near, with a red light behind him; once they have listened he is gone,
/// and the light stays for as long as his voice does.
/// </summary>
internal sealed class AncestorImages
{
    // Where he stands on the page when the party stops before him, at the edge of his square (its first hero is at some 860), and how near they ever come to him: whoever goes on toward
    // him finds him as far away as before. Scene units for one of DD1's; and from where on he is seen.
    private const float StandsAt = 1290f, Nearer = 1250f, Size = .0108f, Behind = .25f, SeenFrom = 5f, WholeAt = 1.2f, LightLeaves = 1.8f;
    private const string Id = "ancestor", Idles = "idle", Goes = "clear";

    private readonly SpineFigure _figure = new();
    private Material _paint;
    private ExpeditionState _for;
    private ExpeditionViewPack.Scene _in;
    private int _mark = -1;
    private readonly List<(int Spot, float X, bool Heard)> _all = new();
    private (int Spot, float X, float Since)? _left;            // whom they have just heard, and since when
    private float _voiceLight;

    private static ObstacleDef In(HallTile tile) =>
        tile.Content == HallContent.Obstacle && Session.Current?.Content.Obstacles?.Get(tile.ContentId) is { AncestorTalk: true } it ? it : null;

    /// <summary>Whether he stands on this square of the hall, or stood there: the page draws nothing of its own then.</summary>
    internal bool On(int spot)
    {
        foreach (var one in _all) if (one.Spot == spot) return true;
        return false;
    }

    /// <summary>Somebody is seen who is never still.</summary>
    /// <param name="place">The place on show.</param>
    /// <param name="view">Where along it the camera is.</param>
    internal bool Moves(ExpeditionViewPack.Scene place, float view) => _voiceLight > .01f || _left != null || Nearest(place, view, out _) > 0f;

    // How much of the next one is seen from here: nothing far off, all of him right before the party.
    private float Nearest(ExpeditionViewPack.Scene place, float view, out (int Spot, float X, bool Heard) nearest)
    {
        nearest = default;
        float seen = 0f;
        foreach (var one in _all)
        {
            if (one.Heard) continue;
            float near = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WholeAt, SeenFrom, Mathf.Abs(one.X - view - OnThePage(place, StandsAt))));
            if (near > seen) (seen, nearest) = (near, (one.Spot, Mathf.Max(one.X, view + OnThePage(place, Nearer)), false));
        }
        return seen;
    }

    /// <summary>A point of the page as so many units beside the party.</summary>
    private static float OnThePage(ExpeditionViewPack.Scene place, float point) => (point - place.AnchorX) * place.Width / 1920f;

    internal void Tick(ExpeditionState exp, ExpeditionViewPack.Scene place, float view)
    {
        var hall = exp?.Map == null || exp.InRoom || place is not { IsHall: true } ? null : exp.Map.Corridor(exp.CorridorId);
        int mark = hall == null ? 0 : SceneStands.Mark(exp);
        if (!ReferenceEquals(exp, _for) || mark != _mark || !ReferenceEquals(place, _in))
        {
            bool sameHall = ReferenceEquals(exp, _for) && ReferenceEquals(place, _in) && hall != null && _all.Count > 0;
            var before = sameHall ? _all.ToArray() : null;
            (_for, _in, _mark) = (exp, place, mark);
            _all.Clear();
            if (hall != null)
                for (int i = 0; i < hall.Tiles.Count; i++)
                    if (In(hall.Tiles[i]) != null)      // slide 360: half a square before its middle
                        _all.Add((i, place.ViewX(i, hall.Tiles.Count, exp.HeadingRoomId != hall.RoomB, 360f) + OnThePage(place, StandsAt), hall.Tiles[i].Resolved));
            if (before == null) _left = null;
            else
                foreach (var one in _all)
                    foreach (var was in before)
                        if (was.Spot == one.Spot && one.Heard && !was.Heard)
                            (_left, _voiceLight) = ((one.Spot, Mathf.Max(one.X, view + OnThePage(place, Nearer)), Time.unscaledTime), 1f);
        }
        if (_left is { } gone && Time.unscaledTime - gone.Since > .5f && !Dd1Audio.VoiceSpeaking)
        {
            _voiceLight = Mathf.MoveTowards(_voiceLight, 0f, Mathf.Min(.1f, Time.unscaledDeltaTime) / LightLeaves);
            if (_voiceLight <= 0f) _left = null;
        }
    }

    /// <param name="halo">The light behind him, and what paints it.</param>
    internal void Draw(ExpeditionViewPack.Scene place, float view, Matrix4x4 space, Camera cam, Halo halo, Shader paintsLight)
    {
        if (_all.Count == 0 || place == null || Session.Current is not { } session) return;
        float now = Time.unscaledTime, seen = Nearest(place, view, out var next);
        if (seen <= 0f && _left == null) return;
        var it = session.Content.Obstacles.Get(Id);
        if (it?.Folder == null || SpineFigure.Of(session.Dd1.PathOf(it.Folder.Split('/')), it.Stem) is not { Paint: { } own } film) return;
        if (_paint == null || _paint.mainTexture != own.mainTexture)
        {
            if (_paint != null) Object.Destroy(_paint);
            _paint = new Material(own) { name = "DD3 the Ancestor's image", renderQueue = ExpeditionViewStage.SeeThrough + ExpeditionViewStage.ExitsAfter + 1 };   // over the light behind him
        }
        float breath = .80f + .12f * Mathf.Sin(now * 1.9f) + .08f * Mathf.Sin(now * 5.1f + 1f);
        if (seen > 0f)
        {
            Light(next.X, seen * .62f * breath);
            Stand(next.X, Idles, now, loop: true, seen);
        }
        if (_left is not { } gone) return;
        float age = now - gone.Since, goes = SpineFigure.Length(film, Goes);
        Light(gone.X, _voiceLight * (.50f * breath + 1.1f * Mathf.Exp(-age * 3f)));
        if (age < goes) Stand(gone.X, Goes, age, loop: false, 1f);

        void Light(float x, float strength) => halo.Shed(paintsLight, ExpeditionViewStage.HaloColour * strength,
            space * Matrix4x4.TRS(new Vector3(x, 1.75f, Behind + .4f), Quaternion.identity, new Vector3(5.4f, 6.2f, 1f)), cam);

        void Stand(float x, string clip, float seconds, bool loop, float much) => _figure.Draw(film, clip, seconds, loop,
            space.MultiplyPoint3x4(new Vector3(x, 0f, Behind)), Size * space.lossyScale.y, HeroLight.None, much, cam, ExpeditionViewStage.Layer, paint: _paint);
    }

    internal void Release()
    {
        _figure.Release();
        if (_paint != null) Object.Destroy(_paint);
        _paint = null;
        _all.Clear();
        (_for, _in, _mark, _left, _voiceLight) = (null, null, -1, null, 0f);
    }
}
