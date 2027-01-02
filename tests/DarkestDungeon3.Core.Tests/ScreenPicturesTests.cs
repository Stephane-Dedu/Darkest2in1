using DarkestDungeon3.Core.Dd1;

namespace DarkestDungeon3.Core.Tests;

public class ScreenPicturesTests
{
    private static string[] Names(IEnumerable<string> paths) => paths.Select(Path.GetFileName).ToArray()!;

    /// <summary>The quest's crest is a picture of 3780 by 1979 dots: read when the quest is done, it stopped the game for 75 ms.</summary>
    [Fact]
    public void What_comes_in_the_middle_of_an_expedition_is_read_ahead()
    {
        var dd1 = Dd1TestInstall.Find();
        var trinkets = Dd1Trinkets.Load(dd1);
        var paths = ScreenPictures.Expedition(dd1, new[] { ("vestal", 1, 2) }, new[] { "encourage" }, trinkets.All.Select(trinket => trinket.Id)).ToArray();
        Assert.All(paths, path => Assert.True(File.Exists(path), path));
        Assert.Equal(paths.Length, paths.Distinct().Count());
        Assert.Subset(Names(paths).ToHashSet(), new HashSet<string>
        {
            "quest_complete_crest.sprite.png", "quest_complete_seal.sprite.png", "torch_flame.sprite.png", "torch.sprite.png", "torch_sparks.sprite.png",
            "raid_results_loot_glow.sprite.png", "quest_log_glow.png", "rarity_common.png", "rarity_trophy.png", "inv_journal_page.png",
            "resolve_level_bar_number_background_lvl1.png", "loading_screen.town_visit.png", "eqp_weapon_1.png", "camp_skill_encourage.png",
            "confirm_dialog.background.png",
        });
        Assert.Equal(trinkets.Count, Names(paths).Count(name => name.StartsWith("inv_trinket+")));   // nobody knows what will lie in the next scroll
    }

    [Fact]
    public void The_Hamlets_list_holds_what_its_windows_show()
    {
        var paths = ScreenPictures.Hamlet(Dd1TestInstall.Find(), trinkets: new[] { "sun_ring" }).ToArray();
        Assert.All(paths, path => Assert.True(File.Exists(path), path));
        Assert.Equal(paths.Length, paths.Distinct().Count());
        Assert.Subset(Names(paths).ToHashSet(), new HashSet<string>
        {
            "inv_trinket+sun_ring.png", "rarity_rare.png", "week_title_bar.png", "menu.check_mark.png", "stress_pip_full.png", "torch_load.sprite.png",
            "loading_screen.tipoverlay.png", "confirm_dialog.background.png", "inv_gold+_3.png", "inv_heirloom+crest.png",
        });
    }

    [Fact]
    public void Recruits_of_an_expansion_have_their_camping_skills_there()
    {
        var dd1 = Dd1TestInstall.Find();
        if (dd1.Expansions.Count == 0) return;
        Assert.Subset(Names(ScreenPictures.Hamlet(dd1)).ToHashSet(), new HashSet<string> { "camp_skill_kindle.png", "camp_skill_encourage.png", "rarity_shieldbreaker.png" });
    }
}
