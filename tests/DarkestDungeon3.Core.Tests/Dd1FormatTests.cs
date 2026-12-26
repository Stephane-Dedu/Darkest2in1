using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class Dd1FormatTests
{
    [Fact]
    public void FillsDd1sSentences()
    {
        Assert.Equal("Eat 4 food, regain 5% health", Dd1Format.Fill("Eat %.0f food, regain %d%% health", 4, 5f));
        Assert.Equal("Eat nothing, take 20% damage plus stress damage", Dd1Format.Fill("Eat nothing, take %d%% damage plus stress damage", 0.2f * 100f));
        Assert.Equal("+15% Trap Disarm Chance", Dd1Format.Fill("%+d%% {colour_start|trap}Trap{colour_end} Disarm Chance", 15));
        Assert.Equal("Raise a Vestal to 3", Dd1Format.Fill("Raise a %s to %d", "Vestal", 3));
    }

    [Fact]
    public void MissingValuesLeaveNoMarksBehind()
    {
        Assert.Null(Dd1Format.Fill(null, 1));
        Assert.Equal("Eat  food", Dd1Format.Fill("Eat %.0f food"));
    }
}
