using System;
using System.Linq;
using Assets.Code.Actor;
using HarmonyLib;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// One of DD2's bodies, the Flayer's that DD1's Cultist Brawler wears, has its bones packed away in its animator: no blow could bend or
/// even push it. Unity unpacks them. That starts the animator anew, so it is done before DD2 sets the figure going.
/// </summary>
internal static class PackedBones
{
    private static bool _failed;

    internal static void Open(GameObject art)
    {
        if (_failed || art == null) return;
        try
        {
            foreach (var animator in art.GetComponentsInChildren<Animator>(true))
                if (!animator.hasTransformHierarchy && animator.avatar != null) Open(animator);
        }
        catch (Exception e)
        {
            _failed = true;
            Plugin.Log.LogWarning($"[blows] a body keeps its bones packed: {e}");
        }
    }

    private static void Open(Animator animator)
    {
        var top = animator.transform;
        var flat = top.Cast<Transform>().ToArray();
        AnimatorUtility.DeoptimizeTransformHierarchy(animator.gameObject);
        var bones = animator.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(body => body.bones).Where(bone => bone != null).Distinct().ToList();
        // What DD2 has hung on a bone (blood, fire) goes along with it, should Unity have made the bone anew.
        int anew = 0;
        foreach (var old in flat)
        {
            if (old == null || old.parent != top || old.GetComponent<Renderer>() != null || bones.Find(bone => bone != old && bone.name == old.name) is not { } bone) continue;
            old.SetParent(bone, false);
            (old.localPosition, old.localRotation, old.localScale) = (Vector3.zero, Quaternion.identity, Vector3.one);
            anew++;
        }
        if (bones.Count == 0 || !animator.hasTransformHierarchy) _failed = true;
        Plugin.Log.LogInfo($"[blows] {animator.name}: {bones.Count} bones unpacked{(anew > 0 ? $", {anew} of them made anew" : "")}");
    }

    [HarmonyPatch(typeof(ActorBhv), "SetClassState")]
    private static class BeforeItMoves
    {
        private static void Prefix(ActorBhv __instance) => Open(__instance.gameObject);
    }
}
