namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class ScriptShorthandTests
{
    private readonly ScriptHarness harness = new();

    private readonly string declarations = "enumeration Mode\n  Fast\n  Slow\n\nenumeration Level\n  Fast\n  High\n\nrecord Job\n  Name: String\n  Mode: Mode = .Fast\n  Levels: List<Level> = []\n";

    [Fact]
    public async Task ParameterAnnotationsResolveShorthandArguments()
        => Assert.Equal("Mode.Slow", await harness.Eval("Pick(.Slow)", declarations + "function Pick(mode: Mode) => mode"));

    [Fact]
    public async Task NamedArgumentsResolveAgainstTheirParameterAnnotation()
        => Assert.Equal("Level.High", await harness.Eval("Pick(1, level: .High)", declarations + "function Pick(first, level: Level) => level"));

    [Fact]
    public async Task RestParameterAnnotationsResolveEachCollectedValue()
        => Assert.Equal("[Level.High, Level.Fast]", await harness.Eval("Pick(.High, .Fast)", declarations + "function Pick(...levels: List<Level>) => levels"));

    [Fact]
    public async Task DefaultsResolveAgainstTheirParameterAnnotation()
        => Assert.Equal("Mode.Fast", await harness.Eval("Pick()", declarations + "function Pick(mode: Mode = .Fast) => mode"));

    [Fact]
    public async Task DeclaredReturnTypesResolveShorthandReturnValues()
    {
        Assert.Equal("Mode.Slow", await harness.Eval("Pick()", declarations + "function Pick() -> Mode\n  return .Slow"));
        Assert.Equal("Mode.Slow", await harness.Eval("Pick()", declarations + "function Pick() -> Mode => .Slow"));
    }

    [Fact]
    public async Task ReturnTypeShorthandsReachInlineIfBranchesAndMatchArms()
    {
        Assert.Equal("Mode.Fast", await harness.Eval("Pick(true)", declarations + "function Pick(flag) -> Mode => if flag then .Fast else .Slow"));
        Assert.Equal("Mode.Slow", await harness.Eval("Pick(false)", declarations + "function Pick(flag) -> Mode\n  match flag\n    true => .Fast\n    _ => .Slow"));
        Assert.Equal("Mode.Slow", await harness.Eval("Pick(false)", declarations + "function Pick(flag) -> Mode\n  if flag\n    return .Fast\n  else\n    return .Slow"));
    }

    [Fact]
    public async Task LetAndConstantAnnotationsResolveShorthands()
    {
        Assert.Equal("Mode.Slow", await harness.Eval("let mode: Mode = .Slow\nmode", declarations));
        Assert.Equal("Level.High", await harness.Eval("constant level: Level = .High\nlevel", declarations));
        Assert.Equal("Mode.Slow", await harness.Eval("let mode: Mode? = .Slow\nmode", declarations));
    }

    [Fact]
    public async Task StateAnnotationsResolveShorthands()
    {
        IScriptProgram program = await harness.LoadText(declarations + "state mode: Mode = .Slow\n");

        Assert.Equal("Mode.Slow", harness.Reactive.States["mode"].Value.Describe());
        Assert.NotNull(program);
    }

    [Fact]
    public async Task AssignmentsResolveAgainstTheVariableAnnotation()
        => Assert.Equal("Mode.Slow", await harness.Eval("let mode: Mode = .Fast\nmode = .Slow\nmode", declarations));

    [Fact]
    public async Task AssignmentsToRecordFieldsResolveAgainstTheFieldType()
        => Assert.Equal("Mode.Slow", await harness.Eval("let job = Job(\"x\")\njob.Mode = .Slow\njob.Mode", declarations));

    [Fact]
    public async Task EqualityResolvesAgainstTheOtherOperand()
    {
        Assert.Equal("true", await harness.Eval("Mode.Fast == .Fast", declarations));
        Assert.Equal("true", await harness.Eval("let same = .Slow == Mode.Slow\nsame", declarations));
        Assert.Equal("true", await harness.Eval("Mode.Fast != .Slow", declarations));
        Assert.Equal("true", await harness.Eval("let job = Job(\"x\")\njob.Mode == .Fast", declarations));
        Assert.Equal("true", await harness.Eval("let mode: Mode = .Slow\nlet same = .Slow == mode\nsame", declarations));
    }

    [Fact]
    public async Task EqualityWithoutAnEnumerationOnTheOtherSideCannotResolve()
        => Assert.Equal("ValueError", await harness.FailureKind("1 == .Fast", declarations));

    [Fact]
    public async Task InlineIfBranchesResolveAgainstTheExpectedType()
        => Assert.Equal("Level.High", await harness.Eval("let level: Level = if true then .High else .Fast\nlevel", declarations));

    [Fact]
    public async Task ListElementsResolveAgainstAListOfEnumerationsAnnotation()
    {
        Assert.Equal("[Level.High, Level.Fast]", await harness.Eval("let levels: List<Level> = [.High, .Fast]\nlevels", declarations));
        Assert.Equal("[Level.High]", await harness.Eval("Job(\"x\", Levels: [.High]).Levels", declarations));
        Assert.Equal("[Level.High]", await harness.Eval("Take([.High])", declarations + "function Take(levels: List<Level>) => levels"));
    }

    [Fact]
    public async Task RecordConstructionResolvesPositionalAndNamedFields()
    {
        Assert.Equal("Mode.Slow", await harness.Eval("Job(\"x\", .Slow).Mode", declarations));
        Assert.Equal("Mode.Slow", await harness.Eval("Job(Name: \"x\", Mode: .Slow).Mode", declarations));
    }

    [Fact]
    public async Task AnAmbiguousMemberInAUnionResolvesOnlyWhenUnique()
    {
        Assert.Equal("Level.High", await harness.Eval("Pick(.High)", declarations + "function Pick(value: Mode | Level) => value"));
        Assert.Equal("ValueError", await harness.FailureKind("Pick(.Fast)", declarations + "function Pick(value: Mode | Level) => value"));
    }

    [Fact]
    public async Task AMemberThatTheEnumerationLacksIsAScriptException()
    {
        ScriptException exception = await harness.Fails("Pick(.Fats)", declarations + "function Pick(mode: Mode) => mode");

        Assert.Equal("ValueError", exception.Error.Kind.Name);
        Assert.Contains("Fast", exception.Message);
    }

    [Fact]
    public async Task AShorthandWithoutAnExpectedTypeIsAScriptException()
    {
        ScriptException exception = await harness.Fails("let x = .Fast\nx", declarations);

        Assert.Equal("ValueError", exception.Error.Kind.Name);
        Assert.Contains(".Fast", exception.Message);
    }

    [Fact]
    public async Task UnannotatedParametersDoNotResolveShorthands()
        => Assert.Equal("ValueError", await harness.FailureKind("Pick(.Fast)", declarations + "function Pick(mode) => mode"));

    [Fact]
    public async Task BuiltInParameterTypesResolveShorthands()
    {
        Assert.Equal("\"2026-11-21\"", await harness.Eval("Time.Format(Time.FromParts(2026, 11, 21), format: .Date)"));
        Assert.Equal("[\"identifier\"]", await harness.Eval("TodoItem(1).ToMap(keyStyle: .LowerCamelCase).Keys()", "record TodoItem\n  Identifier: Integer"));
        Assert.Equal("{\"my-key\":1}", ((StringValue)await harness.Run("Json.Serialize(Map(myKey: 1), keyStyle: .KebabCase)")).Text);
        Assert.Equal("64", (await harness.Eval("Hash.Compute(\"abc\", algorithm: .Sha256).Length")));
    }

    [Fact]
    public async Task PositionalBuiltInArgumentsResolveFromTheSignatureToo()
        => Assert.Equal("\"2026-11-21\"", await harness.Eval("Time.Format(Time.FromParts(2026, 11, 21), .Date)"));

    [Fact]
    public async Task ExitAcceptsAnExitCodeShorthand()
    {
        IScriptProgram program = await harness.LoadText("function Main()\n  Exit(.UsageError)\n");

        ExitRequestedException exit = await Assert.ThrowsAsync<ExitRequestedException>(async () => await program.CallFunction("Main", CallArguments.Empty));

        Assert.Equal(64, exit.Code);
    }

    [Fact]
    public async Task ModuleFunctionsReceivedThroughImportsStillResolveShorthands()
    {
        harness.Source.Add("/app/Lib.ctrl", "enumeration Shade\n  Light\n  Dark\nfunction Pick(shade: Shade) => shade\n");

        Assert.Equal("Shade.Dark", await harness.Eval("Pick(.Dark)", "import \"Lib.ctrl\""));
        Assert.Equal("Shade.Dark", await harness.Eval("Lib.Pick(.Dark)", "import \"Lib.ctrl\" as Lib"));
        Assert.Equal("Shade.Dark", await harness.Eval("let shade: Lib.Shade = .Dark\nshade", "import \"Lib.ctrl\" as Lib"));
    }
}
