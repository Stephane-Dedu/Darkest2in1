using System.Collections.Generic;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// What a hero gains and loses on the road shows over their head, and is heard. As in DD1 it is a bare number whose colour tells what
/// it is (stress in black type, its relief in white, as the help card says), and stress comes down on them while all else rises
/// (scripts/layout/base.popup_text.layout).
/// </summary>
internal sealed class HeroNumbers
{
    private const float Size = 60f, Edge = 3.2f, Fades = .5f, Head = 270f, Beside = 56f;

    private sealed class Kind
    {
        internal readonly string Name;
        internal readonly float From, Way, Seconds;
        internal readonly Color Fill, Rim;

        /// <param name="name">What DD1's colours call it: pop_text_… and pop_text_outline_….</param>
        /// <param name="from">How far over the head it starts; from there it goes <paramref name="way"/> up.</param>
        internal Kind(string name, float from, float way, float seconds, Color fill, Color rim) =>
            (Name, From, Way, Seconds, Fill, Rim) = (name, from, way, seconds, fill, rim);
    }

    private static readonly Kind Hurt = new("damage", 20f, 100f, 1.5f, new(.89f, .04f, 0f), new(.22f, 0f, 0f));
    private static readonly Kind Healed = new("hero_heal", 20f, 100f, 1.5f, new(.31f, .8f, .31f), new(.16f, .27f, .09f));
    private static readonly Kind Stressed = new("stress_damage", 120f, -80f, 1f, Color.black, new(.76f, .76f, .76f));
    private static readonly Kind Soothed = new("stress_reduce", 40f, 80f, 1f, new(.99f, .97f, .78f), new(.49f, .4f, .25f));
    private readonly List<Number> _numbers = new();
    private readonly Dictionary<string, (int Health, int Stress)> _condition = new();
    private readonly Dictionary<string, float> _changesHeard = new();
    private ExpeditionState _conditionOf;
    private float _conditionAt;

    private sealed class Number
    {
        internal string Hero, Text;
        internal Kind Kind;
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
        _numbers.RemoveAll(n => now - n.At > n.Kind.Seconds + Fades);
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
                Show(id, state.Item1 - before.Item1, Healed, Hurt);
                Show(id, state.Item2 - before.Item2, Stressed, Soothed);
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

    private void Show(string hero, int change, Kind more, Kind less)
    {
        if (change == 0) return;
        float now = Time.unscaledTime;
        int row = 0;   // numbers of one moment stand beside each other
        while (_numbers.Exists(n => n.Hero == hero && n.Row == row && now - n.At < 0.6f)) row++;
        _numbers.Add(new Number { Hero = hero, Text = Mathf.Abs(change).ToString(), Kind = change > 0 ? more : less, At = now, Row = row });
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
            var kind = number.Kind;
            float age = Time.unscaledTime - number.At, t = Mathf.Clamp01(age / kind.Seconds);
            float over = Head * larger + kind.From + kind.Way * (1f - (1f - t) * (1f - t));
            x += (number.Row % 2 == 0 ? -1 : 1) * ((number.Row + 1) / 2) * Beside;
            float seen = Mathf.Clamp01(age * 8f) * Mathf.Clamp01((kind.Seconds + Fades - age) / Fades) * GUI.color.a;
            var (fill, rim) = (Dd1Palette.Get("pop_text_" + kind.Name, kind.Fill), Dd1Palette.Get("pop_text_outline_" + kind.Name, kind.Rim));
            (fill.a, rim.a) = (fill.a * seen, rim.a * seen);
            ExpeditionSkin.Rimmed(new Rect(x - 130f, feet - over - 40f, 260f, 80f), number.Text, Size, fill, rim, Edge);
        }
    }
}
