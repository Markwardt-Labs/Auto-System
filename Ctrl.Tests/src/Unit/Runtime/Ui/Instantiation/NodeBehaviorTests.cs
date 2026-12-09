namespace Markwardt.ControlScript.Tests;

public sealed class NodeBehaviorTests
{
    private readonly SceneNode node = new("a", SceneWidgetKind.Button);
    private readonly Mock<IScriptScope> scope = new();

    private NodeBehavior Create()
        => new(node, null, scope.Object);

    [Fact]
    public void ABehaviorKnowsItsNodeAndScope()
    {
        NodeBehavior behavior = Create();

        Assert.Same(node, behavior.Node);
        Assert.Same(scope.Object, behavior.Scope);
        Assert.Null(behavior.Info);
    }

    [Fact]
    public void HandlersAreKeptPerEventInOrder()
    {
        NodeBehavior behavior = Create();
        Mock<IScriptCallable> first = new();
        Mock<IScriptCallable> second = new();
        Mock<IScriptCallable> other = new();

        behavior.AddHandler("Click", first.Object);
        behavior.AddHandler("Click", second.Object);
        behavior.AddHandler("Change", other.Object);

        Assert.Equal([first.Object, second.Object], behavior.HandlersFor("Click"));
        Assert.Equal([other.Object], behavior.HandlersFor("Change"));
        Assert.Empty(behavior.HandlersFor("Submit"));
    }

    [Fact]
    public void HasHandlerTellsWhetherAnyIsRegistered()
    {
        NodeBehavior behavior = Create();
        behavior.AddHandler("Click", new Mock<IScriptCallable>().Object);

        Assert.True(behavior.HasHandler("Click"));
        Assert.False(behavior.HasHandler("Change"));
    }

    [Fact]
    public void HandlersForReturnsASnapshot()
    {
        NodeBehavior behavior = Create();
        behavior.AddHandler("Click", new Mock<IScriptCallable>().Object);
        IReadOnlyList<IScriptCallable> snapshot = behavior.HandlersFor("Click");

        behavior.AddHandler("Click", new Mock<IScriptCallable>().Object);

        Assert.Single(snapshot);
    }

    [Fact]
    public void RealizeRequestsAreClaimedOnceUntilTheyRan()
    {
        NodeBehavior behavior = Create();

        Assert.True(behavior.BeginRealize());
        Assert.False(behavior.BeginRealize());
        behavior.EndRealize();
        Assert.True(behavior.BeginRealize());
    }

    [Fact]
    public void TheRealizedRangeStartsAtTheTopWithAScreenfulOfRows()
        => Assert.Equal(new RealizedRange(0, 32), Create().Realized);

    [Fact]
    public void WriteBackAndValuesStartEmpty()
    {
        NodeBehavior behavior = Create();

        Assert.Empty(behavior.WriteBack);
        Assert.Empty(behavior.Values);
        Assert.Null(behavior.RepeatKey);
        Assert.Null(behavior.Redraw);
        Assert.Null(behavior.Select);
        Assert.Null(behavior.Sort);
        Assert.Null(behavior.Pick);
        Assert.Null(behavior.Realize);
    }

    [Fact]
    public async Task HandlersAreSafeToRegisterFromManyThreads()
    {
        NodeBehavior behavior = Create();

        await Task.WhenAll(Enumerable.Range(0, 100).Select(_ => Task.Run(() => behavior.AddHandler("Click", new Mock<IScriptCallable>().Object))));

        Assert.Equal(100, behavior.HandlersFor("Click").Count);
    }

    [Fact]
    public void ShortcutBindingsAreValueRecords()
    {
        IScriptCallable action = new Mock<IScriptCallable>().Object;

        Assert.Equal(
            new ShortcutBinding { Key = Key.S, Modifiers = ModifierKey.Control, Action = action, Owner = node },
            new ShortcutBinding { Key = Key.S, Modifiers = ModifierKey.Control, Action = action, Owner = node });
    }
}
