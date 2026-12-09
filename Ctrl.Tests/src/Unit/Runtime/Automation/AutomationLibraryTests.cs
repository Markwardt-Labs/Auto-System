namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class AutomationLibraryTests
{
    private readonly Mock<IAutomationHost> host = new();
    private readonly Mock<IUiAutomation> ui = new();
    private readonly Mock<ITimeAutomation> time = new();
    private readonly Mock<IStubService> stubs = new();
    private readonly Mock<ITestSession> session = new();
    private readonly IBuiltinRegistry registry = new IBuiltinRegistry.Factory().Create();
    private readonly ScriptValue node = new StringValue("node");

    public AutomationLibraryTests()
    {
        host.SetupGet(item => item.IsTest).Returns(true);
        host.SetupGet(item => item.Ui).Returns(ui.Object);
        host.SetupGet(item => item.Time).Returns(time.Object);
        host.SetupGet(item => item.Stubs).Returns(stubs.Object);
        host.SetupGet(item => item.Session).Returns(session.Object);
        new AutomationLibrary(host.Object).Register(registry);
    }

    public static TheoryData<string, string> Parameters { get; } = new()
    {
        { "FindText", "text,window" },
        { "Click", "node" },
        { "DoubleClick", "node" },
        { "RightClick", "node" },
        { "Hover", "node" },
        { "TypeText", "node,text,replace" },
        { "Select", "node,value" },
        { "Text", "node" },
        { "PressKey", "key,modifiers" },
        { "Scroll", "node,deltaX,deltaY" },
        { "Focus", "node" },
        { "Screenshot", "window,path" },
        { "Tree", "window" },
        { "WaitUntil", "condition,timeout" },
        { "Stub", "target,replacement" },
        { "CallsTo", "target" },
        { "Windows", "" },
        { "SetValue", "node,value" },
        { "Restart", "stored" },
        { "AdvanceTime", "duration" },
    };

    public static TheoryData<string, int> Required { get; } = new()
    {
        { "FindText", 1 },
        { "Click", 1 },
        { "DoubleClick", 1 },
        { "RightClick", 1 },
        { "Hover", 1 },
        { "TypeText", 2 },
        { "Select", 2 },
        { "Text", 1 },
        { "PressKey", 1 },
        { "Scroll", 1 },
        { "Focus", 1 },
        { "Screenshot", 0 },
        { "Tree", 0 },
        { "WaitUntil", 1 },
        { "Stub", 2 },
        { "CallsTo", 1 },
        { "Windows", 0 },
        { "SetValue", 2 },
        { "Restart", 0 },
        { "AdvanceTime", 1 },
    };

    public static TheoryData<string> Names { get; } = [.. Parameters.Select(row => (string)row[0])];

    private BuiltinFunction Function(string name)
        => registry.FindFunction("Automation", name) ?? throw new InvalidOperationException($"Automation.{name} is not registered");

    private async Task<ScriptValue> Call(string name, params ScriptValue[] arguments)
        => await Function(name).Invoke(null, CallArguments.Of(arguments));

    private bool IsEmptyList(ScriptValue value)
        => value is ListValue { Count: 0 };

    private ScriptValue Seconds(double value)
        => DurationValue.FromTimeSpan(TimeSpan.FromSeconds(value));

    [Fact]
    public void ItRegistersTwentyFunctions()
        => Assert.Equal(20, registry.Functions.Count(function => function.Owner == "Automation"));

    [Fact]
    public void AutomationIsANamespace()
        => Assert.Contains("Automation", registry.Namespaces);

    [Theory]
    [MemberData(nameof(Parameters))]
    public void ParametersFollowTheLibrarySpecification(string name, string expected)
        => Assert.Equal(expected, string.Join(',', Function(name).Parameters.Select(parameter => parameter.Name)));

    [Theory]
    [MemberData(nameof(Required))]
    public void RequiredParameterCountsFollowTheLibrarySpecification(string name, int required)
        => Assert.Equal(required, Function(name).Parameters.Count(parameter => parameter.IsRequired));

    [Theory]
    [MemberData(nameof(Names))]
    public void EveryFunctionHasASummary(string name)
        => Assert.False(string.IsNullOrWhiteSpace(Function(name).Summary));

    [Theory]
    [MemberData(nameof(Names))]
    public void NoFunctionNeedsAPermission(string name)
        => Assert.Null(Function(name).Permission);

    [Fact]
    public void OnlyWaitUntilSuspendsForTheAnalyzer()
        => Assert.Equal(["WaitUntil"], registry.Functions.Where(function => function.Owner == "Automation" && function.Suspends).Select(function => function.Name));

    [Fact]
    public void DefaultsMatchTheSpecification()
    {
        Assert.True(Function("TypeText").Parameters[2].Default is BooleanValue { Value: true });
        Assert.True(Function("Scroll").Parameters[1].Default is IntegerValue { Value: 0 });
        Assert.Equal(TimeSpan.FromSeconds(5), ((DurationValue)Function("WaitUntil").Parameters[1].Default!).ToTimeSpan());
        Assert.True(Function("PressKey").Parameters[1].Default is ListValue);
    }

    [Theory]
    [InlineData("Click")]
    [InlineData("DoubleClick")]
    [InlineData("RightClick")]
    [InlineData("Hover")]
    [InlineData("Text")]
    [InlineData("Focus")]
    public async Task FunctionsOutsideATestThrowUnsupportedError(string name)
    {
        host.SetupGet(item => item.IsTest).Returns(false);

        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Call(name, node));

        Assert.Equal("UnsupportedError", failure.Error.Kind.Name);
        Assert.Contains("test", failure.Message);
    }

    [Fact]
    public async Task EveryFunctionOutsideATestThrowsUnsupportedError()
    {
        host.SetupGet(item => item.IsTest).Returns(false);
        Dictionary<string, ScriptValue[]> arguments = new()
        {
            ["FindText"] = [new StringValue("a")],
            ["TypeText"] = [node, new StringValue("a")],
            ["Select"] = [node, node],
            ["PressKey"] = [node],
            ["Scroll"] = [node],
            ["WaitUntil"] = [new FunctionValue(new NativeCallable("c", (_, _) => ValueTask.FromResult<ScriptValue>(BooleanValue.True)))],
            ["Stub"] = [node, node],
            ["CallsTo"] = [node],
            ["SetValue"] = [node, node],
            ["AdvanceTime"] = [Seconds(1)],
        };

        foreach (BuiltinFunction function in registry.Functions.Where(function => function.Owner == "Automation"))
        {
            ScriptValue[] given = arguments.GetValueOrDefault(function.Name) ?? (function.Parameters.Any(parameter => parameter.IsRequired) ? [node] : []);
            ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await function.Invoke(null, CallArguments.Of(given)));
            Assert.Equal("UnsupportedError", failure.Error.Kind.Name);
        }
    }

    [Theory]
    [InlineData("Click")]
    [InlineData("DoubleClick")]
    [InlineData("RightClick")]
    [InlineData("Hover")]
    public async Task PointerFunctionsSendTheirKind(string name)
    {
        UiInputKind kind = Enum.Parse<UiInputKind>(name);
        ScriptValue result = await Call(name, node);

        Assert.IsType<NullValue>(result);
        ui.Verify(item => item.Pointer(kind, node, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task FindTextPassesTheTextAndNoWindow()
    {
        ScriptValue found = new StringValue("found");
        ui.Setup(item => item.FindText("Milk", null, It.IsAny<CancellationToken>())).ReturnsAsync(found);

        ScriptValue result = await Call("FindText", new StringValue("Milk"));

        Assert.Same(found, result);
    }

    [Fact]
    public async Task FindTextPassesAWindow()
    {
        ScriptValue window = new StringValue("window");
        ui.Setup(item => item.FindText("Milk", window, It.IsAny<CancellationToken>())).ReturnsAsync(node);

        ScriptValue result = await Call("FindText", new StringValue("Milk"), window);

        Assert.Same(node, result);
    }

    [Fact]
    public async Task FindTextNeedsAString()
        => await Assert.ThrowsAsync<ScriptException>(async () => await Call("FindText", new IntegerValue(1)));

    [Fact]
    public async Task TypeTextReplacesByDefault()
    {
        await Call("TypeText", node, new StringValue("Milk"));

        ui.Verify(item => item.TypeText(node, "Milk", true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TypeTextCanAppend()
    {
        await Function("TypeText").Invoke(null, new CallArguments { Positional = [node, new StringValue("Milk")], Named = [new("replace", BooleanValue.False)] });

        ui.Verify(item => item.TypeText(node, "Milk", false, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TypeTextNeedsAStringText()
        => await Assert.ThrowsAsync<ScriptException>(async () => await Call("TypeText", node, new IntegerValue(1)));

    [Fact]
    public async Task SelectForwardsTheValue()
    {
        ScriptValue value = new IntegerValue(2);

        await Call("Select", node, value);

        ui.Verify(item => item.Select(node, value, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TextReturnsTheDisplayedText()
    {
        ui.Setup(item => item.Text(node, It.IsAny<CancellationToken>())).ReturnsAsync("Count: 1");

        ScriptValue result = await Call("Text", node);

        Assert.Equal("Count: 1", ((StringValue)result).Text);
    }

    [Fact]
    public async Task PressKeyDefaultsToNoModifiers()
    {
        ScriptValue key = BuiltinEnumerations.Key.Member("Enter");

        await Call("PressKey", key);

        ui.Verify(item => item.PressKey(key, It.Is<ScriptValue>(modifiers => IsEmptyList(modifiers)), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PressKeyForwardsModifiers()
    {
        ScriptValue key = BuiltinEnumerations.Key.Member("A");
        ScriptValue modifiers = ListValue.Of([BuiltinEnumerations.Find("ModifierKey")!.Member("Control")]);

        await Call("PressKey", key, modifiers);

        ui.Verify(item => item.PressKey(key, modifiers, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ScrollDefaultsToZeroDeltas()
    {
        await Call("Scroll", node);

        ui.Verify(item => item.Scroll(node, 0, 0, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ScrollForwardsDeltasAsNumbers()
    {
        await Call("Scroll", node, new IntegerValue(3), new FloatValue(-1.5));

        ui.Verify(item => item.Scroll(node, 3, -1.5, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ScrollRejectsNonNumbers()
        => await Assert.ThrowsAsync<ScriptException>(async () => await Call("Scroll", node, new StringValue("x")));

    [Fact]
    public async Task FocusForwardsTheNode()
    {
        await Call("Focus", node);

        ui.Verify(item => item.Focus(node, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ScreenshotReturnsThePath()
    {
        ui.Setup(item => item.Screenshot(null, null, It.IsAny<CancellationToken>())).ReturnsAsync("/tmp/a.png");

        ScriptValue result = await Call("Screenshot");

        Assert.Equal("/tmp/a.png", ((StringValue)result).Text);
    }

    [Fact]
    public async Task ScreenshotForwardsWindowAndPath()
    {
        ScriptValue window = new StringValue("window");
        ui.Setup(item => item.Screenshot(window, "/x.png", It.IsAny<CancellationToken>())).ReturnsAsync("/x.png");

        await Call("Screenshot", window, new StringValue("/x.png"));

        ui.Verify(item => item.Screenshot(window, "/x.png", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TreeReturnsTheOutline()
    {
        ui.Setup(item => item.Tree(null, It.IsAny<CancellationToken>())).ReturnsAsync("Window");

        Assert.Equal("Window", ((StringValue)await Call("Tree")).Text);
    }

    [Fact]
    public async Task WaitUntilPassesTheConditionAndTheDefaultTimeout()
    {
        IScriptCallable condition = new NativeCallable("c", (_, _) => ValueTask.FromResult<ScriptValue>(BooleanValue.True));

        await Call("WaitUntil", new FunctionValue(condition));

        time.Verify(item => item.WaitUntil(condition, TimeSpan.FromSeconds(5), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task WaitUntilPassesATimeout()
    {
        IScriptCallable condition = new NativeCallable("c", (_, _) => ValueTask.FromResult<ScriptValue>(BooleanValue.True));

        await Call("WaitUntil", new FunctionValue(condition), Seconds(9));

        time.Verify(item => item.WaitUntil(condition, TimeSpan.FromSeconds(9), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task WaitUntilNeedsAFunction()
        => await Assert.ThrowsAsync<ScriptException>(async () => await Call("WaitUntil", new IntegerValue(1)));

    [Fact]
    public async Task StubInstallsTheReplacement()
    {
        ScriptValue replacement = new StringValue("r");

        await Call("Stub", node, replacement);

        stubs.Verify(item => item.Install(node, replacement), Times.Once);
    }

    [Fact]
    public async Task CallsToReturnsTheRecordedCalls()
    {
        ListValue calls = ListValue.Of([ListValue.Of([new IntegerValue(1)])]);
        stubs.Setup(item => item.CallsTo(node)).Returns(calls);

        Assert.Same(calls, await Call("CallsTo", node));
    }

    [Fact]
    public async Task WindowsReturnsTheOpenWindows()
    {
        ListValue windows = ListValue.Of([new StringValue("w")]);
        ui.Setup(item => item.Windows()).Returns(windows);

        Assert.Same(windows, await Call("Windows"));
    }

    [Fact]
    public async Task SetValueForwardsTheValue()
    {
        ScriptValue value = BooleanValue.True;

        await Call("SetValue", node, value);

        ui.Verify(item => item.SetValue(node, value, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AdvanceTimeForwardsTheDuration()
    {
        await Call("AdvanceTime", Seconds(30));

        time.Verify(item => item.Advance(TimeSpan.FromSeconds(30), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AdvanceTimeNeedsADuration()
        => await Assert.ThrowsAsync<ScriptException>(async () => await Call("AdvanceTime", new IntegerValue(30)));

    [Fact]
    public async Task RestartRequestsARestartAndUnwindsTheBody()
    {
        await Assert.ThrowsAsync<TestRestartException>(async () => await Call("Restart"));

        session.Verify(item => item.RequestRestart(null), Times.Once);
    }

    [Fact]
    public async Task RestartPassesTheStoredMap()
    {
        IReadOnlyDictionary<string, ScriptValue>? stored = null;
        session.Setup(item => item.RequestRestart(It.IsAny<IReadOnlyDictionary<string, ScriptValue>?>())).Callback<IReadOnlyDictionary<string, ScriptValue>?>(value => stored = value);
        MapValue map = MapValue.Of([new("todos", ListValue.Of([new IntegerValue(1)]))]);

        await Assert.ThrowsAsync<TestRestartException>(async () => await Call("Restart", map));

        Assert.True(stored!.ContainsKey("todos"));
    }

    [Fact]
    public async Task RestartRejectsAnythingButAMap()
    {
        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Call("Restart", new IntegerValue(1)));

        Assert.Equal("TypeError", failure.Error.Kind.Name);
        session.Verify(item => item.RequestRestart(It.IsAny<IReadOnlyDictionary<string, ScriptValue>?>()), Times.Never);
    }

    [Fact]
    public async Task RestartAcceptsAnExplicitNull()
    {
        await Assert.ThrowsAsync<TestRestartException>(async () => await Call("Restart", NullValue.Instance));

        session.Verify(item => item.RequestRestart(null), Times.Once);
    }

    [Fact]
    public async Task ErrorsOfTheServicesReachTheScript()
    {
        ui.Setup(item => item.Pointer(It.IsAny<UiInputKind>(), It.IsAny<ScriptValue>(), It.IsAny<CancellationToken>())).ThrowsAsync(ScriptException.NotFoundError("no node"));

        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Call("Click", node));

        Assert.Equal("NotFoundError", failure.Error.Kind.Name);
    }

    [Fact]
    public async Task NamedArgumentsWork()
    {
        await Function("Scroll").Invoke(null, new CallArguments { Positional = [node], Named = [new("deltaY", new IntegerValue(4))] });

        ui.Verify(item => item.Scroll(node, 0, 4, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UnknownNamedArgumentsAreRejected()
        => await Assert.ThrowsAsync<ScriptException>(async () => await Function("Click").Invoke(null, new CallArguments { Positional = [node], Named = [new("speed", new IntegerValue(4))] }));

    [Fact]
    public void TheDisabledHostIsNotATest()
        => Assert.False(new DisabledAutomationHost().IsTest);

    [Fact]
    public void TheDisabledHostDescribesTheLibraryWithoutRunning()
    {
        IBuiltinRegistry docs = new IBuiltinRegistry.Factory().Create();

        new AutomationLibrary(new DisabledAutomationHost()).Register(docs);

        Assert.NotNull(docs.FindFunction("Automation", "Click"));
    }

    [Fact]
    public async Task TheDisabledHostFailsEveryCall()
    {
        IBuiltinRegistry docs = new IBuiltinRegistry.Factory().Create();
        new AutomationLibrary(new DisabledAutomationHost()).Register(docs);

        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await docs.FindFunction("Automation", "Windows")!.Invoke(null, CallArguments.Empty));

        Assert.Equal("UnsupportedError", failure.Error.Kind.Name);
    }

    [Fact]
    public void TheDisabledHostRefusesItsServices()
    {
        DisabledAutomationHost disabled = new();

        Assert.Throws<ScriptException>(() => disabled.Ui);
        Assert.Throws<ScriptException>(() => disabled.Time);
        Assert.Throws<ScriptException>(() => disabled.Stubs);
        Assert.Throws<ScriptException>(() => disabled.Session);
    }
}
