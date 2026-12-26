namespace Sim { /// <summary>The walk key held down by the play script.</summary>
    public static class Walker { public static int Hold; } }
namespace N { public static class DarkestDungeon3_Runtime_Driver { public static int MouseWalk(DarkestDungeon3.Runtime.Driver d) => d._mouseWalk = Sim.Walker.Hold; } }
