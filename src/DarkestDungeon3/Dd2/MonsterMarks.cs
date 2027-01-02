using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Combat;
using Assets.Code.Library;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Dd1;
using HarmonyLib;

namespace DarkestDungeon3.Dd2;

/// <summary>Marks DD2's own enemies with DD1's kinds of monsters, so that DD1's trinkets find what they hunt, and gives DD2
/// the word for each: it stands with the others under an enemy's name.</summary>
internal static class MonsterMarks
{
    private static ActorDataClass _marked;   // one of them: DD2 may read its enemies anew

    internal static void Set()
    {
        var library = SingletonMonoBehaviour<Library<string, ActorDataClass>>.Instance;
        if (library == null || _marked != null && library.TryGetLibraryElement(_marked.Id, out var still) && ReferenceEquals(still, _marked)) return;
        var tagsOf = AccessTools.Field(typeof(ActorDataClass), "m_Tags");
        int count = 0;
        for (int i = 0; i < library.GetNumberOfLibraryElements(); i++)
        {
            var one = library.GetLibraryElementAtIndex(i);
            if (Dd1FoeClasses.Of(one.Id) != null || tagsOf?.GetValue(one) is not List<string> tags) continue;   // DD1's own say it themselves
            var kinds = MonsterKinds.Of(one.Id, tags);
            if (kinds.Count == 0) continue;
            tags.AddRange(kinds.Select(MonsterKinds.Tag).Except(tags).ToList());
            _marked = one;
            count++;
        }
        OwnWords.Add(MonsterKinds.Hunted.ToDictionary(k => "tag_" + MonsterKinds.Tag(k), MonsterKinds.Name));
        Plugin.Log.LogInfo($"[combat] {count} of DD2's enemies marked with DD1's kinds of monsters");
    }

    /// <summary>The kinds of monsters that stand in this fight.</summary>
    internal static IReadOnlyCollection<string> Present()
    {
        var kinds = new HashSet<string>();
        if (FightState.Teams is not { } teams) return kinds;
        for (int i = 0; i < teams.GetNumberOfTeams(); i++)
            foreach (var foe in teams.GetTeam(i).Actors)
                if (foe is { IsLiving: true, ActorDataClass: { } one } && foe.TeamIndex != BattleTeams.HERO_TEAM_INDEX && !one.ContainsTag("corpse"))
                    kinds.UnionWith(MonsterKinds.Hunted.Where(k => one.ContainsTag(MonsterKinds.Tag(k))));
        return kinds;
    }
}
