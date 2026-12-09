namespace Markwardt.ControlScript.Tests;

public sealed class StubParameterTests
{
    [Fact]
    public void FlagsDefaultToFalse()
    {
        StubParameter parameter = new() { Name = "a" };

        Assert.False(parameter.IsRest);
        Assert.False(parameter.IsCollector);
        Assert.Equal("a", parameter.Name);
    }

    [Fact]
    public void RecordsCompareByValue()
        => Assert.Equal(new StubParameter { Name = "a", IsRest = true }, new StubParameter { Name = "a", IsRest = true });
}
