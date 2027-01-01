using DarkestDungeon3.Core.Presentation;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>What moves a boss figure: thirteen poses (<see cref="BossLife"/>) or a skeleton with clips of its own (<see cref="BossBones"/>).</summary>
public interface IBossLife
{
    /// <summary>What it does (idle, ready_melee, melee, hurt ...), the DD1 pose that stands for it, and since when.</summary>
    void Act(string action, string pose, float since);
    /// <summary>DD2's camera leaves it.</summary>
    void LetGo(float at);
    /// <summary>A blow has met it: how far it is thrown (in its own heights), how far it leans, how long everything stands still, what it
    /// was and which way round it takes the shoulders along.</summary>
    void Struck(float at, float units, float degrees, float stands, BlowKind kind = BlowKind.None, int round = 1);
    /// <summary>It stands at rest, as if it had never moved.</summary>
    void Reset();
    /// <summary>The next picture.</summary>
    void Step(float now);
    /// <summary>Where these corners are now, three numbers for each. Several parts may be asked for at the same time.</summary>
    /// <param name="normals">The normals, where the figure has any. The thirteen poses have none and leave this as it is.</param>
    /// <param name="contour">The corners of the line round it, where it has one.</param>
    unsafe void Shape(int from, int to, float* places, float* normals, float* contour);
}
