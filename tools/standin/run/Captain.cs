using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Actor.ActorController;
using Assets.Code.Library;
using Assets.Code.Skill;
using Assets.Code.Utils;
using DarkestDungeon3.Core;
using DarkestDungeon3.Core.Dd2Data;
using DarkestDungeon3.Dd2;
using HarmonyLib;

namespace Run
{
    /// <summary>
    /// Plays the heroes on the bench: a blow where it takes most, help for whoever is badly hurt, otherwise one of their other
    /// skills. No master of the game, but nobody passes or changes places while there is something to do.
    /// </summary>
    internal static class Captain
    {
        private static Rng _rng = new(1);
        private static uint _target;
        // SPARES=swine_piglet: a captain who knows whom better not to strike
        private static readonly string Spares = Environment.GetEnvironmentVariable("SPARES");
        // FIRST=brigand_fuseman[,brigand_cutthroat,...]: whom he strikes before all others, and whom then; by name or by a token they have
        private static readonly string[] First = Environment.GetEnvironmentVariable("FIRST")?.Split(',') ?? Array.Empty<string>();

        internal static void Begin(int seed) => _rng = new Rng(seed);

        internal static void TakesOver(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(ActorControllerRandom), "SelectSkilIId"), prefix: new HarmonyMethod(typeof(Captain), nameof(Skill)));
            harmony.Patch(AccessTools.Method(typeof(ActorControllerRandom), "SelectTargetGuid"), prefix: new HarmonyMethod(typeof(Captain), nameof(Target)));
            // The last boss lets the player name the hero who faces his failure. Nobody is asked here: chance names him.
            harmony.Patch(AccessTools.Method(typeof(ActorControllerRandom), "GetIsInputValid"), prefix: new HarmonyMethod(typeof(Captain), nameof(NobodyIsAsked)));
        }

        private static bool NobodyIsAsked(ref bool __result) => __result = false;

        private static bool Skill(ActorControllerBase __instance, ref string __result)
        {
            var self = __instance.m_PerformerActor;
            if (self.TeamIndex != 0) return true;
            var best = (Worth: float.MinValue, Skill: (string)null, Target: 0u);
            foreach (var entry in __instance.GetValidSkillTargetEntries())
            {
                if (!entry.IsValid || entry.m_ValidTargetActorGuids.Count == 0) continue;
                var skill = SingletonMonoBehaviour<Library<string, ActorDataSkill>>.Instance.GetLibraryElement(entry.m_SkillId);
                var reached = entry.m_ValidTargetActorGuids.Select(LibraryActors.LibraryActorsInstance.GetLibraryElement).Where(a => a != null).ToList();
                foreach (var one in reached)
                {
                    float worth = Worth(self, skill, skill.m_IsMultiHit ? reached : new List<ActorInstance> { one }) + (float)_rng.NextDouble() * 2f;
                    if (worth > best.Worth) best = (worth, entry.m_SkillId, one.ActorGuid);
                }
            }
            (__result, _target) = (best.Skill, best.Target);
            return false;
        }

        private static bool Target(ActorControllerBase __instance, ref uint __result)
        {
            if (__instance.m_PerformerActor.TeamIndex != 0) return true;
            __result = _target;
            return false;
        }

        private static float Worth(ActorInstance self, ActorDataSkill skill, List<ActorInstance> struck)
        {
            if (skill.m_Tags.Contains("pass")) return -20f;
            if (skill.m_Tags.Contains("move")) return -10f;
            string effects = Dd1SkillData.Text<ActorDataEffects>(skill.Id);
            if (skill.m_IsFriendly)
                return effects.Contains("heal") && !effects.Contains("stress_heal") ? struck.Max(a => a.HpRaw <= 0 ? 25f : Left(a) < .5f ? 16f * (1f - Left(a)) : 0f) : 2f;
            var (low, high) = Damage(skill.Id);
            float worth = 0f, before = 0f;
            foreach (var foe in struck)
            {
                if (Left(foe) <= 0 || foe.ActorDataClass.ContainsTag("corpse")) continue;
                if (Spares != null && foe.ActorDataId.Contains(Spares)) { worth -= 9f; continue; }
                float blow = (low + high) / 2f;
                int place = blow > 0 ? Array.FindIndex(First, name => foe.ActorDataId.Contains(name) || foe.TokenContainer.GetInstances().Any(t => t.Definition.Id.Contains(name))) : -1;
                if (place >= 0) before = Math.Max(before, 30f - 4f * place);
                worth += Math.Min(blow, foe.HpRaw) + (blow > 0 && low >= foe.HpRaw ? 6f : 0f) + (1f - Left(foe));
                if (effects.Contains("skill_dot") || effects.Contains("add_1_stun")) worth += 3f;
                if (blow > 0 && foe.ActorDataClass.ContainsTag("boss") && !foe.ActorDataClass.m_IsHealthless) worth += 4f;     // whoever he calls falls with him or is called again
            }
            return worth + before;
        }

        private static float Left(ActorInstance actor) => actor.HpRaw / Math.Max(1f, actor.GetHpMax(true, true));

        private static readonly Dictionary<string, (float, float)> Known = new();

        private static (float Low, float High) Damage(string skill)
        {
            if (Known.TryGetValue(skill, out var known)) return known;
            float low = 0, range = 0;
            string[] keys = null;
            foreach (string[] line in Dd1SkillData.Text<ActorDataStats>(skill).Split('\n').Select(l => l.Trim().TrimEnd(',').Split(',')))
                if (line[0] == "key_map") keys = line;
                else if (line[0] == "add_stats" && keys != null)
                    for (int i = 1; i < line.Length && i < keys.Length; i++)
                        if (float.TryParse(line[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v))
                            if (keys[i] == "health_damage") low = v; else if (keys[i] == "health_damage_range") range = v;
            return Known[skill] = (low, low + range);
        }
    }
}
