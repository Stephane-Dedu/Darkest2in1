using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Assets.Code.Actor;
using Assets.Code.Library;
using Assets.Code.Locale;
using Assets.Code.Skill;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd2Data;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>Native Path effects in combat, menu-safe descriptions and previews in the Guild.</summary>
internal static class HeroPathBridge
{
    public static HeroPathCatalog Catalog => Session.Current?.HeroPaths;
    private static Task<TrinketDescriptions> _descriptions;
    private static bool _warned, _told;

    public static List<HeroPathCatalog.PathDefinition> ForClass(string classId) =>
        ActorResources.Has(classId) == true ? Catalog?.ForClass(classId) ?? new() : new();

    public static void Apply(HeroRecord hero, ActorInstance actor)
    {
        string id = Catalog?.ResolveId(hero.ClassId, hero.PathId);
        var library = SingletonMonoBehaviour<Library<string, ActorDataPath>>.Instance;
        ActorDataPath selected = actor.ActorDataClass.DefualtActorDataPath;
        if (id != null && library != null && library.TryGetLibraryElement(id, out var path)
            && (path == selected || path.GetIsValidForActorDataClass(actor.ActorDataClass))) selected = path;
        actor.SetActorPath(selected, refundUnlockedSkills: false);
        if (hero.PathId != null && selected?.Id != hero.PathId)
            Plugin.Log.LogWarning($"[paths] {hero.Name}: unavailable {hero.PathId}; using {selected?.Id ?? "class default"}");
    }

    private static TrinketDescriptions Descriptions
    {
        get
        {
            if (_descriptions == null)
            {
                string assets = Application.streamingAssetsPath;
                _descriptions = Task.Run(() => TrinketDescriptions.Load(assets, includeHeroes: true));
            }
            if (!_descriptions.IsCompleted) return null;
            try
            {
                var dd2 = _descriptions.GetAwaiter().GetResult();
                if (_told) return dd2;
                _told = true;
                Core.Campaign.Town.VilhelmKit.Tell(dd2);
                Dd1HeroClasses.Tell(dd2);
                return dd2;
            }
            catch (Exception e)
            {
                if (!_warned) Plugin.Log.LogWarning("[paths] descriptions: " + e.Message);
                _warned = true;
                return null;
            }
        }
    }

    private static string Localize(string key) => Singleton<Localization>.Instance?.TryGetString(key);
    private static string Plain(string text) => TrinketDescriptions.Plain(text, Localize);

    public static string Name(string classId, string pathId)
    {
        string id = Catalog?.ResolveId(classId, pathId);
        if (id == null) return "Class default";
        string gender = Catalog.Classes.TryGetValue(classId, out var hero) ? hero.Gender : null;
        string text = Localize("hero_path_name_" + id + (gender == null ? "" : "_" + gender))
            ?? Localize("hero_path_name_" + id) ?? Descriptions?.Text("hero_path_name_" + id);
        return Plain(text) ?? Ui.HamletUi.Pretty(id.Contains("_") ? id.Substring(id.IndexOf('_') + 1) : id);
    }

    public static string Flavour(string classId, string pathId)
    {
        string id = Catalog?.ResolveId(classId, pathId);
        return id == null ? null : Plain(Localize("hero_path_flavour_" + id) ?? Descriptions?.Text("hero_path_flavour_" + id));
    }

    public static string Effects(string classId, string pathId)
    {
        string id = Catalog?.ResolveId(classId, pathId);
        if (id == null) return null;
        var library = SingletonMonoBehaviour<Library<string, ActorDataPath>>.Instance;
        if (library != null && library.IsInitializationFinished() && library.TryGetLibraryElement(id, out var path))
            return Plain(ActorPathDescription.GetEffectStrings(path));
        return Descriptions?.PathEffects(id, out _, Localize);
    }

    public static string SkillId(HeroRecord hero, string baseId, string previewPath = null, bool preview = false) =>
        Version(hero, baseId, IsMastered(hero, baseId), preview ? previewPath : hero.PathId);

    /// <summary>The version of a skill that a hero uses at a level of the Guild's.</summary>
    public static string SkillId(HeroRecord hero, string baseId, int level) => Version(hero, baseId, level >= Core.Campaign.Town.SkillLevels.Mastered, hero.PathId);

    private static string Version(HeroRecord hero, string baseId, bool mastered, string path)
    {
        mastered &= SkillTraining.HasMastery(baseId);
        return Catalog?.SkillId(hero.ClassId, path, baseId, mastered) ?? (mastered ? baseId + "_u" : baseId);
    }

    public static bool IsMastered(HeroRecord hero, string baseId)
    {
        if (hero.MasteredSkills.Contains(baseId)) return true;
        if (HeroSkills.ForClass(hero.ClassId) is not { } skills) return false;
        foreach (var skill in skills)
            if (skill.Id == baseId && skill.MasteredByDefault) return true;
        return false;
    }

    public static Sprite Icon(HeroRecord hero, HeroSkills.Skill skill)
    {
        string id = SkillId(hero, skill.Id);
        if (ActorResources.Get(hero.ClassId) is not { } resource) return skill.Icon;
        return (Named(resource.m_StartingCombatSkills, id) ?? Named(resource.m_AdditionalCombatSkills, id))?.m_SkillSprite ?? skill.Icon;
    }

    // Every skill of the row below the party asks for its picture in every frame.
    private static ResourceSkillBase Named(List<ResourceSkillBase> skills, string id)
    {
        foreach (var skill in skills)
            if (skill != null && skill.GetSkillId() == id) return skill;
        return null;
    }

    /// <summary>What a skill does, from DD2's tables; null while they are read.</summary>
    public static Core.Campaign.Town.SkillFacts Facts(string id) => Descriptions?.Facts(id);

    public static string TokenName(string id) => Plain(Localize("token_name_" + id) ?? Descriptions?.Text("token_name_" + id)) ?? Ui.HamletUi.Pretty(id);

    public static string SkillDescription(string id)
    {
        var library = SingletonMonoBehaviour<Library<string, ActorDataSkill>>.Instance;
        if (library != null && library.IsInitializationFinished() && library.TryGetLibraryElement(id, out var skill))
            return Plain(Assets.Code.Skill.SkillDescription.GetDebugDetailText(skill, true, true, true, true));
        return Descriptions?.SkillEffects(id, out _, Localize) ?? "Preparing skill details…";
    }
}
