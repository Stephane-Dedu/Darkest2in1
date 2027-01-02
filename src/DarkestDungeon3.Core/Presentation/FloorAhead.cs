namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// The picture of a place ends a hand's breadth before the party's feet: DD2's bar lies there. Its close-up looks over that edge, where nothing was
/// ever painted. The floor goes on there as if a mirror stood upright on the edge: what lies so far behind it in the world lies as far before it, and
/// is larger the nearer it is. Rows are those of the page (1080 high), for the eye all places are painted from: 4.5 above the floor, 23 before the party.
/// </summary>
public static class FloorAhead
{
    /// <summary>So many rows lie between the horizon and the picture's lower edge.</summary>
    public const float Horizon = 498f;
    /// <summary>So far below the edge it is drawn. It is dark before that.</summary>
    public const float Deep = 300f;

    /// <summary>What is seen so many rows below the edge.</summary>
    /// <returns>So many rows above the edge it lies in the picture, and so many times as wide it is seen.</returns>
    public static (float Above, float Wider) At(float below)
    {
        if (!(below > 0f)) return (0f, 1f);
        // How far something on the floor is away goes with one over its rows below the horizon.
        float near = Horizon + below, far = 1f / (2f / Horizon - 1f / near);
        return (Horizon - far, near / far);
    }

    /// <summary>How light it is there (1 to 0): nobody's torch lights the ground before the party's feet.</summary>
    public static float Light(float below)
    {
        float t = below <= 0f ? 0f : below >= Deep ? 1f : below / Deep;
        return (1f - t) * (1f - t) * (1f + t * .6f);
    }

    /// <summary>How light it is so many rows above the picture's upper edge. The torch does not reach far up there either, and what nobody was meant to see was
    /// never painted to its end.</summary>
    public static float LightAbove(float above)
    {
        float t = above <= 0f ? 0f : above >= 280f ? 1f : above / 280f;
        return 1f - t * t * (3f - 2f * t) * .94f;
    }
}
