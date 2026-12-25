using System.Numerics;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;

namespace DarkestDungeon3.Core.Tests;

public class ExpeditionPanoramaTests
{
    private static Vector2 Pixel(Vector3 point, ExpeditionViewPack.Scene scene, float x, float focus)
    {
        var e = ExpeditionViewPack.EyeOffset(focus);
        var eye = new Vector3(e.X, e.Y, e.Z);
        var forward = Vector3.Normalize(-eye);
        var right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, forward));
        var up = Vector3.Cross(forward, right);
        var ray = point - new Vector3(x, 0, 0) - eye;
        float pixels = 1920 / scene.Width * eye.Length() / Vector3.Dot(ray, forward);
        return new Vector2(scene.AnchorX + pixels * Vector3.Dot(right, ray), 680 - pixels * Vector3.Dot(up, ray));
    }

    [Theory]
    [InlineData(true, false, 4096, 768, 6)]
    [InlineData(true, false, 4096, 768, 16)]
    [InlineData(false, true, 1920, 720, 0)]
    [InlineData(false, false, 2560, 960, 0)]
    public void NeutralViewRegistersOriginalPaintAndFloor(bool hall, bool mirror, int w, int h, int count)
    {
        var panorama = new ExpeditionPanorama("painting", w, h, count, hall, mirror);
        var crop = hall ? CorridorPanoramaLayout.Crop(w, h, .5f, count) : new PanoramaCrop(0, 0, 1, 1);
        foreach (float y in new[] { 0f, 400f, 609.99f, 610f, 680f, 720f })
        foreach (float x in new[] { 0f, 284f, 788f, 1040f, 1920f })
        {
            var vertex = panorama.Vertex(x, y);
            var screen = Pixel(new Vector3(vertex.X, vertex.Y, vertex.Z), panorama.Scene, 0, 0);
            Assert.Equal(x, screen.X, 2);
            Assert.Equal(y, screen.Y, 2);
            if (y >= ExpeditionPanorama.WallFoot) Assert.Equal(0f, vertex.Y, 4);
            else Assert.Equal(panorama.Vertex(x, 0).Z, vertex.Z, 4);
            Assert.Equal(crop.X + crop.Width * x / 1920, mirror ? 1 - vertex.U : vertex.U, 5);
            Assert.Equal(crop.Y + crop.Height * (1 - y / 720), vertex.V, 5);
        }
        if (hall) Assert.Equal(CorridorSceneMotion.PropOffset(w, h, count, 1, 0),
            panorama.Scene.TravelPixels(1, count, false, 0) - panorama.Scene.TravelPixels(0, count, false, 0), 2);
    }

    [Theory]
    [InlineData(true, 6)]
    [InlineData(true, 16)]
    [InlineData(false, 0)]
    public void FloorAndWallCoverTheViewportAtBothDoorsDuringInspection(bool hall, int count)
    {
        var panorama = new ExpeditionPanorama("painting", hall ? 4096 : 1920, hall ? 768 : 720, count, hall, false);
        foreach (float camera in new[] { panorama.Scene.Start, 0, panorama.Scene.End })
        foreach (float focus in new[] { 0f, .5f, 1f })
        {
            Vector2 At(float x, float y)
            {
                var v = panorama.Vertex(x, y);
                return Pixel(new Vector3(v.X, v.Y, v.Z), panorama.Scene, camera, focus);
            }
            foreach (float y in new[] { -96f, ExpeditionPanorama.WallFoot, 804f })
            {
                Assert.True(At(panorama.Left, y).X <= 0);
                Assert.True(At(panorama.Right, y).X >= 1920);
            }
            foreach (float x in new[] { panorama.Left, panorama.Right })
            {
                Assert.True(At(x, -96).Y < 0);
                Assert.True(At(x, 804).Y > 720);
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CurioReliefRegistersThePaintAndGroundWhileThePartyTracksTheCamera(bool hall)
    {
        var scene = new ExpeditionPanorama("test.png", 4096, 768, 6, hall, false).Scene;
        var painting = new NativeCurioPainting { Width = 315, PixelWidth = 725, PixelHeight = 833, Padding = 16 };
        var shape = new ExpeditionCurioSurface(scene, painting);
        var canvas = painting.At(ExpeditionCurioSurface.Anchor, ExpeditionCurioSurface.Contact);
        foreach (float u in new[] { 0f, .25f, .5f, .75f, 1f })
        foreach (float v in new[] { 0f, .25f, .5f, .75f, 1f })
        {
            var p = shape.Vertex(u, v);
            var registered = Pixel(new Vector3(p.X, p.Y, p.Z), scene, 0, 0);
            Assert.Equal(canvas.Left + u * canvas.Width, registered.X, 2);
            Assert.Equal(canvas.Top + v * canvas.Height, registered.Y, 2);
        }
        float contactV = 1 - (float)painting.Padding / painting.PixelHeight;
        Assert.Equal(0, shape.Vertex(.5f, contactV).Y, 4);
        Assert.True(shape.Vertex(.5f, .5f).Z < shape.Vertex(0, .5f).Z - .4f);

        foreach (float camera in new[] { scene.Start, 0f, scene.End })
        foreach (float focus in new[] { 0f, .5f, 1f })
        foreach (float rankX in new[] { 284f, 452f, 620f, 788f, 1250f })
        {
            var floor = new ExpeditionViewPack.FloorFrame(scene, 6, false, camera, focus);
            var contact = floor.ProjectParty(rankX);
            var expected = Pixel(new Vector3(camera + (rankX - scene.AnchorX) * scene.Width / 1920, 0, 0),
                scene, camera, focus);
            Assert.InRange(Math.Abs(expected.X - contact.X), 0, .001f);
            Assert.InRange(Math.Abs(expected.Y - 680 - contact.FloorOffset), 0, .001f);
        }
    }
}
