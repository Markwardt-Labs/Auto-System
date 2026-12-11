namespace Markwardt.ControlScript.Tests;

public sealed class RangeCounterTests
{
    private List<long> Count(RangeValue range)
    {
        RangeCounter counter = new(range);
        List<long> seen = [];
        while (counter.MoveNext())
        {
            seen.Add(counter.Current.Integer);
        }

        return seen;
    }

    [Fact]
    public void AnExclusiveRangeStopsBeforeItsEnd()
        => Assert.Equal([0L, 1L, 2L], Count(new RangeValue(0, 3, false)));

    [Fact]
    public void AnInclusiveRangeIncludesItsEnd()
        => Assert.Equal([1L, 2L, 3L], Count(new RangeValue(1, 3, true)));

    [Fact]
    public void ARangeWithANegativeStepCountsDown()
        => Assert.Equal([10L, 7L, 4L, 1L], Count(new RangeValue(10, 0, false, -3)));

    [Fact]
    public void AnEmptyRangeHasNoItems()
    {
        Assert.Empty(Count(new RangeValue(5, 5, false)));
        Assert.Empty(Count(new RangeValue(5, 0, false)));
    }

    [Fact]
    public void ItKeepsTheSameItemsAsTheRange()
    {
        RangeValue range = new(-4, 9, true, 3);

        Assert.Equal(range.Values().ToList(), Count(range));
    }
}
