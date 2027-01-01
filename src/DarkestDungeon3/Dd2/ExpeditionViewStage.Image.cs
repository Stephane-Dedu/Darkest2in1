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
internal sealed partial class ExpeditionViewStage
{
    // Where he stands on the page when the party stops before him, at the edge of his square (its first hero is at some 860), and how near they ever come to him: whoever goes on toward
    // him finds him as far away as before. Scene units for one of DD1's; and from where on he is seen.
    private const float ImageAt = 1290f, Nearer = 1250f, ImageSize = .0108f, ImageBehind = .25f, SeenFrom = 5f, WholeAt = 1.2f, LightLeaves = 1.8f;
    private const string ImageIdles = "idle", ImageGoes = "clear";

    private readonly SpineFigure _image = new();
    private Material _imagePaint;
    private ExpeditionState _imagesOf;
    private ExpeditionViewPack.Scene _imagesIn;
    private int _imageMark = -1;
    private readonly List<(int Spot, float X, bool Heard)> _images = new();
    private (int Spot, float X, float Since)? _imageLeft;       // whom they have just heard, and since when
    private float _voiceLight;

    private static ObstacleDef ImageOf(HallTile tile) =>
        tile.Content == HallContent.Obstacle && Session.Current?.Content.Obstacles?.Get(tile.ContentId) is { AncestorTalk: true } it ? it : null;

    /// <summary>Whether he stands on this square of the hall, or stood there: the page draws nothing of its own then.</summary>
    private bool ImageOn(int spot)
    {
        foreach (var one in _images) if (one.Spot == spot) return true;
        return false;
    }

    /// <summary>Somebody is seen who is never still.</summary>
    private bool ImageMoves => _voiceLight > .01f || _imageLeft != null || Nearest(out _) > 0f;

    // How much of the next one is seen from here: nothing far off, all of him right before the party.
    private float Nearest(out (int Spot, float X, bool Heard) nearest)
    {
        nearest = default;
        float seen = 0f;
        foreach (var one in _images)
        {
            if (one.Heard) continue;
            float near = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WholeAt, SeenFrom, Mathf.Abs(one.X - _viewAt - OnThePage(ImageAt))));
            if (near > seen) (seen, nearest) = (near, (one.Spot, Mathf.Max(one.X, _viewAt + OnThePage(Nearer)), false));
        }
        return seen;
    }

    /// <summary>A point of the page as so many units beside the party.</summary>
    private float OnThePage(float point) => (point - _choice.AnchorX) * _choice.Width / 1920f;

    private void TickImages(ExpeditionState exp)
    {
        var hall = exp?.Map == null || exp.InRoom || _choice is not { IsHall: true } ? null : exp.Map.Corridor(exp.CorridorId);
        int mark = hall == null ? 0 : SceneStands.Mark(exp);
        if (!ReferenceEquals(exp, _imagesOf) || mark != _imageMark || !ReferenceEquals(_choice, _imagesIn))
        {
            bool sameHall = ReferenceEquals(exp, _imagesOf) && ReferenceEquals(_choice, _imagesIn) && hall != null && _images.Count > 0;
            var before = sameHall ? _images.ToArray() : null;
            (_imagesOf, _imagesIn, _imageMark) = (exp, _choice, mark);
            _images.Clear();
            if (hall != null)
                for (int i = 0; i < hall.Tiles.Count; i++)
                    if (ImageOf(hall.Tiles[i]) != null)      // slide 360: half a square before its middle
                        _images.Add((i, _choice.ViewX(i, hall.Tiles.Count, exp.HeadingRoomId != hall.RoomB, 360f) + OnThePage(ImageAt), hall.Tiles[i].Resolved));
            if (before == null) _imageLeft = null;
            else
                foreach (var one in _images)
                    foreach (var was in before)
                        if (was.Spot == one.Spot && one.Heard && !was.Heard)
                            (_imageLeft, _voiceLight) = ((one.Spot, Mathf.Max(one.X, _viewAt + OnThePage(Nearer)), Time.unscaledTime), 1f);
        }
        if (_imageLeft is { } gone && Time.unscaledTime - gone.Since > .5f && !Dd1Audio.VoiceSpeaking)
        {
            _voiceLight = Mathf.MoveTowards(_voiceLight, 0f, Mathf.Min(.1f, Time.unscaledDeltaTime) / LightLeaves);
            if (_voiceLight <= 0f) _imageLeft = null;
        }
    }

    private void DrawImages(Matrix4x4 space, Camera cam)
    {
        if (_images.Count == 0 || _choice == null || Session.Current is not { } session) return;
        float now = Time.unscaledTime, seen = Nearest(out var next);
        if (seen <= 0f && _imageLeft == null) return;
        var it = session.Content.Obstacles.Get(ImageId);
        if (it?.Folder == null || SpineFigure.Of(session.Dd1.PathOf(it.Folder.Split('/')), it.Stem) is not { Paint: { } own } film) return;
        if (_imagePaint == null || _imagePaint.mainTexture != own.mainTexture)
        {
            if (_imagePaint != null) Destroy(_imagePaint);
            _imagePaint = new Material(own) { name = "DD3 the Ancestor's image", renderQueue = SeeThrough + ExitsAfter + 1 };   // over the light behind him
        }
        float breath = .80f + .12f * Mathf.Sin(now * 1.9f) + .08f * Mathf.Sin(now * 5.1f + 1f);
        if (seen > 0f)
        {
            Light(next.X, seen * .62f * breath);
            Stand(next.X, ImageIdles, now, loop: true, seen);
        }
        if (_imageLeft is not { } gone) return;
        float age = now - gone.Since, goes = SpineFigure.Length(film, ImageGoes);
        Light(gone.X, _voiceLight * (.50f * breath + 1.1f * Mathf.Exp(-age * 3f)));
        if (age < goes) Stand(gone.X, ImageGoes, age, loop: false, 1f);

        void Light(float x, float strength) => Shed(HaloColour * strength,
            space * Matrix4x4.TRS(new Vector3(x, 1.75f, ImageBehind + .4f), Quaternion.identity, new Vector3(5.4f, 6.2f, 1f)), cam);

        void Stand(float x, string clip, float seconds, bool loop, float much) => _image.Draw(film, clip, seconds, loop,
            space.MultiplyPoint3x4(new Vector3(x, 0f, ImageBehind)), ImageSize * space.lossyScale.y, HeroLight.None, much, cam, Layer, paint: _imagePaint);
    }

    private const string ImageId = "ancestor";

    private void ReleaseImages()
    {
        _image.Release();
        if (_imagePaint != null) Destroy(_imagePaint);
        _imagePaint = null;
        _images.Clear();
        (_imagesOf, _imagesIn, _imageMark, _imageLeft, _voiceLight) = (null, null, -1, null, 0f);
    }
}
