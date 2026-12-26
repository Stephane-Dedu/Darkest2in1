using DarkestDungeon3.Core.Campaign.Town;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class PartyNamesTests
{
    private static readonly PartyNames Names = PartyNames.Load(Dd1TestInstall.Find());

    [Fact]
    public void TheUsualSuspectsAreKnownInAnyOrder()
    {
        Assert.InRange(Names.Count, 383, 500);
        Assert.Equal("0", Names.Of(new[] { "vestal", "plague_doctor", "highwayman", "crusader" }));
        Assert.NotNull(Names.Of(new[] { "crusader", "highwayman", "plague_doctor", "vestal" }));
    }

    [Fact]
    public void TheDlcsClassesHaveTheirNamesToo() =>
        Assert.NotNull(Names.Of(new[] { "houndmaster", "highwayman", "flagellant", "hellion" }));

    [Fact]
    public void NotEveryPartyHasAName()
    {
        Assert.Null(Names.Of(new[] { "runaway", "duelist", "highwayman", "crusader" }));
        Assert.Null(Names.Of(new[] { "vestal", "plague_doctor", "highwayman" }));
        Assert.Null(Names.Of(new string[0]));
    }
}
