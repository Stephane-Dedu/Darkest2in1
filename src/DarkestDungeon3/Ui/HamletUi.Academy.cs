using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// The Academy: DD2's Academic teaches the hero paths. A card for each path with its seal; under them the skills the chosen
/// path changes, as they are and as they would be, and what following it costs.
/// </summary>
internal sealed partial class HamletUi
{
    private string _pathHero, _previewPath, _previewSkill;

    private void DrawAcademy(Hamlet hamlet)
    {
        var hero = HeroSlot(null, "Drag a hero from your roster into the Academy to see the paths they can follow.");
        if (hero == null) return;
        var catalog = HeroPathBridge.Catalog;
        var paths = HeroPathBridge.ForClass(hero.ClassId);
        var skills = HeroSkills.ForClass(hero.ClassId);
        if (catalog == null || paths.Count < 2 || skills == null)
        {
            Gui.Text(W(694, 150, 640, 60), paths.Count > 0 && skills == null ? "Reading the hero's skills…"
                : $"{hero.Name} follows the one path of a {Pretty(hero.ClassId)}. The Academy has nothing to teach here.", 20, Gui.Dd1Class);
            return;
        }
        string current = catalog.ResolveId(hero.ClassId, hero.PathId);
        if (_pathHero != hero.Id)
        {
            (_pathHero, _previewSkill) = (hero.Id, null);
            _previewPath = paths.Select(p => p.Id).FirstOrDefault(p => p != current);
        }
        if (!catalog.IsValid(hero.ClassId, _previewPath)) _previewPath = current;
        if (hero.PathId != null && !catalog.IsValid(hero.ClassId, hero.PathId))
            Gui.Text(W(960, 96, 380, 26), "The path of this save is not installed: the class's own is used.", 16, Gui.Dd1Health, TextAnchor.MiddleRight);

        for (int i = 0; i < paths.Count; i++) PathCard(PathPlace(i, paths.Count), hero, paths[i].Id, current);
        ChosenPath(hero, hamlet, catalog, W(430, 318, 296, 444));

        // The skills either path changes, so that going back to the Wanderer shows what goes back with it.
        var named = catalog.Paths[current].ComparisonSkills.Union(catalog.Paths[_previewPath].ComparisonSkills).ToList();
        var changed = skills.Where(s => named.Contains(s.Id) && new[] { false, true }.Any(mastered =>
            catalog.SkillId(hero.ClassId, current, s.Id, mastered) != catalog.SkillId(hero.ClassId, _previewPath, s.Id, mastered))).ToList();
        PathSkills(hero, changed, current, W(742, 318, 628, 444));
    }

    internal static Rect PathPlace(int index, int count) => W(430 + index * 952f / count, 132, 952f / count - 12, 172);

    private void PathCard(Rect r, HeroRecord hero, string path, string current)
    {
        bool chosen = path == _previewPath, hover = r.Contains(Event.current.mousePosition);
        Gui.Fill(r, chosen ? new Color(.15f, .095f, .06f, .96f) : new Color(.03f, .034f, .036f, hover ? .98f : .86f));
        Outline(r, chosen ? CampaignPanelSkin.Brass : hover ? CampaignPanelSkin.Muted : new Color(.3f, .29f, .26f), chosen ? 2f : 1f);
        var seal = new Rect(r.x + 12, r.y + 13, 62, 146);
        if (HeroSeals.Get(path) is { } wax) Art.DrawSprite(seal, wax);
        else if (Art.HeroIcon(hero.ClassId) is { } face) Art.DrawSprite(new Rect(seal.x - 4, seal.y + 4, 70, 70), face);
        Gui.Text(new Rect(r.x + 86, r.y + 14, r.width - 94, 34), HeroPathBridge.Name(hero.ClassId, path), 25, chosen ? Gui.Dd1Text : Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
        Gui.Text(new Rect(r.x + 86, r.y + 54, r.width - 96, 74), HeroPathBridge.Flavour(hero.ClassId, path), 16, Gui.Dd1Class);
        if (path == current) Gui.Text(new Rect(r.x + 86, r.y + 134, r.width - 94, 26), "Followed now", 17, CampaignPanelSkin.Brass, TextAnchor.MiddleLeft);
        if (!Gui.Hotspot(r)) return;
        _previewPath = path;
        _previewSkill = null;
        Dd1Audio.Play("/ui/town/button_click");
    }

    /// <summary>What the chosen path means for the hero, what following it costs, and the button to do so.</summary>
    private void ChosenPath(HeroRecord hero, Hamlet hamlet, Core.Dd2Data.HeroPathCatalog catalog, Rect r)
    {
        Gui.Fill(r, new Color(0, 0, 0, .45f));
        string effects = HeroPathBridge.Effects(hero.ClassId, _previewPath);
        Gui.Text(new Rect(r.x + 14, r.y + 12, r.width - 24, 304), string.IsNullOrEmpty(effects) ? "No path but their own: every skill as it was first learned." : effects, 17, Gui.Dd1Text);
        string why = hamlet.WhyCantTrainPath(hero, catalog, _previewPath, S.Save.Expedition != null);
        if (_previewPath == catalog.ResolveId(hero.ClassId, hero.PathId))
        {
            Gui.Text(new Rect(r.x + 14, r.yMax - 60, r.width - 24, 50), "They follow this path now.", 18, Gui.Dd1Class, TextAnchor.MiddleLeft);
            return;
        }
        int cost = hamlet.PathTrainingCost;
        if (Art.Dd1("shared", "estate", "currency.gold.icon.png") is { } coin) GUI.DrawTexture(new Rect(r.x + 14, r.yMax - 112, 30, 30), coin);
        Gui.Text(new Rect(r.x + 50, r.yMax - 118, 90, 42), Gui.Num(cost, "#,0"), 25, E.Get(Currency.Gold) < cost ? Gui.Dd1Health : CampaignPanelSkin.Brass, TextAnchor.MiddleLeft, heading: true);
        if (why != null) Gui.Text(new Rect(r.x + 134, r.yMax - 118, r.width - 140, 42), why, 18, Gui.Dd1Health, TextAnchor.MiddleLeft);
        if (!ExpeditionSkin.Button(new Rect(r.x + 8, r.yMax - 68, r.width - 16, 58), "Follow this path", why == null, 26)
            || !hamlet.TrainPath(hero.Id, catalog, _previewPath, S.Save.Expedition != null)) return;
        Dd1Audio.Play("/town/trainer_purchase_skill");
        Gui.Announce($"{hero.Name}: {HeroPathBridge.Name(hero.ClassId, hero.PathId)}");
        S.Persist();
    }

    /// <summary>The changed skills in a row, and one of them side by side: as the hero has it, and on the chosen path.</summary>
    private void PathSkills(HeroRecord hero, List<HeroSkills.Skill> changed, string current, Rect r)
    {
        if (_previewPath == current || changed.Count == 0)
        {
            Gui.Text(new Rect(r.x + 14, r.y + 10, r.width - 28, 60), _previewPath == current ? "Choose another path to see what it changes. Whatever a hero has learned and mastered stays theirs on every path."
                : "This path changes no skill, only the hero.", 19, Gui.Dd1Class);
            return;
        }
        if (changed.All(s => s.Id != _previewSkill)) _previewSkill = changed[0].Id;
        for (int i = 0; i < changed.Count; i++)
        {
            var icon = new Rect(r.x + i * 62, r.y, 54, 54);
            bool shown = changed[i].Id == _previewSkill;
            if (changed[i].Icon != null) Art.DrawSprite(new Rect(icon.x + 3, icon.y + 3, 48, 48), HeroPathBridge.Icon(hero, changed[i]));
            Outline(icon, shown ? CampaignPanelSkin.Brass : new Color(.36f, .34f, .3f), shown ? 2f : 1f);
            if (icon.Contains(Event.current.mousePosition)) _previewSkill = changed[i].Id;
        }
        Gui.Text(new Rect(r.x + changed.Count * 62 + 10, r.y, r.width - changed.Count * 62 - 10, 54), HeroSkills.Name(_previewSkill) + (HeroPathBridge.IsMastered(hero, _previewSkill) ? " +" : ""),
            25, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
        for (int side = 0; side < 2; side++)
        {
            var half = new Rect(r.x + side * 318, r.y + 68, 310, r.height - 68);
            Gui.Fill(half, new Color(0, 0, 0, .45f));
            Gui.Text(new Rect(half.x + 14, half.y + 10, half.width - 24, 28), HeroPathBridge.Name(hero.ClassId, side == 0 ? current : _previewPath) + (side == 0 ? ", now" : ""), 20,
                side == 0 ? Gui.Dd1Class : CampaignPanelSkin.Brass, TextAnchor.MiddleLeft, heading: true);
            string id = side == 0 ? HeroPathBridge.SkillId(hero, _previewSkill) : HeroPathBridge.SkillId(hero, _previewSkill, _previewPath, preview: true);
            Gui.Text(new Rect(half.x + 14, half.y + 44, half.width - 24, half.height - 54), HeroPathBridge.SkillDescription(id), 17, Gui.Dd1Text);
        }
    }

    private static void Outline(Rect r, Color colour, float thick)
    {
        Gui.Fill(new Rect(r.x, r.y, r.width, thick), colour);
        Gui.Fill(new Rect(r.x, r.yMax - thick, r.width, thick), colour);
        Gui.Fill(new Rect(r.x, r.y, thick, r.height), colour);
        Gui.Fill(new Rect(r.xMax - thick, r.y, thick, r.height), colour);
    }
}
