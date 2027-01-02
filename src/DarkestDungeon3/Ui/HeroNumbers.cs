using System.Collections.Generic;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>What a hero gains and loses on the road rises over their head, and is heard.</summary>
internal sealed class HeroNumbers
{
    private const float NumberSeconds = 1.9f, NumberRow = 36f;
    private static readonly Color Hurt = new(0.86f, 0.17f, 0.12f);
    private static readonly Color Healed = new(0.5f, 0.8f, 0.32f);
    private static readonly Color Stressed = new(0.94f, 0.92f, 0.88f);
    private static readonly Color Soothed = new(0.62f, 0.76f, 0.95f);
    private readonly List<Number> _numbers = new();
    private readonly Dictionary<string, (int Health, int Stress)> _condition = new();
    private readonly Dictionary<string, float> _changesHeard = new();
    private ExpeditionState _conditionOf;
    private float _conditionAt;

    private sealed class Number
    {
        internal string Hero, Text;
        internal Color Colour;
        internal float At;
        internal int Row;
    }

    private static Driver D => Driver.Instance;

    /// <summary>Nothing is told yet: what changed meanwhile comes as soon as it is watched again.</summary>
    public void Hold(ExpeditionState exp)
    {
        if (_conditionOf == exp) _conditionAt = Time.unscaledTime;
    }

    /// <summary>Compares the heroes with how they were; what changed rises from now on.</summary>
    public void Watch(ExpeditionState exp)
    {
        if (Event.current.type != EventType.Repaint) return;
        float now = Time.unscaledTime;
        if (_conditionOf != exp || now - _conditionAt > 0.5f)
        {
            _condition.Clear();
            _numbers.Clear();
        }
        _conditionOf = exp;
        _conditionAt = now;
        _numbers.RemoveAll(n => now - n.At > NumberSeconds);
        foreach (var id in exp.Party)
        {
            uint guid = D.Party.Guid(id);
            var actor = Dd2Api.Actor(guid);
            if (actor == null || Dd2Api.IsDead(guid))
            {
                if (_condition.Remove(id) && actor != null) Dd1Audio.Play("/general/char/death_ally");
                continue;
            }
            (int, int) state = (Mathf.RoundToInt(actor.HpRounded), Mathf.RoundToInt(ResolveStress.Dd1(actor.Stress)));
            if (_condition.TryGetValue(id, out (int, int) before))
            {
                Rise(id, state.Item1 - before.Item1, "", Healed, Hurt);
                Rise(id, state.Item2 - before.Item2, " stress", Stressed, Soothed);
                if (state.Item1 > before.Item1) Hear("/general/status/heal_ally");
                if (state.Item2 != before.Item2) Hear(state.Item2 > before.Item2 ? "/general/status/stress_up" : "/general/status/stress_down");
            }
            _condition[id] = state;
        }
    }

    /// <summary>What befalls the whole party at one moment is heard once.</summary>
    private void Hear(string change)
    {
        if (_changesHeard.TryGetValue(change, out float at) && Time.unscaledTime - at < .3f) return;
        _changesHeard[change] = Time.unscaledTime;
        Dd1Audio.Play(change);
    }

    private void Rise(string hero, int change, string of, Color more, Color less)
    {
        if (change == 0) return;
        float now = Time.unscaledTime;
        int row = 0;   // numbers of one moment stand above each other
        while (_numbers.Exists(n => n.Hero == hero && n.Row == row && now - n.At < 0.6f)) row++;
        _numbers.Add(new Number { Hero = hero, Text = (change > 0 ? "+" : "") + change + of,
            Colour = change > 0 ? more : less, At = now, Row = row });
    }

    /// <param name="larger">How much larger than on the road the scene shows the heroes.</param>
    public void Draw(ExpeditionState exp, bool partyInScene, float larger = 1f)
    {
        if (_numbers.Count == 0 || Event.current.type != EventType.Repaint) return;
        bool camping = ExpeditionViewStage.Seated(exp);
        foreach (var number in _numbers)
        {
            int rank = CrawlUi.Rank(number.Hero);
            if (rank < 0 || rank > 3) continue;
            float x = HeroFormation.X(rank, camping) + (HeroStage.Instance?.Aside(D.Party.Guid(number.Hero)) ?? 0f);
            float feet = 680f;
            if (partyInScene && ExpeditionViewStage.Instance?.PartyContact(x) is { } contact) (x, feet) = (contact.x, contact.y);
            float t = (Time.unscaledTime - number.At) / NumberSeconds;
            float up = 1f - (1f - t) * (1f - t);
            var colour = number.Colour;
            colour.a = Mathf.Clamp01(t * 12f) * Mathf.Clamp01((1f - t) * 3f) * GUI.color.a;
            ExpeditionSkin.OutlinedHeading(new Rect(x - 130f, feet - 318f * larger - up * 56f - number.Row * NumberRow, 260f, 44f),
                number.Text, 36f, colour, TextAnchor.MiddleCenter);
        }
    }
}
