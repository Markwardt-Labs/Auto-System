namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class ScriptMainTests
{
    private readonly ScriptHarness harness = new();

    private readonly string copy = "/// Copies a file.\n/// source: the file to copy\n/// target: where to put the copy\n/// overwrite: replace the target if it exists\nfunction Main(source: String, target: String, overwrite: Boolean = false)\n  Print(\"{source}>{target} overwrite={overwrite}\")\n";

    private async Task<MainResult> Run(string text, params string[] arguments)
    {
        IScriptProgram program = await harness.LoadText(text, arguments);
        return await program.RunMain();
    }

    [Theory]
    [InlineData("a.txt b.txt", "a.txt>b.txt overwrite=false")]
    [InlineData("--source a.txt --target b.txt", "a.txt>b.txt overwrite=false")]
    [InlineData("--source=a.txt --target=b.txt", "a.txt>b.txt overwrite=false")]
    [InlineData("a.txt --target b.txt", "a.txt>b.txt overwrite=false")]
    [InlineData("--target b.txt a.txt", "a.txt>b.txt overwrite=false")]
    [InlineData("a.txt b.txt --overwrite", "a.txt>b.txt overwrite=true")]
    [InlineData("--overwrite a.txt b.txt", "a.txt>b.txt overwrite=true")]
    [InlineData("a.txt b.txt --no-overwrite", "a.txt>b.txt overwrite=false")]
    [InlineData("a.txt b.txt --overwrite=false", "a.txt>b.txt overwrite=false")]
    [InlineData("a.txt b.txt --overwrite=true", "a.txt>b.txt overwrite=true")]
    [InlineData("a.txt -- b.txt", "a.txt>b.txt overwrite=false")]
    [InlineData("-- --odd -x", "--odd>-x overwrite=false")]
    public async Task ArgumentsBindPositionallyByNameAndAsFlags(string line, string expected)
    {
        MainResult result = await Run(copy, line.Split(' '));

        Assert.Equal(MainOutcome.Completed, result.Outcome);
        Assert.Equal([expected], harness.Printed);
    }

    [Theory]
    [InlineData("", "Missing the required argument 'source'")]
    [InlineData("a.txt", "Missing the required argument 'target'")]
    [InlineData("a b true c", "Unexpected argument 'c'")]
    [InlineData("a b --nope", "Unknown option '--nope'")]
    [InlineData("a b --overwite", "Did you mean '--overwrite'")]
    [InlineData("a --target", "needs a value")]
    [InlineData("a b --no-overwrite=x", "takes no value")]
    [InlineData("a b --overwrite=maybe", "Invalid value 'maybe' for --overwrite")]
    [InlineData("a --target b --target c", "given more than once")]
    public async Task BadArgumentsAreUsageErrorsWithExitCode64(string line, string message)
    {
        MainResult result = await Run(copy, line.Length == 0 ? [] : line.Split(' '));

        Assert.Equal(MainOutcome.UsageError, result.Outcome);
        Assert.Equal(64, result.ExitCode);
        Assert.Contains(message, result.ErrorMessage);
        Assert.Contains("Usage:", result.UsageText);
        Assert.Empty(harness.Printed);
    }

    [Fact]
    public async Task HelpPrintsUsageGeneratedFromParametersDefaultsAndTheDocComment()
    {
        MainResult result = await Run(copy, "--help");

        Assert.Equal(MainOutcome.Help, result.Outcome);
        Assert.Equal(0, result.ExitCode);
        Assert.Empty(harness.Printed);
        string usage = result.UsageText!;
        Assert.StartsWith("Copies a file.", usage);
        Assert.Contains("Usage: Main <source> <target> [options]", usage);
        Assert.Contains("the file to copy", usage);
        Assert.Contains("where to put the copy", usage);
        Assert.Contains("--overwrite / --no-overwrite", usage);
        Assert.Contains("replace the target if it exists (Boolean, default false)", usage);
        Assert.Contains("--help", usage);
    }

    [Fact]
    public async Task ParametersWithoutADocLineAreShownByNameAndType()
    {
        MainResult result = await Run("function Main(count: Integer = 3, label = \"x\")\n  Print(count)\n", "--help");

        Assert.Contains("--count <count>  Integer, default 3", result.UsageText);
        Assert.Contains("--label <label>  String, default \"x\"", result.UsageText);
    }

    [Fact]
    public async Task OptionNamesAreHyphenatedFromCamelCase()
    {
        MainResult result = await Run("function Main(maximumDepth: Integer = 1, dryRun: Boolean = false, minimumSizeInBytes: Integer = 0)\n  Print(\"{maximumDepth} {dryRun} {minimumSizeInBytes}\")\n", "--maximum-depth", "4", "--dry-run", "--minimum-size-in-bytes=9");

        Assert.Equal(MainOutcome.Completed, result.Outcome);
        Assert.Equal(["4 true 9"], harness.Printed);
    }

    [Theory]
    [InlineData("count: Integer", "5", "5")]
    [InlineData("count: Integer", "-5", "-5")]
    [InlineData("count: Float", "2.5", "2.5")]
    [InlineData("count: Float", "2", "2.0")]
    [InlineData("count: Number", "2", "2")]
    [InlineData("count: Number", "2.5", "2.5")]
    [InlineData("count: Duration", "5Seconds", "5Seconds")]
    [InlineData("count: Duration", "250Milliseconds", "250Milliseconds")]
    [InlineData("count: Color", "#ff0000", "#ff0000")]
    [InlineData("count: Boolean", "true", "true")]
    [InlineData("count: String", "text", "\"text\"")]
    [InlineData("count", "text", "\"text\"")]
    [InlineData("count: String?", "text", "\"text\"")]
    [InlineData("count: Rounding", "down", "Rounding.Down")]
    [InlineData("count: Rounding", "NEAREST", "Rounding.Nearest")]
    [InlineData("count: Rounding", "Exact", "Rounding.Exact")]
    [InlineData("count: Integer | String", "5", "\"5\"")]
    public async Task TextConvertsToTheAnnotatedType(string parameter, string value, string expected)
    {
        MainResult result = await Run($"enumeration Rounding\n  Exact\n  Nearest\n  Down\nfunction Main({parameter})\n  Print(Dump(count))\n", value);

        Assert.Equal(MainOutcome.Completed, result.Outcome);
        Assert.Equal([expected], harness.Printed);
    }

    [Theory]
    [InlineData("count: Integer", "x")]
    [InlineData("count: Integer", "1.5")]
    [InlineData("count: Float", "abc")]
    [InlineData("count: Duration", "soon")]
    [InlineData("count: Color", "red")]
    [InlineData("count: Rounding", "up")]
    [InlineData("count: Map", "x")]
    public async Task ValuesThatCannotBeConvertedAreUsageErrors(string parameter, string value)
    {
        MainResult result = await Run($"enumeration Rounding\n  Exact\n  Nearest\nfunction Main({parameter})\n  Print(count)\n", value);

        Assert.Equal(MainOutcome.UsageError, result.Outcome);
        Assert.Equal(64, result.ExitCode);
        Assert.Empty(harness.Printed);
    }

    [Fact]
    public async Task AnEnumerationConversionErrorListsTheNearestMember()
    {
        MainResult result = await Run("enumeration Rounding\n  Exact\n  Nearest\nfunction Main(mode: Rounding)\n  Print(mode)\n", "Neares");

        Assert.Contains("Nearest", result.ErrorMessage);
    }

    [Fact]
    public async Task ARestParameterCollectsTheRemainingPositionalArguments()
    {
        MainResult result = await Run("function Main(label: String, ...files: List<String>, count: Integer = 1)\n  Print(\"{label} {files} {count}\")\n", "tag", "a", "b", "--count", "3", "c");

        Assert.Equal(["tag [\"a\", \"b\", \"c\"] 3"], harness.Printed);
    }

    [Fact]
    public async Task ARestParameterConvertsItemsAndMayBeEmpty()
    {
        await Run("function Main(...numbers: List<Integer>)\n  Print(numbers)\n", "1", "2");
        await Run("function Main(...numbers: List<Integer>)\n  Print(numbers)\n");

        Assert.Equal(["[1, 2]", "[]"], harness.Printed);
    }

    [Fact]
    public async Task ARepeatedOptionFillsAListParameter()
    {
        MainResult result = await Run("function Main(name: String, tags: List<String> = [], levels: List<Integer> = [])\n  Print(\"{name} {tags} {levels}\")\n", "n", "--tags", "a", "--tags=b", "--levels", "1", "--levels", "2");

        Assert.Equal(MainOutcome.Completed, result.Outcome);
        Assert.Equal(["n [\"a\", \"b\"] [1, 2]"], harness.Printed);
    }

    [Fact]
    public async Task AListParameterNotGivenKeepsItsDefault()
    {
        await Run("function Main(tags: List<String> = [\"x\"])\n  Print(tags)\n");

        Assert.Equal(["[\"x\"]"], harness.Printed);
    }

    [Fact]
    public async Task DefaultsAreEvaluatedByTheFunctionAtCallTime()
    {
        await Run("function Main(first: Integer, second: Integer = first * 2)\n  Print(second)\n", "21");

        Assert.Equal(["42"], harness.Printed);
    }

    [Fact]
    public async Task ShorthandDefaultsOfEnumerationParametersWork()
    {
        await Run("enumeration Rounding\n  Exact\n  Down\nfunction Main(mode: Rounding = .Down)\n  Print(mode)\n");

        Assert.Equal(["Down"], harness.Printed);
    }

    [Fact]
    public async Task AMainWithoutParametersAcceptsAnyArgumentsAndReadsThemFromArguments()
    {
        MainResult result = await Run("function Main()\n  Print(arguments)\n", "--whatever", "x", "--help");

        Assert.Equal(MainOutcome.Completed, result.Outcome);
        Assert.Equal(["[\"--whatever\", \"x\", \"--help\"]"], harness.Printed);
    }

    [Fact]
    public async Task ArgumentsIsAvailableToParameterizedMainsAsWell()
    {
        await Run("function Main(first)\n  Print(arguments.Length)\n", "a");

        Assert.Equal(["1"], harness.Printed);
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("7", 7)]
    [InlineData("255", 255)]
    [InlineData("ExitCode.UsageError", 64)]
    [InlineData("ExitCode.Failure", 1)]
    [InlineData("ExitCode.Success", 0)]
    public async Task AnIntegerOrExitCodeReturnedByMainBecomesTheExitCode(string value, int expected)
    {
        MainResult result = await Run($"function Main()\n  {value}\n");

        Assert.Equal(MainOutcome.Completed, result.Outcome);
        Assert.Equal(expected, result.ExitCode);
        Assert.Equal("null", result.Result.Describe());
    }

    [Fact]
    public async Task AReturnedShorthandExitCodeResolvesAgainstTheDeclaredType()
    {
        MainResult result = await Run("function Main() -> ExitCode\n  return .UsageError\n");

        Assert.Equal(64, result.ExitCode);
    }

    [Fact]
    public async Task AnyOtherReturnValueBecomesTheInstanceResult()
    {
        MainResult result = await Run("function Main() => Map(done: true)\n");

        Assert.Equal(MainOutcome.Completed, result.Outcome);
        Assert.Equal(0, result.ExitCode);
        Assert.Equal("Map(done: true)", result.Result.Describe());
    }

    [Fact]
    public async Task AnOutOfRangeReturnedIntegerIsAValueError()
    {
        IScriptProgram program = await harness.LoadText("function Main() => 300\n");

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await program.RunMain());

        Assert.Equal("ValueError", exception.Error.Kind.Name);
    }

    [Fact]
    public async Task ExitWinsOverAnyValueMainWouldHaveReturned()
    {
        MainResult result = await Run("function Main()\n  Exit(9)\n  3\n");

        Assert.Equal(MainOutcome.ExitRequested, result.Outcome);
        Assert.Equal(9, result.ExitCode);
    }

    [Fact]
    public async Task ExitWithoutACodeMeansSuccessAndAcceptsExitCodeMembers()
    {
        Assert.Equal(0, (await Run("function Main()\n  Exit()\n")).ExitCode);
        Assert.Equal(1, (await Run("function Main()\n  Exit(ExitCode.Failure)\n")).ExitCode);
    }

    [Theory]
    [InlineData("256")]
    [InlineData("-1")]
    [InlineData("\"x\"")]
    public async Task ExitRejectsInvalidCodes(string value)
    {
        IScriptProgram program = await harness.LoadText($"function Main()\n  Exit({value})\n");

        await Assert.ThrowsAsync<ScriptException>(async () => await program.RunMain());
    }

    [Fact]
    public async Task AProgramWithoutMainReportsNoMain()
        => Assert.Equal(MainOutcome.NoMain, (await Run("constant x = 1\n")).Outcome);

    [Fact]
    public async Task AnUncaughtErrorInMainPropagatesToTheHost()
    {
        IScriptProgram program = await harness.LoadText("function Main()\n  throw \"failed\"\n");

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await program.RunMain());

        Assert.Equal("UserError", exception.Error.Kind.Name);
    }

    [Fact]
    public async Task MainRunsAfterTopLevelCode()
    {
        await Run("Print(\"top\")\nfunction Main()\n  Print(\"main\")\n");

        Assert.Equal(["top", "main"], harness.Printed);
    }

    [Fact]
    public async Task TheUsageLineUsesTheConfiguredProgramName()
    {
        harness.Source.Add("/app/Main.ctrl", "function Main(file: String)\n  Print(file)\n");
        IScriptProgram program = await harness.Loader.Load("/app/Main.ctrl", harness.Options("--help") with { ProgramName = "tool" });
        await program.Initialize();

        MainResult result = await program.RunMain();

        Assert.Contains("Usage: tool <file> [options]", result.UsageText);
    }

    [Fact]
    public async Task OptionalParametersAreNotInTheUsageLine()
    {
        MainResult result = await Run("function Main(first: String, second: String = \"b\", ...rest)\n  Print(first)\n", "--help");

        Assert.Contains("Usage: Main <first> [rest...] [options]", result.UsageText);
    }

    [Fact]
    public async Task TheBinderCanBeUsedDirectly()
    {
        IScriptProgram program = await harness.LoadText("function Main(count: Integer = 1)\n  Print(count)\n");
        CommandLineBinder binder = new(program.Evaluator);
        ScriptFunction main = (ScriptFunction)program.FindFunction("Main")!.Callable;

        CommandLineBinding ok = binder.Bind(main, ["--count", "4"], "t");
        CommandLineBinding none = binder.Bind(main, [], "t");
        CommandLineBinding help = binder.Bind(main, ["--help"], "t");
        CommandLineBinding bad = binder.Bind(main, ["--count"], "t");

        Assert.Equal("4", ok.Values![0]!.Describe());
        Assert.Null(none.Values![0]);
        Assert.True(help.IsHelp);
        Assert.False(help.IsSuccess);
        Assert.NotNull(bad.Error);
        Assert.False(bad.IsSuccess);
    }
}
