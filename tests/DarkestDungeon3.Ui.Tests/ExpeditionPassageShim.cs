using DarkestDungeon3.Core.Expedition;

namespace DarkestDungeon3.Dd2;

// Records the presentation callbacks while the test exercises the real traversal methods.
internal sealed class ExpeditionViewStage
{
    [System.ThreadStatic] internal static ExpeditionViewStage Instance;
    [System.ThreadStatic] internal static System.Func<string, bool> Props;
    internal static bool HasProp(string curio) => Props?.Invoke(curio) == true;
    private ExpeditionState _crossing;
    internal int Captures { get; private set; }
    internal (int Corridor, int Room) Endpoint { get; private set; }
    internal bool IsCrossing(ExpeditionState exp) => _crossing != null && ReferenceEquals(_crossing, exp);
    internal float ApproachTime = .8f;
    internal float Pace { get; private set; }
    internal void BeginPassage(ExpeditionState exp, int hall, int room, float pace)
    {
        _crossing = exp;
        Pace = pace;
        Endpoint = (hall, room);
    }
    internal void CancelPassage() => _crossing = null;
    internal void CrossThreshold(ExpeditionState exp)
    {
        if (IsCrossing(exp)) Captures++;
    }
}
