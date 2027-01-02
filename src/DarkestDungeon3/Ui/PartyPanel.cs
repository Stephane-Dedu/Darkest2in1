using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// The lower left of the road's page, as in DD1: the chosen hero's banner with the skills, and their panel with life, stress, stats,
/// weapon, armour and trinkets. The signs at a hero's feet come from the same reading.
/// </summary>
internal sealed class PartyPanel
{
    private static Session S => Session.Current;
    private static Driver D => Driver.Instance;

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
            // DD2 has no bounds for a resistance, and writes an error for whoever asks for them.
            DeathblowResist = actor.GetUnclampedStatValue(ActorStatType.RESISTANCE, "death") };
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

    /// <summary>The panel, and the two tabs on the right edge beside it, which turn the <paramref name="corner"/> there to the map or the pack.</summary>
    /// <returns>The hero whose own page was asked for with the right button, or null.</returns>
    public string Draw(ExpeditionState exp, CampPage camp, MapOrPack corner)
    {
        CrawlUi.SelectWhoStands();
        Gui.Fill(new Rect(0, 720, Gui.W, 360), Color.black);
        Gui.At(Art.Panel("panel_transition.png"), 0, 710);
        var side = Art.Panel("side_decor.png");
        Gui.At(side, 0, 720);
        Gui.At(side, 1670, 720, flipX: true);
        Gui.At(Art.Panel("panel_banner.png"), 207, 720);
        Gui.At(Art.Panel("panel_hero.png"), 240, 856);
        Gui.At(Art.Panel(corner.Pack ? "panel_inventory.png" : "panel_map.png"), 960, 720);

        // Tabs on the right edge of the map panel (DD1 panel.map tab_placement 672,252, 48 x 90): the map above,
        // the inventory bag below; each panel's art lights its own tab.
        var mapTab = new Rect(960 + 672, 720 + 162, 48, 90);
        var bagTab = new Rect(960 + 672, 720 + 252, 48, 90);
        if (Gui.Hotspot(mapTab)) corner.Choose(pack: false);
        if (Gui.Hotspot(bagTab)) corner.Choose(pack: true);
        if (mapTab.Contains(Event.current.mousePosition)) Gui.Text(new Rect(mapTab.x - 120, mapTab.y - 26, 160, 24), "Map (Tab)", 17, Gui.Dd1Text, TextAnchor.MiddleRight);
        if (bagTab.Contains(Event.current.mousePosition)) Gui.Text(new Rect(bagTab.x - 160, bagTab.y - 26, 200, 24), "Inventory (Tab)", 17, Gui.Dd1Text, TextAnchor.MiddleRight);

        var hero = S.Save.Estate.Hero(D.SelectedHeroId);
        var actor = Dd2Api.Actor(D.Party.Guid(D.SelectedHeroId ?? ""));
        if (hero == null || actor == null) return null;

        // Banner (DD1 panel.banner.darkest): portrait, name and class, then the five skill slots above "1-5". The iron
        // crown rings the portrait of a hero whose resolve broke, or held, and pushes the words aside.
        string asked = null, trait = Dd1Stress.Trait(actor);
        bool afflicted = Dd1Stress.Afflicted(actor);
        if (trait != null) Gui.At(Art.Panel(afflicted ? "seal.affliction.png" : "seal.heroic.png"), 271, 733);
        var portrait = Art.HeroIcon(hero.ClassId, actor.ActorDataMode?.Id);
        if (portrait != null) Art.DrawSprite(new Rect(262, 738, 96, 96), portrait);
        if (CrawlUi.RightClicked(new Rect(250, 728, 270, 120))) asked = hero.Id;
        float left = trait != null ? 404 : 366, wide = 516 - left;
        float nameSize = 30;
        while (nameSize > 18 && ExpeditionSkin.Width(hero.Name, nameSize, heading: true) > wide - 4) nameSize -= 2;
        Gui.Text(new Rect(left, 742, wide, 36), hero.Name, nameSize, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
        Gui.Text(new Rect(left, 780, wide, 26), HamletUi.Pretty(hero.ClassId), 18, Gui.Dd1Class, TextAnchor.MiddleLeft);
        if (trait != null) Gui.Text(new Rect(left, 804, wide, 24), Dd1Stress.Name(trait), 18, afflicted ? Gui.Blood : Gui.Gold, TextAnchor.MiddleLeft);
        else Gui.Text(new Rect(left, 804, wide, 24), $"Resolve {hero.ResolveLevel}", 17, Gui.Dd1Class, TextAnchor.MiddleLeft);
        if (!camp.DrawSkills(exp, hero.Id)) DrawSkillRow(hero, actor);

        // Hero panel (DD1 panel.hero.darkest at 240,856): health at (130,11) in red, stress at (130,40) in grey,
        // then DD1's one column of stats at (60,72) in its "stat" font (ubuntu_small): grey label, white value.
        Gui.Text(new Rect(370, 862, 200, 28), $"{Mathf.Max(0f, actor.HpRounded):0}/{actor.CurrentHpMax:0}", 22, new Color(0.75f, 0f, 0f), TextAnchor.MiddleLeft);
        Gui.Text(new Rect(370, 891, 200, 28), $"{Core.Expedition.ResolveStress.Dd1(actor.Stress):0.#}/200", 20, new Color(0.75f, 0.73f, 0.67f), TextAnchor.MiddleLeft);
        DrawStats(hero.Id, actor);

        // Equipment (hero_equipment 238,0) and trinkets (hero_trinket 453,0), in the panel's painted frames.
        string dd1Class = S.Campaign.HeroUpgrades.Dd1Class(hero.ClassId);
        var weapon = new Rect(512, 906, 72, 144);
        var armour = new Rect(604, 906, 72, 144);
        if (Art.Dd1("heroes", dd1Class, "icons_equip", $"eqp_weapon_{Mathf.Clamp(hero.WeaponRank, 0, 4)}.png") is { } w) GUI.DrawTexture(weapon, w);
        if (Art.Dd1("heroes", dd1Class, "icons_equip", $"eqp_armour_{Mathf.Clamp(hero.ArmorRank, 0, 4)}.png") is { } a) GUI.DrawTexture(armour, a);
        if (weapon.Contains(Event.current.mousePosition))
            Gui.Tip($"Weapon rank {hero.WeaponRank + 1}\n{Dd2Heroes.EquipmentText("weapon", hero.WeaponRank)}");
        if (armour.Contains(Event.current.mousePosition))
            Gui.Tip($"Armour rank {hero.ArmorRank + 1}\n{Dd2Heroes.EquipmentText("armour", hero.ArmorRank)}");
        for (int i = 0; i < 2; i++) DrawTrinket(hero, i, new Rect(718 + i * 92, 906f, 72f, 144f));
        return asked;
    }

    /// <summary>One of the chosen hero's two trinkets. As in DD1 it comes out of the pack and goes back there by dragging, also on the road.</summary>
    private static void DrawTrinket(Core.Campaign.HeroRecord hero, int slot, Rect r)
    {
        string worn = hero.TrinketAt(slot), refusal = null;
        string offered = Drag.Payload is PackStack stack && Drag.Hovering<PackStack>(r) ? TrinketEquipment.Packed(stack.Key) : null;
        if (offered != null) refusal = TrinketEquipment.PackRefusal(S.Catalog, D.Expedition.Pack, offered, hero, slot);
        if (offered != null || Drag.Hovering<TrinketDrag>(r)) Gui.Fill(new Rect(r.x, r.yMax + 2, r.width, 4), refusal == null ? Gui.Gold : Gui.Blood);
        if (offered != null && Drag.Drop<PackStack>(r, out var put)) { Tell(D.WearTrinket(hero.Id, offered, put.Slot, slot)); return; }
        if (Drag.Drop<TrinketDrag>(r, out var passed)) { Tell(D.PassTrinket(passed.FromHero, passed.FromSlot, hero.Id, slot)); return; }
        if (worn == null) return;
        bool free = D.MayChangeTrinkets;
        if (free) Drag.Source(r, new TrinketDrag(worn, hero.Id, slot), rect => HeroSheet.TrinketSlot(rect, worn));
        if (Drag.Payload is TrinketDrag t && t.FromHero == hero.Id && t.FromSlot == slot) return;
        HeroSheet.TrinketSlot(r, worn);
        if (!Drag.Active && r.Contains(Event.current.mousePosition)) HeroSheet.TrinketTip(worn, free ? "Drag it into the pack to take it off, or onto another hero" : null);
    }

    /// <summary>Says why something could not be done, if it could not.</summary>
    internal static void Tell(string refusal) { if (refusal != null) Gui.Announce(refusal); }

    /// <summary>The selected hero's equipped DD2 combat skills in DD1's five banner slots with their levels.</summary>
    private void DrawSkillRow(Core.Campaign.HeroRecord hero, Assets.Code.Actor.ActorInstance actor)
    {
        var skills = Dd2.HeroSkills.ForClass(hero.ClassId);
        if (skills == null) return;
        var equipped = Dd2.HeroSkills.EquippedForCurrentMode(actor);
        for (int i = 0; i < 5 && i < equipped.Count; i++)
        {
            string id = equipped[i];
            string baseId = actor.GetCombatBaseSkillId(actor.GetCombatSkillInstance(id));
            var skill = skills.Find(sk => sk.Id == baseId);
            var r = new Rect(520 + i * 76, 755, 72, 72);
            var icon = skill == null ? null : Dd2.HeroPathBridge.Icon(hero, skill);
            if (icon != null) Art.DrawSprite(r, icon);
            else Gui.Text(r, Dd2.HeroSkills.Name(baseId), 15, Gui.Dd1Text, TextAnchor.MiddleCenter);
            if (skill != null) HeroSheet.LevelMarks(r, HeroSkills.Level(hero, skill));
            if (r.Contains(Event.current.mousePosition))
                Gui.Tip(skill != null ? HeroSheet.SkillWords(hero, skill) : HeroSkills.Name(baseId) + "\n" + HeroPathBridge.SkillDescription(id), anchor: new Rect(520, 730, 376, 100));
        }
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

    public void DrawTray(string hero, ActorInstance actor, float x, float feet)
    {
        var tray = Read(hero, actor).Tray;
        for (int i = 0; i < tray.Count; i++)
        {
            var r = new Rect(x + ((float)i - (float)tray.Count / 2f) * 26f, feet - 28f + 2f, 28f, 28f);
            var icon = Art.Overlay(tray[i].Item1);
            if (icon is not null) GUI.DrawTexture(r, icon);
            if (r.Contains(Event.current.mousePosition)) Gui.Tip(tray[i].Item2);
        }
    }

    /// <summary>DD1's ten pips; the second ten burn over the first.</summary>
    public static void DrawStressPips(float x, float y, float stress, float max)
    {
        var full = Art.Overlay("stress_pip_full.png");
        var over = Art.Overlay("stress_pip_full_overstressed.png");
        var empty = Art.Overlay("stress_pip_empty.png");
        const int pips = 10;
        for (int i = 0; i < pips; i++)
        {
            var tex = i < stress-10 ? over ?? full : i < stress ? full : empty;
            if (tex != null) GUI.DrawTexture(new Rect(x + i * 10, y, 9, 11), tex);
        }
    }
}
