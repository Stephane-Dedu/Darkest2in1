using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DarkestDungeon3.Core.Dd1;

public static class ScreenPictures
{
    private const long MaxBytes = 1228800L;

    private static readonly string[] Services = { "stage_coach", "tavern", "abbey", "sanitarium", "blacksmith", "guild",
        "camping_trainer", "nomad_wagon", "graveyard", "statue" };

    /// <summary>What the town's first page is drawn from: read while DD2's main menu is still up.</summary>
    public static IEnumerable<string> FirstPage(Dd1Install dd1) => new[]
    {
        "campaign/town/town_bg.png",
        "campaign/town/estate_title/estate_nameplate.png",
        "shared/estate/currency.gold.large_icon.png",
        "shared/estate/currency.bust.icon.png",
        "shared/estate/currency.portrait.icon.png",
        "shared/estate/currency.deed.icon.png",
        "shared/estate/currency.crest.icon.png",
        "campaign/town/heirloom_exchange/he_icon_idle.png",
        "campaign/town/realm_inventory/realm_inventory.icon.png",
        "campaign/town/activity_log/activity_log.icon.png",
        "campaign/town/embark_party/embark_party.background.png",
        "campaign/town/town_event/town_event.icon.png",
    }.Select(relative => dd1.PathOf(relative.Split('/')));

    public static IEnumerable<string> Hamlet(Dd1Install dd1, string townEvent = null, IEnumerable<string> trinkets = null,
        IEnumerable<string> classes = null)
    {
        var frame = new[] { "estate_title", "roster", "embark_party", "heirloom_exchange", "building_navigation",
            "estate_summary" }.Select(folder => "campaign/town/" + folder).Concat(new[] { "shared/estate" });
        var panels = new[] { "campaign/town/hero_slot", "campaign/town/buildings", "campaign/town/buildings/upgrade",
            "campaign/town/buildings/hero_action" }.Concat(Services.Select(service => "campaign/town/buildings/" + service))
            .Concat(new[] { "shared/progression", "shared/character", "campaign/town/activity_log",
            "campaign/town/realm_inventory", "campaign/town/quest_select", "campaign/town/provision" });
        var news = (townEvent == null ? Enumerable.Empty<string>()
            : new string[] { "background", "character", "tone_frame_good", "tone_frame_neutral", "tone_frame_bad",
            "image_" + townEvent }.Select(part => "town_event." + part));
        return frame.SelectMany(folder => In(dd1, folder)).Concat(Known(dd1, "campaign/town/town_event", news))
            .Concat(panels.SelectMany(folder => In(dd1, folder)))
            .Concat(Known(dd1, "panels/icons_equip/trinket", (trinkets ?? Enumerable.Empty<string>()).Distinct()
            .Select(id => "inv_trinket+" + id)))
            .Concat(new[] { "provision", "supply" }.SelectMany(kind => In(dd1, "panels/icons_equip/" + kind)))
            .Concat((classes ?? Enumerable.Empty<string>()).Where(hero => hero != null).Distinct()
            .SelectMany(hero => In(dd1, "heroes/" + hero + "/icons_equip"))).Concat(In(dd1, "raid/camping/skill_icons"));
    }

    public static IEnumerable<string> Expedition(Dd1Install dd1,
        IEnumerable<(string Class, int Weapon, int Armour)> party = null, IEnumerable<string> campSkills = null) =>
        Known(dd1, "panels", new[] { "panel_transition", "side_decor", "panel_banner", "panel_hero", "panel_map",
            "panel_inventory", "retreat_button", "quest_return_to_hamlet" })
            .Concat(Known(dd1, "overlays", new[] { "quest_log", "torch", "charactershadow_med", "selected_1", "target_h_1",
            "stress_pip_empty", "stress_pip_full", "stress_pip_full_overstressed", "announcement_frame",
            "announcement_rest", "tray_deathsdoor", "tray_bleed", "tray_poison", "tray_buff", "tray_debuff",
            "tray_afflicted", "tray_virtued" })).Concat(In(dd1, "panels/icons_map"))
            .Concat((party ?? Enumerable.Empty<(string, int, int)>()).Where(hero => hero.Class != null)
            .SelectMany(hero => Known(dd1, "heroes/" + hero.Class + "/icons_equip",
            new string[] { "eqp_weapon_" + Rank(hero.Weapon), "eqp_armour_" + Rank(hero.Armour) })))
            .Concat(new[] { "provision", "supply", "gold", "heirloom", "gem",
            "quest_item" }.SelectMany(kind => In(dd1, "panels/icons_equip/" + kind))).Concat(In(dd1, "scrolls"))
            .Concat(Known(dd1, "raid/camping/skill_icons", (campSkills ?? Enumerable.Empty<string>()).Distinct()
            .Select(id => "camp_skill_" + id))).Concat(In(dd1, "raid_results"));

    private static int Rank(int rank) => Math.Max(0, Math.Min(4, rank));

    private static IEnumerable<string> Known(Dd1Install dd1, string folder, IEnumerable<string> names)
    {
        string path = dd1.PathOf(folder.Split('/'));
        return names.Select(name => Path.Combine(path, name + ".png")).Where(File.Exists);
    }

    private static IEnumerable<string> In(Dd1Install dd1, string folder)
    {
        string path = dd1.PathOf(folder.Split('/'));
        if (!Directory.Exists(path)) return Enumerable.Empty<string>();
        return Directory.GetFiles(path, "*.png").Where(file => 
        {
            string fileName = Path.GetFileName(file);
            return fileName.IndexOf(".dd.", StringComparison.Ordinal) < 0
                && !fileName.StartsWith("dueling_grounds", StringComparison.Ordinal)
                && new FileInfo(file).Length <= MaxBytes;
        }).OrderBy(file => file.IndexOf(".character", StringComparison.Ordinal) < 0).ThenBy(file => file, StringComparer.Ordinal);
    }
}
