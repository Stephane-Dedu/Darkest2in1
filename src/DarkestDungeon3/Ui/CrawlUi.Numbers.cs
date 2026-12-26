using System; // woven
using System.Collections.Generic; // woven
using System.IO; // woven
using System.Linq; // woven
using Assets.Code.Actor; // woven
using DarkestDungeon3.Core.Campaign; // woven
using DarkestDungeon3.Core.Dd1; // woven
using DarkestDungeon3.Core.Dungeon; // woven
using DarkestDungeon3.Core.Expedition; // woven
using DarkestDungeon3.Core.Presentation; // woven
using DarkestDungeon3.Dd2; // woven
using DarkestDungeon3.Runtime; // woven
using UnityEngine; // woven

namespace DarkestDungeon3.Ui;

internal sealed partial class CrawlUi
{
    private static readonly Color Hurt = new(0.86f, 0.17f, 0.12f);
    private static readonly Color Healed = new(0.5f, 0.8f, 0.32f);
    private static readonly Color Stressed = new(0.94f, 0.92f, 0.88f);
    private static readonly Color Soothed = new(0.62f, 0.76f, 0.95f);
    private readonly List<Number> _numbers = new();
    private readonly Dictionary<string, (int Health, int Stress)> _condition = new();
    private ExpeditionState _conditionOf;
    private float _conditionAt;

    private sealed class Number
    {
        internal string Hero, Text;
        internal Color Colour;
        internal float At;
        internal int Row;
    }

    private void WatchHeroes(ExpeditionState exp)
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
                _condition.Remove(id);
                continue;
            }
            (int, int) state = (Mathf.RoundToInt(actor.HpRounded), Mathf.RoundToInt(ResolveStress.Dd1(actor.Stress)));
            if (_condition.TryGetValue(id, out (int, int) before))
            {
                Rise(id, state.Item1 - before.Item1, "", Healed, Hurt);
                Rise(id, state.Item2 - before.Item2, " stress", Stressed, Soothed);
            }
            _condition[id] = state;
        }
    }

    private void Rise(string hero, int change, string of, Color more, Color less)
    {
        if (change != 0)
        {
            float now = Time.unscaledTime;
            int row;
            for (row = 0; _numbers.Exists(n => n.Hero == hero && n.Row == row && now - n.At < 0.6f); row++)
            {
            }
            _numbers.Add(new Number { Hero = hero, Text = (change > 0 ? "+" : "") + change + of, Colour = change > 0 ? more
                : less, At = now, Row = row });
        }
    }

    private void DrawNumbers(ExpeditionState exp, bool partyInScene)
    {
        if (_numbers.Count == 0 || Event.current.type != EventType.Repaint) return;
        bool camping = ExpeditionViewStage.Seated(exp);
        foreach (var number in _numbers)
        {
            int rank = exp.Party.IndexOf(number.Hero);
            if (rank < 0 || rank > 3 ? true : false) continue;
            float x = HeroFormation.X(rank, camping);
            float feet = 680f;
            if (partyInScene)
            {
                var vector = ExpeditionViewStage.Instance?.PartyContact(x);
                if (vector.HasValue)
                {
                    var contact = vector.GetValueOrDefault();
                    float x2 = contact.x;
                    feet = contact.y;
                    x = x2;
                }
            }
            float t = (Time.unscaledTime - number.At) / NumberSeconds;
            float up = 1f - (1f - t) * (1f - t);
            var colour = number.Colour;
            colour.a = Mathf.Clamp01(t * 12f) * Mathf.Clamp01((1f - t) * 3f) * GUI.color.a;
            ExpeditionSkin.OutlinedHeading(new Rect(x - 130f, feet - 318f - up * 56f - (float)number.Row * 36f, 260f, 44f),
                number.Text, 36f, colour, TextAnchor.MiddleCenter);
        }
    }
}
