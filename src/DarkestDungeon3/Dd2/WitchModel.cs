using System.Collections.Generic;
using System.IO;
using DarkestDungeon3.Core.Dd1;

namespace DarkestDungeon3.Dd2;

internal static class WitchModel
{
    internal const string Family = "cultist_witch", Stem = "witch";

    // The older overlay path has no skill-selection cue. Its target FX start
    // 350 ms after the skill, so leave the last 80 ms for the forward stroke.
    internal static (string Action, float Since) Cast(float start, float now, float targetDelay)
    {
        float strike = start + targetDelay - BossLife.Lands;
        return now < strike ? ("ready_special", start) : ("special", strike);
    }

    // Keep the normal regional body unless both private files exist.
    internal static bool Installed(string root)
    {
        if (string.IsNullOrWhiteSpace(root)) return false;
        var folder = Path.Combine(root, Family);
        return File.Exists(Path.Combine(folder, Stem + ".bin")) && File.Exists(Path.Combine(folder, Stem + ".png"));
    }

    // The caster effects include a second painted body and its silhouette.
    // Keep the aura and halo. Target effects never go through this filter.
    internal static bool CasterEffect(string family, string effect) =>
        family == Family && effect is "incantation" or "move";

    internal static void RemoveBody(List<SpineSkeleton.Piece> pieces) =>
        pieces.RemoveAll(p => p.Slot is "attack_ranged" or "rim_light");
}
