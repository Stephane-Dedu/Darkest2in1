using System; using Assets.Code.Actor; using Assets.Code.Combat; using Assets.Code.Game; using UnityEngine;
namespace Sim { /// <summary>The pretended fight: DD2's battle is running or not, and what happens when the mod asks for another mode.</summary>
    public static class Ring { public static bool Running; public static Action<GameModeType> To; public static Action<DarkestDungeon3.Core.Expedition.FightPlan> Begin; } }
namespace N
{
    using Sim;
    public static class Assets_Code_Combat_CombatActorBhv
    {
        public static void Update(CombatActorBhv c) { } public static void OnDestroy(CombatActorBhv c) { }
        public static ActorInstance get_ActorInstance(CombatActorBhv c) => Troupe.Get(c.m_ActorGuid)?.actor; public static uint GetActorGuid(CombatActorBhv c) => c.m_ActorGuid; public static ActorBhv get_CachedActorBhv(CombatActorBhv c) => c.GetComponent<ActorBhv>();
    }
    public static class Assets_Code_Combat_CombatBhv { public static bool get_IsBattleRunning(CombatBhv b) => Ring.Running; public static bool get_IsRetreatInvalid(CombatBhv b) => false; }
    /// <summary>DD2's list of creatures is only read for whole fights (run/Bench.cs keeps the mod's own): here every body there is a drawing of is one.</summary>
    public static class DarkestDungeon3_Dd2_Dd1FoeClasses
    {
        public static DarkestDungeon3.Core.Dd1.Dd1FoeBody Body(string monster) => DarkestDungeon3.Dd2.Dd1FoeClasses.Foes?.BodyOf(monster);
        public static bool Ensure(string classId) => true;
    }
    public static class DarkestDungeon3_Dd2_Dd2Combat
    {
        /// <summary>The mod asks DD2 for a battle: the pretended one begins (see run/Battle.cs), after the same checkpoint in the save.</summary>
        public static bool Start(DarkestDungeon3.Core.Expedition.FightPlan plan, System.Collections.Generic.IReadOnlyList<uint> party, float torch, bool heroesSurprised, System.Collections.Generic.IReadOnlyList<(uint Guid, DarkestDungeon3.Core.Dd1.Dd1Buff Buff)> buffs, bool monstersSurprised, Func<string, string, bool> onPrepared)
        {
            if (Ring.Begin == null) { DarkestDungeon3.Plugin.Log.LogWarning("[sim] no pretended fight here"); return false; }
            if (party == null || party.Count == 0) { DarkestDungeon3.Plugin.Log.LogError("[combat] no party"); return false; }
            string battle = plan.Enemies != null ? "dd3_dd1_encounter" : plan.BattleId; if (string.IsNullOrEmpty(battle)) { DarkestDungeon3.Plugin.Log.LogError($"[combat] unknown battle from {plan}"); return false; }
            if (onPrepared != null && !onPrepared(battle, plan.Arenas.Count > 0 ? plan.Arenas[0] : null)) return false;
            DarkestDungeon3.Dd2.Dd2Combat.LastBattleId = battle; DarkestDungeon3.Dd2.Dd2Api.Torch = torch; DarkestDungeon3.Plugin.Log.LogInfo($"[combat] {plan}, heroes surprised {heroesSurprised}, monsters surprised {monstersSurprised}"); Ring.Begin(plan); return true;
        }
    }
}
