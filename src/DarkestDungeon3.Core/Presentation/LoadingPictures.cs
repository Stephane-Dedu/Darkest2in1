using System.Collections.Generic;
using System.IO;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// DD1 has a painting for each of its loading pages. DD2's regions get some of their own places instead, drawn large and
/// without anybody in them: <c>loading/&lt;region&gt;-0.dd3t</c>, <c>-1</c> and so on. A quest always has the same one, and
/// two quests in a row never do.
/// </summary>
public sealed class LoadingPictures
{
    public const string Folder = "loading";
    public const int Most = 8;

    private readonly Dictionary<string, (int Seed, int Number)> _shown = new();

    /// <summary>The file for a quest, or null where the region has none.</summary>
    public string For(string packs, string region, int seed)
    {
        if (string.IsNullOrWhiteSpace(packs) || string.IsNullOrEmpty(region) || region.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
        int count = 0;
        while (count < Most && PackFiles.Exists(File(packs, region, count))) count++;
        return count == 0 ? null : File(packs, region, Pick(region, seed, count));
    }

    /// <summary>Which of a region's pictures a quest gets.</summary>
    public int Pick(string region, int seed, int count)
    {
        if (_shown.TryGetValue(region, out var last) && last.Seed == seed && last.Number < count) return last.Number;
        int number = (int)((uint)(seed * -1640531527) >> 8) % count;
        if (count > 1 && _shown.ContainsKey(region) && last.Number == number) number = (number + 1) % count;
        _shown[region] = (seed, number);
        return number;
    }

    private static string File(string packs, string region, int number) => Path.Combine(packs, Folder, $"{region}-{number}.dd3t");
}
