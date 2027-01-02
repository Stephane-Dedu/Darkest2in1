using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Assets.Code.Actor;
using Assets.Code.Effect;
using Assets.Code.Resource;
using Assets.Code.Skill;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Runtime;
using HarmonyLib;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// DD1's monsters as enemies of their own in DD2's fights, with the life, the skills and the effects <see cref="Dd1Foe"/>
/// gives them. Each is a class of its own. Its figure, voice and gestures are those of the DD2 enemy it stands on, which
/// stays as it is: DD2 finds that one's art under the new name too.
/// </summary>
internal static class Dd1FoeClasses
{
    private static readonly Dictionary<string, ResourceActor> Made = new();   // by class: the living and their corpses
    private static readonly HashSet<string> Failed = new();
    private static Session _session;
    private static Dd1Foes _foes;
    private static readonly HashSet<string> Signs = new();      // DD2 knows how these tokens look

    private static Dd1Foes Foes
    {
        get
        {
            var session = Session.Current;
            if (session?.FoeBodies == null || session.Content?.Effects == null || session.Content.Buffs == null) return null;
            if (_session == session) return _foes;
            _session = session;
            return _foes = new Dd1Foes(session.Dd1, session.FoeBodies, session.Content.Effects.Get, session.Content.Buffs.Get, Dd2Text, session.Lore, session.Brains);
        }
    }

    private static string Dd2Text(string kind, string id) => kind switch
    {
        "ActorDataClass" => Dd1SkillData.Text<ActorDataClass>(id),
        "ActorDataStats" => Dd1SkillData.Text<ActorDataStats>(id),
        _ => null,
    };

    /// <summary>Where DD2 finds the art of every class.</summary>
    private static IDictionary Addresses => Singleton<ResourceDatabaseActors>.HasInstance()
        ? AccessTools.Field(typeof(ResourceDatabaseAddressable<ResourceDatabaseActors, ResourceActor>), "m_ResourceLocationDictionary")
            ?.GetValue(Singleton<ResourceDatabaseActors>.Instance) as IDictionary : null;

    /// <summary>The DD1 monster behind a class of these, alive or as its corpse, or null for any other class.</summary>
    internal static Dd1Foe Of(string classId) => Foes?.OfClass(classId);

    /// <summary>The DD2 class a DD1 monster fights as, one of these or DD2's own, or null.</summary>
    internal static string ClassOf(string monster) => Foes?.ClassOf(monster);

    /// <summary>What a class of these is made from, or null for any other class.</summary>
    internal static ResourceActor Resource(string classId) => classId != null && Made.TryGetValue(classId, out var made) ? made : null;

    /// <summary>Whether a class of another name stands in this body: DD2 finds both at one address.</summary>
    internal static bool Wears(string classId, string body) => classId != null && classId != body && Addresses is { } at
        && at.Contains(classId) && at.Contains(body) && Equals(at[classId], at[body]);

    /// <summary>The foe as it steps into a fight.</summary>
    internal static Dd1FoeInAction Enter(Dd1Foe foe) => Foes?.Enter(foe);

    /// <summary>The body a DD1 monster has, with this game's art for it, or null.</summary>
    internal static Dd1FoeBody Body(string monster) => Foes?.BodyOf(monster) is { } body && Addresses?.Contains(body.Of) == true ? body : null;

    /// <summary>Whether this game has a body for everyone in a DD1 group.</summary>
    internal static bool HaveBodies(IReadOnlyList<string> monsters) =>
        monsters.Count > 0 && monsters.All(m => Body(m) != null && !Failed.Contains(Foes.ClassOf(m)));

    /// <summary>A DD1 group as DD2 classes in the same order, all of them ready, or null.</summary>
    internal static List<string> Group(IReadOnlyList<string> monsters) =>
        Foes?.Group(monsters) is { } classes && classes.All(Ensure) ? classes : null;

    /// <summary>Teaches DD2 a class of these if it does not know it yet. False when it has no such class at all.</summary>
    internal static bool Ensure(string classId)
    {
        if (Dd1Foe.MonsterOf(classId) == null) return OwnRules.Has("ActorDataClass", classId);
        if (OwnRules.Has("ActorDataClass", classId) && Resource(classId) != null) return true;
        if (Failed.Contains(classId) || Of(classId) is not { } foe) return false;
        try
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Teach(foe);
            Plugin.Log.LogInfo($"[foes] {foe.Monster} stands on {foe.Body.Of} ({foe.Skills.Count} skills, {watch.ElapsedMilliseconds} ms)");
            return true;
        }
        catch (Exception e)
        {
            Failed.Add(classId);
            Plugin.Log.LogError($"[foes] {foe.Monster} cannot fight: {e}");
            return false;
        }
    }

    /// <summary>The effect that marks somebody for DD1's monsters.</summary>
    internal static EffectDefinition Mark()
    {
        var rules = new Dd1FoeRules(_ => null, _ => null, _ => null);
        string mark = rules.MarkOnly();
        if (!OwnRules.Has("Effect", mark))
        {
            OwnTokens.Add(Dd1FoeRules.Mark, "marked_for_death");
            foreach (var (kind, id, text) in rules.All)
                if (!OwnRules.Has(kind, id)) OwnRules.Add(kind, id, text);
            OwnWords.Add(rules.Words);
        }
        return OwnRules.Get<EffectDefinition>(mark);
    }

    private static void Teach(Dd1Foe first)
    {
        var all = new List<Dd1Foe>();
        WithThoseItCalls(first, all);
        Mark();
        // Some die with another who need not be here (the Necromancer's dead, long after him): DD2 only has to know his name.
        foreach (string lord in all.Select(f => f.LivesBy).Where(l => l != null).Distinct().ToList())
            if (Foes.Of(lord) is { } his && !all.Contains(his) && !OwnRules.Has("ActorDataClass", his.Id))
                OwnRules.Add("ActorDataClass", his.Id, his.Rules.First(r => r.Kind == "ActorDataClass" && r.Id == his.Id).Text);
        // Some call each other: DD2 hears of every class before it learns an effect that names one.
        foreach (var foe in all)
            foreach (var (kind, id, text) in foe.Rules.Where(r => IsClass(foe, r.Id) && r.Kind != "ActorDataEffects"))
                OwnRules.Add(kind, id, string.Join("\n", text.Split('\n').Where(l => !l.StartsWith("m_DeathFrontActorClassIds,", StringComparison.Ordinal))));      // whom it brings along may be unknown yet
        foreach (var foe in all)
        {
            foreach (var (kind, id, text) in foe.Rules)
                if (IsClass(foe, id) || !OwnRules.Has(kind, id)) OwnRules.Add(kind, id, text);
            OwnWords.Add(foe.Words);
            Embody(foe);
        }
        // A pot that is struck down is a pot with nobody in it, not a corpse.
        foreach (var pot in all.Where(f => f.Empty != null)) Made[pot.Id].m_DeathClassResource = Made[Foes.ClassOf(pot.Empty)];
        // Nor does it end with everybody whose life is out.
        foreach (var form in all.Where(f => f.Next != null)) Made[form.Id].m_DeathClassResource = Made[Foes.ClassOf(form.Next)];
        foreach (var (token, like) in new[] { (Dd1FoeRules.Enthralled, "daze"), (Dd1FoeRules.Anchored, "immobilize") })
            if (OwnRules.Has("Token", token) && Signs.Add(token)) OwnTokens.Add(token, like);
    }

    private static bool IsClass(Dd1Foe foe, string id) => id == foe.Id || id == foe.CorpseId;

    /// <summary>These DD1 monsters and everyone they may call into the fight.</summary>
    internal static IReadOnlyCollection<string> AndWhomTheyCall(IEnumerable<string> monsters)
    {
        var all = new HashSet<string>();
        var ask = new Queue<string>(monsters);
        while (ask.Count > 0)
            if (ask.Dequeue() is { } one && all.Add(one) && Foes?.Of(one) is { } foe)
                foreach (string called in foe.Calls) ask.Enqueue(called);
        return all;
    }

    private static void WithThoseItCalls(Dd1Foe foe, List<Dd1Foe> all)
    {
        if (all.Contains(foe) || foe != null && Resource(foe.Id) != null && OwnRules.Has("ActorDataClass", foe.Id)) return;
        all.Add(foe);
        foreach (string called in foe.Calls)
            if (Foes.Of(called) is { } friend) WithThoseItCalls(friend, all);
            else if (!OwnRules.Has("ActorDataClass", Foes.ClassOf(called))) throw new InvalidOperationException("nobody in DD2 stands in for " + called);
    }

    private static void Embody(Dd1Foe foe)
    {
        var actors = Singleton<ResourceDatabaseActors>.Instance;
        var addresses = Addresses;
        var body = addresses.Contains(foe.Body.Of) ? actors.GetResource(foe.Body.Of) : null;
        if (body == null) throw new InvalidOperationException("no body " + foe.Body.Of);
        var fallen = foe.CorpseId == null ? null : string.IsNullOrEmpty(foe.Body.Corpse) ? body.m_DeathClassResource : actors.GetResource(foe.Body.Corpse);
        ResourceActor corpse = null;
        if (fallen != null)
        {
            Made[foe.CorpseId] = corpse = Copy(fallen, foe.CorpseId, new List<ResourceSkillBase>(), null);
            addresses[foe.CorpseId] = addresses[fallen.name];
        }
        Made[foe.Id] = Copy(body, foe.Id, foe.Skills.SelectMany(Gestures).ToList(), corpse);
        if (foe.Riposte != null) Made[foe.Id].m_RiposteSkill = Gestures(foe.Riposte).First() as ResourceZoomInSkill;
        addresses[foe.Id] = addresses[foe.Body.Of];
    }

    private static ResourceActor Copy(ResourceActor body, string id, List<ResourceSkillBase> skills, ResourceActor corpse)
    {
        var made = UnityEngine.Object.Instantiate(body);
        made.name = id;
        made.hideFlags = HideFlags.HideAndDontSave;
        made.m_StartingCombatSkills = skills;
        made.m_AdditionalCombatSkills = new List<ResourceSkillBase>();
        made.m_ActOutSkills = new();
        made.m_RiposteSkill = null;
        made.m_AiGraph = null;   // DD1's brain chooses (see Dd1FoeFights)
        made.m_DeathClassResource = corpse;
        return made;
    }

    private static IEnumerable<ResourceSkillBase> Gestures(Dd1FoeSkill skill)
    {
        var gesture = Singleton<ResourceDatabaseSkills>.Instance.GetResource(skill.Donor);
        if (gesture == null) throw new InvalidOperationException("no gesture " + skill.Donor);
        foreach (var (id, _) in skill.Ways)
        {
            var copy = UnityEngine.Object.Instantiate(gesture);
            copy.name = id;
            copy.hideFlags = HideFlags.HideAndDontSave;
            AccessTools.Field(typeof(ResourceSkillBase), "m_DataSkillIdOverride")?.SetValue(copy, null);
            AccessTools.Field(typeof(ResourceSkillBase), "m_SelectSkillIdOverride")?.SetValue(copy, "");
            yield return copy;
        }
    }

    /// <summary>When a foe falls and when a corpse is raised DD2 changes its class, and takes the skills and what comes
    /// after from the class the art belongs to. It gets the foe's own.</summary>
    [HarmonyPatch]
    private static class KeepsItsOwnSkills
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(ActorInstance), nameof(ActorInstance.SetResource));
            yield return AccessTools.Method(typeof(ActorInstance), "SetInitialSkills");
        }

        private static void Prefix(ActorInstance __instance, ref ResourceActor actorResource)
        {
            if (Resource(__instance.ActorDataId) is { } own) actorResource = own;
        }
    }
}
