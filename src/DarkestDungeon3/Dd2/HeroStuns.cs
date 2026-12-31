using Assets.Code.Actor;
using Assets.Code.Library;
using Assets.Code.Skill;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Dd2Data;

namespace DarkestDungeon3.Dd2;

/// <summary>The heroes' stuns as in DD1 (<see cref="OpenStuns"/>) in DD2's own libraries: what a skill does in a
/// fight and what DD2's tooltips say of it both come from there.</summary>
internal static class HeroStuns
{
    private static Library<string, ActorDataEffects> _changed;

    /// <summary>Once for each time DD2 loads its libraries, as soon as they and the heroes' skills are known.</summary>
    internal static void Apply()
    {
        var library = SingletonMonoBehaviour<Library<string, ActorDataEffects>>.Instance;
        var skills = SingletonMonoBehaviour<Library<string, ActorDataSkill>>.Instance;
        var catalog = HeroPathBridge.Catalog;
        if (library == null || library == _changed || catalog == null || skills == null
            || !library.IsInitializationFinished() || !skills.IsInitializationFinished()) return;
        _changed = library;
        int changed = 0;
        foreach (string id in catalog.Skills.Keys)
        {
            string native = Dd1SkillData.Text<ActorDataEffects>(id), open = OpenStuns.Rewrite(nameof(ActorDataEffects), id, native);
            if (ReferenceEquals(open, native)) continue;
            var effects = new ActorDataEffects(id, open);
            effects.Init(id);
            library.AddLibraryElement(effects, overrideCSV: true);
            // A skill keeps hold of its effects from the day it is read: it is read again.
            var skill = new ActorDataSkill(id, OpenStuns.Rewrite(nameof(ActorDataSkill), id, Dd1SkillData.Text<ActorDataSkill>(id)));
            skill.Init(id);
            skill.PostInit();
            skills.AddLibraryElement(skill, overrideCSV: true);
            changed++;
        }
        Plugin.Log.LogInfo($"[skills] {changed} stuns and dazes no longer need a Combo, or stun as in DD1");
    }
}
