using System;
using DarkestDungeon3.Core.Presentation;

namespace DarkestDungeon3.Core.Dungeon;

/// <summary>A shallow relief for registered curio paint. The neutral view preserves its original
/// pixel registration, including the ground contact shared by the closed and used paintings.</summary>
public sealed class ExpeditionCurioSurface
{
    public const int Columns = 12, Rows = 10;
    public const float Anchor = 1040, Contact = 690;
    private readonly NativeCurioPlacement _placement;
    private readonly float _origin, _ppu, _distance, _upY, _upZ, _floorZ, _footV;
    private readonly (float X, float Y, float Z) _eye;

    public ExpeditionCurioSurface(ExpeditionViewPack.Scene scene, NativeCurioPainting art)
    {
        _placement = art.At(Anchor, Contact);
        _origin = scene.AnchorX;
        _ppu = 1920 / scene.Width;
        _eye = ExpeditionViewPack.EyeOffset(0);
        _distance = (float)Math.Sqrt(_eye.Y * _eye.Y + _eye.Z * _eye.Z);
        _upY = -_eye.Z / _distance;
        _upZ = _eye.Y / _distance;
        float contactRay = (680 - Contact) / (_ppu * _distance);
        _floorZ = _eye.Z + _eye.Y * (_upY + contactRay * _upZ) / (_upZ - contactRay * _upY);
        _footV = 1f - (float)art.Padding / art.PixelHeight;
    }

    public (float X, float Y, float Z) Vertex(float u, float v)
    {
        float height = Math.Min(1, v / _footV);
        float relief = (float)(Math.Sin(Math.PI * u) * Math.Sin(Math.PI * height));
        float z = _floorZ - .16f * _placement.Width / _ppu * relief;
        float pixelX = _placement.Left + u * _placement.Width;
        float pixelY = _placement.Top + v * _placement.Height;
        float vertical = (680 - pixelY) / (_ppu * _distance);
        float alongRay = (z - _eye.Z) / (_upY + vertical * _upZ);
        return ((pixelX - _origin) * alongRay / (_ppu * _distance),
            _eye.Y + alongRay * (-_upZ + vertical * _upY), z);
    }
}
