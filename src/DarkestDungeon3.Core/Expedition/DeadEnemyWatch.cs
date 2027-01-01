using System.Collections.Generic;

namespace DarkestDungeon3.Core.Expedition;

public sealed class DeadEnemyWatch
{
    public const float Patience = 8f, Silence = 1.5f, Settle = 1f;
    private readonly Dictionary<uint, float> _dead = new();
    private readonly Dictionary<uint, float> _silent = new();
    private readonly Dictionary<uint, float> _reported = new();
    public enum Step { None, TakeOff, ClearTeams }

    /// <summary>Nobody waits for the dead to fall: a test has struck them all down.</summary>
    public bool AtOnce { get; set; }

    public void Reset()
    {
        _dead.Clear();
        _silent.Clear();
        _reported.Clear();
        AtOnce = false;
    }

    public Step See(uint enemy, bool living, bool leaving, bool awaitingOrder, bool silent, float clock)
    {
        if (living)
        {
            _dead.Remove(enemy);
            _silent.Remove(enemy);
            _reported.Remove(enemy);
            return Step.None;
        }
        if (_reported.TryGetValue(enemy, out var told))
        {
            if (!leaving || !awaitingOrder || clock - told < Settle) return Step.None;
            _reported[enemy] = clock;
            return Step.ClearTeams;
        }
        if (!_dead.TryGetValue(enemy, out var since)) since = (_dead[enemy] = clock);
        float quiet = clock;
        if (!silent) _silent.Remove(enemy);
        else if (!_silent.TryGetValue(enemy, out quiet)) quiet = (_silent[enemy] = clock);
        if (!AtOnce && clock - since < Patience && clock - quiet < Silence) return Step.None;
        _reported[enemy] = clock;
        return Step.TakeOff;
    }
}
