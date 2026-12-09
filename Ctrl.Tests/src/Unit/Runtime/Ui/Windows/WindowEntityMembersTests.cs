namespace Markwardt.ControlScript.Tests;

public sealed class WindowEntityMembersTests
{
    private readonly Mock<IWindowManager> manager = new();
    private readonly Mock<IWindowRegistry> registry = new();
    private readonly WindowDefinition definition = new()
    {
        Name = "Editor",
        ModulePath = "/app/Main.ctrl",
        Scope = new Mock<IScriptScope>().Object,
        Span = default,
        Syntax = new WindowSyntax { Span = default, Name = "Editor", Parameters = [], Items = [] },
    };

    private Mock<IWindowInstance> Open(WindowDefinition? owner = null)
    {
        Mock<IWindowInstance> window = new();
        window.SetupGet(mock => mock.Definition).Returns(owner ?? definition);
        window.SetupGet(mock => mock.Names).Returns(new NameScope());
        window.SetupGet(mock => mock.Values).Returns(new ConcurrentDictionary<string, ScriptValue>());
        window.SetupGet(mock => mock.Title).Returns("Open title");
        window.SetupGet(mock => mock.IsOpen).Returns(true);
        window.SetupGet(mock => mock.Handle).Returns(() => new WindowHandle(window.Object));
        registry.SetupGet(mock => mock.Windows).Returns([window.Object]);
        return window;
    }

    [Fact]
    public async Task OpenCreatesANewWindowWithTheArguments()
    {
        WindowEntityMembers members = new(definition, manager.Object, registry.Object);
        registry.SetupGet(mock => mock.Windows).Returns([]);
        CallArguments arguments = CallArguments.Of(new StringValue("x"));
        manager.Setup(mock => mock.Open(definition, arguments, It.IsAny<CancellationToken>())).ReturnsAsync((WindowHandle)null!);

        await ((FunctionValue)members.GetMember("Open")).Callable.Invoke(arguments);

        manager.Verify(mock => mock.Open(definition, arguments, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void MembersOfAnOpenWindowAreThoseOfItsHandle()
    {
        Open();
        WindowEntityMembers members = new(definition, manager.Object, registry.Object);

        Assert.Equal("Open title", ((StringValue)members.GetMember("Title")).Text);
    }

    [Fact]
    public void TheLastOpenWindowOfTheDefinitionIsTheOneDescribed()
    {
        Mock<IWindowInstance> first = Open();
        Mock<IWindowInstance> second = Open();
        second.SetupGet(mock => mock.Title).Returns("Second");
        registry.SetupGet(mock => mock.Windows).Returns([first.Object, second.Object]);
        WindowEntityMembers members = new(definition, manager.Object, registry.Object);

        Assert.Equal("Second", ((StringValue)members.GetMember("Title")).Text);
    }

    [Fact]
    public void WindowsOfOtherDefinitionsAreIgnored()
    {
        WindowDefinition other = definition with { Name = "Other" };
        Mock<IWindowInstance> window = Open(other);
        registry.SetupGet(mock => mock.Windows).Returns([window.Object]);
        WindowEntityMembers members = new(definition, manager.Object, registry.Object);

        Assert.False(((BooleanValue)members.GetMember("IsOpen")).Value);
    }

    [Fact]
    public void IsOpenIsFalseWhenNothingIsOpen()
    {
        registry.SetupGet(mock => mock.Windows).Returns([]);
        WindowEntityMembers members = new(definition, manager.Object, registry.Object);

        Assert.False(((BooleanValue)members.GetMember("IsOpen")).Value);
    }

    [Fact]
    public void OtherMembersOfAClosedWindowThrowUnsupportedError()
    {
        registry.SetupGet(mock => mock.Windows).Returns([]);
        WindowEntityMembers members = new(definition, manager.Object, registry.Object);

        ScriptException exception = Assert.Throws<ScriptException>(() => members.GetMember("Title"));

        Assert.Equal("UnsupportedError", exception.Error.Kind.Name);
        Assert.Contains("not open", exception.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FocusOnAClosedWindowOpensIt()
    {
        registry.SetupGet(mock => mock.Windows).Returns([]);
        WindowEntityMembers members = new(definition, manager.Object, registry.Object);
        manager.Setup(mock => mock.Open(definition, It.IsAny<CallArguments>(), It.IsAny<CancellationToken>())).ReturnsAsync((WindowHandle)null!);

        await ((FunctionValue)members.GetMember("Focus")).Callable.Invoke(CallArguments.Empty);

        manager.Verify(mock => mock.Open(definition, It.IsAny<CallArguments>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
