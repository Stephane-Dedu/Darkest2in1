using DarkestDungeon3.Core.Expedition;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class FightMemoryTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(-300, false)]       // something was freed since
    [InlineData(599, false)]
    [InlineData(601, true)]
    public void TheCleanUpWaitsUntilTheGameHasGrown(int megabytes, bool needed)
    {
        const long after = 3L << 30;
        Assert.Equal(needed, FightMemory.NeedsCleanUp(after + ((long)megabytes << 20), after));
    }
}
