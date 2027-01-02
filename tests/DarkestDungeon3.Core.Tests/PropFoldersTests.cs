using DarkestDungeon3.Core.Expedition;

namespace DarkestDungeon3.Core.Tests;

/// <summary>DD1 keeps the picture of a trap or an obstacle where its table says, which is not always a folder of its own name.</summary>
public class PropFoldersTests
{
    [Fact]
    public void Every_obstacle_has_its_picture_where_the_table_says()
    {
        var dd1 = Dd1TestInstall.Find();
        var obstacles = ObstacleLibrary.Load(dd1);
        Assert.Equal("props/shared/obstacles/ancestor_ghost", obstacles.Get("ancestor").Folder);
        Assert.All(obstacles.Ids, id => Assert.True(File.Exists(Path.Combine(dd1.PathOf(obstacles.Get(id).Folder.Split('/')), obstacles.Get(id).Stem + ".skel")), id));
    }

    [Theory]
    [InlineData("spikes", "spikes")]
    [InlineData("spikes_ambush", "spikes")]
    [InlineData("poison_cloud", "poison_cloud")]
    [InlineData("blade_wheel", "blade_wheel")]
    [InlineData("lurker", "lurker")]
    public void Every_trap_has_its_picture_where_the_table_says(string trap, string folder)
    {
        var dd1 = Dd1TestInstall.Find();
        Assert.Equal("props/shared/traps/" + folder, TrapLibrary.Load(dd1).FolderOf(trap));
        Assert.True(File.Exists(dd1.PathOf("props", "shared", "traps", folder, folder + ".skel")));
    }

    [Fact]
    public void What_DD1_does_not_know_has_no_picture() => Assert.Null(TrapLibrary.Load(Dd1TestInstall.Find()).FolderOf("nothing"));
}
