using System;

namespace DarkestDungeon3.Core.Dungeon;

/// <summary>Registers the existing expedition painting on a floor and back wall at the neutral camera.</summary>
public sealed class ExpeditionPanorama
{
    public const float WallFoot = 610;
    private const float PixelsPerUnit = 100;
    private readonly PanoramaCrop _crop;
    private readonly bool _mirror;
    public ExpeditionViewPack.Scene Scene { get; }
    // The front of the floor is closer than the contact line and pans farther at either door.
    private float EdgeMargin => 240 + .45f * Scene.End * PixelsPerUnit;
    public float Left => -1920 * _crop.X / _crop.Width - EdgeMargin;
    public float Right => 1920 * (1 - _crop.X) / _crop.Width + EdgeMargin;

    public ExpeditionPanorama(string file, int width, int height, int tiles, bool hall, bool mirror)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException();
        _crop = hall ? CorridorPanoramaLayout.Crop(width, height, .5f, tiles) : new PanoramaCrop(0, 0, 1, 1);
        _mirror = mirror;
        float halfTravel = hall ? 1920 * (1 / _crop.Width - 1) / (2 * PixelsPerUnit) : 0;
        Scene = new ExpeditionViewPack.Scene(file, null, -halfTravel, halfTravel, 1920 / PixelsPerUnit, hall);
    }

    public (float X, float Y, float Z, float U, float V) Vertex(float pixelX, float pixelY)
    {
        var eye = ExpeditionViewPack.EyeOffset(0);
        float distance = (float)Math.Sqrt(eye.Y * eye.Y + eye.Z * eye.Z);
        float upY = -eye.Z / distance, upZ = eye.Y / distance;
        float vertical = (680 - pixelY) / (PixelsPerUnit * distance);
        float rayY = -upZ + vertical * upY, rayZ = upY + vertical * upZ;
        float join = (680 - WallFoot) / (PixelsPerUnit * distance);
        float wallDistance = eye.Y * (upY + join * upZ) / (upZ - join * upY);
        float t = pixelY >= WallFoot ? -eye.Y / rayY : wallDistance / rayZ;
        float u = _crop.X + pixelX / 1920 * _crop.Width;
        float v = _crop.Y + (1 - pixelY / 720) * _crop.Height;
        return ((pixelX - Scene.AnchorX) * t / (PixelsPerUnit * distance),
            eye.Y + t * rayY, eye.Z + t * rayZ, _mirror ? 1 - u : u, v);
    }
}
