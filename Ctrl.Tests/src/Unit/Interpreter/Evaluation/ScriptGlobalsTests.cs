namespace Markwardt.ControlScript.Tests;

public sealed class ScriptGlobalsTests
{
    private readonly ScriptHarness harness = new();

    [Fact]
    public async Task ArgumentsIsTheListOfStartupStrings()
    {
        IScriptProgram program = await harness.LoadText("function Main() => arguments\n", "a", "--b");

        Assert.Equal("[\"a\", \"--b\"]", (await program.CallFunction("Main", CallArguments.Empty)).Describe());
    }

    [Fact]
    public async Task ThemesAreOpaqueValuesCompareByIdentity()
    {
        Assert.Equal("[<Theme Dark>, <Theme Light>, true, false]", await harness.Eval("[Dark, Light, Dark == Dark, Dark == Light]"));
        Assert.Equal("\"Theme\"", await harness.Eval("TypeOf(Dark)"));
    }

    [Fact]
    public async Task ThisWindowIsAPlaceholderHandleUntilTheRuntimeDefinesIt()
    {
        Assert.Equal("\"Window\"", await harness.Eval("TypeOf(thisWindow)"));
        IScriptProgram program = await harness.LoadText("function Main() => TypeOf(thisWindow)\n");
        program.Globals.Define("thisWindow", new IntegerValue(1));

        Assert.Equal("\"Integer\"", (await program.CallFunction("Main", CallArguments.Empty)).Describe());
    }

    [Fact]
    public async Task LinearGradientBuildsAnOpaqueValue()
    {
        GradientValue gradient = (GradientValue)await harness.Run("LinearGradient(90, #ff0000, [0.25, #00ff00], #0000ff)");

        Assert.Equal(90, gradient.Angle);
        Assert.Equal([0.0, 0.25, 1.0], gradient.Stops.Select(stop => stop.Key));
        Assert.Equal("#00ff00", gradient.Stops[1].Value.Describe());
        Assert.Equal("<Gradient 90.0 degrees, 3 stops>", gradient.Describe());
        Assert.True(gradient.ValueEquals((GradientValue)await harness.Run("LinearGradient(90, #ff0000, [0.25, #00ff00], #0000ff)")));
        Assert.Equal("\"Gradient\"", await harness.Eval("TypeOf(LinearGradient(0, #fff))"));
    }

    [Fact]
    public async Task LinearGradientRejectsBadStops()
    {
        Assert.Equal("ValueError", await harness.FailureKind("LinearGradient(0)"));
        Assert.Equal("TypeError", await harness.FailureKind("LinearGradient(0, \"red\")"));
        Assert.Equal("TypeError", await harness.FailureKind("LinearGradient(0, [1, \"red\"])"));
    }

    [Fact]
    public async Task UntrackRunsTheFunctionThroughTheReactiveFactoryAndReturnsItsValue()
    {
        Assert.Equal("9", await harness.Eval("Untrack(() => 4 + 5)"));
        Assert.Equal(1, harness.Reactive.Untracked);
    }

    [Fact]
    public async Task UntrackRejectsANonFunction()
        => Assert.Equal("TypeError", await harness.FailureKind("Untrack(5)"));

    [Fact]
    public async Task OnCleanupRegistersTheFunctionWithTheReactiveFactory()
    {
        await harness.Run("OnCleanup(() => Print(\"cleaned\"))");

        Assert.Single(harness.Reactive.Cleanups);
        await harness.Reactive.Cleanups[0]();
        Assert.Equal(["cleaned"], harness.Printed);
    }

    [Fact]
    public async Task OnCleanupRejectsANonFunction()
        => Assert.Equal("TypeError", await harness.FailureKind("OnCleanup(1)"));

    [Fact]
    public async Task DumpMasksSecretStates()
    {
        IScriptProgram program = await harness.LoadText("state token = \"hunter2\" secret\nstate visible = \"shown\"\nstate data = [1, 2] secret\nfunction Main()\n  Print(Dump(token), Dump(visible), Dump(data), Dump(\"hunter2\"), Dump(token.Length))\n");

        await program.CallFunction("Main", CallArguments.Empty);

        Assert.Equal(["*** \"shown\" *** *** 7"], harness.Printed);
        Assert.True(program.Entry.FindDefinition<StateDefinition>("token")!.Variable.IsSecret);
        Assert.False(program.Entry.FindDefinition<StateDefinition>("visible")!.Variable.IsSecret);
    }

    [Fact]
    public async Task DumpMasksTheCurrentValueOfASecretAfterReassignment()
    {
        IScriptProgram program = await harness.LoadText("state token = \"one\" secret\nfunction Main()\n  token = \"two\"\n  [Dump(token), Dump(\"two\"), Dump(\"one\")]\n");

        Assert.Equal("[\"***\", \"***\", \"\\\"one\\\"\"]", (await program.CallFunction("Main", CallArguments.Empty)).Describe());
    }

    [Fact]
    public async Task TheSecretMaskTracksVariablesAndReportsItsMask()
    {
        SecretMask mask = new();
        Variable uninitialized = new("a", VariableKind.State);
        Variable secret = new("b", VariableKind.Let);
        secret.Initialize(new StringValue("x"));
        mask.Track(uninitialized);
        mask.Track(secret);

        Assert.Equal("***", mask.Mask);
        Assert.True(mask.IsSecret(new StringValue("x")));
        Assert.False(mask.IsSecret(new StringValue("y")));
        Assert.False(mask.IsSecret(NullValue.Instance));
    }

    [Fact]
    public async Task GlobalFunctionsFromTheRegistryAreAvailableAndCanBeShadowed()
    {
        Assert.Equal("3", await harness.Eval("Range(3).Length ?? 3"));
        Assert.Equal("\"mine\"", await harness.Eval("TypeOf()", "function TypeOf() => \"mine\""));
    }

    [Fact]
    public async Task ScriptDeclarationsShadowBuiltInEnumerationsAndNamespaces()
        => Assert.Equal("[Orientation.Tall, \"shadowed\"]", await harness.Eval("[Orientation.Tall, Math.Pi]", "enumeration Orientation\n  Tall", "constant Math = Map(Pi: \"shadowed\")"));

    [Fact]
    public async Task BuiltInNamespacesResolveFunctionsAndConstants()
    {
        Assert.Equal("true", await harness.Eval("Math.Pi > 3.14"));
        Assert.Equal("\"Namespace\"", await harness.Eval("TypeOf(Math)"));
        Assert.Equal("TypeError", await harness.FailureKind("Math.Nope(1)"));
    }

    [Fact]
    public async Task NamespaceMembersSuggestNearestNames()
    {
        ScriptException exception = await harness.Fails("Math.Roun(1.5)");

        Assert.Contains("Round", exception.Message);
    }

    [Fact]
    public async Task AGlobalCanBeDefinedByTheRuntimeAndShadowedLocally()
    {
        IScriptProgram program = await harness.LoadText("function Main() => event.Value\nfunction Other(event) => event\n");
        program.Globals.Define("event", MapValue.Of([new("Value", new IntegerValue(7))]));

        Assert.Equal("7", (await program.CallFunction("Main", CallArguments.Empty)).Describe());
        Assert.Equal("1", (await program.CallFunction("Other", CallArguments.Of(1))).Describe());
        Assert.Contains("event", program.Globals.VisibleNames);
        Assert.Null(program.Globals.Find("definitelyNotAGlobal"));
    }
}
