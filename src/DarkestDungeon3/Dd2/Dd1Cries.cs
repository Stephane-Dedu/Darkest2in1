using System;
using System.Linq;
using Assets.Code.Audio;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Runtime;
using FMODUnity;
using HarmonyLib;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// The voice DD1 gave a monster, from whichever body it has here: its call when it comes, its cries when it strikes hard, is
/// struck and falls. Its blows keep the body's own sounds, because those fit the body's gestures.
/// </summary>
[HarmonyPatch(typeof(AudioPathUtils), nameof(AudioPathUtils.MakeActorEventRef))]
internal static class Dd1Cries
{
    private static readonly string[] Known = { "vo_aggro", "vo_hurt", "vo_crit", "vo_death" };

    internal static string Event(string family, string what) => $"/char/enemy/{family}_{what}";

    /// <summary>It will be heard: its cries are read in the background.</summary>
    internal static void Expect(Dd1Foe foe) => Dd1Audio.Expect(Known.Select(cry => Event(foe.Family, cry)));

    internal static void Comes(Dd1Foe foe) => Dd1Audio.Play(Event(foe.Family, "vo_aggro"));

    // DD2 asks for a cry in the moment it plays it. Without an answer it stays silent, and DD1's is heard.
    private static bool Prefix(uint actorGuid, string suffix, ref EventReference __result)
    {
        if (!Dd2Combat.InFight || suffix?.StartsWith("vo_", StringComparison.Ordinal) != true) return true;
        if (Dd2Api.Actor(actorGuid)?.ActorDataId is not { } id || Dd1FoeClasses.Of(id) is not { Body.Voice: true } foe || DrawnFoes.Stands(foe)) return true;
        string cry = suffix.StartsWith("vo_death", StringComparison.Ordinal) ? "vo_death" : suffix;
        if (Known.Contains(cry)) Dd1Audio.Play(Event(foe.Family, cry));
        __result = default;
        return false;
    }
}
