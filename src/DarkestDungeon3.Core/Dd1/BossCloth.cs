using System;
using System.Linq;
using DarkestDungeon3.Core.Presentation;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>
/// What hangs loose on a boss: cloth, hair, beards, sashes, strips of paper. In the clips they are ropes that the body drags along, and where a blow
/// throws it the ropes flew up at five thousand degrees a second: a sleeve turned inside out, a hood stood open like two wings. Cloth has air to get
/// through. Here each of these bones comes after what its clip wants of it and never faster than <see cref="Fastest"/>; where the clip lets it swing
/// gently nothing is seen to change. It is done once for each model, when it has been read.
/// </summary>
public static class BossCloth
{
    /// <summary>Degrees in a second.</summary>
    public const float Fastest = 420f;
    private const float Follows = 26f;              // of what is left of its way it goes so many parts in a second, twice over
    private const float Every = 1f / 30f;

    private static readonly string[] Names =
        { "flap", "beard", "loin", "scroll", "sleeve", "robe", "bib", "hair", "cape", "skirt", "sash", "taila", "tailb", "rag", "tatters", "lure", "feeler", "fuse", "tongue", "ear_" };

    /// <summary>Whether a bone of this name only hangs there.</summary>
    public static bool Hangs(string bone) => bone != null && Names.Any(name => bone.StartsWith(name, StringComparison.Ordinal));

    /// <summary>The same model, its loose parts calmed.</summary>
    public static GltfModel Calm(GltfModel model)
    {
        foreach (var clip in model.Animations)
            foreach (var channel in clip.Channels)
                if (channel.Path == 'r' && !channel.Step && channel.Times.Length > 2 && Hangs(model.Nodes[channel.Node].Name))
                    Calm(channel, clip.Duration, goesRound: clip.Name.EndsWith("_idle", StringComparison.Ordinal));
        return model;
    }

    private static void Calm(GltfModel.Channel channel, float seconds, bool goesRound)
    {
        int many = Math.Max(2, (int)Math.Ceiling(seconds / Every - .01f) + 1);
        float step = seconds / (many - 1), follows = 1f - (float)Math.Exp(-Follows * step), most = Fastest * step * (float)Math.PI / 180f;
        float[] times = new float[many], values = new float[many * 4], wants = new float[4], comes = new float[4], now = new float[4];
        GltfModel.Sample(channel, 0f, now);
        Array.Copy(now, comes, 4);
        // A clip that goes round begins where it ends: the first round only brings it there.
        for (int round = goesRound ? 0 : 1; round < 2; round++)
            for (int i = 0; i < many; i++)
            {
                times[i] = i == many - 1 ? seconds : i * step;
                GltfModel.Sample(channel, times[i], wants);
                if (i > 0 || round > 0 && goesRound)
                {
                    Towards(comes, wants, follows, most);
                    Towards(now, comes, follows, most);
                }
                Array.Copy(now, 0, values, i * 4, 4);
            }
        if (goesRound) Array.Copy(values, (many - 1) * 4, values, 0, 4);
        (channel.Times, channel.Values) = (times, values);
    }

    // A turn a part of the way towards another, but no farther than so many radians.
    private static void Towards(float[] turn, float[] to, float part, float most)
    {
        float dot = 0f;
        for (int k = 0; k < 4; k++) dot += turn[k] * to[k];
        float sign = dot < 0f ? -1f : 1f, half = (float)Math.Acos(Math.Min(1f, dot * sign));
        if (half < 1e-5f) return;
        float goes = Math.Min(part, most / (2f * half)), sine = (float)Math.Sin(half);
        float a = (float)Math.Sin((1f - goes) * half) / sine, b = sign * (float)Math.Sin(goes * half) / sine, length = 0f;
        for (int k = 0; k < 4; k++)
        {
            turn[k] = a * turn[k] + b * to[k];
            length += turn[k] * turn[k];
        }
        length = (float)Math.Sqrt(length);
        for (int k = 0; k < 4; k++) turn[k] /= length;
    }
}
