namespace Markwardt.ControlScript.Tests;

public sealed class ReloadHandoffTests
{
    private readonly ScriptHarness harness = new();

    private async Task<(IScriptProgram Previous, IScriptProgram Next, ReloadHandoff Handoff)> Create(string before, string after)
    {
        IScriptProgram previous = await harness.LoadText(before);
        harness.Source.Add("/app/Main.ctrl", after);
        IScriptProgram next = await harness.Load("/app/Main.ctrl");
        ReloadHandoff handoff = new();
        handoff.Prepare(previous, [], next);
        return (previous, next, handoff);
    }

    private StateDeclarationSyntax Declaration(IScriptProgram program, string name)
        => program.Definitions.OfType<StateDefinition>().Single(state => state.Name == name).Syntax;

    private IStateCell Cell(IScriptProgram program, string name)
        => program.Definitions.OfType<StateDefinition>().Single(state => state.Name == name).Variable.State!;

    [Fact]
    public async Task ASameNamedStateTakesTheOldCell()
    {
        (IScriptProgram previous, IScriptProgram next, ReloadHandoff handoff) = await Create("state count = 5\n", "state count = 0\n");
        Assert.Same(Cell(previous, "count"), handoff.Take(Declaration(next, "count"), next.Entry.Scope));
        Assert.Equal(["count"], handoff.Kept);
    }

    [Fact]
    public async Task ANewStateStartsFromItsInitializer()
    {
        (_, IScriptProgram next, ReloadHandoff handoff) = await Create("state count = 5\n", "state fresh = 1\n");
        Assert.Null(handoff.Take(Declaration(next, "fresh"), next.Entry.Scope));
        Assert.Equal(["fresh"], handoff.New);
        Assert.Empty(handoff.Kept);
    }

    [Fact]
    public async Task FormerlyTakesTheCellOfTheOldName()
    {
        (IScriptProgram previous, IScriptProgram next, ReloadHandoff handoff) = await Create("state items = 5\n", "state entries = 0 formerly items\n");
        Assert.Same(Cell(previous, "items"), handoff.Take(Declaration(next, "entries"), next.Entry.Scope));
        Assert.Equal(["entries"], handoff.Kept);
    }

    [Fact]
    public async Task ACellIsHandedOutOnlyOnce()
    {
        (_, IScriptProgram next, ReloadHandoff handoff) = await Create("state count = 5\n", "state count = 0\nstate other = 0 formerly count\n");
        Assert.NotNull(handoff.Take(Declaration(next, "count"), next.Entry.Scope));
        Assert.Null(handoff.Take(Declaration(next, "other"), next.Entry.Scope));
    }

    [Fact]
    public async Task DroppedStatesAreListedAndWarnWhenTheyHeldData()
    {
        (_, IScriptProgram next, ReloadHandoff handoff) = await Create("state gone = 7\nstate empty = 0\nstate text = \"\"\nstate list = [1]\n", "state kept = 0\n");
        handoff.Take(Declaration(next, "kept"), next.Entry.Scope);
        handoff.Finish();
        Assert.Equal(["empty", "gone", "list", "text"], handoff.Dropped.Order());
        Assert.Equal(2, handoff.Warnings.Count);
        Assert.Contains(handoff.Warnings, warning => warning.Contains("'gone'", StringComparison.Ordinal));
        Assert.Contains(handoff.Warnings, warning => warning.Contains("'list'", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ATakenStateIsNeverDropped()
    {
        (_, IScriptProgram next, ReloadHandoff handoff) = await Create("state a = 1\n", "state a = 0\n");
        handoff.Take(Declaration(next, "a"), next.Entry.Scope);
        handoff.Finish();
        Assert.Empty(handoff.Dropped);
    }

    [Fact]
    public async Task ResetMovesAStateFromKeptToResetWithTheReasonAndWarnsWhenItHeldData()
    {
        (_, IScriptProgram next, ReloadHandoff handoff) = await Create("state count = 5\n", "state count = 0\n");
        StateDeclarationSyntax declaration = Declaration(next, "count");
        handoff.Take(declaration, next.Entry.Scope);
        handoff.Reset(declaration, next.Entry.Scope, "cannot convert");
        Assert.Empty(handoff.Kept);
        ReloadReset reset = Assert.Single(handoff.Resets);
        Assert.Equal("count", reset.Name);
        Assert.Equal("cannot convert", reset.Reason);
        Assert.Single(handoff.Warnings);
    }

    [Fact]
    public async Task ResettingAnInitialValueDoesNotWarn()
    {
        (_, IScriptProgram next, ReloadHandoff handoff) = await Create("state count = 0\n", "state count = 0\n");
        StateDeclarationSyntax declaration = Declaration(next, "count");
        handoff.Take(declaration, next.Entry.Scope);
        handoff.Reset(declaration, next.Entry.Scope, "x");
        Assert.Empty(handoff.Warnings);
    }

    [Fact]
    public async Task AfterCompleteNothingIsHandedOut()
    {
        (_, IScriptProgram next, ReloadHandoff handoff) = await Create("state count = 5\n", "state count = 0\n");
        handoff.Complete();
        Assert.Null(handoff.Take(Declaration(next, "count"), next.Entry.Scope));
    }

    [Fact]
    public async Task AScopeThatIsNotAModuleOrWindowGetsNothing()
    {
        (_, IScriptProgram next, ReloadHandoff handoff) = await Create("state count = 5\n", "state count = 0\n");
        Assert.Null(handoff.Take(Declaration(next, "count"), next.Entry.Scope.CreateChild()));
    }

    [Fact]
    public async Task WindowStatesAreMatchedByWindowNameWhileTheWindowIsRebuilt()
    {
        IScriptProgram previous = await harness.LoadText("window MainWindow\n  Title: \"x\"\n  state draft = \"\"\n");
        harness.Source.Add("/app/Main.ctrl", "window MainWindow\n  Title: \"x\"\n  state draft = \"\"\n");
        IScriptProgram next = await harness.Load("/app/Main.ctrl");
        Mock<IWindowInstance> window = new();
        ScriptScope scope = new(previous.Entry.Scope);
        IStateCell cell = harness.Reactive.CreateState("draft", new StringValue("typed"));
        Variable variable = new("draft", VariableKind.State);
        variable.Attach(cell);
        scope.Add(variable);
        window.SetupGet(candidate => candidate.Scope).Returns(scope);
        window.SetupGet(candidate => candidate.ComponentScopes).Returns([]);
        window.SetupGet(candidate => candidate.Definition).Returns(previous.Definitions.OfType<WindowDefinition>().Single());
        ReloadHandoff handoff = new();
        handoff.Prepare(previous, [window.Object], next);
        StateDeclarationSyntax declaration = new() { Name = "draft", Value = null!, Span = default };
        IScriptScope windowScope = next.Entry.Scope.CreateChild();
        Assert.Null(handoff.Take(declaration, windowScope));
        handoff.CurrentWindow = "MainWindow";
        Assert.Same(cell, handoff.Take(declaration, windowScope));
        Assert.Equal(["MainWindow.draft"], handoff.Kept);
    }

    [Fact]
    public async Task EveryModuleOfTheProgramIsAnOwner()
    {
        harness.Source.Add("/app/Lib.ctrl", "state shared = 1\n");
        IScriptProgram previous = await harness.LoadText("import \"Lib.ctrl\"\nstate local = 1\n");
        harness.Source.Add("/app/Main.ctrl", "import \"Lib.ctrl\"\nstate local = 2\n");
        IScriptProgram next = await harness.Load("/app/Main.ctrl");
        ReloadHandoff handoff = new();
        handoff.Prepare(previous, [], next);
        IScriptModule library = next.Modules.Single(module => module.Snapshot.Path.EndsWith("Lib.ctrl", StringComparison.Ordinal));
        Assert.NotNull(handoff.Take(library.Syntax.Statements.OfType<StateDeclarationSyntax>().Single(), library.Scope));
        Assert.NotNull(handoff.Take(Declaration(next, "local"), next.Entry.Scope));
    }
}
