using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// DD1's Guild with DD2's skills: all of a hero's skills on one page, a row for each. A row says what the next training
/// costs, or that the skill is mastered, and whether the hero brings it along; the plate over the instructors says what
/// the skill does, now and mastered. The paths are taught next door, at the Academy.
/// </summary>
internal sealed partial class HamletUi
{
    private string _guildSkill;

    private void DrawGuild(Hamlet hamlet)
    {
        var hero = HeroSlot("str_help_town_guild_1", "[DRAG] a hero from your roster into the Guild to see their combat skills.", withPath: true);
        if (hero == null) return;
        var skills = HeroSkills.ForClass(hero.ClassId);
        if (skills == null || skills.Count == 0) return;
        if (HeroPathBridge.ForClass(hero.ClassId).Count > 1 && ExpeditionSkin.Button(W(1150, 50, 176, 46), "Academy", true, 22)) { Open(Buildings.Academy); return; }

        var chosen = HeroSkills.Loadout(hero);
        bool forms = skills.Any(s => s.ModeId != null);
        Gui.Text(W(700, 130, 280, 26), "Skill", 18, Gui.Dd1Class, TextAnchor.MiddleLeft);
        Gui.Text(W(986, 130, 200, 26), "Training", 18, Gui.Dd1Class, TextAnchor.MiddleLeft);
        Gui.Text(W(1196, 130, 170, 26), forms ? $"Brings {chosen.Count}" : $"Brings {chosen.Count} of {HeroSkills.EquipLimit}", 18, Gui.Dd1Class, TextAnchor.MiddleLeft);

        float step = Mathf.Min(54f, 552f / skills.Count);
        for (int i = 0; i < skills.Count; i++) SkillRow(hamlet, hero, skills[i], chosen, W(694, 160 + i * step, 676, step - 4));

        if (hero.EquippedSkills.Count > 0 && Gui.DdButton(W(1186, 718, 180, 36), "Default skills", true, 18))
        {
            hero.EquippedSkills.Clear();
            S.Persist();
        }
        if (skills.All(s => s.Id != _guildSkill)) _guildSkill = skills[0].Id;
        if (!_upgradesOpen) SkillPlate(hero, skills.First(s => s.Id == _guildSkill));
    }

    private void SkillRow(Hamlet hamlet, HeroRecord hero, HeroSkills.Skill skill, List<string> chosen, Rect r)
    {
        bool known = HeroSkills.Knows(hero, skill), mastered = HeroPathBridge.IsMastered(hero, skill.Id);
        bool equipped = skill.AlwaysEquipped || chosen.Contains(skill.Id), hover = r.Contains(Event.current.mousePosition) && !Drag.Active;
        if (hover) _guildSkill = skill.Id;
        Gui.Fill(r, _guildSkill == skill.Id ? new Color(.15f, .12f, .08f, .9f) : new Color(.052f, .057f, .053f, .8f));

        float size = r.height - 4;
        var icon = new Rect(r.x + 6, r.y + 2, size, size);
        var colour = GUI.color;
        if (!known) GUI.color = Gui.Dimmed(.4f);
        if (skill.Icon != null) Art.DrawSprite(icon, HeroPathBridge.Icon(hero, skill)); else Gui.Fill(icon, new Color(.15f, .12f, .09f));
        GUI.color = colour;
        Gui.Text(new Rect(icon.xMax + 12, r.y, 222, r.height), HeroSkills.Name(skill.Id) + (skill.ModeId != null ? $" ({HeroSkills.ModeName(skill)})" : ""), 22,
            known ? Gui.Dd1Name : Gui.Dd1Class, TextAnchor.MiddleLeft, heading: true);

        var training = new Rect(r.x + 286, r.y + 4, 194, r.height - 8);
        if (mastered)
        {
            if (UpgradeArt("requirement_purchased_icon.png") is { } seal) GUI.DrawTexture(new Rect(training.x, training.y, training.height, training.height), seal);
            Gui.Text(new Rect(training.x + training.height + 8, training.y, 140, training.height), "Mastered", 18, CampaignPanelSkin.Brass, TextAnchor.MiddleLeft);
        }
        else
        {
            string why = known ? hamlet.WhyCantMasterSkill(hero, skill.Id, known) : hamlet.WhyCantLearnSkill(hero, skill.Id);
            int cost = known ? hamlet.SkillMasterCost(hero, skill.Id) : hamlet.SkillLearnCost(hero, skill.Id);
            if (Training(training, known ? "Master" : "Learn", cost, why))
            {
                if (known) hamlet.MasterSkill(hero.Id, skill.Id, known); else hamlet.LearnSkill(hero.Id, skill.Id);
                Dd1Audio.Play("/town/trainer_purchase_skill");
                S.Persist();
            }
        }

        var bring = new Rect(r.x + 502, r.y, 170, r.height);
        bool full = known && !equipped && !HeroSkills.Loadout(hero, chosen.Concat(new[] { skill.Id })).Contains(skill.Id);
        if (known)
        {
            var box = new Rect(bring.x, bring.center.y - 9, 18, 18);
            Gui.Fill(box, new Color(.36f, .33f, .27f));
            Gui.Fill(new Rect(box.x + 2, box.y + 2, 14, 14), new Color(.05f, .045f, .04f));
            if (equipped) Gui.Fill(new Rect(box.x + 5, box.y + 5, 8, 8), CampaignPanelSkin.Brass);
        }
        Gui.Text(new Rect(bring.x + 28, bring.y, 142, bring.height), !known ? "Not learned" : skill.AlwaysEquipped ? "Always" : equipped ? "Brought" : full ? "Kit full" : "Left behind", 18,
            equipped ? Gui.Dd1Text : Gui.Dim, TextAnchor.MiddleLeft);
        if (!known || skill.AlwaysEquipped || full || !Gui.Hotspot(bring)) return;
        if (hero.EquippedSkills.Count == 0) hero.EquippedSkills.AddRange(chosen);
        if (equipped) hero.EquippedSkills.Remove(skill.Id); else hero.EquippedSkills.Add(skill.Id);
        Dd1Audio.Play(equipped ? "/ui/town/character_unequip" : "/ui/town/character_equip");
        S.Persist();
    }

    /// <summary>The next training of a skill: its price to click, washed in red when the gold is missing, or what else is.</summary>
    private static bool Training(Rect r, string verb, int cost, string why)
    {
        bool poor = why == "Not enough gold", ready = why == null;
        if (!ready && !poor)
        {
            if (UpgradeArt("requirement_locked_icon.png") is { } shut) GUI.DrawTexture(new Rect(r.x, r.y, r.height, r.height), shut);
            Gui.Text(new Rect(r.x + r.height + 8, r.y, r.width - r.height - 8, r.height), why, 17, Gui.Dim, TextAnchor.MiddleLeft);
            return false;
        }
        bool hover = ready && r.Contains(Event.current.mousePosition);
        Gui.Fill(r, hover ? new Color(.30f, .22f, .11f, .95f) : new Color(.10f, .088f, .07f, .95f));
        NextLevel(new Rect(r.x, r.y, r.height, r.height), ready);
        Gui.Text(new Rect(r.x + r.height + 8, r.y, 66, r.height), verb, 19, ready ? Gui.Dd1Text : Gui.Dd1Class, TextAnchor.MiddleLeft);
        if (Art.Dd1("shared", "estate", "currency.gold.icon.png") is { } coin) GUI.DrawTexture(new Rect(r.xMax - 80, r.center.y - 11, 22, 22), coin);
        Gui.Text(new Rect(r.xMax - 56, r.y, 54, r.height), Gui.Num(cost, "#,0"), 19, ready ? Gui.Gold : Gui.Dd1Health, TextAnchor.MiddleLeft);
        return ready && Gui.Hotspot(r);
    }

    /// <summary>What the pointed skill does: as the hero has it on their path, and mastered.</summary>
    private void SkillPlate(HeroRecord hero, HeroSkills.Skill skill)
    {
        var plate = W(16, 478, 656, 284);
        Gui.Fill(plate, new Color(.028f, .032f, .031f, .93f));
        ExpeditionSkin.Rule(new Rect(plate.x, plate.y - 2, plate.width, 5));
        Gui.Text(new Rect(plate.x + 20, plate.y + 10, plate.width - 40, 34), HeroSkills.Name(skill.Id), 27, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
        bool mastered = HeroPathBridge.IsMastered(hero, skill.Id);
        for (int side = 0; side < 2; side++)
        {
            float x = plate.x + 20 + side * 316;
            bool has = side == 0 ? HeroSkills.Knows(hero, skill) && !mastered : mastered;
            Gui.Text(new Rect(x, plate.y + 46, 300, 24), side == 0 ? "Learned" : "Mastered", 17, has ? CampaignPanelSkin.Brass : Gui.Dd1Class, TextAnchor.MiddleLeft);
            Gui.Text(new Rect(x, plate.y + 72, 300, plate.height - 80), HeroPathBridge.SkillDescription(HeroPathBridge.Catalog?.SkillId(hero.ClassId, hero.PathId, skill.Id, side == 1) ?? skill.Id),
                17, has ? Gui.Dd1Text : Gui.Dd1Class);
        }
    }
}
