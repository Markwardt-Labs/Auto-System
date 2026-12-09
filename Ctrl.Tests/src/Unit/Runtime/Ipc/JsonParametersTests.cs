namespace Markwardt.ControlScript.Tests;

public sealed class JsonParametersTests
{
    [Fact]
    public void ReadsRequiredString()
        => Assert.Equal("v", new JsonObject { ["a"] = "v" }.RequiredString("a"));

    [Fact]
    public void MissingRequiredStringIsInvalidParams()
    {
        IpcException failure = Assert.Throws<IpcException>(() => new JsonObject().RequiredString("a"));

        Assert.Equal(IpcErrorCode.InvalidParams, failure.Code);
        Assert.Contains("'a'", failure.Message);
    }

    [Fact]
    public void NullRequiredStringIsInvalidParams()
        => Assert.Throws<IpcException>(() => new JsonObject { ["a"] = null }.RequiredString("a"));

    [Fact]
    public void WrongTypeStringIsInvalidParams()
        => Assert.Throws<IpcException>(() => new JsonObject { ["a"] = 5 }.OptionalString("a"));

    [Fact]
    public void OptionalStringMayBeAbsent()
        => Assert.Null(new JsonObject().OptionalString("a"));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReadsFlags(bool value)
        => Assert.Equal(value, new JsonObject { ["a"] = value }.Flag("a"));

    [Fact]
    public void AbsentFlagIsFalse()
    {
        Assert.False(new JsonObject().Flag("a"));
        Assert.False(new JsonObject { ["a"] = null }.Flag("a"));
    }

    [Fact]
    public void WrongTypeFlagIsInvalidParams()
        => Assert.Throws<IpcException>(() => new JsonObject { ["a"] = "yes" }.Flag("a"));

    [Fact]
    public void ReadsIntegers()
    {
        Assert.Equal(5, new JsonObject { ["a"] = 5 }.OptionalInteger("a"));
        Assert.Null(new JsonObject().OptionalInteger("a"));
    }

    [Theory]
    [InlineData("\"x\"")]
    [InlineData("1.5")]
    public void NonIntegersAreInvalidParams(string json)
    {
        JsonObject parameters = new() { ["a"] = JsonNode.Parse(json) };

        Assert.Throws<IpcException>(() => parameters.OptionalInteger("a"));
    }

    [Fact]
    public void ReadsStringArrays()
    {
        JsonObject parameters = new() { ["a"] = new JsonArray("x", "y") };

        Assert.Equal(["x", "y"], parameters.Strings("a"));
    }

    [Fact]
    public void AbsentStringArrayIsEmpty()
        => Assert.Empty(new JsonObject().Strings("a"));

    [Fact]
    public void MixedArrayIsInvalidParams()
    {
        JsonObject parameters = new() { ["a"] = new JsonArray("x", 5) };

        Assert.Throws<IpcException>(() => parameters.Strings("a"));
    }

    [Fact]
    public void NonArrayStringsIsInvalidParams()
        => Assert.Throws<IpcException>(() => new JsonObject { ["a"] = "x" }.Strings("a"));

    [Fact]
    public void ReadsValueArrays()
    {
        JsonObject parameters = new() { ["a"] = new JsonArray(1, "b", null) };

        IReadOnlyList<JsonNode?> values = parameters.Values("a");

        Assert.Equal(3, values.Count);
        Assert.Null(values[2]);
    }

    [Fact]
    public void NonArrayValuesIsInvalidParams()
        => Assert.Throws<IpcException>(() => new JsonObject { ["a"] = 1 }.Values("a"));
}
