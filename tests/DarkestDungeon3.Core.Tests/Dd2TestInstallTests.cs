namespace DarkestDungeon3.Core.Tests;

public class Dd2TestInstallTests
{
    [Fact]
    public void AnExplicitInstallWinsAndAnInvalidOverrideDoesNotFallBack()
    {
        string root = Path.Combine(Path.GetTempPath(), "dd3-dd2-catalog-" + Guid.NewGuid());
        string assets = Path.Combine(root, "Darkest Dungeon II_Data", "StreamingAssets");
        Directory.CreateDirectory(Path.Combine(assets, "aa"));
        File.WriteAllText(Path.Combine(assets, "aa", "catalog.json"), "{}");
        try
        {
            Assert.Equal(Path.GetFullPath(assets), Dd2TestInstall.StreamingAssets(root, "missing-build-install"));
            Assert.Equal(Path.GetFullPath(assets), Dd2TestInstall.StreamingAssets(null, root));
            Assert.Throws<DirectoryNotFoundException>(() => Dd2TestInstall.StreamingAssets(Path.Combine(root, "missing"), root));
        }
        finally { Directory.Delete(root, true); }
    }
}
