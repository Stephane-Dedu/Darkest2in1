using DarkestDungeon3.Core.Expedition;

namespace DarkestDungeon3.Core.Dungeon;

/// <summary>Tracks the requested camera state and the last completed frame for one scenery texture.</summary>
public sealed class ExpeditionViewFrames
{
    private (ExpeditionState Expedition, bool Room, int Id, float X, float Focus, int SurfaceFrame)? _request, _finished;
    private const int CampId = -2;

    public bool AtCamp { get; set; }

    public bool Tracks(ExpeditionState expedition) => Matches(_request, expedition);

    public bool CanPresent(ExpeditionState expedition) => Matches(_finished, expedition);

    public bool TryGetCompletedCamera(ExpeditionState expedition, out float x, out float focus)
    {
        x = focus = 0;
        if (!CanPresent(expedition)) return false;
        (x, focus) = (_finished.Value.X, _finished.Value.Focus);
        return true;
    }

    public bool Request(ExpeditionState expedition, float x, float focus, int surfaceFrame = 0)
    {
        _request = (expedition, expedition.InRoom, SceneId(expedition), x, focus, surfaceFrame);
        return !Matches(_finished, expedition) || _finished.Value.X != x || _finished.Value.Focus != focus ||
            _finished.Value.SurfaceFrame != surfaceFrame;
    }

    /// <summary>
    /// Can a fight in place freeze the finished frame as its backdrop? The scene ID alone is not enough in a hall:
    /// a fight starts as the party steps onto its square, while the step still holds the camera up to a square
    /// back. The frame must show the hall where the camera rests once the step ends (keeping any held-walk carry,
    /// as the crawl does after the fight), with no inspection lens. A room camera never travels.
    /// </summary>
    public bool ShowsSettledView(ExpeditionState expedition, ExpeditionViewPack.Scene scene, int tileCount, bool reverse,
        float settledSlide)
    {
        if (!CanPresent(expedition) || Behind || scene == null) return false;
        if (expedition.InRoom || !scene.IsHall) return true;
        var done = _finished.Value;
        return done.Focus == 0 && done.X == scene.ViewX(expedition.TileIndex, tileCount, reverse, settledSlide);
    }

    public void Complete()
    {
        _finished = _request;
        Behind = false;
    }

    /// <summary>Another picture of the same view showed this request (the party's own, which holds the whole place),
    /// and this texture was left as it was: the page lays its marks by the request, the texture is behind.</summary>
    public void CompleteElsewhere()
    {
        _finished = _request;
        Behind = true;
    }

    /// <summary>The texture shows an earlier view than the last completed one: draw it before anybody uses it.</summary>
    public bool Behind { get; private set; }

    public void Clear()
    {
        _request = null;
        _finished = null;
        Behind = false;
    }

    private bool Matches((ExpeditionState Expedition, bool Room, int Id, float X, float Focus, int SurfaceFrame)? frame,
        ExpeditionState expedition) =>
        expedition != null && frame is { } shown && shown.Expedition == expedition && shown.Room == expedition.InRoom
        && shown.Id == SceneId(expedition);

    private int SceneId(ExpeditionState expedition) =>
        AtCamp ? -2 : expedition.InRoom ? expedition.RoomId : expedition.CorridorId;
}
