namespace Markwardt.ControlScript.Tests;

public sealed class ArgumentParserTests
{
    private readonly ArgumentParser parser = new();

    private CommandSpec Spec(int min = 0, int? max = null, bool passThrough = false, params FlagSpec[] flags)
        => new() { Name = "x", Usage = "x", Summary = "x", MinimumPositionals = min, MaximumPositionals = max, PassThroughAfterFirst = passThrough, Flags = flags };

    [Fact]
    public void ParsesPositionals()
    {
        ParsedCommand parsed = parser.Parse(Spec(), ["a", "b"]);

        Assert.Equal(["a", "b"], parsed.Positionals);
    }

    [Fact]
    public void ParsesSwitch()
    {
        ParsedCommand parsed = parser.Parse(Spec(0, null, false, new FlagSpec { Name = "check" }), ["--check", "f"]);

        Assert.True(parsed.Has("check"));
        Assert.Equal(["f"], parsed.Positionals);
    }

    [Fact]
    public void ParsesValueFlagWithSeparateValue()
    {
        ParsedCommand parsed = parser.Parse(Spec(0, null, false, new FlagSpec { Name = "name", TakesValue = true }), ["--name", "n1"]);

        Assert.Equal("n1", parsed.Value("name"));
    }

    [Fact]
    public void ParsesValueFlagWithEquals()
    {
        ParsedCommand parsed = parser.Parse(Spec(0, null, false, new FlagSpec { Name = "name", TakesValue = true }), ["--name=n1"]);

        Assert.Equal("n1", parsed.Value("name"));
    }

    [Fact]
    public void ParsesShortFlag()
    {
        ParsedCommand parsed = parser.Parse(Spec(0, null, false, new FlagSpec { Name = "count", Short = 'n', TakesValue = true }), ["-n", "5"]);

        Assert.Equal("5", parsed.Value("count"));
    }

    [Fact]
    public void LastValueWinsForSingleFlags()
    {
        ParsedCommand parsed = parser.Parse(Spec(0, null, false, new FlagSpec { Name = "name", TakesValue = true }), ["--name", "a", "--name", "b"]);

        Assert.Equal("b", parsed.Value("name"));
        Assert.Single(parsed.Values("name"));
    }

    [Fact]
    public void RepeatableFlagsCollectAllValues()
    {
        ParsedCommand parsed = parser.Parse(Spec(0, null, false, new FlagSpec { Name = "allow", TakesValue = true, Repeatable = true }), ["--allow", "Shell", "--allow", "Network"]);

        Assert.Equal(["Shell", "Network"], parsed.Values("allow"));
    }

    [Fact]
    public void ValuesOfAbsentFlagAreEmpty()
    {
        ParsedCommand parsed = parser.Parse(Spec(), []);

        Assert.Empty(parsed.Values("allow"));
        Assert.Null(parsed.Value("allow"));
        Assert.False(parsed.Has("allow"));
    }

    [Fact]
    public void GlobalFlagsAreAcceptedEverywhere()
    {
        ParsedCommand parsed = parser.Parse(Spec(), ["--runtime", "agent", "--json", "--format", "compact", "--shared-storage"]);

        Assert.Equal("agent", parsed.Value("runtime"));
        Assert.True(parsed.Has("json"));
        Assert.Equal("compact", parsed.Value("format"));
        Assert.True(parsed.Has("shared-storage"));
    }

    [Fact]
    public void UnknownFlagIsAUsageError()
    {
        UsageException failure = Assert.Throws<UsageException>(() => parser.Parse(Spec(), ["--bogus"]));

        Assert.Contains("--bogus", failure.Message);
        Assert.Equal("x", failure.Usage);
    }

    [Fact]
    public void UnknownShortFlagIsAUsageError()
        => Assert.Throws<UsageException>(() => parser.Parse(Spec(), ["-z"]));

    [Fact]
    public void MissingFlagValueIsAUsageError()
    {
        UsageException failure = Assert.Throws<UsageException>(() => parser.Parse(Spec(0, null, false, new FlagSpec { Name = "name", TakesValue = true }), ["--name"]));

        Assert.Contains("needs a value", failure.Message);
    }

    [Fact]
    public void ValueOnASwitchIsAUsageError()
        => Assert.Throws<UsageException>(() => parser.Parse(Spec(0, null, false, new FlagSpec { Name = "check" }), ["--check=1"]));

    [Fact]
    public void TooFewPositionalsIsAUsageError()
    {
        UsageException failure = Assert.Throws<UsageException>(() => parser.Parse(Spec(2), ["a"]));

        Assert.Equal("Missing arguments", failure.Message);
    }

    [Fact]
    public void TooManyPositionalsIsAUsageError()
    {
        UsageException failure = Assert.Throws<UsageException>(() => parser.Parse(Spec(0, 1), ["a", "b"]));

        Assert.Equal("Too many arguments", failure.Message);
    }

    [Fact]
    public void DoubleDashEndsFlagParsing()
    {
        ParsedCommand parsed = parser.Parse(Spec(), ["--", "--not-a-flag", "-x"]);

        Assert.Equal(["--not-a-flag", "-x"], parsed.Positionals);
    }

    [Theory]
    [InlineData("-5")]
    [InlineData("-0.5")]
    [InlineData("-.5")]
    [InlineData("-12")]
    public void NegativeNumbersAreArguments(string number)
    {
        ParsedCommand parsed = parser.Parse(Spec(), [number]);

        Assert.Equal([number], parsed.Positionals);
    }

    [Fact]
    public void SingleDashIsAnArgument()
    {
        ParsedCommand parsed = parser.Parse(Spec(), ["-"]);

        Assert.Equal(["-"], parsed.Positionals);
    }

    [Fact]
    public void PassThroughKeepsFlagsBeforeTheFile()
    {
        ParsedCommand parsed = parser.Parse(Spec(1, null, true, new FlagSpec { Name = "wait" }), ["--wait", "f.ctrl", "--wait", "x"]);

        Assert.True(parsed.Has("wait"));
        Assert.Equal(["f.ctrl"], parsed.Positionals);
        Assert.Equal(["--wait", "x"], parsed.Rest);
    }

    [Fact]
    public void PassThroughSendsHelpToTheScript()
    {
        ParsedCommand parsed = parser.Parse(Spec(1, null, true), ["f.ctrl", "--help"]);

        Assert.Equal(["--help"], parsed.Rest);
    }

    [Fact]
    public void PassThroughDoesNotValidateScriptFlags()
    {
        ParsedCommand parsed = parser.Parse(Spec(1, null, true), ["f.ctrl", "--ignore-case", "-x", "error"]);

        Assert.Equal(["--ignore-case", "-x", "error"], parsed.Rest);
    }

    [Fact]
    public void PassThroughWithoutFileIsAUsageError()
        => Assert.Throws<UsageException>(() => parser.Parse(Spec(1, null, true), []));

    [Fact]
    public void GlobalFlagsBeforeTheFileAreParsed()
    {
        ParsedCommand parsed = parser.Parse(Spec(1, null, true), ["--runtime", "agent", "f.ctrl", "--runtime", "other"]);

        Assert.Equal("agent", parsed.Value("runtime"));
        Assert.Equal(["--runtime", "other"], parsed.Rest);
    }

    [Fact]
    public void GlobalFlagListHasTheDocumentedFlags()
        => Assert.Equal(["runtime", "format", "json", "shared-storage"], parser.GlobalFlags.Select(flag => flag.Name));

    [Fact]
    public void FlagsMayFollowPositionalsWithoutPassThrough()
    {
        ParsedCommand parsed = parser.Parse(Spec(1, null, false, new FlagSpec { Name = "check" }), ["f", "--check"]);

        Assert.Equal(["f"], parsed.Positionals);
        Assert.True(parsed.Has("check"));
    }

    [Fact]
    public void EmptyArgumentIsAPositional()
    {
        ParsedCommand parsed = parser.Parse(Spec(), [""]);

        Assert.Equal([""], parsed.Positionals);
    }

    [Fact]
    public void EqualsInValueIsKept()
    {
        ParsedCommand parsed = parser.Parse(Spec(0, null, false, new FlagSpec { Name = "search", TakesValue = true }), ["--search=a=b"]);

        Assert.Equal("a=b", parsed.Value("search"));
    }
}
