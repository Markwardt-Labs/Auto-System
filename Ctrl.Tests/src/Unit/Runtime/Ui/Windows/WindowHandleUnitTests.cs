namespace Markwardt.ControlScript.Tests;

public sealed class WindowHandleUnitTests
{
    public WindowHandleUnitTests()
    {
        window.SetupGet(mock => mock.Surface).Returns(surface.Object);
        window.SetupGet(mock => mock.Values).Returns(values);
        window.SetupGet(mock => mock.Names).Returns(names);
        window.SetupGet(mock => mock.IsOpen).Returns(true);
        window.SetupGet(mock => mock.Title).Returns("Title");
        window.SetupGet(mock => mock.Definition).Returns(new WindowDefinition
        {
            Name = "MainWindow",
            ModulePath = "/app/Main.ctrl",
            Scope = new Mock<IScriptScope>().Object,
            Span = default,
            Syntax = new WindowSyntax { Span = default, Name = "MainWindow", Parameters = [], Items = [] },
        });
        handle = new WindowHandle(window.Object);
    }

    private readonly Mock<IWindowInstance> window = new();
    private readonly Mock<IWindowSurface> surface = new();
    private readonly ConcurrentDictionary<string, ScriptValue> values = new();
    private readonly NameScope names = new();
    private readonly WindowHandle handle;

    private ValueTask<ScriptValue> Call(string member, params ScriptValue[] arguments)
        => ((FunctionValue)handle.GetMember(member)).Callable.Invoke(CallArguments.Of(arguments));

    [Fact]
    public void TheHandleIsATypeValueNamedAfterTheWindow()
    {
        Assert.Equal("Window", handle.TypeName);
        Assert.Equal("MainWindow", handle.Name);
        Assert.Same(window.Object, handle.Window);
    }

    [Fact]
    public void TitleComesFromTheWindow()
        => Assert.Equal("Title", ((TextValue)handle.GetMember("Title")).Text);

    [Fact]
    public void WidthAndHeightComeFromTheSurfaceWhenShown()
    {
        surface.SetupGet(mock => mock.Width).Returns(321);
        surface.SetupGet(mock => mock.Height).Returns(123);

        Assert.Equal(321, ((IntegerValue)handle.GetMember("Width")).Value);
        Assert.Equal(123, ((IntegerValue)handle.GetMember("Height")).Value);
    }

    [Fact]
    public void WidthAndHeightFallBackToTheDeclaredValuesBeforeShowing()
    {
        window.SetupGet(mock => mock.Surface).Returns((IWindowSurface?)null);
        values["Width"] = new IntegerValue(400);

        Assert.Equal(400, ((IntegerValue)handle.GetMember("Width")).Value);
        Assert.Equal(480, ((IntegerValue)handle.GetMember("Height")).Value);
    }

    [Fact]
    public void StateFlagsComeFromTheSurface()
    {
        surface.SetupGet(mock => mock.IsMaximized).Returns(true);
        surface.SetupGet(mock => mock.IsFocused).Returns(true);

        Assert.True(((ConditionValue)handle.GetMember("IsMaximized")).Value);
        Assert.False(((ConditionValue)handle.GetMember("IsMinimized")).Value);
        Assert.True(((ConditionValue)handle.GetMember("IsFocused")).Value);
        Assert.True(((ConditionValue)handle.GetMember("IsOpen")).Value);
    }

    [Fact]
    public void FlagsAreFalseWithoutASurface()
    {
        window.SetupGet(mock => mock.Surface).Returns((IWindowSurface?)null);

        Assert.False(((ConditionValue)handle.GetMember("IsMaximized")).Value);
        Assert.False(((ConditionValue)handle.GetMember("IsMinimized")).Value);
    }

    [Fact]
    public async Task MinimizeMaximizeRestoreAndFocusReachTheSurface()
    {
        await Call("Minimize");
        await Call("Maximize");
        await Call("Restore");
        await Call("Focus");

        surface.Verify(mock => mock.Minimize(), Times.Once);
        surface.Verify(mock => mock.Maximize(), Times.Once);
        surface.Verify(mock => mock.Restore(), Times.Once);
        surface.Verify(mock => mock.Focus(), Times.Once);
    }

    [Fact]
    public async Task CloseForwardsTheResultAndReturnsWhetherTheWindowClosed()
    {
        window.Setup(mock => mock.Close(It.IsAny<ScriptValue?>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        ScriptValue closed = await Call("Close", new IntegerValue(5));

        Assert.True(((ConditionValue)closed).Value);
        window.Verify(mock => mock.Close(It.Is<ScriptValue?>(result => result is IntegerValue && ((IntegerValue)result).Value == 5), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CloseWithoutAResultPassesNull()
    {
        window.Setup(mock => mock.Close(It.IsAny<ScriptValue?>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        ScriptValue closed = await Call("Close");

        Assert.False(((ConditionValue)closed).Value);
        window.Verify(mock => mock.Close(null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task WaitYieldsTheResultOfTheWindow()
    {
        window.Setup(mock => mock.Wait(It.IsAny<CancellationToken>())).ReturnsAsync(new TextValue("done"));

        Assert.Equal("done", ((TextValue)await Call("Wait")).Text);
    }

    [Fact]
    public async Task SetTitleStoresTheTitleAndAppliesItToTheSurface()
    {
        await Call("SetTitle", new TextValue("Renamed"));

        Assert.Equal("Renamed", ((TextValue)values["Title"]).Text);
        surface.Verify(mock => mock.Apply("Title", values), Times.Once);
    }

    [Fact]
    public void NamedNodesAreMembers()
    {
        names.Register("SearchBox", new SceneNode("a", SceneWidgetKind.Input), false);

        NodeRefValue reference = Assert.IsType<NodeRefValue>(handle.GetMember("SearchBox"));

        Assert.Equal("Node", reference.TypeName);
    }

    [Fact]
    public void RepeatedNamesAreNodeSets()
    {
        names.Register("Row", new SceneNode("a", SceneWidgetKind.Row), true);
        names.Register("Row", new SceneNode("b", SceneWidgetKind.Row), true);

        Assert.Equal("NodeSet", ((NodeRefValue)handle.GetMember("Row")).TypeName);
    }

    [Fact]
    public void UnknownMembersThrowATypeErrorSuggestingTheNearest()
    {
        names.Register("SearchBox", new SceneNode("a", SceneWidgetKind.Input), false);

        ScriptException exception = Assert.Throws<ScriptException>(() => handle.GetMember("SerchBox"));

        Assert.Equal("TypeError", exception.Error.Kind.Name);
        Assert.Contains("SearchBox", exception.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DescribeShowsWhetherTheWindowIsClosed()
    {
        Assert.Equal("<Window MainWindow>", handle.Describe());
        window.SetupGet(mock => mock.IsOpen).Returns(false);
        Assert.Equal("<Window MainWindow closed>", handle.Describe());
    }
}
