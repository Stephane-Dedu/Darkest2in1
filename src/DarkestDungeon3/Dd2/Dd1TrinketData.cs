using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Buff;
using Assets.Code.Item;
using Assets.Code.Library;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;

namespace DarkestDungeon3.Dd2;

internal static class Dd1TrinketData
{
    public static Dd1Trinket Get(string id) => id?.StartsWith(FadedMemory.TrinketPrefix, StringComparison.Ordinal) == true
        ? Session.Current?.MemoryTrinkets?.Get(id.Substring(FadedMemory.TrinketPrefix.Length)) : null;
    public static string Name(string id) => Get(id) is { } t ? Session.Current.Lore.Text("str_inventory_title_trinket" + t.Id)
        ?? Ui.HamletUi.Pretty(t.Id) : null;
    public static IEnumerable<Dd1TrinketEffect> Effects(string id) => Get(id) is { } t
        ? t.BuffIds.Select(b => Dd1TrinketEffect.Adapt(Session.Current.Content.Buffs.Get(b))).Where(b => b != null)
        : Enumerable.Empty<Dd1TrinketEffect>();
    public static string Description(string id) => string.Join("\n", Dd1TrinketEffect.Lines(Effects(id)).Concat(SetLines(Get(id))));

    /// <summary>What wearing its whole set adds to a trinket.</summary>
    private static IEnumerable<Dd1TrinketEffect> Bonus(Dd1Trinket t)
    {
        var all = Session.Current.MemoryTrinkets;
        int pieces = all.Pieces(t.Set).Count;
        return all.SetBuffs(t.Set).Select(b => Dd1TrinketEffect.WithSet(Session.Current.Content.Buffs.Get(b), t.Set, pieces)).Where(b => b != null);
    }

    private static IEnumerable<string> SetLines(Dd1Trinket t)
    {
        if (t?.Set == null) yield break;
        var others = Session.Current.MemoryTrinkets.Pieces(t.Set).Where(p => p != t).Select(p => Name(FadedMemory.TrinketPrefix + p.Id));
        yield return "With " + string.Join(", ", others) + ":";
        foreach (string line in Dd1TrinketEffect.Lines(Bonus(t))) yield return line;
    }

    /// <summary>What a word in its description means here, or null.</summary>
    public static string Note(string id) => string.Join("\n", Dd1TrinketEffect.Notes(Effects(id))) is { Length: > 0 } note ? note : null;

    public static bool Register(string id)
    {
        var t = Get(id);
        var items = SingletonMonoBehaviour<Library<string, ItemDefinition>>.Instance;
        if (t == null || items?.IsInitializationFinished() != true) return false;
        if (items.GetHasLibraryKey(id)) return true;
        var buffIds = new List<string>();
        int index = 0;
        // The first piece of a set brings what the whole of it adds.
        bool leads = t.Set != null && Session.Current.MemoryTrinkets.Pieces(t.Set)[0] == t;
        foreach (var effect in leads ? Effects(id).Concat(Bonus(t)) : Effects(id))
        {
            string buffId = id + "_" + index++;
            if (Dd1NativeBuffs.Define(buffId, effect,
                "m_DurationType,infinite,\nm_showPopText,False,\nm_IsVisible,False,\n") != null)
                buffIds.Add(buffId);
        }
        var external = new DataExternalBuffs(id, "buffs," + string.Join(",", buffIds) + ",\n"); external.Init(id);
        SingletonMonoBehaviour<Library<string, DataExternalBuffs>>.Instance.AddLibraryElement(external, overrideCSV: true);
        var item = new ItemDefinition(id, "m_type,trinket,\nm_possessionLimit,1,\nm_maxQty,1,\nm_combinable,False,\nm_isConsumable,False,\nsub_type," + (t.Rarity == "ancestral" ? "epic" : "rare") + ",\n"
            + (t.Set == null ? "" : "m_tags," + Dd1TrinketEffect.SetTag(t.Set) + ",\n"), 0);
        items.AddLibraryElement(item, overrideCSV: true);
        Plugin.Log.LogInfo($"[DD1 trinket] registered {id}: {buffIds.Count} native modifiers");
        return true;
    }

    /// <summary>How much of a stress an actor gains just now their DD1 trinkets and quirks leave.</summary>
    public static float StressMultiplier(ActorInstance actor)
    {
        var works = (actor?.GetTrinketInventory()?.GetItemIds().SelectMany(Effects) ?? Enumerable.Empty<Dd1TrinketEffect>())
            .Concat(Quirks(actor).Select(Dd1TrinketEffect.Adapt)).Where(e => e is { Stress: not 0f }).ToList();
        if (works.Count == 0) return 1f;
        var now = Now(actor);
        return Math.Max(0f, 1f + works.Sum(e => e.StressAt(now)));
    }

    private static IEnumerable<Dd1Buff> Quirks(ActorInstance actor) =>
        actor != null && FightTalk.HeroOf(actor.ActorGuid) is { } hero ? Driver.Instance.QuirkBuffs(hero) : Enumerable.Empty<Dd1Buff>();

    private static Dd1TrinketEffect.Moment Now(ActorInstance actor)
    {
        bool fights = Dd2Combat.InFight;
        var driver = Driver.Instance;
        var away = driver?.Expedition;
        int place = fights ? actor.GetFrontRank() : away?.Party.IndexOf(FightTalk.HeroOf(actor.ActorGuid)) ?? -1;
        return new Dd1TrinketEffect.Moment
        {
            Torch = away?.Light ?? 100f, Life = Dd2Api.HpFraction(actor), Stress = ResolveStress.Dd1(actor.Stress), Rank = place + 1,
            Round = fights ? Dd1FoeFights.Round : 0, Skill = fights ? Dd1FoeFights.LastSkill : null, Foes = fights ? MonsterMarks.Present() : null,
            Region = Core.Dungeon.ZoneBase.Of(away?.Quest?.Dungeon), InHall = away is { InRoom: false }, Backing = driver?.Crawl?.Backing == true,
        };
    }

    /// <summary>What arrives of a comfort given in a fight (DD2's points, a tenth of them is one of DD1's): some DD1 trinkets make its giver
    /// better at it, some the one who takes it.</summary>
    public static float Comforted(ActorInstance giver, ActorInstance taker, float points) =>
        (float)Math.Round(points * 10f * Comfort(giver, "stress_heal_percent") * Comfort(taker, "stress_heal_received_percent"), MidpointRounding.AwayFromZero) / 10f;

    private static float Comfort(ActorInstance actor, string stat)
    {
        var ids = actor?.GetTrinketInventory()?.GetItemIds() ?? Enumerable.Empty<string>();
        var buffs = ids.Select(Get).Where(t => t != null).SelectMany(t => t.BuffIds).Select(Session.Current.Content.Buffs.Get).Concat(Quirks(actor)).Where(b => b?.Stat == stat).ToList();
        return buffs.Count == 0 ? 1f : Dd1TrinketEffect.Left(buffs, stat, "", Now(actor));
    }
}

[HarmonyLib.HarmonyPatch(typeof(Assets.Code.Locale.Localization), nameof(Assets.Code.Locale.Localization.GetString))]
internal static class Dd1TrinketNames
{
    private static bool Prefix(string key, ref string __result)
    {
        if (key?.StartsWith("item_name_" + FadedMemory.TrinketPrefix, StringComparison.Ordinal) != true) return true;
        string name = Dd1TrinketData.Name(key.Substring(10));
        if (name == null) return true;
        __result = name; return false;
    }
}

[HarmonyLib.HarmonyPatch(typeof(Assets.Code.Locale.Localization), nameof(Assets.Code.Locale.Localization.TryGetString))]
internal static class Dd1TrinketNamesTry
{
    private static bool Prefix(string key, ref string __result)
    {
        if (key?.StartsWith("item_name_" + FadedMemory.TrinketPrefix, StringComparison.Ordinal) != true) return true;
        string name = Dd1TrinketData.Name(key.Substring(10));
        if (name == null) return true;
        __result = name; return false;
    }
}

[HarmonyLib.HarmonyPatch(typeof(ItemDescription), nameof(ItemDescription.GetDescription), new[] { typeof(ItemDefinition), typeof(int), typeof(bool), typeof(int), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(string) })]
internal static class Dd1NativeTrinketDescription
{
    private static bool Prefix(ItemDefinition itemDef, bool hideTitle, ref string __result)
    {
        if (Dd1TrinketData.Get(itemDef?.m_id) is not { } item) return true;
        __result = (hideTitle ? "" : Dd1TrinketData.Name(itemDef.m_id) + "\n" + item.Rarity.Replace('_', ' ') + "\n")
            + (item.HeroClasses.Count == 0 ? "" : string.Join(", ", item.HeroClasses) + " only\n") + Dd1TrinketData.Description(itemDef.m_id);
        return false;
    }
}

[HarmonyLib.HarmonyPatch(typeof(ActorInstance), nameof(ActorInstance.ApplyStressDamage))]
internal static class Dd1TrinketStress
{
    private static readonly Random Rng = new();
    private static void Prefix(ActorInstance __instance, ref float damage)
    {
        if (damage <= 0 || Runtime.Driver.Instance is { Phase: not (Phase.Crawling or Phase.Fighting) }) return;
        float k = Dd1TrinketData.StressMultiplier(__instance);
        if (k == 1) return;
        if (Dd1Stress.Owns(__instance)) { damage *= k; return; }
        float n = damage * k, whole = (float)Math.Floor(n);
        damage = whole + (Rng.NextDouble() < n - whole ? 1 : 0);
    }
}

/// <summary>DD1's trinkets for stress healing, on the skills of DD2.</summary>
[HarmonyLib.HarmonyPatch(typeof(Assets.Code.Effect.EffectCalculation), nameof(Assets.Code.Effect.EffectCalculation.GetStressHeal))]
internal static class Dd1TrinketComfort
{
    private static void Postfix(ActorInstance performerActor, ActorInstance targetActor, Assets.Code.Effect.EffectInstance effect, ref float __result)
    {
        if (__result <= 0f || effect.StressHeal <= 0f || !Dd1Stress.Owns(targetActor)) return;
        __result += Dd1TrinketData.Comforted(performerActor, targetActor, effect.StressHeal) - effect.StressHeal;
    }
}
