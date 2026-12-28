using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// Choosing a hero's skills as DD1 does it, at the Guild and on the hero's own page: a click on a skill adds it, another takes
/// it out, and those the hero brings wear DD1's gold frame.
/// </summary>
internal static class SkillPicks
{
    private static string _refusal;
    private static float _refusedUntil;

    /// <summary>A skill's picture: in its gold frame when the hero brings it, darker when it stays home, dark under a lock when they never learned it.</summary>
    public static void Picture(Rect r, HeroRecord hero, HeroSkills.Skill skill, bool known, bool brought)
    {
        ExpeditionSkin.Slot(r);
        var colour = GUI.color;
        GUI.color = Gui.Dimmed(!known ? .35f : brought || r.Contains(Event.current.mousePosition) ? 1f : .55f);
        if (skill.Icon != null) Art.DrawSprite(r, HeroPathBridge.Icon(hero, skill)); else Gui.Fill(r, new Color(.15f, .12f, .09f));
        GUI.color = colour;
        float part = r.width / 72f;   // DD1 draws its skills 72 wide
        if (!known) { if (Dd1("lockedskill.png") is { } shut) GUI.DrawTexture(new Rect(r.center.x - 16 * part, r.center.y - 16 * part, 32 * part, 32 * part), shut); }
        else if (brought && Dd1("selected_ability.png") is { } frame) GUI.DrawTexture(new Rect(r.x - 9 * part, r.y - 9 * part, 90 * part, 90 * part), frame);
    }

    private static Texture2D Dd1(string file) => Art.Dd1("shared", "character", file);

    /// <summary>The player clicked on a skill. True when that changed what the hero brings.</summary>
    public static bool Click(HeroRecord hero, HeroSkills.Skill skill)
    {
        var pick = HeroSkills.Click(hero, skill);
        if (pick is SkillPick.Added or SkillPick.TakenOut)
        {
            _refusedUntil = 0;
            Dd1Audio.Play(pick == SkillPick.Added ? "/ui/town/character_equip" : "/ui/town/character_unequip");
            Session.Current.Persist();
            return true;
        }
        _refusal = pick switch
        {
            SkillPick.NotLearned => "Not learned yet", SkillPick.AlwaysThere => "Always comes along",
            SkillPick.LastOne => "A hero needs one skill", _ => "Take one out first",
        };
        _refusedUntil = Time.unscaledTime + 2.5f;
        Dd1Audio.Play("/ui/shared/button_invalid");
        return false;
    }

    /// <summary>How many of the skills there is room for the hero brings, or why the last click changed nothing.</summary>
    public static void Count(Rect r, List<HeroSkills.Skill> skills, int brought, TextAnchor where)
    {
        bool refused = Time.unscaledTime < _refusedUntil;
        // The Abomination has five for each of its two shapes.
        string count = skills.Any(s => s.ModeId != null) ? brought + " chosen" : $"{brought} of {HeroSkills.EquipLimit} chosen";
        Gui.Text(r, refused ? _refusal : count, 18, refused ? Gui.Dd1Health : Gui.Dd1Class, where);
    }
}
