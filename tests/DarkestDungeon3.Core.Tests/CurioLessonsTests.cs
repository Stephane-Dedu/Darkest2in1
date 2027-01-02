using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Expedition;

namespace DarkestDungeon3.Core.Tests;

/// <summary>The signs that remind the player what an item did to a curio.</summary>
public class CurioLessonsTests
{
    [Fact]
    public void AnItemIsAQuestionUntilItIsTried()
    {
        var estate = new Estate();
        Assert.Equal(CurioLessons.Untried, CurioLessons.Sign(estate, "troubling_effigy", "holy_water"));
        Assert.True(CurioLessons.Learn(estate, "troubling_effigy", "holy_water", "quirk_pos"));
        Assert.False(CurioLessons.Learn(estate, "troubling_effigy", "holy_water", "quirk_pos"));
        Assert.True(CurioLessons.Learn(estate, "troubling_effigy", "torch", null));
        Assert.Equal("quirk_pos", CurioLessons.Sign(estate, "troubling_effigy", "holy_water"));
        Assert.Equal(CurioLessons.Nothing, CurioLessons.Sign(estate, "troubling_effigy", "torch"));
        Assert.Equal(CurioLessons.Untried, CurioLessons.Sign(estate, "confession_booth", "holy_water"));
    }

    [Fact]
    public void EveryItemThatDoesSomethingHasItsSign()
    {
        var install = Dd1TestInstall.Find();
        var library = CurioLibrary.Load(install, includeDlc: true);
        var items = library.Curios.Values.SelectMany(c => c.Items.Select(i => (Curio: c.Id, i.Item, i.Sign))).ToList();
        Assert.True(items.Count > 40, items.Count.ToString());
        foreach (var (curio, item, sign) in items)
            Assert.True(File.Exists(install.PathOf("panels", "icons_curio_tracker", sign + ".curio_tracker.png")), $"{curio} {item}: {sign}");
        foreach (string sign in new[] { CurioLessons.Untried, CurioLessons.Nothing })
            Assert.True(File.Exists(install.PathOf("panels", "icons_curio_tracker", sign + ".curio_tracker.png")), sign);

        var curios = CrawlContent.Load(install).Curios;
        Assert.Equal("quirk_pos", curios.SignOf("troubling_effigy", "holy_water"));
        Assert.Null(curios.SignOf("troubling_effigy", "torch"));
    }
}
