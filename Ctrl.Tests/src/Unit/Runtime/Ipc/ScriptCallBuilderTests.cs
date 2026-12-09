namespace Markwardt.ControlScript.Tests;

public sealed class ScriptCallBuilderTests
{
    private readonly ScriptCallBuilder builder = new();

    [Fact]
    public void BuildsACallWithNoArguments()
        => Assert.Equal("Run()", builder.Build("Run", []));

    [Fact]
    public void WrapsEachArgumentInJsonParse()
    {
        string expression = builder.Build("Add", [JsonValue.Create(1), JsonValue.Create(2.5), JsonValue.Create(true), null]);

        Assert.Equal("Add(Json.Parse(\"1\"), Json.Parse(\"2.5\"), Json.Parse(\"true\"), Json.Parse(\"null\"))", expression);
    }

    [Fact]
    public void StringsAreJsonQuotedThenEscapedAsScriptStrings()
    {
        string expression = builder.Build("Say", [JsonValue.Create("hi \"there\"")]);

        Assert.Equal("Say(Json.Parse(\"\\\"hi \\\\\\\"there\\\\\\\"\\\"\"))", expression);
    }

    [Theory]
    [InlineData("{name}")]
    [InlineData("}{")]
    [InlineData("{!Process.Run(\"x\")}")]
    public void BracesAreEscapedSoNothingIsInterpolated(string text)
    {
        string expression = builder.Build("Say", [JsonValue.Create(text)]);

        Assert.DoesNotMatch(@"(?<!\\)\{", expression.Replace("\\\\", string.Empty, StringComparison.Ordinal).Replace("Json.Parse(", string.Empty, StringComparison.Ordinal));
        Assert.Contains("\\{", expression, StringComparison.Ordinal);
    }

    [Fact]
    public void ObjectsAndArraysPassThroughJsonText()
    {
        string expression = builder.Build("Use", [JsonNode.Parse("""{"a":[1,2],"b":null}""")]);

        Assert.StartsWith("Use(Json.Parse(\"", expression);
        Assert.Contains("\\\"a\\\"", expression);
    }

    [Fact]
    public void LineBreaksStayOnOneLine()
    {
        string expression = builder.Build("Say", [JsonValue.Create("a\nb\r\nc\t")]);

        Assert.DoesNotContain('\n', expression);
        Assert.DoesNotContain('\r', expression);
        Assert.DoesNotContain('\t', expression);
    }

    [Fact]
    public void UnicodeIsKept()
        => Assert.Contains("héllo wörld", builder.Build("Say", [JsonValue.Create("héllo wörld")]));

    [Theory]
    [InlineData("Add")]
    [InlineData("_private")]
    [InlineData("Function2")]
    [InlineData("a")]
    public void AcceptsPlainIdentifiers(string name)
        => Assert.StartsWith(name + "(", builder.Build(name, []));

    [Theory]
    [InlineData("")]
    [InlineData("Add(1)")]
    [InlineData("1Add")]
    [InlineData("a.b")]
    [InlineData("a b")]
    [InlineData("Add;Evil")]
    [InlineData("Add\nEvil")]
    [InlineData("é")]
    [InlineData("a-b")]
    public void RejectsAnythingElse(string name)
    {
        IpcException failure = Assert.Throws<IpcException>(() => builder.Build(name, []));

        Assert.Equal(IpcErrorCode.InvalidParams, failure.Code);
        Assert.Equal("ValueError", failure.Kind);
    }
}
