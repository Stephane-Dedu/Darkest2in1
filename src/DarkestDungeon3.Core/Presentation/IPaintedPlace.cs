using System.Collections.Generic;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>What the manifest of a painted place that stands by itself (the Hamlet, the quest map's valley) tells of its model's parts.</summary>
public interface IPaintedPlace
{
    IReadOnlyList<PaintedTown.Turn> Turns { get; }
    IReadOnlyList<PaintedTown.Flock> Birds { get; }

    /// <summary>What a player points at on a part with this paint, a house or a region; null where nothing answers.</summary>
    string PlaceOf(string material);
}
