using Assets.Code.Gfx.Timeline;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Playables;

namespace DarkestDungeon3.Dd2;

/// <summary>The hidden Crusader's weapon particles do not match the original Onyx Blade motion. DD2 asks once for each of
/// a skill's twenty or thirty particle clips, all in the picture of the blow, so the answer must cost nothing.</summary>
[HarmonyPatch(typeof(RedhookParticleSystemPlayableAsset),nameof(RedhookParticleSystemPlayableAsset.CreatePlayable))]
internal static class VilhelmPresentation
{
    private static bool Prefix(RedhookParticleSystemPlayableAsset __instance,PlayableGraph graph,GameObject owner,ref Playable __result)
    {
        var model = owner == null ? null : owner.GetComponentInParent<ExportedHeroModel>();
        if (model == null || model.PerformedSkill == null) return true;
        // Keep native animation, camera, signals, damage and target reactions. Only the
        // performer's borrowed particle clips are replaced by his original flame atlas.
        __result=Playable.Create(graph);
        return false;
    }
}
