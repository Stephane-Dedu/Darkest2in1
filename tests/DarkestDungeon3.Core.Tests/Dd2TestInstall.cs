using System.Reflection;

namespace DarkestDungeon3.Core.Tests;

internal static class Dd2TestInstall
{
    internal static string StreamingAssets() => StreamingAssets(
        Environment.GetEnvironmentVariable("DD3_TEST_DD2"),
        typeof(Dd2TestInstall).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(a => a.Key == "TestGameDir").Value);

    internal static string StreamingAssets(string? configured, string? buildGameDir)
    {
        string? root = string.IsNullOrWhiteSpace(configured) ? buildGameDir : configured;
        if (string.IsNullOrWhiteSpace(root)) throw new DirectoryNotFoundException("Set DD3_TEST_DD2 or build with GameDir pointing to DD2.");
        string assets = Path.GetFullPath(Path.Combine(root, "Darkest Dungeon II_Data", "StreamingAssets"));
        if (!File.Exists(Path.Combine(assets, "aa", "catalog.json")))
            throw new DirectoryNotFoundException("DD3_TEST_DD2 or GameDir must contain DD2's addressable catalog: " + assets);
        return assets;
    }
}
