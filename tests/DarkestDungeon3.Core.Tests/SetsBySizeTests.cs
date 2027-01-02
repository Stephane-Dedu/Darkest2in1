using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class SetsBySizeTests
{
    [Fact]
    public void EverySizeHasASetOfItsOwnAndKeepsIt()
    {
        var sets = new SetsBySize<object>(20);
        int made = 0;
        object Make() { made++; return new object(); }

        var behind = sets.Of(3200, 1200, 1, 0, Make);
        var heroes = sets.Of(1920, 720, 1, 0, Make);
        Assert.NotSame(behind, heroes);
        for (int i = 1; i < 30; i++)
        {
            Assert.Same(behind, sets.Of(3200, 1200, 1, i, Make));
            Assert.Same(heroes, sets.Of(1920, 720, 1, i, Make));
        }
        Assert.Equal(2, made);
        Assert.NotSame(behind, sets.Of(3200, 1200, 2, 30, Make));         // the same size in other colours
        Assert.Equal(3, sets.Count);
    }

    [Fact]
    public void ASetNobodyAsksForIsGivenAwayOnce()
    {
        var sets = new SetsBySize<object>(20);
        var heroes = sets.Of(1920, 720, 1, 0, () => new object());
        var behind = sets.Of(3200, 1200, 1, 15, () => new object());

        Assert.Null(sets.Forgotten(20));
        Assert.Same(heroes, sets.Forgotten(21));
        Assert.Null(sets.Forgotten(21));
        Assert.Same(behind, sets.Of(3200, 1200, 1, 30, () => new object()));
        Assert.Null(sets.Forgotten(50));
        Assert.Same(behind, sets.Forgotten(50.5));
        Assert.Equal(0, sets.Count);
    }
}
