using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DarkestDungeon3.Core.Dd1;

/// <summary>Which of its drawings a DD1 monster shows for what it does (monsters/&lt;family&gt;/&lt;id&gt;/&lt;id&gt;.art.darkest).</summary>
public sealed class Dd1MonsterArt
{
    /// <summary>A skill's pose, what bursts out of the monster with it, and what bursts over whom it strikes; null for none.</summary>
    public sealed class Deed
    {
        public string Pose { get; internal set; }
        public string Burst { get; internal set; }
        public string Strike { get; internal set; }
        /// <summary>Where on whom it strikes: 0 at the feet, 1 at the top of the head.</summary>
        public float Height { get; internal set; }
    }

    private static readonly (string Key, float Height)[] Places = { ("targchestfx", .6f), ("targheadfx", .92f), ("targfx", 0f) };

    private readonly Dictionary<string, Deed> _deeds = new();

    public string Family { get; private set; }
    /// <summary>What bursts over it when it dies.</summary>
    public string Death { get; private set; }

    /// <summary>The skills it has a picture for.</summary>
    public IEnumerable<string> Skills => _deeds.Keys;

    /// <summary>What it shows with a skill, or null when DD1 says nothing.</summary>
    public Deed Of(string skill) => skill != null && _deeds.TryGetValue(skill, out var deed) ? deed : null;

    public static Dd1MonsterArt Read(Dd1Install dd1, string family, char tier)
    {
        string id = family + "_" + tier, file = dd1?.PathOf("monsters", family, id, id + ".art.darkest");
        if (file == null || !File.Exists(file)) return null;
        var art = new Dd1MonsterArt { Family = family };
        foreach (var row in DarkestFile.Load(file))
            if (row.Type == "skill" && row.Str("id") is { } skill)
            {
                var (key, height) = Places.FirstOrDefault(place => row.Str(place.Key) != null);
                art._deeds[skill] = new Deed { Pose = row.Str("anim"), Burst = row.Str("fx"), Strike = key == null ? null : row.Str(key), Height = height };
            }
            else if (row.Type == "commonfx") art.Death = row.Str("deathfx");
        return art;
    }

    /// <summary>The folder and the file name without its end of one of the monster's own animations ("combat", "defend", "attack_peck").</summary>
    public static (string Folder, string Stem) Pose(Dd1Install dd1, string family, string pose) =>
        (dd1.PathOf("monsters", family, "anim"), family + ".sprite." + pose);

    /// <summary>The same of a burst: the monster's own, or one that all of them share. Null when there is none of that name.</summary>
    public static (string Folder, string Stem)? Burst(Dd1Install dd1, string family, string burst)
    {
        if (string.IsNullOrEmpty(burst)) return null;
        var own = (Folder: dd1.PathOf("monsters", family, "fx"), Stem: family + ".sprite." + burst);
        var shared = (Folder: dd1.PathOf("fx", burst), Stem: burst + ".sprite");
        return File.Exists(Path.Combine(own.Folder, own.Stem + ".skel")) ? own
            : File.Exists(Path.Combine(shared.Folder, shared.Stem + ".skel")) ? shared : null;
    }

    /// <summary>Every picture these monsters are drawn from, to be read before they are met.</summary>
    /// <param name="figure">Whether a family is shown as something else than its drawing: then only what bursts out of it is drawn.</param>
    public static IEnumerable<string> Pictures(Dd1Install dd1, Func<string, bool> figure, params string[] monsters)
    {
        foreach (string monster in monsters)
        {
            var (family, tier) = Expedition.Dd1Bestiary.Split(monster);
            foreach (string part in figure(family) ? new[] { "fx" } : new[] { "anim", "fx" })
                if (dd1.PathOf("monsters", family, part) is var folder && Directory.Exists(folder))
                    foreach (string picture in Directory.GetFiles(folder, "*.png").OrderBy(f => f, StringComparer.Ordinal)) yield return picture;
            if (Read(dd1, family, tier) is not { } art) continue;
            foreach (string burst in art._deeds.Values.Select(d => d.Strike).Append(art.Death).Distinct())
                if (Burst(dd1, family, burst) is { } shared && !shared.Folder.EndsWith("fx", StringComparison.Ordinal)
                    && Path.Combine(shared.Folder, shared.Stem + ".png") is var picture && File.Exists(picture)) yield return picture;
        }
    }
}
