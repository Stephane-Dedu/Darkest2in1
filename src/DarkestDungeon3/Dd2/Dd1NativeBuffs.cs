using Assets.Code.Actor;
using Assets.Code.Buff;
using Assets.Code.Condition;
using Assets.Code.Library;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Dd1;

namespace DarkestDungeon3.Dd2;

internal static class Dd1NativeBuffs
{
    public const string Lasting = "m_DurationType,infinite,\nm_showPopText,False,\n", Hidden = "m_IsVisible,False,\n";

    public static BuffDefinition Define(string id, Dd1TrinketEffect effect, string settings)
    {
        var library = SingletonMonoBehaviour<Library<string, BuffDefinition>>.Instance;
        if (effect == null || effect.Stats == null || library == null) return null;
        if (library.TryGetLibraryElement(id, out var made)) return made;
        var stats = new ActorDataStats(id, effect.Stats);
        stats.Init(id);
        SingletonMonoBehaviour<Library<string, ActorDataStats>>.Instance.AddLibraryElement(stats, overrideCSV: true);
        if (effect.Condition != null)
        {
            SingletonMonoBehaviour<Library<string,
                ConditionDefinition>>.Instance.AddLibraryElement(new ConditionDefinition(id, effect.Condition),
                overrideCSV: true);
        }
        var buff = new BuffDefinition(id, settings);
        buff.Init();
        library.AddLibraryElement(buff, overrideCSV: true);
        return buff;
    }
}
