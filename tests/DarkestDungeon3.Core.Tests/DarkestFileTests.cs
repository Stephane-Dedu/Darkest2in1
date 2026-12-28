using System.Linq;
using DarkestDungeon3.Core.Dd1;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class DarkestFileTests
{
    /// <summary>DD1's own files leave out a space here and there, as in "-33%.on_hit true".</summary>
    [Fact]
    public void ANumberEndsWhereTheNextKeyBegins()
    {
        var line = DarkestFile.Parse("effect: .name \"a 1.b\" .low -33% .high -33%.on_hit true .chance .5 .file fx/some.name .step 4.is_first false").Single();
        Assert.Equal("a 1.b", line.Str("name"));
        Assert.Equal(-.33f, line.Float("high"), 3);
        Assert.Equal("true", line.Str("on_hit"));
        Assert.Equal(.5f, line.Float("chance"), 3);
        Assert.Equal("fx/some.name", line.Str("file"));
        Assert.Equal(4, line.Int("step"));
        Assert.Equal("false", line.Str("is_first"));
    }
}
