namespace Markwardt.ControlScript.Tests;

public sealed class NameScopeTests
{
    private SceneNode Node(string key)
        => new(key, SceneWidgetKind.Button);

    [Fact]
    public void RegisteredNodesAreFoundByName()
    {
        NameScope scope = new();
        SceneNode node = Node("a");

        scope.Register("AddButton", node, false);

        Assert.Same(node, Assert.Single(scope.Find("AddButton")));
        Assert.Equal(["AddButton"], scope.Names);
    }

    [Fact]
    public void UnknownNamesFindNothing()
        => Assert.Empty(new NameScope().Find("Nope"));

    [Fact]
    public void SeveralNodesMayShareAName()
    {
        NameScope scope = new();
        scope.Register("Row", Node("a"), true);
        scope.Register("Row", Node("b"), true);

        Assert.Equal(2, scope.Find("Row").Count);
        Assert.True(scope.IsRepeated("Row"));
    }

    [Fact]
    public void SingleNamesAreNotRepeated()
    {
        NameScope scope = new();
        scope.Register("One", Node("a"), false);

        Assert.False(scope.IsRepeated("One"));
    }

    [Fact]
    public void MarkRepeatedFlagsAnExistingName()
    {
        NameScope scope = new();
        scope.Register("One", Node("a"), false);

        scope.MarkRepeated("One");

        Assert.True(scope.IsRepeated("One"));
    }

    [Fact]
    public void UnregisterRemovesOnlyTheGivenNodes()
    {
        NameScope scope = new();
        SceneNode keep = Node("a");
        SceneNode drop = Node("b");
        scope.Register("Row", keep, true);
        scope.Register("Row", drop, true);

        scope.Unregister([drop]);

        Assert.Same(keep, Assert.Single(scope.Find("Row")));
    }

    [Fact]
    public void FindReturnsASnapshot()
    {
        NameScope scope = new();
        scope.Register("Row", Node("a"), true);
        IReadOnlyList<SceneNode> snapshot = scope.Find("Row");

        scope.Register("Row", Node("b"), true);

        Assert.Single(snapshot);
    }

    [Fact]
    public void NamesAreCaseSensitive()
    {
        NameScope scope = new();
        scope.Register("Name", Node("a"), false);

        Assert.Empty(scope.Find("name"));
    }

    [Fact]
    public async Task RegistrationIsThreadSafe()
    {
        NameScope scope = new();

        await Task.WhenAll(Enumerable.Range(0, 200).Select(index => Task.Run(() => scope.Register("Shared", Node("n" + index), true))));

        Assert.Equal(200, scope.Find("Shared").Count);
    }
}
