namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class TestExecutorTests : IAsyncLifetime
{
    private readonly InstanceScheduler scheduler = new();
    private readonly Mock<ITestEnvironment> environment = new();
    private readonly Mock<ITestSession> session = new();
    private readonly List<string> executed = [];
    private readonly TemporaryFolder folder = new();
    private bool restartPending;
    private (bool Replace, IReadOnlyDictionary<string, ScriptValue> Stored) restart = (false, new Dictionary<string, ScriptValue>());
    private IReadOnlyList<string> unhandled = [];
    private IInstanceRun? current;

    public TestExecutorTests()
    {
        environment.SetupGet(item => item.Session).Returns(session.Object);
        session.SetupGet(item => item.Run).Returns(() => current);
        session.SetupGet(item => item.IsRestartPending).Returns(() => restartPending);
        session.SetupGet(item => item.UnhandledErrors).Returns(() => unhandled);
        session.SetupGet(item => item.ScreenshotDirectory).Returns(() => folder.Combine("shots"));
        session.Setup(item => item.TakeRestart()).Returns(() =>
        {
            restartPending = false;
            return restart;
        });
    }

    public Task InitializeAsync()
        => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await scheduler.DisposeAsync();
        folder.Dispose();
    }

    private StatementSyntax Statement(int index)
    {
        SourceSpan span = new SourceText("/a.ctrl", string.Join('\n', Enumerable.Repeat("break", 20))).GetSpan(index * 6, (index * 6) + 5);
        return new BreakStatementSyntax { Span = span };
    }

    private TestDefinition Definition(string name, string module, int statements)
    {
        SourceSpan span = new SourceText(module, "test").GetSpan(0, 4);
        Mock<IScriptScope> scope = new();
        scope.Setup(item => item.CreateChild()).Returns(() => new ScriptScope());
        return new TestDefinition { Name = name, ModulePath = module, Scope = scope.Object, Span = span, Syntax = new TestSyntax { Name = name, Span = span, Body = new BodySyntax { Statements = [.. Enumerable.Range(0, statements).Select(Statement)], Span = span } } };
    }

    private (Mock<IInstanceRun> Run, Mock<IEvaluator> Evaluator) Run(string name = "T", int statements = 3, string file = "/a.ctrl", Func<int, ValueTask<ScriptValue>>? behavior = null, params TestDefinition[] extra)
    {
        Mock<IEvaluator> evaluator = new();
        evaluator.Setup(item => item.Execute(It.IsAny<IReadOnlyList<StatementSyntax>>(), It.IsAny<IScriptScope>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns<IReadOnlyList<StatementSyntax>, IScriptScope, string, CancellationToken>((list, _, _, _) =>
        {
            int index = list[0].Span.Line - 1;
            executed.Add($"{name}:{index}");
            return behavior?.Invoke(index) ?? ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        });
        Mock<IScriptProgram> program = new();
        program.SetupGet(item => item.Definitions).Returns([.. extra, Definition(name, file, statements)]);
        Mock<IInstanceRun> run = new();
        run.SetupGet(item => item.Program).Returns(program.Object);
        run.SetupGet(item => item.File).Returns(file);
        run.SetupGet(item => item.Evaluator).Returns(evaluator.Object);
        run.SetupGet(item => item.Scheduler).Returns(scheduler);
        run.Setup(item => item.StartTask(It.IsAny<Func<CancellationToken, ValueTask<ScriptValue>>>(), It.IsAny<string>())).Returns<Func<CancellationToken, ValueTask<ScriptValue>>, string>((body, taskName) => scheduler.Start(body, taskName));
        current = run.Object;
        return (run, evaluator);
    }

    private async Task<TestOutcome> Execute(string name = "T", TimeSpan? wall = null)
        => await new TestExecutor().Execute(environment.Object, name, new TestRunRequest { File = "/a.ctrl", WallTimeout = wall ?? TimeSpan.FromSeconds(20) });

    private ScriptException Failure(string message, string kind = "AssertionError", string? frame = null)
    {
        ScriptException exception = ScriptException.Of(kind, message);
        if (frame is not null)
        {
            exception.Error.StackTrace.Items.Add(new StringValue(frame));
        }

        return exception;
    }

    [Fact]
    public async Task ATestWhoseStatementsAllRunPasses()
    {
        Run();

        TestOutcome outcome = await Execute();

        Assert.True(outcome.Passed);
        Assert.Null(outcome.Message);
        Assert.Equal("T", outcome.Name);
        Assert.Equal(["T:0", "T:1", "T:2"], executed);
    }

    [Fact]
    public async Task TheSessionIsToldWhichTestBegins()
    {
        Run("Adds");

        await Execute("Adds");

        session.Verify(item => item.Begin("Adds"), Times.Once);
    }

    [Fact]
    public async Task ATestWithoutStatementsPasses()
    {
        Run(statements: 0);

        Assert.True((await Execute()).Passed);
    }

    [Fact]
    public async Task EachStatementRunsUnderTheNameOfTheTest()
    {
        (_, Mock<IEvaluator> evaluator) = Run("Adds", 2);

        await Execute("Adds");

        evaluator.Verify(item => item.Execute(It.IsAny<IReadOnlyList<StatementSyntax>>(), It.IsAny<IScriptScope>(), "test Adds", It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task AllStatementsShareOneScope()
    {
        List<IScriptScope> scopes = [];
        (_, Mock<IEvaluator> evaluator) = Run();
        evaluator.Setup(item => item.Execute(It.IsAny<IReadOnlyList<StatementSyntax>>(), It.IsAny<IScriptScope>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns<IReadOnlyList<StatementSyntax>, IScriptScope, string, CancellationToken>((_, scope, _, _) =>
        {
            scopes.Add(scope);
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        });

        await Execute();

        Assert.Equal(3, scopes.Count);
        Assert.Single(scopes.Distinct());
    }

    [Fact]
    public async Task AnAssertionFailureFailsTheTestWithItsMessageAndKind()
    {
        Run(behavior: index => index == 1 ? throw Failure("Values are not equal") : ValueTask.FromResult<ScriptValue>(NullValue.Instance));

        TestOutcome outcome = await Execute();

        Assert.False(outcome.Passed);
        Assert.Equal("Values are not equal", outcome.Message);
        Assert.Equal("AssertionError", outcome.Kind);
    }

    [Fact]
    public async Task TheFailedStatementStopsTheTest()
    {
        Run(behavior: index => index == 1 ? throw Failure("x") : ValueTask.FromResult<ScriptValue>(NullValue.Instance));

        await Execute();

        Assert.Equal(["T:0", "T:1"], executed);
    }

    [Fact]
    public async Task TheLocationIsTheFirstFrameWithAPosition()
    {
        Run(behavior: _ => throw Failure("x", frame: "test T (/a.ctrl:12:5)"));

        TestOutcome outcome = await Execute();

        Assert.Equal("/a.ctrl:12", outcome.Location);
    }

    [Fact]
    public async Task FramesWithoutAPositionAreSkipped()
    {
        ScriptException failure = Failure("x", frame: "AssertEqual");
        failure.Error.StackTrace.Items.Add(new StringValue("test T (/b.ctrl:3:1)"));
        Run(behavior: _ => throw failure);

        TestOutcome outcome = await Execute();

        Assert.Equal("/b.ctrl:3", outcome.Location);
    }

    [Fact]
    public async Task AFailureWithoutFramesHasNoLocation()
    {
        Run(behavior: _ => throw Failure("x"));

        Assert.Null((await Execute()).Location);
    }

    [Theory]
    [InlineData("TypeError")]
    [InlineData("ValueError")]
    [InlineData("NotFoundError")]
    [InlineData("PermissionError")]
    [InlineData("TimeoutError")]
    public async Task EveryScriptErrorKindFailsTheTestAndIsReported(string kind)
    {
        Run(behavior: _ => throw Failure("m", kind));

        TestOutcome outcome = await Execute();

        Assert.False(outcome.Passed);
        Assert.Equal(kind, outcome.Kind);
    }

    [Fact]
    public async Task ExitFailsTheTest()
    {
        Run(behavior: _ => throw new ExitRequestedException(3));

        TestOutcome outcome = await Execute();

        Assert.False(outcome.Passed);
        Assert.Equal("UnexpectedExit", outcome.Kind);
        Assert.Contains("Exit(3)", outcome.Message);
    }

    [Fact]
    public async Task AnUnexpectedExceptionFailsTheTestInsteadOfTheRun()
    {
        Run(behavior: _ => throw new InvalidOperationException("kaboom"));

        TestOutcome outcome = await Execute();

        Assert.False(outcome.Passed);
        Assert.Equal("InternalError", outcome.Kind);
        Assert.Contains("kaboom", outcome.Message);
    }

    [Fact]
    public async Task ATestThatNeverFinishesFailsAfterTheWallTimeout()
    {
        Run(behavior: _ => new ValueTask<ScriptValue>(Task.Delay(Timeout.Infinite).ContinueWith<ScriptValue>(_ => NullValue.Instance)));

        TestOutcome outcome = await Execute(wall: TimeSpan.FromMilliseconds(150));

        Assert.False(outcome.Passed);
        Assert.Equal("TimeoutError", outcome.Kind);
        Assert.Contains("did not finish", outcome.Message);
    }

    [Fact]
    public async Task CallersCancellationIsNotATimeout()
    {
        Run(behavior: _ => new ValueTask<ScriptValue>(Task.Delay(Timeout.Infinite).ContinueWith<ScriptValue>(_ => NullValue.Instance)));
        using CancellationTokenSource source = new(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await new TestExecutor().Execute(environment.Object, "T", new TestRunRequest { File = "/a.ctrl" }, source.Token));
    }

    [Fact]
    public async Task UnhandledErrorsOfTheInstanceFailAnOtherwisePassingTest()
    {
        Run();
        unhandled = ["on Click: ValueError: bad"];

        TestOutcome outcome = await Execute();

        Assert.False(outcome.Passed);
        Assert.Equal("UnhandledError", outcome.Kind);
        Assert.Contains("on Click: ValueError: bad", outcome.Message);
    }

    [Fact]
    public async Task UnhandledErrorsAreAddedToAFailureMessage()
    {
        Run(behavior: _ => throw Failure("first"));
        unhandled = ["timer: boom"];

        TestOutcome outcome = await Execute();

        Assert.Equal("AssertionError", outcome.Kind);
        Assert.StartsWith("first\n", outcome.Message);
        Assert.Contains("timer: boom", outcome.Message);
    }

    [Fact]
    public async Task ErrorsRecordedByWindowsFailTheTest()
    {
        (Mock<IInstanceRun> run, _) = Run();
        Mock<IUiRuntime> ui = new();
        Mock<IWindowManager> manager = new();
        Mock<IWindowRegistry> registry = new();
        Mock<IWindowInstance> window = new();
        SourceSpan span = new SourceText("/a.ctrl", "window").GetSpan(0, 6);
        window.SetupGet(item => item.Definition).Returns(new WindowDefinition { Name = "MainWindow", ModulePath = "/a.ctrl", Scope = new Mock<IScriptScope>().Object, Span = span, Syntax = new WindowSyntax { Name = "MainWindow", Span = span } });
        window.SetupGet(item => item.Errors).Returns([new UiError { Source = "on Click", Message = "handler failed" }]);
        registry.SetupGet(item => item.Windows).Returns([window.Object]);
        manager.SetupGet(item => item.Registry).Returns(registry.Object);
        ui.SetupGet(item => item.Windows).Returns(manager.Object);
        Mock<IUiInspector> inspector = new();
        inspector.Setup(item => item.Screenshot(It.IsAny<IWindowInstance?>(), It.IsAny<CancellationToken>())).ReturnsAsync((ReadOnlyMemory<byte>)new byte[] { 1 });
        ui.SetupGet(item => item.Inspector).Returns(inspector.Object);
        run.SetupGet(item => item.Ui).Returns(ui.Object);

        TestOutcome outcome = await Execute();

        Assert.False(outcome.Passed);
        Assert.Contains("MainWindow on Click: handler failed", outcome.Message);
    }

    [Fact]
    public async Task AFailingTestWithoutWindowsHasNoScreenshots()
    {
        Run(behavior: _ => throw Failure("x"));

        TestOutcome outcome = await Execute();

        Assert.Empty(outcome.Screenshots);
        Assert.Null(outcome.Screenshot);
    }

    [Fact]
    public async Task APassingTestTakesNoScreenshots()
    {
        (Mock<IInstanceRun> run, _) = Run();
        Mock<IUiRuntime> ui = new();
        Mock<IWindowManager> manager = new();
        Mock<IWindowRegistry> registry = new();
        registry.SetupGet(item => item.Windows).Returns([]);
        manager.SetupGet(item => item.Registry).Returns(registry.Object);
        ui.SetupGet(item => item.Windows).Returns(manager.Object);
        run.SetupGet(item => item.Ui).Returns(ui.Object);

        await Execute();

        ui.VerifyGet(item => item.Inspector, Times.Never);
    }

    [Fact]
    public async Task AFailingTestSavesAScreenshotOfEachWindow()
    {
        (Mock<IInstanceRun> run, _) = Run("Adds", behavior: _ => throw Failure("x"));
        Mock<IUiRuntime> ui = new();
        Mock<IWindowManager> manager = new();
        Mock<IWindowRegistry> registry = new();
        Mock<IUiInspector> inspector = new();
        Mock<IWindowInstance> window = new();
        SourceSpan span = new SourceText("/a.ctrl", "window").GetSpan(0, 6);
        window.SetupGet(item => item.Definition).Returns(new WindowDefinition { Name = "MainWindow", ModulePath = "/a.ctrl", Scope = new Mock<IScriptScope>().Object, Span = span, Syntax = new WindowSyntax { Name = "MainWindow", Span = span } });
        window.SetupGet(item => item.Errors).Returns([]);
        registry.SetupGet(item => item.Windows).Returns([window.Object]);
        manager.SetupGet(item => item.Registry).Returns(registry.Object);
        ui.SetupGet(item => item.Windows).Returns(manager.Object);
        ui.SetupGet(item => item.Inspector).Returns(inspector.Object);
        inspector.Setup(item => item.Screenshot(It.IsAny<IWindowInstance?>(), It.IsAny<CancellationToken>())).ReturnsAsync((ReadOnlyMemory<byte>)new byte[] { 9 });
        run.SetupGet(item => item.Ui).Returns(ui.Object);

        TestOutcome outcome = await Execute("Adds");

        string path = Assert.Single(outcome.Screenshots);
        Assert.Equal(path, outcome.Screenshot);
        Assert.EndsWith("Adds-MainWindow.png", path);
        Assert.Equal([9], await File.ReadAllBytesAsync(path));
    }

    [Fact]
    public async Task AScreenshotFailureDoesNotHideTheTestFailure()
    {
        (Mock<IInstanceRun> run, _) = Run(behavior: _ => throw Failure("the real failure"));
        Mock<IUiRuntime> ui = new();
        ui.SetupGet(item => item.Windows).Throws(new InvalidOperationException("gone"));
        run.SetupGet(item => item.Ui).Returns(ui.Object);

        TestOutcome outcome = await Execute();

        Assert.Equal("the real failure", outcome.Message);
    }

    [Fact]
    public async Task TheNameOfAFailedTestIsMadeSafeForFiles()
    {
        (Mock<IInstanceRun> run, _) = Run("Adds/../x y", behavior: _ => throw Failure("x"));
        Mock<IUiRuntime> ui = new();
        Mock<IWindowManager> manager = new();
        Mock<IWindowRegistry> registry = new();
        Mock<IUiInspector> inspector = new();
        Mock<IWindowInstance> window = new();
        SourceSpan span = new SourceText("/a.ctrl", "window").GetSpan(0, 6);
        window.SetupGet(item => item.Definition).Returns(new WindowDefinition { Name = "W", ModulePath = "/a.ctrl", Scope = new Mock<IScriptScope>().Object, Span = span, Syntax = new WindowSyntax { Name = "W", Span = span } });
        window.SetupGet(item => item.Errors).Returns([]);
        registry.SetupGet(item => item.Windows).Returns([window.Object]);
        manager.SetupGet(item => item.Registry).Returns(registry.Object);
        ui.SetupGet(item => item.Windows).Returns(manager.Object);
        ui.SetupGet(item => item.Inspector).Returns(inspector.Object);
        inspector.Setup(item => item.Screenshot(It.IsAny<IWindowInstance?>(), It.IsAny<CancellationToken>())).ReturnsAsync((ReadOnlyMemory<byte>)new byte[] { 1 });
        run.SetupGet(item => item.Ui).Returns(ui.Object);

        TestOutcome outcome = await Execute("Adds/../x y");

        Assert.Equal(folder.Combine("shots"), Path.GetDirectoryName(outcome.Screenshot));
        Assert.DoesNotContain("..", Path.GetFileName(outcome.Screenshot!));
    }

    [Fact]
    public async Task AMissingTestFailsWithNotFound()
    {
        Run("Other");

        TestOutcome outcome = await Execute("Missing");

        Assert.False(outcome.Passed);
        Assert.Equal("NotFoundError", outcome.Kind);
    }

    [Fact]
    public async Task ATestWithoutARunFails()
    {
        current = null;

        TestOutcome outcome = await Execute();

        Assert.False(outcome.Passed);
        Assert.Equal("UnsupportedError", outcome.Kind);
    }

    [Fact]
    public async Task TheTestOfTheEntryFileIsPreferredOverAnImportedOneOfTheSameName()
    {
        List<string> modules = [];
        (_, Mock<IEvaluator> evaluator) = Run("Same", 1, "/a.ctrl", null, Definition("Same", "/lib.ctrl", 1));
        evaluator.Setup(item => item.Execute(It.IsAny<IReadOnlyList<StatementSyntax>>(), It.IsAny<IScriptScope>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns<IReadOnlyList<StatementSyntax>, IScriptScope, string, CancellationToken>((list, _, _, _) =>
        {
            modules.Add(list[0].Span.ToString());
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        });

        TestOutcome outcome = await Execute("Same");

        Assert.True(outcome.Passed);
        Assert.Single(modules);
        Assert.StartsWith("/a.ctrl", modules[0]);
    }

    [Fact]
    public async Task TheDurationIsMeasured()
    {
        Run(behavior: _ => new ValueTask<ScriptValue>(Task.Delay(30).ContinueWith<ScriptValue>(_ => NullValue.Instance)));

        TestOutcome outcome = await Execute();

        Assert.True(outcome.Duration >= TimeSpan.FromMilliseconds(20));
    }

    [Fact]
    public async Task ARestartRestartsTheEnvironmentAndContinuesInTheNewRun()
    {
        (_, _) = Run(behavior: index => index == 1 ? Restart(null) : ValueTask.FromResult<ScriptValue>(NullValue.Instance));
        environment.Setup(item => item.Restart(It.IsAny<bool>(), It.IsAny<IReadOnlyDictionary<string, ScriptValue>>(), It.IsAny<CancellationToken>())).Callback(() => Run("T", 3)).Returns(ValueTask.CompletedTask);

        TestOutcome outcome = await Execute();

        Assert.True(outcome.Passed, outcome.Message);
        Assert.Equal(["T:0", "T:1", "T:2"], executed);
        environment.Verify(item => item.Restart(false, It.IsAny<IReadOnlyDictionary<string, ScriptValue>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ARestartWithStoredValuesPassesThemOn()
    {
        Dictionary<string, ScriptValue> stored = new() { ["todos"] = new IntegerValue(1) };
        restart = (true, stored);
        Run(behavior: index => index == 0 ? Restart(stored) : ValueTask.FromResult<ScriptValue>(NullValue.Instance));
        environment.Setup(item => item.Restart(It.IsAny<bool>(), It.IsAny<IReadOnlyDictionary<string, ScriptValue>>(), It.IsAny<CancellationToken>())).Callback(() => Run("T", 3)).Returns(ValueTask.CompletedTask);

        await Execute();

        environment.Verify(item => item.Restart(true, stored, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TheStatementThatRestartsIsNotRepeated()
    {
        Run(behavior: index => index == 0 ? Restart(null) : ValueTask.FromResult<ScriptValue>(NullValue.Instance));
        environment.Setup(item => item.Restart(It.IsAny<bool>(), It.IsAny<IReadOnlyDictionary<string, ScriptValue>>(), It.IsAny<CancellationToken>())).Callback(() => Run("T", 3)).Returns(ValueTask.CompletedTask);

        await Execute();

        Assert.Equal(["T:0", "T:1", "T:2"], executed);
    }

    [Fact]
    public async Task SeveralRestartsAreSupported()
    {
        int restarts = 0;
        ValueTask<ScriptValue> Behave(int index)
            => index is 0 or 1 && restarts < 2 ? Restart(null, () => restarts++) : ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        Run(behavior: Behave);
        environment.Setup(item => item.Restart(It.IsAny<bool>(), It.IsAny<IReadOnlyDictionary<string, ScriptValue>>(), It.IsAny<CancellationToken>())).Callback(() => Run("T", 3, behavior: Behave)).Returns(ValueTask.CompletedTask);

        TestOutcome outcome = await Execute();

        Assert.True(outcome.Passed, outcome.Message);
        environment.Verify(item => item.Restart(It.IsAny<bool>(), It.IsAny<IReadOnlyDictionary<string, ScriptValue>>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task AFailedRestartFailsTheTest()
    {
        Run(behavior: index => index == 0 ? Restart(null) : ValueTask.FromResult<ScriptValue>(NullValue.Instance));
        environment.Setup(item => item.Restart(It.IsAny<bool>(), It.IsAny<IReadOnlyDictionary<string, ScriptValue>>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InstanceStartException(InstanceStartFailure.Failed, "on Start threw"));

        TestOutcome outcome = await Execute();

        Assert.False(outcome.Passed);
        Assert.Equal("StartError", outcome.Kind);
        Assert.Contains("on Start threw", outcome.Message);
    }

    [Fact]
    public async Task ARestartSignalWithoutARequestFailsTheTest()
    {
        Run(behavior: _ => throw new TestRestartException());

        TestOutcome outcome = await Execute();

        Assert.False(outcome.Passed);
    }

    [Fact]
    public async Task LocalsOfTheBodySurviveARestart()
    {
        List<IScriptScope> scopes = [];
        (_, Mock<IEvaluator> evaluator) = Run(behavior: index => index == 0 ? Restart(null) : ValueTask.FromResult<ScriptValue>(NullValue.Instance));
        evaluator.Setup(item => item.Execute(It.IsAny<IReadOnlyList<StatementSyntax>>(), It.IsAny<IScriptScope>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns<IReadOnlyList<StatementSyntax>, IScriptScope, string, CancellationToken>((list, scope, _, _) =>
        {
            if (scopes.Count == 0)
            {
                scope.Declare("saved", new IntegerValue(7));
            }

            scopes.Add(scope);
            return list[0].Span.Line == 1 ? Restart(null) : ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        });
        environment.Setup(item => item.Restart(It.IsAny<bool>(), It.IsAny<IReadOnlyDictionary<string, ScriptValue>>(), It.IsAny<CancellationToken>())).Callback(() =>
        {
            (_, Mock<IEvaluator> second) = Run("T", 3);
            second.Setup(item => item.Execute(It.IsAny<IReadOnlyList<StatementSyntax>>(), It.IsAny<IScriptScope>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns<IReadOnlyList<StatementSyntax>, IScriptScope, string, CancellationToken>((_, scope, _, _) =>
            {
                scopes.Add(scope);
                return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
            });
        }).Returns(ValueTask.CompletedTask);

        await Execute();

        Variable carried = scopes[^1].FindLocal("saved")!;
        Assert.Equal(7, ((IntegerValue)carried.Read()).Value);
    }

    private ValueTask<ScriptValue> Restart(IReadOnlyDictionary<string, ScriptValue>? stored, Action? count = null)
    {
        count?.Invoke();
        restartPending = true;
        return ValueTask.FromException<ScriptValue>(new TestRestartException());
    }
}
