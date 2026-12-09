namespace Markwardt.ControlScript.Tests;

public sealed class DebouncedFunctionTests : IAsyncLifetime
{
    private readonly SchedulerHarness h = new();
    private readonly List<string> printed = [];

    public Task InitializeAsync()
        => Task.CompletedTask;

    public async Task DisposeAsync()
        => await h.DisposeAsync();

    private async Task<IScriptProgram> Load(string text, bool withPolicies = true)
    {
        Mock<IOutput> output = new();
        output.Setup(sink => sink.Print(It.IsAny<string>(), It.IsAny<CancellationToken>())).Callback<string, CancellationToken>((line, _) =>
        {
            lock (printed)
            {
                printed.Add(line);
            }
        }).Returns(ValueTask.CompletedTask);
        Mock<IPathContext> paths = new();
        paths.SetupGet(context => context.WorkingDirectory).Returns("/app");
        paths.Setup(context => context.ResolveSymbolicLinks(It.IsAny<string>())).Returns<string>(path => path);
        IBuiltinRegistry registry = new IBuiltinRegistry.Factory().Create();
        ValueOperations operations = new(registry);
        new CoreLibraries(operations, h.Clock, output.Object, paths.Object).Register(registry);
        InMemoryModuleSource source = new InMemoryModuleSource().Add("/app/Main.ctrl", text);
        ProgramLoader loader = new(source, new ISourceParser.Factory().Create(), registry, operations, new ImportResolver(source, paths.Object), paths.Object);
        IScriptProgram program = await loader.Load("/app/Main.ctrl", new ProgramLoadOptions { Reactive = h.Graph, Policies = withPolicies ? new FunctionPolicies(h.Scheduler, h.Clock) : null });
        await h.Scheduler.Run(async () => await program.Initialize());
        return program;
    }

    private async Task<ScriptValue> Call(IScriptProgram program, string function, params ScriptValue[] arguments)
        => await h.Await(h.Start(async token => await program.CallFunction(function, CallArguments.Of(arguments), token)));

    private IReadOnlyList<string> Printed()
    {
        lock (printed)
        {
            return [.. printed];
        }
    }

    [Fact]
    public async Task OnlyTheLastCallOfABurstRunsAfterTheQuietPeriod()
    {
        IScriptProgram program = await Load("@Debounced(300Milliseconds)\nfunction Search(query)\n  Print(\"search {query}\")\n");

        await Call(program, "Search", new StringValue("a"));
        await h.Advance(TimeSpan.FromMilliseconds(100));
        await Call(program, "Search", new StringValue("ab"));
        await h.Advance(TimeSpan.FromMilliseconds(100));
        await Call(program, "Search", new StringValue("abc"));
        await h.Advance(TimeSpan.FromMilliseconds(299));
        Assert.Empty(Printed());
        await h.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Equal(["search abc"], Printed());
    }

    [Fact]
    public async Task CallsReturnNullImmediatelyAndRunNothingBeforeTheDelay()
    {
        IScriptProgram program = await Load("@Debounced(1Second)\nfunction Search(query)\n  Print(\"search {query}\")\n  42\n");

        ScriptValue result = await Call(program, "Search", new StringValue("a"));

        Assert.IsType<NullValue>(result);
        Assert.Empty(Printed());
    }

    [Fact]
    public async Task CallsSeparatedByTheQuietPeriodAllRun()
    {
        IScriptProgram program = await Load("@Debounced(50Milliseconds)\nfunction Search(query)\n  Print(\"search {query}\")\n");

        await Call(program, "Search", new StringValue("a"));
        await h.Advance(TimeSpan.FromMilliseconds(50));
        await Call(program, "Search", new StringValue("b"));
        await h.Advance(TimeSpan.FromMilliseconds(50));

        Assert.Equal(["search a", "search b"], Printed());
    }

    [Fact]
    public async Task EachDebouncedFunctionKeepsItsOwnState()
    {
        IScriptProgram program = await Load("@Debounced(100Milliseconds)\nfunction First()\n  Print(\"first\")\n\n@Debounced(100Milliseconds)\nfunction Second()\n  Print(\"second\")\n");

        await Call(program, "First");
        await Call(program, "Second");
        await h.Advance(TimeSpan.FromMilliseconds(100));

        Assert.Equal(["first", "second"], Printed().Order());
    }

    [Fact]
    public async Task DelayedCallRunsAsItsOwnRootTaskThatCancellingTheCallerDoesNotStop()
    {
        IScriptProgram program = await Load("@Debounced(100Milliseconds)\nfunction Search()\n  Print(\"ran\")\n");

        TaskHandle caller = h.Start(async token => await program.CallFunction("Search", CallArguments.Of(), token));
        await h.Await(caller);
        caller.Cancel();
        await h.Advance(TimeSpan.FromMilliseconds(100));

        Assert.Equal(["ran"], Printed());
    }

    [Fact]
    public async Task ArgumentsAreCheckedWhenCalledNotWhenTheDelayEnds()
    {
        IScriptProgram program = await Load("@Debounced(100Milliseconds)\nfunction Search(query)\n  Print(query)\n");

        await Assert.ThrowsAsync<ScriptException>(async () => await Call(program, "Search"));
        await h.Advance(TimeSpan.FromMilliseconds(100));

        Assert.Empty(Printed());
    }

    [Fact]
    public async Task FunctionsWithoutTheAnnotationRunAtOnce()
    {
        IScriptProgram program = await Load("function Search(query)\n  Print(\"search {query}\")\n");

        await Call(program, "Search", new StringValue("a"));

        Assert.Equal(["search a"], Printed());
    }

    [Fact]
    public async Task WithoutPoliciesTheAnnotationIsMetadataOnly()
    {
        IScriptProgram program = await Load("@Debounced(1Second)\nfunction Search(query)\n  Print(\"search {query}\")\n", withPolicies: false);

        await Call(program, "Search", new StringValue("a"));

        Assert.Equal(["search a"], Printed());
    }
}
