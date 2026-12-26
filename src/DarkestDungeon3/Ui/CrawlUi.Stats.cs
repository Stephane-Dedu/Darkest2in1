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
    private readonly Dictionary<string, Readout> _readouts = new();
    private static readonly Color Raised = new(0.36862746f, 67f / 85f, 0.8392157f);
    private static readonly Color Lowered = new(0.7647059f, 33f / 85f, 1f / 17f);

    private sealed class Readout
    {
        internal uint Actor;
        internal float Until;
        internal List<HeroPanel.Row> Stats;
        internal List<(string File, string Tip)> Tray;
    }

    private Readout Read(string hero, ActorInstance actor)
    {
        if (_readouts.TryGetValue(hero, out var known) && known.Actor == actor.ActorGuid && Time.unscaledTime < known.Until)
            return known;
        var waiting = D.Crawl.FightBuffs().Where(b => b.Hero == hero)
            .Select(b => (Buff: b.Buff, Battles: D.Crawl.BattlesLeft(hero, b.Buff))).ToList();
        var hits = HeroSkills.DamageRange(actor);
        var stats = new HeroPanel.Stats { Crit = actor.GetClampedStatValue(ActorStatType.CRIT_CHANCE),
            WeakestHit = hits.Item1, StrongestHit = hits.Item2,
            DamageDealt = actor.GetClampedStatValue(ActorStatType.HEALTH_DAMAGE_DEALT_PERCENT),
            DamageReceived = actor.GetClampedStatValue(ActorStatType.HEALTH_DAMAGE_RECEIVED_PERCENT),
            Speed = actor.GetClampedStatValue(ActorStatType.SPEED),
            DeathblowResist = actor.GetClampedStatValue(ActorStatType.RESISTANCE, "death") };
        var tray = HeroPanel.Tray(actor.GetIsStatusActive(ActorStatusType.DEATHS_DOOR), stats.DeathblowResist,
            D.Expedition.TravelEffects.Where(e => e.HeroId == hero), waiting);
        if (Dd1Stress.Trait(actor) != null)
        {
            tray.Insert(0, (Dd1Stress.Afflicted(actor) ? "tray_afflicted.png"
                : "tray_virtued.png", Dd1Stress.Description(actor)));
        }
        return _readouts[hero] = new Readout { Actor = actor.ActorGuid, Until = Time.unscaledTime + 0.25f,
            Stats = HeroPanel.Rows(stats, waiting), Tray = tray };
    }

    private void DrawStats(string hero, ActorInstance actor)
    {
        var rows = Read(hero, actor).Stats;
        for (int i = 0; i < rows.Count; i++)
        {
            var row = new Rect(300f, 929 + i * 27, 160f, 27f);
            Gui.Text(new Rect(row.x, row.y, 90f, row.height), rows[i].Label, 18f, new Color(0.6f, 0.6f, 0.56f),
                TextAnchor.MiddleLeft);
            Gui.Text(new Rect(row.x + 70f, row.y, 90f, row.height), rows[i].Value, 18f, rows[i].Change > 0
                ? Dd1Palette.Get("buff", Raised)
                : (rows[i].Change < 0 ? Dd1Palette.Get("debuff", Lowered) : new Color(0.93f, 0.9f, 0.82f)),
                TextAnchor.MiddleRight);
            if (row.Contains(Event.current.mousePosition)) Gui.Tip(rows[i].Tip);
        }
    }

    private void DrawTray(string hero, ActorInstance actor, float x, float feet)
    {
        var tray = Read(hero, actor).Tray;
        for (int i = 0; i < tray.Count; i++)
        {
            var r = new Rect(x + ((float)i - (float)tray.Count / 2f) * 26f, feet - 28f + 2f, 28f, 28f);
            var icon = Art.Overlay(tray[i].Item1);
            if ((object)icon != null) GUI.DrawTexture(r, icon);
            if (r.Contains(Event.current.mousePosition)) Gui.Tip(tray[i].Item2);
        }
    }
}
