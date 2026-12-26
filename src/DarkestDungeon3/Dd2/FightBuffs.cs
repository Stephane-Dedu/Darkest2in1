using Assets.Code.Combat.Presentation; // woven
using Assets.Code.Combat; // woven
using DarkestDungeon3.Runtime; // woven
using System.Collections; // woven
using System; // woven
using UnityEngine; // woven
using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Buff;
using Assets.Code.Library;
using Assets.Code.Source;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Dd1;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// DD1's camp and town buffs (+20% damage, +7% crit, +25% blight resist, a hangover's -10% accuracy ...) as DD2's
/// own single-stat buffs, put on the hero when a fight starts and taken off when it ends. DD1 counts how many battles
/// each lasts (see Crawl.FightBuffs). DD2 has no accuracy or dodge: accuracy becomes a little crit, dodge and
/// protection become damage taken.
/// </summary>
internal static class FightBuffs
{
    private const string Source = "dd3_fight";

    /// <summary>DD2 has no "stress taken" stat: during our fights, stress on these actors is scaled (see the patch below).</summary>
    internal static readonly Dictionary<uint, float> StressTakenMultiplier = new();

    /// <summary>Put each hero's DD1 buffs on their DD2 actor for this fight.</summary>
    public static void Apply(IEnumerable<(uint Guid, Dd1Buff Buff)> buffs)
    {
        if (SingletonMonoBehaviour<Library<string, BuffDefinition>>.Instance == null) return;
        StressTakenMultiplier.Clear();
        foreach (var group in buffs.GroupBy(b => b.Guid))
        {
            float stress = 1f + group.Where(b => b.Buff.Stat == "stress_dmg_received_percent").Sum(b => b.Buff.Amount);
            if (stress != 1f) StressTakenMultiplier[group.Key] = System.Math.Max(0f, stress);
            var actor = Dd2Api.Actor(group.Key);
            if (actor?.BuffContainer == null) continue;
            var applied = new List<string>();
            foreach (var item in group)
            {
                var buff = item.Item2;
                var effect = Dd1TrinketEffect.Adapt(buff);
                var native = Dd1NativeBuffs.Define("dd3_fight_" + buff.Id, effect,
                    "m_DurationType,infinite,\nm_showPopText,False,\n"
                    + (effect == null || effect.Condition == null ? "" : "m_IsVisible,False,\n"));
                if (native != null)
                {
                    actor.BuffContainer.TryAdd(native, isLockedTeamPosition: false, SourceType.STORY, Source,
                        actor.ActorGuid);
                    applied.Add(effect.Text);
                }
            }
            Plugin.Log.LogInfo($"[buffs] actor {group.Key}: {string.Join(", ", group.Select(b => b.Buff.Id))} → {string.Join(", ", applied)}");
        }
    }

    /// <summary>The side that surprised the other gets an extra turn in round one.</summary>
    public static void Surprise(IReadOnlyList<uint> party, bool heroesActFirst) =>
        Runtime.Driver.Instance.StartCoroutine(SurpriseWhenReady(party.ToList(), heroesActFirst));

    // Enemies spawn a little after DD2 enters combat: wait for them (up to ~10 s).
    private static System.Collections.IEnumerator SurpriseWhenReady(List<uint> party, bool heroesActFirst)
    {
        var library = SingletonMonoBehaviour<Library<string, BuffDefinition>>.Instance;
        if (library == null || !library.TryGetLibraryElement("extra_initiative_1_round_buff", out var buff)) yield break;
        var heroes = new HashSet<uint>(party);
        List<ActorInstance> actors = null;
        for (int tries = 0; tries < 40 && Dd2Combat.InFight; tries++)
        {
            if (heroesActFirst) actors = party.Select(Dd2Api.Actor).Where(a => a != null).ToList();
            else
            {
                var combat = UnityEngine.Object.FindObjectOfType<Assets.Code.Combat.Presentation.CombatPresentationBhv>();
                actors = combat?.AllActors.Select(a => a?.ActorInstance).Where(a => a != null && !heroes.Contains(a.ActorGuid)).ToList();
            }
            if (actors != null && actors.Count > 0) break;
            yield return new UnityEngine.WaitForSeconds(0.25f);
        }
        if (actors == null || actors.Count == 0) { Plugin.Log.LogWarning("[buffs] surprise: no actors found"); yield break; }
        foreach (var actor in actors)
        {
            actor.BuffContainer?.TryAdd(buff, isLockedTeamPosition: false, SourceType.STORY, Source, actor.ActorGuid);
            actor.BuffContainer?.RefreshActiveBuffs();
        }
        Plugin.Log.LogInfo($"[buffs] surprise: {(heroesActFirst ? "heroes" : "monsters")} act first ({actors.Count} actors)");
    }

    /// <summary>Take this fight's DD1 buffs off again (DD2 ends its own combat-length ones itself).</summary>
    public static void Remove(IEnumerable<uint> guids)
    {
        StressTakenMultiplier.Clear();
        foreach (var guid in guids)
        {
            var actor = Dd2Api.Actor(guid);
            actor?.BuffContainer?.RemoveAllInstances((BuffInstance i) => i.SourceId == Source, SourceType.STORY, Source, guid, sendEvent: false);
        }
    }
}

/// <summary>DD1's stress resistance buffs (Pep Talk ...) during our fights: scale the stress DD2 deals to that hero.
/// Expedition heroes retain fractional units; unrelated native actors retain the original integer roll.</summary>
[HarmonyLib.HarmonyPatch(typeof(ActorInstance), nameof(ActorInstance.ApplyStressDamage))]
internal static class StressTakenInOurFights
{
    private static readonly System.Random Rng = new();

    private static void Prefix(ActorInstance __instance, ref float damage)
    {
        if (damage <= 0f || !Dd2Combat.InFight || !FightBuffs.StressTakenMultiplier.TryGetValue(__instance.ActorGuid, out float k)) return;
        if (Dd1Stress.Owns(__instance)) { damage *= k; return; }
        float scaled = damage * k;
        float whole = (float)System.Math.Floor(scaled);
        damage = whole + (Rng.NextDouble() < scaled - whole ? 1f : 0f);
    }
}
