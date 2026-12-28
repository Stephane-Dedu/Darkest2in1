using System.Linq;
using DarkestDungeon3.Core.Dungeon;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class SceneSolidsTests
{
    // A wall at z = 5 from (-1, 0) to (1, 2), a second one behind it, and a floor.
    private static SceneSolids Room() => new(new[]
    {
        (new float[] { -1, 0, 5, 1, 0, 5, 1, 2, 5, -1, 2, 5 }, new[] { 0, 1, 2, 0, 2, 3 }),
        (new float[] { -9, 0, 9, 9, 0, 9, 9, 9, 9, -9, 9, 9 }, new[] { 0, 2, 1, 0, 3, 2 }),
        (new float[] { -9, 0, 0, 9, 0, 0, 9, 0, 9, -9, 0, 9 }, new[] { 0, 1, 2, 0, 2, 3 }),
    });

    [Fact]
    public void ALineEndsAtTheNearestSolidThing()
    {
        var near = Room().Meets(0f, 1f, 0f, (0f, 0f, 1f), 100f);
        Assert.NotNull(near);
        Assert.Equal(5f, near.Value.Far, 4);
        Assert.Equal(-1f, near.Value.Z, 4);              // it looks at whoever comes, however its triangles run
        Assert.False(near.Value.Lies);
        var past = Room().Meets(3f, 1f, 0f, (0f, 0f, 1f), 100f);
        Assert.Equal(9f, past.Value.Far, 4);
        Assert.Equal(-1f, past.Value.Z, 4);
    }

    [Fact]
    public void ManyTrianglesGiveWhatEachOfThemWould()
    {
        // A crumpled sheet of 2,000 triangles, once in one part and once cut into parts of one triangle each.
        var dice = new System.Random(4);
        var points = new float[26 * 41 * 3];
        for (int i = 0; i < points.Length / 3; i++)
            (points[i * 3], points[i * 3 + 1], points[i * 3 + 2]) = (i % 26 * .4f, i / 26 * .25f, 6f + (float)dice.NextDouble());
        var triangles = new System.Collections.Generic.List<int>();
        for (int y = 0; y < 40; y++)
            for (int x = 0; x < 25; x++)
            {
                int a = y * 26 + x;
                triangles.AddRange(new[] { a, a + 1, a + 26, a + 1, a + 27, a + 26 });
            }
        var whole = new SceneSolids(new[] { (points, triangles.ToArray()) });
        var single = new SceneSolids(System.Linq.Enumerable.Range(0, triangles.Count / 3).Select(i => (points, triangles.GetRange(i * 3, 3).ToArray())).ToArray());
        int met = 0;
        for (int i = 0; i < 300; i++)
        {
            (float, float, float) way = ((float)dice.NextDouble() - .5f, (float)dice.NextDouble() - .5f, 1f);
            var one = whole.Meets(5f, 5f, 0f, way, 50f);
            var other = single.Meets(5f, 5f, 0f, way, 50f);
            Assert.Equal(other?.Far, one?.Far);
            if (one != null) met++;
        }
        Assert.InRange(met, 200, 300);
    }

    [Fact]
    public void AFloorLiesAndTheSkyIsEmpty()
    {
        var floor = Room().Meets(4f, 1f, 1f, (0f, -1f, 1f), 100f);
        Assert.True(floor.Value.Lies);
        Assert.Equal(1f, floor.Value.Y, 4);
        Assert.Null(Room().Meets(0f, 1f, 0f, (0f, 1f, 0f), 100f));
        Assert.Null(Room().Meets(0f, 1f, 0f, (0f, 0f, 1f), 4f));       // too far
    }
}
