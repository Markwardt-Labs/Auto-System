namespace Markwardt.ControlScript.Tests;

public sealed class TestRunnerTests
{
    private readonly Mock<ITestEnvironmentFactory> factory = new();
    private readonly Mock<ITestExecutor> executor = new();
    private readonly List<Mock<ITestEnvironment>> created = [];
    private readonly List<string> executed = [];
    private readonly Queue<Func<ITestEnvironment>> queue = new();

    public TestRunnerTests()
    {
        factory.Setup(item => item.Create(It.IsAny<TestRunRequest>(), It.IsAny<CancellationToken>())).Returns<TestRunRequest, CancellationToken>((_, _) => ValueTask.FromResult(queue.Dequeue()()));
        executor.Setup(item => item.Execute(It.IsAny<ITestEnvironment>(), It.IsAny<string>(), It.IsAny<TestRunRequest>(), It.IsAny<CancellationToken>())).Returns<ITestEnvironment, string, TestRunRequest, CancellationToken>((_, name, _, _) =>
        {
            executed.Add(name);
            return ValueTask.FromResult(new TestOutcome { Name = name, Passed = true });
        });
    }

    private TestRunner Runner()
        => new(factory.Object, executor.Object);

    private TestDefinition Definition(string name, string module)
    {
        SourceSpan span = new SourceText(module, "test").GetSpan(0, 4);
        return new TestDefinition { Name = name, ModulePath = module, Scope = new Mock<IScriptScope>().Object, Span = span, Syntax = new TestSyntax { Name = name, Span = span, Body = new BodySyntax { Statements = [], Span = span } } };
    }

    private Mock<ITestEnvironment> Environment(string file, params string[] names)
        => Environment(file, [.. names.Select(name => Definition(name, file))]);

    private Mock<ITestEnvironment> Environment(string file, IReadOnlyList<TestDefinition> tests)
    {
        Mock<IInstance> instance = new();
        instance.SetupGet(item => item.File).Returns(file);
        instance.SetupGet(item => item.Tests).Returns(tests);
        Mock<ITestEnvironment> environment = new();
        environment.SetupGet(item => item.Instance).Returns(instance.Object);
        environment.SetupGet(item => item.Session).Returns(new Mock<ITestSession>().Object);
        created.Add(environment);
        return environment;
    }

    private void Queue(params Mock<ITestEnvironment>[] environments)
    {
        foreach (Mock<ITestEnvironment> environment in environments)
        {
            queue.Enqueue(() => environment.Object);
        }
    }

    [Fact]
    public async Task ItRunsEveryTestInDeclarationOrder()
    {
        Queue(Environment("/a.ctrl", "One", "Two", "Three"), Environment("/a.ctrl", "One", "Two", "Three"), Environment("/a.ctrl", "One", "Two", "Three"));

        TestReport report = await Runner().Run(new TestRunRequest { File = "/a.ctrl" });

        Assert.Equal(["One", "Two", "Three"], executed);
        Assert.Equal(["One", "Two", "Three"], report.Results.Select(result => result.Name));
    }

    [Fact]
    public async Task EachTestGetsAFreshEnvironment()
    {
        Queue(Environment("/a.ctrl", "One", "Two"), Environment("/a.ctrl", "One", "Two"));

        await Runner().Run(new TestRunRequest { File = "/a.ctrl" });

        factory.Verify(item => item.Create(It.IsAny<TestRunRequest>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
        Assert.NotSame(created[0].Object, created[1].Object);
    }

    [Fact]
    public async Task TheFirstEnvironmentIsReusedForTheFirstTest()
    {
        Mock<ITestEnvironment> first = Environment("/a.ctrl", "One", "Two");
        Queue(first, Environment("/a.ctrl", "One", "Two"));

        await Runner().Run(new TestRunRequest { File = "/a.ctrl" });

        executor.Verify(item => item.Execute(first.Object, "One", It.IsAny<TestRunRequest>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task EveryEnvironmentIsDisposedOnce()
    {
        Queue(Environment("/a.ctrl", "One", "Two"), Environment("/a.ctrl", "One", "Two"));

        await Runner().Run(new TestRunRequest { File = "/a.ctrl" });

        foreach (Mock<ITestEnvironment> environment in created)
        {
            environment.Verify(item => item.DisposeAsync(), Times.Once);
        }
    }

    [Fact]
    public async Task AFileWithoutTestsRunsNothing()
    {
        Queue(Environment("/a.ctrl"));

        TestReport report = await Runner().Run(new TestRunRequest { File = "/a.ctrl" });

        Assert.Empty(report.Results);
        Assert.True(report.Passed);
        created[0].Verify(item => item.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task AnExactFilterRunsOneTest()
    {
        Queue(Environment("/a.ctrl", "Adds", "AddsMore", "Subtracts"));

        TestReport report = await Runner().Run(new TestRunRequest { File = "/a.ctrl", Filter = "Adds" });

        Assert.Equal(["Adds"], executed);
        Assert.Single(report.Results);
    }

    [Fact]
    public async Task AFilterMatchesPartsOfTheNameIgnoringCase()
    {
        Queue(Environment("/a.ctrl", "AddingATodo", "RemovingATodo", "Sorting"), Environment("/a.ctrl", "AddingATodo", "RemovingATodo", "Sorting"));

        await Runner().Run(new TestRunRequest { File = "/a.ctrl", Filter = "atodo" });

        Assert.Equal(["AddingATodo", "RemovingATodo"], executed);
    }

    [Fact]
    public async Task AFilterWithAStarMatchesAnyText()
    {
        Queue(Environment("/a.ctrl", "AddsOne", "AddsTwo", "Removes"), Environment("/a.ctrl", "AddsOne", "AddsTwo", "Removes"));

        await Runner().Run(new TestRunRequest { File = "/a.ctrl", Filter = "Adds*" });

        Assert.Equal(["AddsOne", "AddsTwo"], executed);
    }

    [Fact]
    public async Task AStarFilterIsAnchored()
    {
        Queue(Environment("/a.ctrl", "AddsOne", "OneAdds"));

        await Runner().Run(new TestRunRequest { File = "/a.ctrl", Filter = "Adds*" });

        Assert.Equal(["AddsOne"], executed);
    }

    [Fact]
    public async Task AStarFilterEscapesOtherRegularExpressionCharacters()
    {
        Queue(Environment("/a.ctrl", "AddsOne", "Ad.dsOne"));

        await Runner().Run(new TestRunRequest { File = "/a.ctrl", Filter = "Ad.ds*" });

        Assert.Equal(["Ad.dsOne"], executed);
    }

    [Fact]
    public async Task AFilterThatMatchesNothingIsNotFound()
    {
        Queue(Environment("/a.ctrl", "Adds", "Subtracts"));

        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Runner().Run(new TestRunRequest { File = "/a.ctrl", Filter = "Missing" }));

        Assert.Equal("NotFoundError", failure.Error.Kind.Name);
        Assert.Contains("Adds, Subtracts", failure.Message);
        created[0].Verify(item => item.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task AFilterOnAFileWithoutTestsIsNotAnError()
    {
        Queue(Environment("/a.ctrl"));

        TestReport report = await Runner().Run(new TestRunRequest { File = "/a.ctrl", Filter = "Missing" });

        Assert.Empty(report.Results);
    }

    [Fact]
    public async Task AnEmptyFilterRunsEverything()
    {
        Queue(Environment("/a.ctrl", "One", "Two"), Environment("/a.ctrl", "One", "Two"));

        await Runner().Run(new TestRunRequest { File = "/a.ctrl", Filter = string.Empty });

        Assert.Equal(2, executed.Count);
    }

    [Fact]
    public async Task OnlyTestsOfTheEntryFileRun()
    {
        Mock<ITestEnvironment> environment = Environment("/a.ctrl", [Definition("Own", "/a.ctrl"), Definition("Imported", "/lib.ctrl")]);
        Queue(environment);

        await Runner().Run(new TestRunRequest { File = "/a.ctrl" });

        Assert.Equal(["Own"], executed);
    }

    [Fact]
    public async Task ImportedTestsRunWhenTheEntryFileHasNone()
    {
        Queue(Environment("/a.ctrl", [Definition("Imported", "/lib.ctrl")]));

        await Runner().Run(new TestRunRequest { File = "/a.ctrl" });

        Assert.Equal(["Imported"], executed);
    }

    [Fact]
    public async Task DuplicateNamesRunOnce()
    {
        Queue(Environment("/a.ctrl", [Definition("Same", "/a.ctrl"), Definition("Same", "/a.ctrl")]));

        await Runner().Run(new TestRunRequest { File = "/a.ctrl" });

        Assert.Equal(["Same"], executed);
    }

    [Fact]
    public async Task TheRequestReachesTheFactoryWithAnAbsolutePath()
    {
        TestRunRequest? seen = null;
        factory.Setup(item => item.Create(It.IsAny<TestRunRequest>(), It.IsAny<CancellationToken>())).Callback<TestRunRequest, CancellationToken>((request, _) => seen = request).Returns(() => ValueTask.FromResult(Environment("/a.ctrl").Object));

        await Runner().Run(new TestRunRequest { File = "a.ctrl", Live = true });

        Assert.Equal(Path.GetFullPath("a.ctrl"), seen!.File);
        Assert.True(seen.Live);
    }

    [Fact]
    public async Task TheReportCarriesTheFullPath()
    {
        Queue(Environment("/a.ctrl"));

        TestReport report = await Runner().Run(new TestRunRequest { File = "/a.ctrl" });

        Assert.Equal("/a.ctrl", report.File);
    }

    [Fact]
    public async Task FailuresAreReportedAndTheRunContinues()
    {
        Queue(Environment("/a.ctrl", "One", "Two"), Environment("/a.ctrl", "One", "Two"));
        executor.Setup(item => item.Execute(It.IsAny<ITestEnvironment>(), "One", It.IsAny<TestRunRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(new TestOutcome { Name = "One", Passed = false, Message = "bad" });

        TestReport report = await Runner().Run(new TestRunRequest { File = "/a.ctrl" });

        Assert.False(report.Passed);
        Assert.Equal(1, report.Failed);
        Assert.Equal(2, report.Results.Count);
    }

    [Fact]
    public async Task AStartFailureOfALaterTestFailsThatTestOnly()
    {
        Queue(Environment("/a.ctrl", "One", "Two", "Three"));
        queue.Enqueue(() => throw new InstanceStartException(InstanceStartFailure.Failed, "on Start threw"));
        Queue(Environment("/a.ctrl", "One", "Two", "Three"));

        TestReport report = await Runner().Run(new TestRunRequest { File = "/a.ctrl" });

        Assert.Equal([true, false, true], report.Results.Select(result => result.Passed));
        Assert.Equal("StartError", report.Results[1].Kind);
        Assert.Contains("on Start threw", report.Results[1].Message);
        Assert.Equal(["One", "Three"], executed);
    }

    [Fact]
    public async Task AFileThatCannotBeLoadedThrowsBeforeAnyTestRuns()
    {
        queue.Enqueue(() => throw new InstanceStartException(InstanceStartFailure.Diagnostics, "has errors"));

        InstanceStartException failure = await Assert.ThrowsAsync<InstanceStartException>(async () => await Runner().Run(new TestRunRequest { File = "/a.ctrl" }));

        Assert.Equal(InstanceStartFailure.Diagnostics, failure.Failure);
        Assert.Empty(executed);
    }

    [Fact]
    public async Task ALaterLoadFailureOtherThanStartupPropagates()
    {
        Queue(Environment("/a.ctrl", "One", "Two"));
        queue.Enqueue(() => throw new InstanceStartException(InstanceStartFailure.NotFound, "gone"));

        await Assert.ThrowsAsync<InstanceStartException>(async () => await Runner().Run(new TestRunRequest { File = "/a.ctrl" }));
    }

    [Fact]
    public async Task TheEnvironmentIsDisposedWhenTheExecutorThrows()
    {
        Mock<ITestEnvironment> environment = Environment("/a.ctrl", "One");
        Queue(environment);
        executor.Setup(item => item.Execute(It.IsAny<ITestEnvironment>(), It.IsAny<string>(), It.IsAny<TestRunRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("boom"));

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await Runner().Run(new TestRunRequest { File = "/a.ctrl" }));

        environment.Verify(item => item.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task CancellationStopsTheRun()
    {
        Queue(Environment("/a.ctrl", "One"));
        using CancellationTokenSource source = new();
        executor.Setup(item => item.Execute(It.IsAny<ITestEnvironment>(), It.IsAny<string>(), It.IsAny<TestRunRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(new OperationCanceledException());

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await Runner().Run(new TestRunRequest { File = "/a.ctrl" }, source.Token));
    }

    [Fact]
    public async Task TheReportHasADuration()
    {
        Queue(Environment("/a.ctrl", "One"), Environment("/a.ctrl", "One"));

        TestReport report = await Runner().Run(new TestRunRequest { File = "/a.ctrl" });

        Assert.True(report.Duration >= TimeSpan.Zero);
    }

    [Fact]
    public void TheRunnerFactoryBuildsARunner()
    {
        Mock<IWindowHostProvider> hosts = new();

        Assert.NotNull(new TestRunnerFactory().Create(hosts.Object, "/shots"));
    }
}
