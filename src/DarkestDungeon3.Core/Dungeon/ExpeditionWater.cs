using System;
using DarkestDungeon3.Core.Presentation;

namespace DarkestDungeon3.Core.Dungeon;

public static class ExpeditionWater
{
    private const int UpdatesPerSecond = 12;
    private const int CycleSeconds = 30;

    public static bool IsAnimated(string region, GltfModel.MaterialInfo material) =>
        region == "dd2_coast" && material.Name == "shroud-water-bake" &&
        material.BaseColor != null && !material.Mask && !material.Blend;

    public static int Frame(double seconds)
    {
        if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0) return 0;
        return (int)(seconds % CycleSeconds * UpdatesPerSecond);
    }

    public static (float U, float V) Offset(int frame)
    {
        double phase = frame * (2 * Math.PI / (UpdatesPerSecond * CycleSeconds));
        return (.11f * (float)Math.Sin(phase), .034f * (1 - (float)Math.Cos(phase)));
    }
}
