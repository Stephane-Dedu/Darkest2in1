using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>Where the crawl's scene lies in a screen-sized snapshot of the letterboxed 1920x1080 canvas.</summary>
internal static class FightBackdropLayout
{
    public const float CanvasWidth = 1920f, CanvasHeight = 1080f, SceneHeight = 720f;

    /// <summary>The scene strip (full width, virtual y 0..720) of a <paramref name="width"/>x<paramref name="height"/>
    /// snapshot, in texture coordinates (origin bottom-left).</summary>
    public static Rect SceneStrip(float width, float height) => Part(width, height, SceneHeight);

    /// <summary>The whole page of such a picture, without the bars beside or above it.</summary>
    public static Rect Canvas(float width, float height) => Part(width, height, CanvasHeight);

    // Fine enough for a window of twice the size, no larger than a 4K screen's picture.
    private const float Widest = 3840f;

    /// <summary>How many pixels a picture gets for each of the window's: more where the scenery is drawn finer.</summary>
    public static float Fineness(float window, float detail) => Mathf.Max(1f, Mathf.Min(detail, Widest / Mathf.Max(1f, window)));

    /// <summary>The size of the whole 1920x1080 page, as it stands in the window, drawn that fine.</summary>
    public static (int X, int Y) PageSize(float width, float height, float detail)
    {
        float s = Mathf.Min(width / CanvasWidth, height / CanvasHeight) * Fineness(width, detail);
        return ((int)(CanvasWidth * s + .5f), (int)(CanvasHeight * s + .5f));
    }

    /// <summary>Whether a picture shows the whole of a place: both are as light at the same points. Null in a place too dark
    /// to tell.</summary>
    public static bool? ShowsWhole(float[] picture, float[] place)
    {
        float light = 0f, apart = 0f;
        for (int i = 0; i < place.Length; i++)
        {
            light += place[i];
            apart += Mathf.Abs(picture[i] - place[i]);
        }
        return light < place.Length * .02f ? null : apart < light * .35f;
    }

    private static Rect Part(float width, float height, float rows)
    {
        float s = Mathf.Min(width / CanvasWidth, height / CanvasHeight);
        float ox = (width - CanvasWidth * s) / 2f, oy = (height - CanvasHeight * s) / 2f;
        return new Rect(ox / width, 1f - (oy + rows * s) / height, CanvasWidth * s / width, rows * s / height);
    }
}
