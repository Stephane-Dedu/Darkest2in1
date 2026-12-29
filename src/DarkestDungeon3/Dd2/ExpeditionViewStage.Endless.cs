using DarkestDungeon3.Core.Dungeon;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// A hall without an end (the Mountain's last, 28 squares long): the place is as long as any other and stands behind itself as often as the hall needs it. What is far off stands
/// there once, all along the way, so that nobody sees the same ruin twice; and the sky goes with the party, while what hangs in it comes to its middle and grows.
/// </summary>
internal sealed partial class ExpeditionViewStage
{
    // From here on a thing is far off, or belongs to the sky (scene units behind the party's line; the eye stands 23 before it).
    private const float FarFrom = 18f, SkyFrom = 60f, EyeBefore = 23f;

    private int _times = 1;

    private bool Endless => _times > 1;

    /// <summary>How much longer a square of this hall is than one of a common hall, of six squares: that much longer the party takes for it.</summary>
    internal float SquareLength => Endless ? _choice.Every * CorridorPanoramaLayout.TravelSpan(1) / (_choice.End - _choice.Start) : 1f;

    /// <summary>The whole place, for a camera that sees the region through <paramref name="region"/>.</summary>
    private void DrawPlace(Matrix4x4 region, Camera cam)
    {
        if (!Endless)
        {
            var space = region * PlacePose;
            foreach (var part in _sceneMeshes) DrawPart(part, space, cam);
            return;
        }
        var (first, last) = CopiesInView();
        var far = region * CopyPose(_mirrored ? _times - 1 : 0);
        foreach (var part in _sceneMeshes)
        {
            float behind = part.Local.MultiplyPoint3x4(part.Mesh.bounds.min).z;
            if (behind >= SkyFrom) DrawPart(part, region * SkyPose(), cam);
            else if (behind >= FarFrom) DrawPart(part, far, cam);
            else
                for (int n = first; n <= last; n++) DrawPart(part, region * CopyPose(n), cam);
        }
    }

    private Matrix4x4 PlacePose => Matrix4x4.TRS(_geometry.transform.localPosition, _geometry.transform.localRotation, _geometry.transform.localScale);

    /// <summary>The place, so many times further along the hall.</summary>
    private Matrix4x4 CopyPose(int times) => Matrix4x4.Translate(Vector3.right * ((_choice.End - _choice.Start) * times)) * PlacePose;

    private float MiddleOfView => _viewAt + (960f - _choice.AnchorX) * _choice.Width / 1920f;

    /// <summary>The first and the last of them that the view shows.</summary>
    private (int First, int Last) CopiesInView()
    {
        if (!Endless) return (0, 0);
        float whole = _choice.End - _choice.Start, half = _choice.Width * .5f * (FarFrom + EyeBefore) / EyeBefore, middle = MiddleOfView - _choice.Start;
        return (Mathf.FloorToInt((middle - half) / whole), Mathf.FloorToInt((middle + half) / whole));
    }

    private Matrix4x4 SkyPose()
    {
        var sky = _choice.Sky ?? default;
        float way = (_viewAt - _choice.Start) / ((_choice.End - _choice.Start) * _times);
        var (beside, size) = _choice.Sky is { } heaven ? heaven.After(_mirrored ? 1f - way : way) : (0f, 1f);
        return Matrix4x4.Translate(new Vector3(MiddleOfView + beside, sky.Y, 0f)) * Matrix4x4.Scale(new Vector3(_mirrored ? -size : size, size, 1f))
            * Matrix4x4.Translate(new Vector3(-sky.X, -sky.Y, 0f));
    }
}
