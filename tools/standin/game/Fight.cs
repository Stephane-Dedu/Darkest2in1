using System; using Assets.Code.Actor; using Assets.Code.Combat; using Assets.Code.Game; using UnityEngine;
namespace Sim { /// <summary>The pretended fight: DD2's battle is running or not, and what happens when the mod asks for another mode.</summary>
    public static class Ring { public static bool Running; public static Action<GameModeType> To; } }
namespace N
{
    using Sim;
    public static class Assets_Code_Combat_CombatActorBhv
    {
        public static void Update(CombatActorBhv c) { } public static void OnDestroy(CombatActorBhv c) { }
        public static ActorInstance get_ActorInstance(CombatActorBhv c) => Troupe.Get(c.m_ActorGuid)?.actor; public static uint GetActorGuid(CombatActorBhv c) => c.m_ActorGuid; public static ActorBhv get_CachedActorBhv(CombatActorBhv c) => c.GetComponent<ActorBhv>();
    }
    public static class Assets_Code_Combat_CombatBhv { public static bool get_IsBattleRunning(CombatBhv b) => Ring.Running; public static bool get_IsRetreatInvalid(CombatBhv b) => false; }
}
