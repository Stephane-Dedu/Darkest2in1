using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// DD1's Guild with DD2's skills: all of a hero's skills on one page, a row for each. As in DD1 a click on a skill adds it to
/// what the hero brings or takes it out again, and beside it stand its five levels with the price of the next. The plate over
/// the instructors says what the skill does, now and a level higher. The paths are taught next door, at the Academy.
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
        Gui.Text(W(700, 126, 120, 30), "Skills", 18, Gui.Dd1Class, TextAnchor.MiddleLeft);
        SkillPicks.Count(W(790, 126, 210, 30), skills, chosen.Count, TextAnchor.MiddleRight);
        Gui.Text(W(TrainingAt + 6, 126, 200, 30), "Training", 18, Gui.Dd1Class, TextAnchor.MiddleLeft);

        float step = Mathf.Min(58f, 554f / skills.Count);
        for (int i = 0; i < skills.Count; i++) SkillRow(hamlet, hero, skills[i], chosen, W(694, 158 + i * step, 676, step - 4));
        Gui.Text(W(700, 714, 670, 30), "Click a skill to add it or take it out. Click a price to train it.", 18, Gui.Dd1Class, TextAnchor.MiddleLeft);
        if (skills.All(s => s.Id != _guildSkill)) _guildSkill = skills[0].Id;
        if (!_upgradesOpen) SkillPlate(hamlet, hero, skills.First(s => s.Id == _guildSkill));
    }

    /// <summary>Where the levels of the skills begin, on the building's window.</summary>
    private const float TrainingAt = 1016;
    private static readonly Color Unlearned = new(.36f, .35f, .32f);

    private void SkillRow(Hamlet hamlet, HeroRecord hero, HeroSkills.Skill skill, List<string> chosen, Rect r)
    {
        bool known = HeroSkills.Knows(hero, skill), brought = known && (skill.AlwaysEquipped || chosen.Contains(skill.Id));
        var mouse = Event.current.mousePosition;
        if (r.Contains(mouse) && !Drag.Active) _guildSkill = skill.Id;
        var pick = new Rect(r.x, r.y, W(TrainingAt, 0, 0, 0).x - r.x - 4, r.height);
        var train = new Rect(pick.xMax + 4, r.y, r.xMax - pick.xMax - 4, r.height);
        Gui.Fill(pick, _guildSkill == skill.Id ? new Color(.15f, .12f, .08f, .9f) : new Color(.052f, .057f, .053f, .8f));

        float size = r.height - 6;
        var icon = new Rect(r.x + 10, r.y + 4, size, size);
        SkillPicks.Picture(icon, hero, skill, known, brought);
        bool lit = brought || known && pick.Contains(mouse);
        Gui.Text(new Rect(icon.xMax + 16, r.y, pick.xMax - icon.xMax - 20, r.height), HeroSkills.Name(skill.Id) + (skill.ModeId != null ? $" ({HeroSkills.ModeName(skill)})" : ""), 23,
            lit ? Gui.Dd1Name : known ? Gui.Dd1Class : Unlearned, TextAnchor.MiddleLeft, heading: true);
        if (Gui.Hotspot(pick)) SkillPicks.Click(hero, skill);

        if (Training(train, HeroSkills.Level(hero, skill), hamlet.SkillCost(hero, skill.Id, known), hamlet.WhyCantTrainSkill(hero, skill.Id, known)))
        {
            hamlet.TrainSkill(hero.Id, skill.Id, known);
            Dd1Audio.Play("/town/trainer_purchase_skill");
            S.Persist();
        }
    }

    /// <summary>DD1's sign for each of the five levels, and the next one's price to click: red when the gold is missing, or what else is.</summary>
    private static bool Training(Rect r, int level, int cost, string why)
    {
        bool poor = why == "Not enough gold", ready = why == null, hover = ready && r.Contains(Event.current.mousePosition);
        Gui.Fill(r, hover ? new Color(.15f, .12f, .08f, .9f) : new Color(.052f, .057f, .053f, .8f));
        float size = Mathf.Min(34f, r.height - 10f);
        for (int i = 0; i < SkillLevels.Top; i++)
        {
            var sign = new Rect(r.x + 6 + i * (size + 2), r.center.y - size / 2, size, size);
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
        if (level >= SkillLevels.Top) return false;
        float signs = r.x + 6 + SkillLevels.Top * (size + 2) + 8;
        var says = new Rect(signs, r.y + 5, r.xMax - 6 - signs, r.height - 10);
        if (!ready && !poor)
        {
            Gui.Text(new Rect(says.x, r.y, says.width, r.height), r.height >= 42 ? why.Replace("Instructor ", "Instructor\n") : why.Replace("Needs Instructor ", ""),
                16, Gui.Dim, TextAnchor.MiddleCenter);
            return false;
        }
        Gui.Fill(says, hover ? CampaignPanelSkin.Brass : new Color(.27f, .23f, .16f, ready ? 1f : .5f));
        Gui.Fill(new Rect(says.x + 1, says.y + 1, says.width - 2, says.height - 2), hover ? new Color(.30f, .22f, .11f) : new Color(.10f, .088f, .07f));
        string price = Gui.Num(cost, "#,0");
        float wide = 24 + price.Length * 10f, left = says.center.x - wide / 2;
        if (Art.Dd1("shared", "estate", "currency.gold.icon.png") is { } coin) GUI.DrawTexture(new Rect(left, says.center.y - 10, 20, 20), coin);
        Gui.Text(new Rect(left + 24, says.y, says.xMax - left - 26, says.height), price, 20, ready ? Gui.Gold : Gui.Dd1Health, TextAnchor.MiddleLeft);
        return ready && Gui.Hotspot(r);
    }

    /// <summary>What the pointed skill does on the hero's path: at the level they have, and at the next.</summary>
    private void SkillPlate(Hamlet hamlet, HeroRecord hero, HeroSkills.Skill skill)
    {
        var plate = W(16, 456, 656, 306);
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
            Gui.Text(box, text, Gui.TextHeight(text, 17, box.width) > box.height ? 16 : 17, has ? Gui.Dd1Text : Gui.Dd1Class);
        }
        string why = level == 0 ? null : hamlet.WhyCantTrainSkill(hero, skill.Id, known: true);
        if (why != null && why.StartsWith("Needs")) Gui.Text(new Rect(plate.xMax - 250, plate.y + 46, 230, 24), why, 17, Gui.Dd1Health, TextAnchor.MiddleRight);
    }
}
