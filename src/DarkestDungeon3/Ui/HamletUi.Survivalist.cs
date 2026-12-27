using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// DD1's Survivalist (camping_trainer.layout): the hero slot and description every trainer has, then the class's own
/// camping skills four to a row, 110 apart, and the ones any hero can learn in a second grid under them. Known skills
/// are lit; the others are dark with their price under them.
/// </summary>
internal sealed partial class HamletUi
{
    private const int CampSkillsInRow = 4;

    private void DrawSurvivalist(Hamlet hamlet)
    {
        var hero = HeroSlot("str_help_town_camping_trainer_1", "[DRAG] a hero from your roster into the Survivalist to see the camping skills they can learn.");
        if (hero == null) return;
        HeroVerbose(hero, Buildings.Survivalist);
        string dd1Class = S.Campaign.HeroUpgrades.Dd1Class(hero.ClassId);
        var all = S.Content.Camping.ForClass(hero.ClassId);
        var own = all.Where(id => S.Content.Camping.Get(id) is { } skill && skill.Classes.Count == 1 && skill.Classes.Contains(dd1Class)).ToList();
        float y = CampSkills(hamlet, hero, own, 140, Pretty(hero.ClassId) + " skills");
        CampSkills(hamlet, hero, all.Except(own).ToList(), y + 24, "Skills any hero can learn");
        Help("Lit skills are known. Click a dark one to have it taught.");
    }

    /// <summary>One titled grid of camping skills; gives back where the next one may start.</summary>
    private float CampSkills(Hamlet hamlet, HeroRecord hero, List<string> ids, float y, string title)
    {
        Gui.Text(W(930, y, 430, 34), title, 24, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
        for (int i = 0; i < ids.Count; i++)
        {
            if (S.Content.Camping.Get(ids[i]) is not { } skill) continue;
            bool known = hero.CampingSkills.Contains(skill.Id);
            var r = W(932 + i % CampSkillsInRow * 110, y + 46 + i / CampSkillsInRow * 112, 72, 72);
            string why = known ? null : hamlet.WhyCantLearnCampSkill(hero, skill.Id);
            bool hover = r.Contains(Event.current.mousePosition);
            if (!known && Art.Dd1("campaign", "town", "buildings", "blg_townupgrade_costframe.png") is { } frame)
                GUI.DrawTexture(new Rect(r.x - 4, r.y - 5, 80, 108), frame);
            var old = GUI.color;
            if (!known) GUI.color = why == null ? Gui.Dimmed(.6f) : Gui.Dimmed(.35f);
            if (Art.Dd1("raid", "camping", "skill_icons", $"camp_skill_{skill.Id}.png") is { } picture) GUI.DrawTexture(r, picture);
            else Gui.Fill(r, new Color(.15f, .12f, .09f));
            GUI.color = old;
            if (why != null) Gui.Fill(r, CannotPay);
            if (hover && UpgradeArt("requirement_highlight_overlay.png") is { } glow) GUI.DrawTexture(r, glow);
            if (!known)
            {
                if (Art.Dd1("shared", "estate", "currency.gold.icon.png") is { } coin) GUI.DrawTexture(new Rect(r.x, r.yMax + 4, 20, 20), coin);
                Gui.Text(new Rect(r.x + 21, r.yMax + 2, 58, 24), Gui.Num(hamlet.CampSkillCost(skill), "#,0"), 17, why == null ? Gui.Gold : Gui.Dd1Health, TextAnchor.MiddleLeft);
            }
            if (hover)
                Gui.Tip($"{Dd1Text.CampSkillName(skill.Id)}\nCosts {skill.Cost} respite\n" + string.Join("\n", S.Content.Camping.DescribeAll(skill))
                    + "\n" + (known ? "Known." : why ?? "Click to learn."));
            if (known || why != null || !Gui.Hotspot(r)) continue;
            hamlet.LearnCampSkill(hero.Id, skill.Id);
            Dd1Audio.Play("/town/trainer_purchase_skill");
            S.Persist();
        }
        return y + 46 + Mathf.Max(1, (ids.Count + CampSkillsInRow - 1) / CampSkillsInRow) * 112;
    }
}
