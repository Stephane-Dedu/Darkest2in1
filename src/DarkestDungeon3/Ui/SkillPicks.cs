using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Expedition;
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
    private static bool _camping;   // which of the page's two lists the refusal is about

    /// <summary>A skill's picture: in its gold frame when the hero brings it, darker when it stays home, dark under a lock when they never learned it.</summary>
    public static void Picture(Rect r, HeroRecord hero, HeroSkills.Skill skill, bool known, bool brought)
    {
        ExpeditionSkin.Slot(r);
        var colour = GUI.color;
        GUI.color = Gui.Dimmed(!known ? .35f : brought || r.Contains(Event.current.mousePosition) ? 1f : .55f);
        if (skill.Icon != null) Art.DrawSprite(r, HeroPathBridge.Icon(hero, skill)); else Gui.Fill(r, new Color(.15f, .12f, .09f));
        GUI.color = colour;
        Marks(r, known, brought);
    }

    /// <summary>A camping skill's picture, framed and darkened in the same way.</summary>
    public static void CampPicture(Rect r, string id, bool known, bool brought)
    {
        ExpeditionSkin.Slot(r);
        var colour = GUI.color;
        GUI.color = Gui.Dimmed(!known ? .35f : brought || r.Contains(Event.current.mousePosition) ? 1f : .55f);
        if (Art.Dd1("raid", "camping", "skill_icons", $"camp_skill_{id}.png") is { } picture) GUI.DrawTexture(r, picture);
        else Gui.Fill(r, new Color(.15f, .12f, .09f));
        GUI.color = colour;
        Marks(r, known, brought);
    }

    private static void Marks(Rect r, bool known, bool brought)
    {
        float part = r.width / 72f;   // DD1 draws its skills 72 wide
        if (!known) { if (Dd1("lockedskill.png") is { } shut) GUI.DrawTexture(new Rect(r.center.x - 16 * part, r.center.y - 16 * part, 32 * part, 32 * part), shut); }
        else if (brought && Dd1("selected_ability.png") is { } frame) GUI.DrawTexture(new Rect(r.x - 9 * part, r.y - 9 * part, 90 * part, 90 * part), frame);
    }

    private static Texture2D Dd1(string file) => Art.Dd1("shared", "character", file);

    /// <summary>The player clicked on a skill. True when that changed what the hero brings.</summary>
    public static bool Click(HeroRecord hero, HeroSkills.Skill skill) => Done(HeroSkills.Click(hero, skill), camping: false);

    /// <summary>The same for a camping skill.</summary>
    public static bool Click(HeroRecord hero, CampSkill skill) => Done(CampingKit.Click(hero, skill.Id), camping: true);

    private static bool Done(SkillPick pick, bool camping)
    {
        _camping = camping;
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
    public static void Count(Rect r, List<HeroSkills.Skill> skills, int brought, TextAnchor where) =>
        // The Abomination has five for each of its two shapes.
        Count(r, skills.Any(s => s.ModeId != null) ? brought + " chosen" : $"{brought} of {HeroSkills.EquipLimit} chosen", where, camping: false);

    public static void CampCount(Rect r, HeroRecord hero, TextAnchor where) =>
        Count(r, $"{CampingKit.Brought(hero).Count} of {CampingKit.Room} chosen", where, camping: true);

    private static void Count(Rect r, string count, TextAnchor where, bool camping)
    {
        bool refused = Time.unscaledTime < _refusedUntil && _camping == camping;
        Gui.Text(r, refused ? _refusal : count, 18, refused ? Gui.Dd1Health : Gui.Dd1Class, where);
    }
}
