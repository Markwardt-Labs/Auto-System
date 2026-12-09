namespace Markwardt.ControlScript.Tests;

public sealed class UiInspectorUnitTests
{
    private readonly Mock<IWindowHost> host = new();
    private readonly Mock<IWindowRegistry> registry = new();
    private readonly Mock<IInstanceScheduler> scheduler = new();
    private readonly Mock<ISceneInspector> scene = new();
    private readonly Mock<ISceneQuery> query = new();
    private readonly Mock<IOffscreenRenderer> renderer = new();
    private readonly Mock<IUiEventDispatcher> dispatcher = new();

    private UiInspector Create()
        => new(host.Object, registry.Object, scheduler.Object, scene.Object, query.Object, renderer.Object, dispatcher.Object, new UiEventFields());

    private Mock<IWindowInstance> Window(string name, string title, int identifier = 1, int width = 100, int height = 50)
    {
        Mock<IWindowInstance> window = new();
        window.SetupGet(mock => mock.Identifier).Returns(identifier);
        window.SetupGet(mock => mock.Title).Returns(title);
        window.SetupGet(mock => mock.Definition).Returns(new WindowDefinition
        {
            Name = name,
            ModulePath = "/m.ctrl",
            Scope = new Mock<IScriptScope>().Object,
            Span = default,
            Syntax = new WindowSyntax { Span = default, Name = name, Parameters = [], Items = [] },
        });
        Mock<IWindowSurface> surface = new();
        surface.SetupGet(mock => mock.Width).Returns(width);
        surface.SetupGet(mock => mock.Height).Returns(height);
        window.SetupGet(mock => mock.Surface).Returns(surface.Object);
        return window;
    }

    [Fact]
    public void WindowsDescribeEachOpenWindowInOneLine()
    {
        registry.SetupGet(mock => mock.Windows).Returns([Window("Main", "Hello", 1, 640, 480).Object, Window("Editor", "Edit", 2, 300, 200).Object]);

        IReadOnlyList<string> lines = Create().Windows();

        Assert.Equal(["1 Main \"Hello\" 640x480", "2 Editor \"Edit\" 300x200"], lines);
    }

    [Fact]
    public void NoWindowsGiveNoLines()
    {
        registry.SetupGet(mock => mock.Windows).Returns([]);

        Assert.Empty(Create().Windows());
    }

    [Fact]
    public async Task ScreenshotWithoutAnyWindowThrowsNotFound()
    {
        registry.SetupGet(mock => mock.Current).Returns((IWindowInstance?)null);

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await Create().Screenshot());

        Assert.Equal("NotFoundError", exception.Error.Kind.Name);
    }

    [Fact]
    public async Task ScreenshotOfAWindowThatIsNotShownThrowsNotFound()
    {
        Mock<IWindowInstance> window = Window("Main", "t");
        host.Setup(mock => mock.Find(window.Object)).Returns((WindowView?)null);

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await Create().Screenshot(window.Object));

        Assert.Equal("NotFoundError", exception.Error.Kind.Name);
        Assert.Contains("not shown", exception.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InputWithoutAnyWindowThrowsNotFound()
    {
        registry.SetupGet(mock => mock.Current).Returns((IWindowInstance?)null);

        await Assert.ThrowsAsync<ScriptException>(async () => await Create().Input(null, new UiInputAction { Kind = UiInputKind.Click, Target = "x" }));
    }

    [Fact]
    public async Task InputOnARealDisplayWindowIsUnsupported()
    {
        Mock<IWindowInstance> window = Window("Main", "t");
        Mock<IPlatformWindow> real = new();
        WindowView view = new(window.Object, scheduler.Object, real.Object, new Mock<IWindowController>().Object, new Mock<IWindowObserver>().Object, new Mock<IUiThemeService>().Object, new InlineUiThread());
        host.Setup(mock => mock.Find(window.Object)).Returns(view);

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await Create().Input(window.Object, new UiInputAction { Kind = UiInputKind.Click, Target = "x" }));

        Assert.Equal("UnsupportedError", exception.Error.Kind.Name);
    }

    [Fact]
    public async Task WaitForReturnsTrueImmediatelyWhenTheConditionAlreadyHolds()
    {
        host.Setup(mock => mock.Settle(scheduler.Object, It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);

        Assert.True(await Create().WaitFor(() => true));
    }

    [Fact]
    public async Task WaitForRepeatsUntilTheConditionHolds()
    {
        host.Setup(mock => mock.Settle(scheduler.Object, It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);
        int calls = 0;

        bool held = await Create().WaitFor(() => ++calls >= 3);

        Assert.True(held);
        Assert.Equal(3, calls);
    }

    [Fact]
    public async Task WaitForTimesOutWithFalse()
    {
        host.Setup(mock => mock.Settle(scheduler.Object, It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);

        Assert.False(await Create().WaitFor(() => false, TimeSpan.FromMilliseconds(40)));
    }

    [Fact]
    public async Task OutlineOfAWindowThatIsNotShownIsSkipped()
    {
        Mock<IWindowInstance> window = Window("Main", "t");
        registry.SetupGet(mock => mock.Windows).Returns([window.Object]);
        host.Setup(mock => mock.Settle(scheduler.Object, It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);
        host.Setup(mock => mock.Find(window.Object)).Returns((WindowView?)null);

        Assert.Equal(string.Empty, await Create().Outline());
    }

    [Fact]
    public void InputActionsDefaultToReplacingTheTextWithNoModifiers()
    {
        UiInputAction action = new() { Kind = UiInputKind.Type };

        Assert.True(action.Replace);
        Assert.Equal(ModifierKey.None, action.Modifiers);
        Assert.Null(action.Target);
        Assert.Null(action.Text);
        Assert.Equal(0, action.DeltaX);
        Assert.Equal(0, action.DeltaY);
    }

    [Theory]
    [InlineData("Click")]
    [InlineData("DoubleClick")]
    [InlineData("RightClick")]
    [InlineData("Hover")]
    [InlineData("Type")]
    [InlineData("Key")]
    [InlineData("Scroll")]
    [InlineData("Focus")]
    [InlineData("Select")]
    [InlineData("SetValue")]
    public void EveryInputKindIsDefined(string name)
        => Assert.True(Enum.IsDefined(typeof(UiInputKind), name));
}
