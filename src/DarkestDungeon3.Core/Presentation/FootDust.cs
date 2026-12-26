using System; // woven

namespace DarkestDungeon3.Core.Presentation;

public static class FootDust
{
    public const float Seconds = 0.55f;

    public static (float Width, float Height, float Rise, float Back, float Strength) At(float age, float force)
    {
        if (!(age >= 0f) || age >= Seconds || !(force > 0f)) return default;
        force = Math.Min(1f, force);
        float t = age / Seconds;
        float spread = 1f - (1f - t) * (1f - t);
        return (Width: Seconds + spread, Height: 0.3f + 0.42f * spread, Rise: 0.02f + 0.1f * t, Back: 0.35f * spread,
            Strength: force * (float)Math.Pow(1f - t, 1.5) * Math.Min(1f, t / 0.07f));
    }
}
