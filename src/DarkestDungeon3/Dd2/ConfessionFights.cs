using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Audio.Banks;
using Assets.Code.Boss;
using Assets.Code.Combat;
using Assets.Code.Condition;
using Assets.Code.Effect;
using Assets.Code.Game;
using Assets.Code.Library;
using Assets.Code.Run;
using Assets.Code.Source;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Campaign;
using HarmonyLib;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// DD2's five confession bosses at the ends of the Mountain's quests. They are DD2's own battles in DD2's own arenas; what is done here is to
/// keep DD2 from taking the fight for the end of its run, and to give it the sounds of the boss it expects.
/// </summary>
internal static class ConfessionFights
{
    private const string LastBattle = "mountain_boss_body", God = "boss_body_phase3", Stats = "dd3_no_failure";

    /// <summary>DD2 loads the sounds of one boss for a whole run, and by his name its torch works too. A quest of the Mountain sets out with
    /// the right one (<see cref="Dd2Run.Start"/>); a test fight in one of the regions changes him here.</summary>
    internal static void Ready(Confession confession)
    {
        if (confession == null) return;
        try
        {
            var run = SingletonMonoBehaviour<RunBhv>.HasInstance() ? SingletonMonoBehaviour<RunBhv>.Instance.RunManager : null;
            var boss = OwnRules.Get<BossDefinition>(confession.Boss);
            if (run == null || boss == null || run.Boss?.m_Id == confession.Boss) return;
            AccessTools.Field(typeof(RunManager), "m_Boss")?.SetValue(run, boss);
            if (SingletonMonoBehaviour<AudioBankMgr>.HasInstance())
                AccessTools.Method(typeof(AudioBankMgr), "SetExpeditionBossActive")?.Invoke(SingletonMonoBehaviour<AudioBankMgr>.Instance, new object[] { boss });
            Plugin.Log.LogInfo($"[confession] DD2's boss is {confession.Boss} from here on");
        }
        catch (Exception e) { Plugin.Log.LogWarning("[confession] sounds: " + e.Message); }
    }

    private static readonly System.Reflection.FieldInfo EndsTheRun = AccessTools.Field(typeof(CombatScenarioData), "m_IsExpeditionBoss");

    /// <summary>Before its last boss DD2 throws its road away, since nobody comes back to it. Here the party does.</summary>
    internal static void KeepTheRoad(CombatScenarioData scenario)
    {
        if (scenario.m_IsExpeditionBoss) EndsTheRun?.SetValue(scenario, false);
    }

    // ---- the last boss's third form: every hero faces a failure of their own, and the blow they win by it is a good third of his life ----

    private static HashSet<string> _faced;          // the classes DD2 has a failure for
    private static uint _measured;                  // the god whose life has been measured to this party

    private static bool TheLast => Dd2Combat.InFight && Dd2Combat.LastBattleId == LastBattle;

    internal static void Begin() => (_faced, _measured) = (null, 0);

    private static bool Faces(string heroClass)
    {
        if (_faced == null)
        {
            _faced = new HashSet<string>(StringComparer.Ordinal);
            var effects = SingletonMonoBehaviour<Library<string, EffectDefinition>>.Instance;
            for (int i = 0; effects != null && i < effects.GetNumberOfLibraryElements(); i++)
            {
                var effect = effects.GetLibraryElementAtIndex(i);
                if (effect?.m_Id == null || !effect.m_Id.StartsWith("god_summon_failure_", StringComparison.Ordinal)) continue;
                foreach (var condition in effect.AllConditions ?? new List<ConditionDefinition>())
                    if (condition.Id.StartsWith("performer_is_", StringComparison.Ordinal)) _faced.Add(condition.ConditionString);
            }
            Plugin.Log.LogInfo("[confession] failures to face: " + string.Join(", ", _faced));
        }
        return _faced.Count == 0 || _faced.Contains(heroClass);
    }

    /// <summary>A hero DD2 has no failure for (the Shieldbreaker, Sir Vilhelm) is not asked to face one. DD2 would wait for ever for theirs to fall,
    /// and never take its shackles off them.</summary>
    internal static bool Spares(EffectInstance effect, ActorInstance target)
    {
        if (!TheLast || target == null || target.TeamIndex != 0) return false;
        string id = effect.EffectDefinition.m_Id;
        return (id == "add_1_failure_incomplete" || id.StartsWith("god_denial", StringComparison.Ordinal)) && !Faces(target.ActorDataId);
    }

    /// <summary>Where fewer than three of the party can win such a blow, his life is as much shorter: three are enough for all of it.</summary>
    internal static void RoundStarts()
    {
        if (!TheLast) return;
        try
        {
            var actors = FightState.Actors().ToList();
            var god = actors.Where(a => a.Team != 0 && a.Actor.ActorDataId == God && a.Actor.IsLiving).Select(a => a.Actor).FirstOrDefault();
            if (god?.BattleActorData == null || god.ActorGuid == _measured) return;
            _measured = god.ActorGuid;
            float share = LastConfession.LifeLeft(actors.Count(a => a.Team == 0 && Faces(a.Actor.ActorDataId)));
            if (share >= 1f) return;
            // DD2 adds such changes up before it multiplies: this one takes its share of what the fight's own strength has left him.
            float less = (share - 1f) * ExpeditionCombatBalance.Health;
            var stats = new ActorDataStats(Stats, "multiply_stat,health_max," + less.ToString("0.###", CultureInfo.InvariantCulture) + ",\n");
            stats.Init(Stats);
            stats.SetSource(SourceType.COMBAT, Stats);
            god.BattleActorData.AddChild(stats);
            god.RefreshStats();
            Plugin.Log.LogInfo($"[confession] few failures to face: his life x{share:0.##}");
        }
        catch (Exception e) { Plugin.Log.LogWarning("[confession] the last form: " + e.Message); }
    }

    /// <summary>For DD2 a dead confession boss ends its run: the score, its film and the way back to the main menu. Here the party walks on.</summary>
    [HarmonyPatch(typeof(RunScoreManager), nameof(RunScoreManager.SetGameOver))]
    private static class TheRunGoesOn
    {
        private static bool Prefix(GameOverReason reason)
        {
            if (!Dd2Combat.InFight || reason != GameOverReason.VICTORY) return true;
            Plugin.Log.LogInfo("[confession] won; DD2's run goes on");
            return false;
        }
    }

    [HarmonyPatch(typeof(EffectInstance), nameof(EffectInstance.Apply))]
    private static class NobodyFacesWhatIsNotThere
    {
        private static bool Prefix(EffectInstance __instance, ActorInstance targetActor) => !Spares(__instance, targetActor);
    }
}
