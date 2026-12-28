using System;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class LoadingPicturesTests
{
    [Fact]
    public void A_quest_keeps_its_picture_and_the_next_one_gets_another()
    {
        var pictures = new LoadingPictures();
        int last = -1;
        for (int seed = -40; seed < 40; seed++)
        {
            int number = pictures.Pick("dd2_city", seed, 3);
            Assert.InRange(number, 0, 2);
            Assert.NotEqual(last, number);
            Assert.Equal(number, pictures.Pick("dd2_city", seed, 3));
            last = number;
        }
    }

    [Fact]
    public void All_pictures_get_their_turn()
    {
        var pictures = new LoadingPictures();
        var seen = Enumerable.Range(1000, 60).Select(seed => pictures.Pick("dd2_farm", seed, 4)).ToList();
        Assert.Equal(4, seen.Distinct().Count());
        Assert.All(seen.GroupBy(n => n), group => Assert.True(group.Count() > 6));
        Assert.Equal(0, pictures.Pick("dd2_coast", 7, 1));
        Assert.Equal(0, pictures.Pick("dd2_coast", 8, 1));
    }

    [Fact]
    public void Counts_what_a_region_has()
    {
        string packs = Path.Combine(Path.GetTempPath(), "dd3-loading-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(packs, LoadingPictures.Folder));
        try
        {
            var pictures = new LoadingPictures();
            Assert.Null(pictures.For(packs, "dd2_city", 5));
            File.WriteAllText(Path.Combine(packs, LoadingPictures.Folder, "dd2_city-0.dd3t"), "a picture");
            Assert.EndsWith("dd2_city-0.dd3t", pictures.For(packs, "dd2_city", 5));
            Assert.Null(pictures.For(packs, "dd2_farm", 5));
            Assert.Null(pictures.For(null, "dd2_city", 5));
            Assert.Null(pictures.For(packs, "../dd2_city", 5));
        }
        finally { Directory.Delete(packs, true); }
    }
}
