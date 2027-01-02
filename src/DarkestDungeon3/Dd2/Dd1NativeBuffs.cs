using Assets.Code.Buff;
using Assets.Code.Library;
using Assets.Code.Utils;
using DarkestDungeon3.Core.Dd1;

namespace DarkestDungeon3.Dd2;

internal static class Dd1NativeBuffs
{
    public const string Lasting = "m_DurationType,infinite,\nm_showPopText,False,\n", Hidden = "m_IsVisible,False,\n";

    /// <summary>DD2's buff for what a DD1 one does here, or null if DD2's rules have no part in it.</summary>
    public static BuffDefinition Define(string id, Dd1TrinketEffect effect, string settings)
    {
        if (effect == null || effect.Stats == null && effect.OnHit == null && effect.Tag == null) return null;
        if (SingletonMonoBehaviour<Library<string, BuffDefinition>>.Instance == null) return null;
        if (!OwnRules.Has("Buff", id))
        {
            if (effect.Stats != null) OwnRules.Add("ActorDataStats", id, effect.Stats);
            if (effect.OnHit != null) OwnRules.Add("ActorDataEffects", id, "on_hit_as_performer_to_target_effects," + effect.OnHit + ",\n");
            if (effect.Condition != null) OwnRules.Add("Condition", id, effect.Condition);
            OwnRules.Add("Buff", id, settings + (effect.Tag == null ? "" : "m_Tags," + effect.Tag + ",\n" + Hidden));
        }
        return OwnRules.Get<BuffDefinition>(id);
    }
}
