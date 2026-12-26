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
    private bool _campMeal;

    private static bool CampOpen(ExpeditionState exp)
    {
        if (exp.Camp != null)
        {
            var view = ExpeditionViewStage.Instance;
            if ((object)view != null)
            {
                if (view.Shade < 0.5f)
                {
                    if (view.PaintsCamp(exp)) return view.ShowsCamp(exp);
                    return true;
                }
                return false;
            }
            return true;
        }
        return false;
    }

    private float CampPanelOffset(ExpeditionState exp)
    {
        bool meal = !exp.Camp.Ate;
        if (_campPanelAt < 0f || meal != _campMeal)
        {
            _campPanelAt = Time.unscaledTime;
            _campMeal = meal;
        }
        float t = 1f - Mathf.Clamp01((Time.unscaledTime - _campPanelAt) / UnrollSeconds);
        return -340f * t * t;
    }

    private static void DrawMeal(Crawl crawl, ExpeditionState exp, float down)
    {
        var page = new Rect(732f, -6f + down, 456f, 333f);
        var scroll = Scroll("meal_scroll.png");
        if (scroll != null) GUI.DrawTexture(page, scroll);
        else Gui.Fill(new Rect(page.x + 20f, page.y + 36f, 416f, 280f), new Color(0.03f, 0.025f, 0.02f, 0.94f));
        Gui.Text(new Rect(page.x + 40f, page.y + 46f, 376f, 72f), Words("str_ui_meal_title", "Repast"), 40f, Gui.Dd1Name,
            TextAnchor.MiddleCenter, heading: true);
        int food = exp.Pack.Count("food");
        string says = food == 0 ? "There is no food in the pack." : $"{food} food in the pack";
        var colour = Gui.Dd1Class;
        foreach (Meal meal in Enum.GetValues(typeof(Meal)))
        {
            int cost = crawl.MealCost(meal);
            bool can = food >= cost && crawl.CanContinueCamp;
            float centre = page.x + 228f + ((float)meal - 1.5f) * 74f;
            var picture = new Rect(centre - 62f, page.y + 148f, 124f, 69f);
            var plate = new Rect(centre - 37f, page.y + 146f, 74f, 112f);
            bool hover = plate.Contains(Event.current.mousePosition);
            var old = GUI.color;
            if (!can) GUI.color = new Color(old.r * 0.38f, old.g * 0.38f, old.b * 0.38f, old.a);
            var tex = Scroll(meal == Meal.None ? "starve.png" : "eat.png");
            if (tex != null) GUI.DrawTexture(hover && can ? Grown(picture, 1.06f) : picture, tex);
            GUI.color = old;
            var r = new Rect(plate.x - 6f, page.y + 210f, plate.width + 12f, 26f);
            int num = (int)meal;
            Gui.Text(r, Words("str_meal_title_" + num, meal.ToString()), 22f, !can ? Gui.Dim
                : (hover ? Color.white : Gui.Dd1Name), TextAnchor.MiddleCenter, heading: true);
            Gui.Text(new Rect(plate.x, page.y + 234f, plate.width, 24f), cost == 0 ? "" : cost.ToString(), 20f, food >= cost
                ? Gui.Dd1Text : Gui.Blood, TextAnchor.MiddleCenter);
            if (hover)
            {
                says = food < cost ? Words("str_meal_not_enough_provisions", "(Not Enough Food)")
                    : crawl.DescribeMeal(meal);
                colour = food < cost ? Gui.Blood : Gui.Dd1Text;
            }
            if (can && Gui.Hotspot(plate) && D.EatMeal(meal)) return;
        }
        Gui.Text(new Rect(page.x + 84f, page.y + 262f, 288f, 32f), says, 21f, colour, TextAnchor.MiddleCenter);
    }

    private bool DrawCampSkills(ExpeditionState exp, string hero)
    {
        var camp = exp.Camp;
        if (camp == null || !camp.Ate || !CampOpen(exp)) return false;
        var crawl = D.Crawl;
        if (hero == null || !exp.CampSkills.TryGetValue(hero, out var skills)) return false;
        for (int i = 0; i < skills.Count && i < 5; i++)
        {
            var skill = S.Content.Camping.Get(skills[i]);
            if (skill == null) continue;
            var slot = new Rect(520 + i * 76, 755f, 72f, 72f);
            string why = crawl.WhyCantUseCampSkill(hero, skill.Id);
            bool hover = slot.Contains(Event.current.mousePosition);
            bool pending = _campSkillPending == skill.Id && _campSkillUser == hero;
            var old = GUI.color;
            if (why != null) GUI.color = new Color(0.34f, 0.34f, 0.34f, 1f);
            var icon = Art.Dd1("raid", "camping", "skill_icons", "camp_skill_" + skill.Id + ".png");
            if (icon != null) GUI.DrawTexture(hover && why == null ? Grown(slot, 1.06f) : slot, icon);
            else
            {
                Gui.Fill(slot, new Color(0.1f, 0.09f, 0.1f));
                Gui.Text(slot, Dd1Text.CampSkillName(skill.Id), 15f, Gui.Dd1Text, TextAnchor.MiddleCenter);
            }
            GUI.color = old;
            var r = new Rect(slot.xMax - 25f, slot.yMax - 25f, 25f, 25f);
            Gui.Fill(r, new Color(0f, 0f, 0f, 0.82f));
            Gui.Text(r, skill.Cost.ToString(), 21f, why == null ? Gui.Gold
                : Gui.Dim, TextAnchor.MiddleCenter, heading: true);
            if (pending) Frame(Grown(slot, 1.06f), Gui.Gold);
            if (hover && !UiRoot.ModalOpen) Gui.Tip(CampSkillTip(exp, hero, skill, why));
            if (!UiRoot.ModalOpen && Gui.Hotspot(slot))
            {
                if (why != null) Dd1Audio.Play("/ui/shared/button_invalid");
                else if (pending) _campSkillPending = null;
                else if (skill.NeedsTarget)
                {
                    string id = skill.Id;
                    _campSkillPending = id;
                    _campSkillUser = hero;
                }
                else
                {
                    _campSkillPending = null;
                    D.UseCampSkill(hero, skill.Id, null);
                }
            }
        }
        return true;
    }

    private static string CampSkillTip(ExpeditionState exp, string hero, CampSkill skill, string why)
    {
        exp.Camp.Uses.TryGetValue(hero + ":" + skill.Id, out var used);
        var lines = new List<string> { Dd1Text.CampSkillName(skill.Id),
            $"Costs {skill.Cost} respite" + (skill.UseLimit > 1 ? $", {skill.UseLimit - used} of {skill.UseLimit} uses left"
            : "") };
        lines.AddRange(S.Content.Camping.DescribeAll(skill));
        if (why != null) lines.Add(why);
        return string.Join("\n", lines);
    }

    private static bool CampButton(Rect r, string label, bool enabled)
    {
        bool hover = enabled && r.Contains(Event.current.mousePosition);
        var plate = Art.Overlay("announcement_rest.png");
        var old = GUI.color;
        if (!enabled) GUI.color = new Color(old.r * 0.5f, old.g * 0.5f, old.b * 0.5f, old.a);
        if (plate != null) GUI.DrawTexture(hover ? Grown(r, 1.04f) : r, plate);
        else Gui.Fill(new Rect(r.x + 26f, r.y + 8f, r.width - 52f, 48f), new Color(0.05f, 0.03f, 0.07f, 0.92f));
        GUI.color = old;
        Gui.Text(new Rect(r.x, r.y + 8f, r.width, 50f), label, 32f, !enabled ? Gui.Dim
            : (hover ? Color.white : Gui.Dd1Name), TextAnchor.MiddleCenter, heading: true);
        if (enabled) return Gui.Hotspot(new Rect(r.x + 22f, r.y + 6f, r.width - 44f, 54f));
        return false;
    }

    private static Rect Grown(Rect r, float by) =>
        new Rect(r.center.x - r.width * by / 2f, r.center.y - r.height * by / 2f, r.width * by, r.height * by);

    private static void Frame(Rect r, Color colour, float line = 3f)
    {
        Gui.Fill(new Rect(r.x, r.y, r.width, line), colour);
        Gui.Fill(new Rect(r.x, r.yMax - line, r.width, line), colour);
        Gui.Fill(new Rect(r.x, r.y + line, line, r.height - 2f * line), colour);
        Gui.Fill(new Rect(r.xMax - line, r.y + line, line, r.height - 2f * line), colour);
    }

    private static string Words(string id, string otherwise) => Dd1Text.Get("miscellaneous", id) ?? otherwise;

    private static void DrawFlatCampfire()
    {
        float flicker = HeroLight.Flicker(Time.unscaledTime);
        Darkness.Campfire(flicker);
        var glow = Art.TorchFlame;
        if (glow != null)
        {
            var color = GUI.color;
            GUI.color = new Color(1f, 0.6f, 0.25f, 0.35f);
            float w = 900f * flicker;
            float h = 420f * flicker;
            GUI.DrawTexture(new Rect(960f - w / 2f, 550f - h / 2f, w, h), glow);
            GUI.color = new Color(1f, 0.85f, 0.5f, 0.9f);
            GUI.DrawTexture(new Rect(960f - 40f * flicker, 530f, 80f * flicker, 110f * flicker), glow);
            GUI.color = color;
        }
        var camp = Art.Dd1("props", "shared", "campfire.png");
        if (camp != null)
        {
            GUI.DrawTexture(new Rect(960f - (float)camp.width / 2f, 710f - (float)camp.height, camp.width, camp.height),
                camp);
        }
    }
}
