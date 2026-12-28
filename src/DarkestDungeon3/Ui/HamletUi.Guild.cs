using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// DD1's Guild with DD2's skills: all of a hero's skills on one page, a row for each. A row shows DD1's five levels, what the
/// next one costs, and whether the hero brings the skill along; the plate over the instructors says what the skill does, now
/// and a level higher. The paths are taught next door, at the Academy.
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
        if (!_upgradesOpen) SkillPlate(hamlet, hero, skills.First(s => s.Id == _guildSkill));
    }

    private void SkillRow(Hamlet hamlet, HeroRecord hero, HeroSkills.Skill skill, List<string> chosen, Rect r)
    {
        bool known = HeroSkills.Knows(hero, skill);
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

        if (Training(new Rect(r.x + 284, r.y + 3, 214, r.height - 6), HeroSkills.Level(hero, skill), hamlet.SkillCost(hero, skill.Id, known), hamlet.WhyCantTrainSkill(hero, skill.Id, known)))
        {
            hamlet.TrainSkill(hero.Id, skill.Id, known);
            Dd1Audio.Play("/town/trainer_purchase_skill");
            S.Persist();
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

    /// <summary>DD1's sign for each of the five levels, and the next one's price to click: red when the gold is missing, or what else is.</summary>
    private static bool Training(Rect r, int level, int cost, string why)
    {
        bool poor = why == "Not enough gold", ready = why == null, hover = ready && r.Contains(Event.current.mousePosition);
        if (ready || poor) Gui.Fill(r, hover ? new Color(.30f, .22f, .11f, .95f) : new Color(.10f, .088f, .07f, .95f));
        float size = Mathf.Min(25f, r.height - 8f);
        for (int i = 0; i < SkillLevels.Top; i++)
        {
            var sign = new Rect(r.x + 4 + i * (size + 1), r.center.y - size / 2, size, size);
            if (i < level) { if (UpgradeArt("requirement_purchased_icon.png") is { } had) GUI.DrawTexture(sign, had); }
            else if (i == level && (ready || poor)) NextLevel(sign, ready);
            else if (UpgradeArt("requirement_locked_icon.png") is { } shut)
            {
                var colour = GUI.color;
                GUI.color = Gui.Dimmed(i == level ? .9f : .45f);
                GUI.DrawTexture(sign, shut);
                GUI.color = colour;
            }
        }
        var says = new Rect(r.x + 4 + SkillLevels.Top * (size + 1) + 6, r.y, r.xMax - r.x - 10 - SkillLevels.Top * (size + 1), r.height);
        if (level >= SkillLevels.Top) return false;
        if (!ready && !poor)
        {
            Gui.Text(says, why.Replace("Needs Instructor ", "").Replace("Needs resolve", "Resolve"), 17, Gui.Dim, TextAnchor.MiddleLeft);
            return false;
        }
        if (Art.Dd1("shared", "estate", "currency.gold.icon.png") is { } coin) GUI.DrawTexture(new Rect(says.x, says.center.y - 10, 20, 20), coin);
        Gui.Text(new Rect(says.x + 23, says.y, says.width - 23, says.height), Gui.Num(cost, "#,0"), 19, ready ? Gui.Gold : Gui.Dd1Health, TextAnchor.MiddleLeft);
        return ready && Gui.Hotspot(r);
    }

    /// <summary>What the pointed skill does on the hero's path: at the level they have, and at the next.</summary>
    private void SkillPlate(Hamlet hamlet, HeroRecord hero, HeroSkills.Skill skill)
    {
        var plate = W(16, 478, 656, 284);
        Gui.Fill(plate, new Color(.028f, .032f, .031f, .93f));
        ExpeditionSkin.Rule(new Rect(plate.x, plate.y - 2, plate.width, 5));
        Gui.Text(new Rect(plate.x + 20, plate.y + 10, plate.width - 40, 34), HeroSkills.Name(skill.Id), 27, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
        int level = HeroSkills.Level(hero, skill), first = Mathf.Max(1, level);
        for (int side = 0; side < 2; side++)
        {
            float x = plate.x + 20 + side * 316;
            int shown = first + side;
            bool has = shown <= level;
            if (shown > SkillLevels.Top) break;
            Gui.Text(new Rect(x, plate.y + 46, 300, 24), (level == 0 && side == 0 ? "Not learned" : "Level " + shown)
                + (shown == SkillLevels.Mastered && SkillTraining.HasMastery(skill.Id) ? ", mastered" : ""), 17, has ? CampaignPanelSkin.Brass : Gui.Dd1Class, TextAnchor.MiddleLeft);
            string version = HeroPathBridge.SkillId(hero, skill.Id, shown), added = SkillTraining.Words(skill.Id, version, shown);
            string text = HeroPathBridge.SkillDescription(version);
            var box = new Rect(x, plate.y + 72, 300, plate.height - 80);
            // What the level adds stands above DD2's own words, which can run long.
            if (added.Length > 0)
            {
                float high = Gui.TextHeight(added, 17, box.width);
                Gui.Text(new Rect(box.x, box.y, box.width, high), added, 17, has ? Gui.Gold : CampaignPanelSkin.Brass);
                box.yMin += high + 4;
            }
            Gui.Text(box, text, 17, has ? Gui.Dd1Text : Gui.Dd1Class);
        }
        string why = level == 0 ? null : hamlet.WhyCantTrainSkill(hero, skill.Id, known: true);
        if (why != null && why.StartsWith("Needs")) Gui.Text(new Rect(plate.xMax - 250, plate.y + 46, 230, 24), why, 17, Gui.Dd1Health, TextAnchor.MiddleRight);
    }
}
