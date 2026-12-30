using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Dd2;
using Xunit;

namespace DarkestDungeon3.Ui.Tests;

public class WitchModelTests
{
    [Fact]
    public void OverlayWindsUpAndLandsWithTheTargetEffect()
    {
        Assert.Equal(("ready_special", 55f), WitchModel.Cast(55f, 55.25f, .35f));
        var cast = WitchModel.Cast(55f, 55.3f, .35f);
        Assert.Equal("special", cast.Action);
        Assert.Equal(55.35f, cast.Since + BossLife.Lands, 4);
        Assert.Equal(cast, WitchModel.Cast(55f, 55.7f, .35f));
    }

    [Fact]
    public void NormalBattleKeepsItsBodyUntilBothPrivateFilesExist()
    {
        var temp = Directory.CreateTempSubdirectory("witch-");
        try
        {
            Assert.False(WitchModel.Installed(null));
            Assert.False(WitchModel.Installed(temp.FullName));
            var folder = temp.CreateSubdirectory("cultist_witch");
            string mesh = Path.Combine(folder.FullName, "witch.bin");
            File.WriteAllBytes(mesh, []);
            Assert.False(WitchModel.Installed(temp.FullName));
            File.WriteAllBytes(Path.Combine(folder.FullName, "witch.png"), []);
            Assert.True(WitchModel.Installed(temp.FullName));
            File.Delete(mesh);
            Assert.False(WitchModel.Installed(temp.FullName));
        }
        finally { temp.Delete(true); }
    }

    [Theory]
    [InlineData("incantation", true)]
    [InlineData("move", true)]
    [InlineData("stress_cloud", false)]
    [InlineData("push_target", false)]
    [InlineData("pull_target", false)]
    public void OnlyCasterEffectsCanHideTheDrawing(string fx, bool expected)
    {
        Assert.Equal(expected, WitchModel.CasterEffect("cultist_witch", fx));
        Assert.False(WitchModel.CasterEffect("hag", fx));
    }

    [Fact]
    public void LiveMeshKeepsTheAuraAndStressHalo()
    {
        var names = new[] { "attack_ranged", "aura", "rim_light", "stress_halo" };
        var pieces = names.Select(name => new SpineSkeleton.Piece { Slot = name }).ToList();
        WitchModel.RemoveBody(pieces);
        Assert.Equal(new[] { "aura", "stress_halo" }, pieces.Select(p => p.Slot));
    }
}
