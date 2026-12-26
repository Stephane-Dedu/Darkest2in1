using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Game;
using Assets.Code.Library;
using Assets.Code.Roster;
using Assets.Code.Run;
using Assets.Code.Source;
using Assets.Code.Utils;

namespace DarkestDungeon3.Dd2;

/// <summary>Thin, null-safe access to the DD2 systems the mod drives. Every call here was read off the decomp.</summary>
internal static class Dd2Api
{
    public static GameTypeMgr GameType => Singleton<GameTypeMgr>.Instance;
    public static GameModeMgr Modes => Singleton<GameModeMgr>.Instance;
    public static RosterManager Roster => GameType?.RosterManager;

    public static ActorInstance Actor(uint guid) =>
        SingletonMonoBehaviour<Library<uint, ActorInstance>>.HasInstance()
            ? SingletonMonoBehaviour<Library<uint, ActorInstance>>.Instance.GetLibraryElement(guid)
            : null;

    public static IReadOnlyList<uint> Party => Roster?.GetActorGuids(RosterStatusType.PARTY) ?? new List<uint>();

    public static bool IsDead(uint guid) => Roster is { } roster && (Actor(guid) is not { IsLiving: true } || Dead(roster).Contains(guid));

    private static IReadOnlyList<uint> _dead;
    private static int _deadAt = -1;

    // DD2 makes this list anew for everyone who asks, and the pages ask for every hero several times a frame.
    private static IReadOnlyList<uint> Dead(RosterManager roster)
    {
        if (_dead != null && _deadAt == UnityEngine.Time.frameCount) return _dead;
        _deadAt = UnityEngine.Time.frameCount;
        return _dead = roster.GetActorGuids(RosterStatusType.DEAD);
    }

    /// <summary>DD2's torch (0-100), which drives its own light rules in combat.</summary>
    public static float Torch
    {
        get => GameType?.RunValues?.GetValue(RunValueType.TORCH) ?? 100f;
        set
        {
            var values = GameType?.RunValues;
            if (values == null) return;
            values.ChangeValue(RunValueType.TORCH, value - values.GetValue(RunValueType.TORCH), SourceType.DRIVING);
        }
    }

    public static float HpFraction(ActorInstance a) =>
        a == null || a.CurrentHpMax <= 0 ? 0f : UnityEngine.Mathf.Clamp01(a.HpRaw / a.CurrentHpMax);
}
