using System;
using Assets.Code.Actor;
using Assets.Code.Buff;
using Assets.Code.Condition;
using Assets.Code.Dot;
using Assets.Code.Effect;
using Assets.Code.Library;
using Assets.Code.Skill;
using Assets.Code.Token;
using Assets.Code.Unlock;
using Assets.Code.Utils;

namespace DarkestDungeon3.Dd2;

/// <summary>Adds entries of the mod's own to DD2's rules, written in the words of DD2's data files. DD2 looks them up like
/// any of its own; an entry of the same id is replaced. What an entry names has to be there before it.</summary>
internal static class OwnRules
{
    internal static void Add(string kind, string id, string text)
    {
        switch (kind)
        {
            // DD2's last step for a condition is only a check against tags it listed when it started: a new one is not on it.
            case "Condition": Put(new ConditionDefinition(id, text)); break;
            case "ActorDataStats": { var rule = new ActorDataStats(id, text); rule.Init(id); Put(rule); break; }
            case "ActorDataEffects": { var rule = new ActorDataEffects(id, text); rule.Init(id); Put(rule); break; }
            case "ActorDataSkill": { var rule = new ActorDataSkill(id, text); rule.Init(id); rule.PostInit(); Put(rule); break; }
            // A buff takes the effects of its own name, and DD2 hands them out in a step of their own.
            case "Buff": { var rule = new BuffDefinition(id, text); rule.Init(); if (Has<ActorDataEffects>(id)) rule.PostLibraryLoadInit(); Put(rule); break; }
            case "Dot": { var rule = new DotDefinition(id, text); rule.Init(); Put(rule); break; }
            case "Effect": { var rule = new EffectDefinition(id, text); rule.Init(); rule.PostInit(); Put(rule); break; }
            case "SkillBlock": { var rule = new SkillBlockDefinition(id, text); rule.Init(); rule.PostInit(); Put(rule); break; }      // a token takes the one of its own name
            case "Token": { var rule = new TokenDefinition(id, text); rule.Init(); rule.PostInit(); Put(rule); break; }
            case "Unlock": { var rule = new UnlockDefinition(id, text); rule.Init(); Put(rule); break; }
            case "ActorDataClass": { var rule = new ActorDataClass(id, text, 0); rule.Init(id); rule.PostInit(); Put(rule); break; }
            default: throw new ArgumentOutOfRangeException(nameof(kind), kind, "not a sort of rule the mod can add");
        }
    }

    /// <summary>Whether DD2 knows an entry of this sort and id.</summary>
    internal static bool Has(string kind, string id) => kind switch
    {
        "Condition" => Has<ConditionDefinition>(id), "ActorDataStats" => Has<ActorDataStats>(id), "ActorDataEffects" => Has<ActorDataEffects>(id),
        "ActorDataSkill" => Has<ActorDataSkill>(id), "ActorDataClass" => Has<ActorDataClass>(id), "Buff" => Has<BuffDefinition>(id),
        "Dot" => Has<DotDefinition>(id), "Effect" => Has<EffectDefinition>(id), "Token" => Has<TokenDefinition>(id), "SkillBlock" => Has<SkillBlockDefinition>(id), "Unlock" => Has<UnlockDefinition>(id),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "not a sort of rule the mod can add"),
    };

    private static bool Has<T>(string id) where T : class, ILibraryElement<string> =>
        SingletonMonoBehaviour<Library<string, T>>.Instance is { } library && library.GetHasLibraryKey(id);

    /// <summary>DD2's entry of this id, or null.</summary>
    internal static T Get<T>(string id) where T : class, ILibraryElement<string> =>
        Has<T>(id) ? SingletonMonoBehaviour<Library<string, T>>.Instance.GetLibraryElement(id) : null;

    private static void Put<T>(T rule) where T : class, ILibraryElement<string> =>
        SingletonMonoBehaviour<Library<string, T>>.Instance.AddLibraryElement(rule, overrideCSV: true);
}
