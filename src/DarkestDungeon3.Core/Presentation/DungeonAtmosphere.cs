using System;
using System.Collections.Generic;
using DarkestDungeon3.Core.Dungeon;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>Decorative motion in panorama space. Never consumes expedition RNG or follows party heading.</summary>
public static class DungeonAtmosphere
{
    public readonly struct Scene
    {
        public readonly string Region, PaintedFile;
        public readonly int Seed;
        public readonly float Light, Alpha;
        public readonly PanoramaCrop Crop;
        public readonly float? Travel;

        public Scene(string region, int seed, float light, PanoramaCrop crop, float alpha, string paintedFile,
            float? travel = null)
        {
            Travel = travel;
            Region = region;
            Seed = seed;
            Light = light;
            Crop = crop;
            Alpha = alpha;
            PaintedFile = paintedFile;
        }

        public static Scene For3D(string region, int seed, float light, float travel = 0f, float alpha = 1f) =>
            new Scene(region, seed, light, new PanoramaCrop(0f, 0f, 1f, 1f), alpha, null, travel);

        public void Fill(List<Particle> output, float seconds, IReadOnlyList<ExpeditionMap3D.MapRect> fires) =>
            DungeonAtmosphere.Fill(output, Region, Seed, seconds, Light, PaintedFile == null ? null : fires, Travel);
    }

    public readonly struct Particle
    {
        public readonly string Effect;
        public readonly float X, Y, Width, Height, Phase, R, G, B, Alpha;
        public Particle(string effect, float x, float y, float width, float height, float phase,
            float r, float g, float b, float alpha)
        { Effect = effect; X = x; Y = y; Width = width; Height = height; Phase = phase; R = r; G = g; B = b; Alpha = alpha; }
    }

    /// <summary>What drifts through a region's air: clouds, and sparks that rise. A spark of a long life is no ember but
    /// something that floats: spores, or what is left of stars.</summary>
    private readonly struct Air
    {
        public readonly string Cloud;
        public readonly int Clouds, Sparks;
        public readonly bool Rises;
        public readonly float R, G, B, Strength, Life;
        public readonly (float R, float G, float B) Spark;

        public Air(string cloud, int clouds, float r, float g, float b, float strength, bool rises = false, int sparks = 0,
            (float, float, float) spark = default, float life = 1f)
        {
            (Cloud, Clouds, Rises, Sparks, Spark, Life) = (cloud, clouds, rises, sparks, spark, life);
            (R, G, B, Strength) = (r, g, b, strength);
        }
    }

    private static readonly Dictionary<string, Air> Airs = new()
    {
        ["dd2_city"] = new Air("smoke", 6, .42f, .32f, .28f, .22f, rises: true, sparks: 18, spark: (1f, .56f, .18f)),
        ["dd2_farm"] = new Air("gas", 9, .58f, .4f, .27f, .16f),
        ["dd2_forest"] = new Air("forest", 9, .42f, .57f, .64f, .16f),
        ["dd2_coast"] = new Air("mist", 9, .42f, .57f, .64f, .16f),
        ["darkestdungeon_1"] = new Air("smoke", 5, .40f, .12f, .12f, .20f, rises: true, sparks: 26, spark: (1f, .36f, .12f)),
        ["darkestdungeon_2"] = new Air("smoke", 6, .46f, .13f, .14f, .22f, rises: true, sparks: 32, spark: (1f, .32f, .12f)),
        ["darkestdungeon_3"] = new Air("gas", 8, .50f, .20f, .28f, .17f, sparks: 18, spark: (.95f, .52f, .58f), life: 2.6f),
        ["darkestdungeon_4"] = new Air("mist", 5, .42f, .26f, .38f, .11f, sparks: 24, spark: (1f, .72f, .74f), life: 3.4f),
    };

    public static void Fill(List<Particle> output, string region, int seed, float seconds, float light,
        IReadOnlyList<ExpeditionMap3D.MapRect> fires = null, float? travel = null)
    {
        output.Clear();
        if (float.IsNaN(seconds) || float.IsInfinity(seconds)) seconds = 0f;
        if (float.IsNaN(light) || float.IsInfinity(light)) light = 100f;
        float visibility = 0.35f + 0.65f * Math.Max(0f, Math.Min(100f, light)) / 100f;
        if (region == null || !Airs.TryGetValue(region, out var air)) return;
        for (int i = 0; i < air.Clouds; i++)
        {
            float phase = Hash(seed, i);
            float cycle = Fraction(seconds / (13f + phase * 9f) + phase);
            float x = Past(110f + Hash(seed, i + 31) * 1700f + (cycle - 0.5f) * 110f, travel,
                1f + 0.5f * Hash(seed, i + 53), 320f);
            float y = (float)(air.Rises ? 310 : 470) + Hash(seed, i + 67) * (float)(air.Rises ? 180 : 110) - cycle
                * (float)(air.Rises ? 150 : 32);
            float alpha = (float)Math.Sin((double)cycle * Math.PI) * air.Strength * visibility;
            output.Add(new Particle(air.Cloud, x, y, air.Rises ? (170f + cycle * 170f) : (380f + phase * 210f), air.Rises
                ? (230f + cycle * 140f) : (95f + phase * 65f), phase, air.R, air.G, air.B, alpha));
        }
        for (int j = 0; j < air.Sparks; j++)
        {
            float phase2 = Hash(seed, j + 101);
            float cycle2 = Fraction(seconds / ((3f + phase2 * 4f) * air.Life) + phase2);
            output.Add(new Particle("ember",
                Past(50f + Hash(seed, j + 131) * 1820f + cycle2 * 42f, travel, 0.9f + 0.6f * Hash(seed, j + 163), 20f),
                610f - cycle2 * 420f, 2f + phase2 * 3f, air.Life > 1f ? 2f + phase2 * 3f : 4f + phase2 * 4f, phase2, air.Spark.R, air.Spark.G, air.Spark.B,
                (float)Math.Sin((double)cycle2 * Math.PI) * 0.7f * visibility));
        }
        if (fires != null && air.Sparks > 0)
        {
            for (int k = 0; k < fires.Count; k++)
            {
                var fire = fires[k];
                float phase3 = Hash(seed, k + 211);
                float flicker = 0.85f + 0.15f * (float)Math.Sin(seconds * 5f + phase3 * 13f);
                output.Add(new Particle("mist", fire.X, fire.Y + fire.Height * 0.2f, fire.Width * 2.5f, fire.Height * 1.2f,
                    phase3, 1f, 0.32f, 0.06f, 0.11f * flicker * visibility));
                output.Add(new Particle("fire", fire.X, fire.Y, fire.Width, fire.Height, phase3, 1f, 0.396745f, 0.127358f,
                    0.588235f * visibility));
            }
        }
    }

    // Air drifts past the party while it walks: nearer particles faster, each coming back in on the far side.
    private static float Past(float x, float? travel, float depth, float margin) =>
        travel is not { } way || float.IsNaN(way) || float.IsInfinity(way) ? x
        : Fraction((x - way * depth + margin) / (1920f + 2f * margin)) * (1920f + 2f * margin) - margin;

    /// <summary>Apply exactly the same crop as the background, then clip without reversing atlas UVs.</summary>
    public static bool Project(Particle particle, PanoramaCrop crop, ExpeditionMap3D.MapRect atlas,
        out ExpeditionMap3D.MapRect rect, out ExpeditionMap3D.MapRect uv)
    {
        float left = ((particle.X-particle.Width/2)/1920-crop.X) / crop.Width*1920;
        float top = ((particle.Y-particle.Height/2)/720-(1-crop.Y-crop.Height)) / crop.Height*720;
        float width = particle.Width/crop.Width, height = particle.Height/crop.Height;
        float x = Math.Max(0,left), y = Math.Max(0,top), right = Math.Min(1920,left+width), bottom = Math.Min(720,top+height);
        rect = default; uv = default;
        if (right <= x || bottom <= y || particle.Alpha <= 0) return false;
        rect = new ExpeditionMap3D.MapRect(x,y,right-x,bottom-y);
        uv = new ExpeditionMap3D.MapRect(atlas.X+(x-left)/width*atlas.Width,
            atlas.Y+(top+height-bottom)/height*atlas.Height,
            (right-x)/width*atlas.Width, (bottom-y)/height*atlas.Height);
        return true;
    }

    /// <summary>
    /// The same colour for a picture that is mixed in linear light. The road's mist is drawn by the pages, which mix
    /// finished colours; a fight's scenery is mixed in linear light, where the same opacity over a dark wall shows
    /// several times as much of it. Exact over <paramref name="ground"/>, an ordinary dark wall or floor.
    /// </summary>
    public static (float R, float G, float B, float Alpha) InLinearLight(float r, float g, float b, float alpha,
        float ground = 0.25f)
    {
        alpha = Math.Max(0f, Math.Min(1f, alpha));
        float value = Math.Max(r, Math.Max(g, b)), wall = Linear(ground), full = Linear(value) - wall;
        float share = Math.Abs(full) < 0.004f ? alpha : (Linear(ground + (value - ground) * alpha) - wall) / full;
        return (Linear(r), Linear(g), Linear(b), Math.Max(0f, Math.Min(1f, share)));
    }

    private static float Linear(float value) => value <= 0.04045f ? Math.Max(0f, value) / 12.92f
        : (float)Math.Pow((value + 0.055) / 1.055, 2.4);

    private static float Fraction(float value) => value-(float)Math.Floor(value);
    private static float Hash(int seed, int index)
    {
        unchecked
        {
            uint value = (uint)seed ^ ((uint)index+1)*0x9e3779b9u;
            value = (value^(value>>16))*0x85ebca6bu;
            value = (value^(value>>13))*0xc2b2ae35u;
            return (value^(value>>16))%65536/65536f;
        }
    }
}
