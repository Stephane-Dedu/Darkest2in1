using DarkestDungeon3.Dd2;
using Xunit;

namespace DarkestDungeon3.Ui.Tests;

public class FightBackdropLayoutTests
{
    [Theory]
    [InlineData(1920, 1080, 0f, 1f / 3f, 1f, 2f / 3f)]       // the virtual canvas itself
    [InlineData(1600, 900, 0f, 1f / 3f, 1f, 2f / 3f)]        // the test window: same proportions
    [InlineData(2560, 1080, 0.125f, 1f / 3f, 0.75f, 2f / 3f)] // ultrawide: bars left and right
    [InlineData(1280, 1024, 0f, 0.3828125f, 1f, 0.46875f)]   // 5:4: bars above and below
    public void TheSceneStripFollowsTheLetterboxedCanvas(int width, int height, float x, float y, float w, float h)
    {
        var strip = FightBackdropLayout.SceneStrip(width, height);
        Assert.Equal(x, strip.x, 4);
        Assert.Equal(y, strip.y, 4);
        Assert.Equal(w, strip.width, 4);
        Assert.Equal(h, strip.height, 4);
    }

    [Theory]
    [InlineData(1920, 1080, 0f, 0f, 1f, 1f)]
    [InlineData(2560, 1080, 0.125f, 0f, 0.75f, 1f)]
    [InlineData(1280, 1024, 0f, 0.1484375f, 1f, 0.703125f)]
    public void AFadingPageLeavesTheBarsOut(int width, int height, float x, float y, float w, float h)
    {
        var page = FightBackdropLayout.Canvas(width, height);
        Assert.Equal(x, page.x, 4);
        Assert.Equal(y, page.y, 4);
        Assert.Equal(w, page.width, 4);
        Assert.Equal(h, page.height, 4);
        Assert.Equal(FightBackdropLayout.SceneStrip(width, height).yMax, page.yMax, 4);
    }

    [Fact]
    public void TheStripIsTheTopOfTheCanvasInTextureCoordinates()
    {
        // Texture coordinates start at the bottom: the scene (top two thirds of the canvas) ends at v = 1.
        var strip = FightBackdropLayout.SceneStrip(1920, 1080);
        Assert.Equal(1f, strip.yMax, 4);
    }

    [Theory]
    [InlineData(1600f, 2f, 2f)]        // the test window with scenery drawn twice as fine
    [InlineData(1600f, 1f, 1f)]
    [InlineData(1600f, .5f, 1f)]       // never coarser than the window
    [InlineData(2560f, 2f, 1.5f)]      // no wider than 3840 pixels
    [InlineData(3840f, 2f, 1f)]
    [InlineData(5120f, 2f, 1f)]
    public void TheSnapshotIsAsFineAsTheSceneryUpTo4K(float window, float detail, float fine) =>
        Assert.Equal(fine, FightBackdropLayout.Fineness(window, detail), 4);

    [Theory]
    [InlineData(1600, 900, 2f, 3200, 1800)]
    [InlineData(1920, 1080, 1f, 1920, 1080)]
    [InlineData(2560, 1080, 1f, 1920, 1080)]   // ultrawide: only the page, without the bars
    [InlineData(1280, 1024, 2f, 2560, 1440)]
    public void ThePageBehindTheFightHasTheSnapshotsPixels(int width, int height, float detail, int x, int y)
    {
        Assert.Equal((x, y), FightBackdropLayout.PageSize(width, height, detail));
    }

    [Fact]
    public void AFinerPictureIsOnlyKeptWhenItShowsTheWholePlace()
    {
        const int across = 16, down = 6;
        var place = new float[across * down];
        for (int i = 0; i < place.Length; i++) place[i] = .1f + .05f * (i * 7 % 9);

        var withSign = (float[])place.Clone();
        for (int row = 1; row < 4; row++) withSign[row * across + 12] = .5f;
        Assert.True(FightBackdropLayout.ShowsWhole(withSign, place));

        // The whole place in the upper left quarter, the rest black (the owner's fights of 27 December).
        var shrunk = new float[place.Length];
        for (int row = down / 2; row < down; row++)
            for (int column = 0; column < across / 2; column++)
                shrunk[row * across + column] = place[(row - down / 2) * 2 * across + column * 2];
        Assert.False(FightBackdropLayout.ShowsWhole(shrunk, place));

        Assert.Null(FightBackdropLayout.ShowsWhole(new float[place.Length], new float[place.Length]));
    }
}
