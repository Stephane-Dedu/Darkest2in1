using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Item;
using Assets.Code.Library;
using Assets.Code.Quirk;
using Assets.Code.Roster;
using Assets.Code.Source;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Expedition;
using HarmonyLib;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// Hamlet heroes ⇄ DD2 actors. At embark each <see cref="HeroRecord"/> becomes a fresh DD2 actor of its class,
/// carrying the record's name, quirks, trinkets and stress; on the way home the actor's condition is read back.
/// </summary>
internal static class Dd2Heroes
{
    private static readonly AccessTools.FieldRef<RosterManager, List<RosterEntry>> Entries =
        AccessTools.FieldRefAccess<RosterManager, List<RosterEntry>>("m_Entries");

    /// <summary>Replace DD2's party with our heroes, front rank first. Returns hero id → actor guid.</summary>
    public static Dictionary<string, uint> BuildParty(IReadOnlyList<HeroRecord> heroes, IReadOnlyDictionary<string, ExpeditionHeroState> states = null)
    {
        var roster = Dd2Api.Roster;
        var map = new Dictionary<string, uint>();
        if (roster == null) { Plugin.Log.LogError("BuildParty: no RosterManager (is a run active?)"); return map; }

        HeroStuns.Apply();
        // Everyone DD2 put in the party goes back to the bench; their actors stay in the library untouched.
        var entries = Entries(roster);
        foreach (var e in entries.Where(e => e.GetRosterStatus() == RosterStatusType.PARTY))
            e.SetRosterStatus(RosterStatusType.IDLE, 0u);

        foreach (var original in heroes)
        {
            ExpeditionHeroState condition = null;
            states?.TryGetValue(original.Id, out condition);
            var hero = ExpeditionParty.HeroForRestore(original, condition);
            if (hero == null) continue;
            if (condition?.Outcome?.HeroId != hero.Id || !ExpeditionParty.IsValid(condition)) condition = null;
            if (hero.ClassId == Core.Campaign.Town.ExperimentalHeroes.Vilhelm && !SoulsHeroClasses.TryRegister())
            {
                Plugin.Log.LogError("Could not prepare Sir Vilhelm's private test class");
                continue;
            }
            // DD1 classes DD2 has no hero for (the Shieldbreaker) are made into DD2 classes first.
            if (Core.Campaign.Town.RecruitClasses.IsDd1Only(hero.ClassId) && !Dd1HeroClasses.TryRegister(hero.ClassId))
            {
                Plugin.Log.LogError($"Could not make the DD1 class {hero.ClassId} for {hero.Name}");
                continue;
            }
            uint guid = LibraryActors.LibraryActorsInstance.CreateActor(hero.ClassId);
            var actor = Dd2Api.Actor(guid);
            if (actor == null) { Plugin.Log.LogError($"Could not create a DD2 {hero.ClassId} for {hero.Name}"); continue; }

            Apply(hero, actor, condition);
            var entry = new RosterEntry(hero.ClassId, guid);
            entries.Add(entry);
            // Like DD2's own roster code: a new entry starts IDLE, then joins the party. Going straight to PARTY
            // crashes ActorInstance.HandleEventRosterEntryStatusChanged (it reads the previous status, null here).
            entry.SetRosterStatus(RosterStatusType.IDLE, 0u);
            entry.SetRosterStatus(RosterStatusType.PARTY, 0u);
            map[hero.Id] = guid;
            Plugin.Log.LogInfo($"[party] {hero.Name} ({hero.ClassId}) → actor {guid}, hp {actor.HpRaw}/{actor.CurrentHpMax}, stress {actor.Stress}/{actor.StressMax}");
        }
        return map;
    }

    /// <summary>Write a record's persistent state onto a fresh DD2 actor.</summary>
    public static void Apply(HeroRecord hero, ActorInstance actor, ExpeditionHeroState condition = null)
    {
        actor.SetActorName(hero.Name);
        Dd1Stress.Bind(actor,hero,condition?.Resolve ?? hero.Resolve);

        // DD2 rolls starting quirks for a new actor; the Hamlet's record is the truth.
        if (actor.QuirkContainer != null)
        {
            actor.QuirkContainer.RemoveAllInstances(_ => true, SourceType.ROSTER, "dd3", 0u, sendEvent: false);
            var quirks = SingletonMonoBehaviour<Library<string, QuirkDefinition>>.Instance;
            foreach (var id in hero.Quirks)
                if (quirks != null && quirks.TryGetLibraryElement(id, out var q))
                    actor.QuirkContainer.Add(q, SourceType.ROSTER, "dd3", 0u);
        }

        Wear(hero, actor);
        ApplyEquipment(hero, actor, fillHealth: condition == null);
        HeroSkills.Apply(hero, actor);
        HeroPathExpedition.Restore(actor, condition?.MonarchOath);
        if (condition != null) ExpeditionActorRestore.Apply(actor, condition);
        else Dd1Stress.Raw(actor,hero.Stress);
        Dd1Stress.CompleteRestore(actor);
    }

    private static void Wear(HeroRecord hero, ActorInstance actor)
    {
        var trinkets = actor.GetTrinketInventory();
        var items = SingletonMonoBehaviour<Library<string, ItemDefinition>>.Instance;
        // A new actor may spawn with trinkets of its own (DD2's hired Bounty Hunter); the record says what is worn.
        trinkets?.RemoveItemsThatMeetCondition(_ => true);
        if (trinkets != null && items != null)
            foreach (var id in hero.WornTrinkets)
            {
                if (Dd1TrinketData.Get(id) != null) Dd1TrinketData.Register(id);
                if (items.TryGetLibraryElement(id, out var t))
                    trinkets.AddItems(t, 1, false);
            }
    }

    /// <summary>A hero of the party has changed trinkets on the way. DD2 reckons their strength anew once all pieces are in place: with every
    /// single one it would round the life they have once more.</summary>
    public static void Dress(HeroRecord hero, ActorInstance actor)
    {
        if (actor == null) return;
        actor.PauseRefreshStats();
        try { Wear(hero, actor); }
        finally { actor.UnpauseRefreshStats(refreshStats: true); }
        Plugin.Log.LogInfo($"[party] {hero.Name} wears {string.Join(" and ", hero.WornTrinkets.DefaultIfEmpty("no trinket"))}; hp {actor.HpRaw}/{actor.CurrentHpMax}");
    }

    // DD1's Blacksmith ranks as DD2's own permanent buffs, distinct ids stacked per rank (the same id doesn't stack).
    // DD1 weapons gain damage, crit and speed; armour gains HP (DD2 has no dodge stat).
    private static readonly string[][] WeaponBuffs =
    {
        new string[0],
        new[] { "memory_buff_04", "trinket_tiered_minor_heartseeker_01" },                                  // +10% dmg, +3% crit
        new[] { "trinket_tiered_sharpness_charm_01", "trinket_tiered_heartseeker_01", "memory_buff_02" },    // +15%, +5%, +1 speed
        new[] { "trinket_tiered_greater_sharpness_charm_01", "memory_buff_04", "trinket_tiered_heartseeker_01",
                "trinket_tiered_minor_heartseeker_01", "memory_buff_02" },                                   // +30%, +8%, +1
        new[] { "trinket_tiered_greater_sharpness_charm_01", "trinket_tiered_sharpness_charm_01", "memory_buff_04",
                "trinket_tiered_greater_heartseeker_01", "quirk_lightning_reflexes" },                       // +45%, +10%, +2
    };

    private static readonly string[][] ArmourBuffs =
    {
        new string[0],
        new[] { "memory_buff_01" },                                                                         // +10% max HP
        new[] { "trinket_tiered_hale_draught_01", "memory_buff_18_end_buff" },                              // +20%
        new[] { "trinket_tiered_greater_hale_draught_01", "memory_buff_01" },                               // +30%
        new[] { "trinket_tiered_greater_hale_draught_01", "trinket_tiered_hale_draught_01", "memory_buff_01" }, // +45%
    };

    /// <summary>What a Blacksmith rank gives, for the building window (rank 0 = as recruited).</summary>
    public static string EquipmentText(string slot, int rank) => slot == "weapon"
        ? rank switch { 0 => "Standard issue", 1 => "+10% damage, +3% crit", 2 => "+15% damage, +5% crit, +1 speed", 3 => "+30% damage, +8% crit, +1 speed", _ => "+45% damage, +10% crit, +2 speed" }
        : rank switch { 0 => "Standard issue", 1 => "+10% max HP", 2 => "+20% max HP", 3 => "+30% max HP", _ => "+45% max HP" };

    private static void ApplyEquipment(HeroRecord hero, ActorInstance actor, bool fillHealth)
    {
        var buffs = SingletonMonoBehaviour<Library<string, Assets.Code.Buff.BuffDefinition>>.Instance;
        if (buffs == null || actor.BuffContainer == null) return;
        var ids = WeaponBuffs[System.Math.Min(hero.WeaponRank, 4)].Concat(ArmourBuffs[System.Math.Min(hero.ArmorRank, 4)]).ToList();
        if (ids.Count == 0) return;
        foreach (var id in ids)
        {
            if (buffs.TryGetLibraryElement(id, out var buff))
                actor.BuffContainer.TryAdd(buff, isLockedTeamPosition: false, SourceType.CLASS, "dd3_blacksmith", actor.ActorGuid);
            else Plugin.Log.LogWarning($"[party] buff {id} not in DD2's library");
        }
        actor.BuffContainer.RefreshActiveBuffs();
        // A bigger health pool starts full.
        if (fillHealth && actor.HpRaw < actor.CurrentHpMax)
            actor.ApplyHealthHeal(actor.CurrentHpMax - actor.HpRaw, isCrit: false, SourceType.DRIVING, hasDisplayed: false);
        Plugin.Log.LogInfo($"[party] {hero.Name}: weapon rank {hero.WeaponRank + 1}, armour rank {hero.ArmorRank + 1} → hp {actor.HpRaw}/{actor.CurrentHpMax}");
    }

    /// <summary>Read live condition without damage/heal/stress events. Actor teardown is not evidence of death.</summary>
    public static bool TryCapture(HeroRecord hero, uint guid, ExpeditionHeroState previous, out ExpeditionHeroState snapshot)
    {
        snapshot = null;
        if (guid == 0) return false;
        var actor = Dd2Api.Actor(guid);
        bool rosterDead = Dd2Api.Roster?.GetActorGuids(RosterStatusType.DEAD)?.Contains(guid) == true;
        bool heartAttackDeath = Dd1Stress.DeathCause(guid) == "heart attack";
        if (actor == null && !rosterDead && !heartAttackDeath) return false;
        bool dead = rosterDead || heartAttackDeath || actor?.IsLiving == false;
        float hpMax = actor?.CurrentHpMax ?? previous?.HpMax ?? 1;
        if (dead && hpMax <= 0) hpMax = previous?.HpMax > 0 ? previous.HpMax : 1;
        snapshot = new ExpeditionHeroState
        {
            Hp = dead ? 0 : actor.HpRaw, HpMax = hpMax,
            Stress = actor?.Stress ?? previous?.Stress ?? hero.Stress, WoundPercent = actor?.WoundPercent ?? previous?.WoundPercent ?? 0,
            MonarchOath = actor != null ? HeroPathExpedition.Capture(actor) : previous?.MonarchOath?.Copy(),
            Resolve = actor != null ? Dd1Stress.Capture(actor) : previous?.Resolve?.Copy(),
            Outcome = new HeroOutcome
            {
                HeroId = hero.Id, Died = dead, CauseOfDeath = dead ? Dd1Stress.DeathCause(guid) ?? "fell in the dungeon" : null,
                Resolve = actor != null ? Dd1Stress.Capture(actor) : previous?.Resolve?.Copy(),
                Quirks = actor?.QuirkContainer?.GetInstances().Select(i => i.Definition.Id) is { } dd2s
                    ? Runtime.Session.Current.Campaign.Quirks.Beside(dd2s, previous?.Outcome.Quirks ?? hero.Quirks) : previous?.Outcome.Quirks?.ToList(),
                // The dead keep what they wore, whatever DD2 does with their pockets: the living may take it (ExpeditionParty.Strip).
                Trinkets = (dead ? previous?.Outcome.Trinkets?.ToList() : null) ?? actor?.GetTrinketInventory()?.GetItemIds()?.ToList()
                    ?? previous?.Outcome.Trinkets?.ToList()
            }
        };
        return true;
    }
}
