using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Dd1;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class Dd1HeroArtTests
{
    private static readonly Dd1Install Install = Dd1TestInstall.Find();

    [Theory]
    [InlineData("abomination")]
    [InlineData("bounty_hunter")]
    [InlineData("crusader")]
    [InlineData("flagellant")]
    [InlineData("grave_robber")]
    [InlineData("hellion")]
    [InlineData("highwayman")]
    [InlineData("jester")]
    [InlineData("leper")]
    [InlineData("man_at_arms")]
    [InlineData("occultist")]
    [InlineData("plague_doctor")]
    [InlineData("vestal")]
    public void CampaignIdleDefendAndSkillPosesHaveOutfitPages(string id)
    {
        var art = Dd1HeroArt.Find(Install, id);
        Assert.NotNull(art);
        Assert.DoesNotContain("arena", art.Root);
        foreach (string animation in art.SkillAnimations.Values.Append("combat").Append("defend").Distinct())
        {
            Assert.True(art.HasAnimation(animation), id + "/" + animation);
            var atlas = SpineAtlas.Parse(File.ReadAllText(Path.Combine(art.AnimationDirectory, art.Stem(animation) + ".atlas")));
            var skeleton = SpineSkeleton.Load(Path.Combine(art.AnimationDirectory, art.Stem(animation) + ".skel"));
            var pieces = skeleton.Pose(atlas, skeleton.Animations.FirstOrDefault()?.Name, 0, true);
            Assert.NotEmpty(pieces);
            Assert.All(pieces, p => Assert.NotEmpty(p.Triangles));
        }
    }

    [Theory]
    [InlineData("../highwayman")]
    [InlineData("highwayman/A")]
    [InlineData("")]
    public void MissingOrInvalidClassNeverBorrowsUnrelatedOrArenaArt(string id) =>
        Assert.Null(Dd1HeroArt.Find(Install, id));

    [Theory]
    [InlineData("duelist")]
    [InlineData("runaway")]
    public void MissingCampaignClassesDoNotDependOnWhichDlcsAreInstalled(string id)
    {
        // The active install may legitimately contain either class. A controlled install keeps unrelated
        // campaign art and matching arena art available, so neither can hide a missing campaign class.
        string root = Path.Combine(Path.GetTempPath(), "dd3-missing-hero-" + Guid.NewGuid());
        Directory.CreateDirectory(Path.Combine(root, "scripts"));
        Directory.CreateDirectory(Path.Combine(root, "dungeons"));
        File.WriteAllText(Path.Combine(root, "scripts", "map_generator.darkest"), "");
        try
        {
            LookupArt(Path.Combine(root, "heroes", "highwayman"), "highwayman");
            LookupArt(Path.Combine(root, "dlc", "fixture_arena", "heroes", id), id);
            var fixture = Dd1Install.Find(root);
            Assert.NotNull(Dd1HeroArt.Find(fixture, "highwayman"));
            Assert.Null(Dd1HeroArt.Find(fixture, id));
        }
        finally { Directory.Delete(root, true); }
    }

    private static void LookupArt(string root, string id)
    {
        // Lookup tests require names and atlas pages, not raster/skeleton decoding or game assets.
        string anim = Path.Combine(root, "anim"), outfit = Path.Combine(root, id + "_A", "anim");
        Directory.CreateDirectory(anim);
        Directory.CreateDirectory(outfit);
        File.WriteAllText(Path.Combine(root, id + ".art.darkest"), "");
        File.WriteAllText(Path.Combine(outfit, "page.asset"), "lookup marker");
        foreach (string pose in new[] { "combat", "defend" })
        {
            File.WriteAllText(Path.Combine(anim, id + ".sprite." + pose + ".skel"), "");
            File.WriteAllText(Path.Combine(anim, id + ".sprite." + pose + ".atlas"), "page.asset\nsize: 1, 1\n");
        }
    }

    [Theory]
    [InlineData("hwm_wicked_slice", "attack_slice")]
    [InlineData("hwm_wicked_slice_u", "attack_slice")]
    [InlineData("hwm_pistol_shot_u_p1", "attack_pistol")]
    [InlineData("hwm_duelist_advance", "attack_lunge")]
    [InlineData("hwm_double_tap", "combat")]
    [InlineData("hwm_fakewicked_slice", "combat")]
    public void SharedDd2SkillUsesOnlyItsDd1Pose(string skill, string animation) =>
        Assert.Equal(animation, Dd1HeroArt.Find(Install, "highwayman").AnimationFor(skill));
}
