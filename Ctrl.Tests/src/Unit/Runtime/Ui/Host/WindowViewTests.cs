namespace Markwardt.ControlScript.Tests;

public sealed class WindowViewTests
{
    public WindowViewTests()
    {
        window.SetupGet(mock => mock.Title).Returns("Window title");
        window.SetupGet(mock => mock.Values).Returns(values);
        platform.SetupGet(mock => mock.Width).Returns(300);
        platform.SetupGet(mock => mock.Height).Returns(200);
        view = new WindowView(window.Object, scheduler.Object, platform.Object, controller.Object, observer.Object, themes.Object, new InlineUiThread());
    }

    private readonly Mock<IWindowInstance> window = new();
    private readonly Mock<IInstanceScheduler> scheduler = new();
    private readonly Mock<IPlatformWindow> platform = new();
    private readonly Mock<IWindowController> controller = new();
    private readonly Mock<IWindowObserver> observer = new();
    private readonly Mock<IUiThemeService> themes = new();
    private readonly ConcurrentDictionary<string, ScriptValue> values = new();
    private readonly WindowView view;

    [Fact]
    public void PropertiesComeFromThePlatformWindow()
    {
        platform.SetupGet(mock => mock.IsMaximized).Returns(true);
        platform.SetupGet(mock => mock.IsMinimized).Returns(true);
        platform.SetupGet(mock => mock.IsFocused).Returns(true);

        Assert.Equal(300, view.Width);
        Assert.Equal(200, view.Height);
        Assert.True(view.IsMaximized);
        Assert.True(view.IsMinimized);
        Assert.True(view.IsFocused);
        Assert.Same(platform.Object, view.Platform);
        Assert.Same(window.Object, view.Window);
        Assert.Same(controller.Object, view.Controller);
    }

    [Fact]
    public void MinimizeMaximizeRestoreAndFocusAreForwardedOnTheUiThread()
    {
        view.Minimize();
        view.Maximize();
        view.Restore();
        view.Focus();

        platform.Verify(mock => mock.Minimize(), Times.Once);
        platform.Verify(mock => mock.Maximize(), Times.Once);
        platform.Verify(mock => mock.Restore(), Times.Once);
        platform.Verify(mock => mock.Focus(), Times.Once);
    }

    [Fact]
    public void FocusNodeMovesTheControllerFocus()
    {
        SceneNode node = new("a", SceneWidgetKind.Input);

        view.FocusNode(node);

        controller.Verify(mock => mock.Focus(node), Times.Once);
    }

    [Fact]
    public void InvalidateInvalidatesTheController()
    {
        view.Invalidate();

        controller.Verify(mock => mock.Invalidate(), Times.Once);
    }

    [Fact]
    public async Task DestroyClosesTheController()
    {
        await view.Destroy();

        controller.Verify(mock => mock.Close(), Times.Once);
    }

    [Fact]
    public void TitleUsesTheGuardedTitleOfTheWindow()
    {
        view.Apply("Title", values);

        platform.Verify(mock => mock.SetTitle("Window title"), Times.Once);
        controller.Verify(mock => mock.Invalidate(), Times.Once);
    }

    [Fact]
    public void WidthAndHeightResizeKeepingTheOtherDimension()
    {
        values["Width"] = new IntegerValue(500);

        view.Apply("Width", values);

        platform.Verify(mock => mock.SetSize(500, 200), Times.Once);
    }

    [Fact]
    public void HeightResizeKeepsTheCurrentWidthWhenUnset()
    {
        values["Height"] = new NumberValue(321.9);

        view.Apply("Height", values);

        platform.Verify(mock => mock.SetSize(300, 321), Times.Once);
    }

    [Theory]
    [InlineData("MinimumWidth")]
    [InlineData("MinimumHeight")]
    [InlineData("MaximumWidth")]
    [InlineData("MaximumHeight")]
    public void SizeLimitsAreAppliedTogether(string name)
    {
        values["MinimumWidth"] = new IntegerValue(10);
        values["MaximumHeight"] = new IntegerValue(99);

        view.Apply(name, values);

        platform.Verify(mock => mock.SetSizeLimits(10, null, null, 99), Times.Once);
    }

    [Fact]
    public void ResizableDecoratedAndAlwaysOnTopAreForwarded()
    {
        values["Resizable"] = ConditionValue.False;
        values["Decorated"] = ConditionValue.False;
        values["AlwaysOnTop"] = ConditionValue.True;
        values["FullScreen"] = ConditionValue.True;

        view.Apply("Resizable", values);
        view.Apply("Decorated", values);
        view.Apply("AlwaysOnTop", values);
        view.Apply("FullScreen", values);

        platform.Verify(mock => mock.SetResizable(false), Times.Once);
        platform.Verify(mock => mock.SetDecorated(false), Times.Once);
        platform.Verify(mock => mock.SetAlwaysOnTop(true), Times.Once);
        platform.Verify(mock => mock.SetFullScreen(true), Times.Once);
    }

    [Fact]
    public void AlwaysOnTopAndFullScreenAreIgnoredWhileAnApprovalIsPending()
    {
        view.ApprovalPending = () => true;
        values["AlwaysOnTop"] = ConditionValue.True;
        values["FullScreen"] = ConditionValue.True;

        view.Apply("AlwaysOnTop", values);
        view.Apply("FullScreen", values);

        platform.Verify(mock => mock.SetAlwaysOnTop(false), Times.Once);
        platform.Verify(mock => mock.SetFullScreen(false), Times.Once);
    }

    [Fact]
    public void IconPathIsForwardedAndNonTextClearsIt()
    {
        values["Icon"] = new TextValue("/i.png");
        view.Apply("Icon", values);
        values["Icon"] = NullValue.Instance;
        view.Apply("Icon", values);

        platform.Verify(mock => mock.SetIcon("/i.png"), Times.Once);
        platform.Verify(mock => mock.SetIcon(null), Times.Once);
    }

    [Fact]
    public void ApplyDoesNothingOnAClosedPlatformWindow()
    {
        platform.SetupGet(mock => mock.IsClosed).Returns(true);

        view.Apply("Title", values);

        platform.Verify(mock => mock.SetTitle(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void UnknownPropertiesOnlyInvalidate()
    {
        view.Apply("Padding", values);

        platform.Verify(mock => mock.SetSize(It.IsAny<int>(), It.IsAny<int>()), Times.Never);
        platform.Verify(mock => mock.SetTitle(It.IsAny<string>()), Times.Never);
        controller.Verify(mock => mock.Invalidate(), Times.Once);
    }

    [Fact]
    public void ApplyTakesASnapshotOfTheValues()
    {
        Mock<IUiThread> deferred = new();
        Action? queued = null;
        deferred.Setup(mock => mock.Post(It.IsAny<Action>())).Callback<Action>(work => queued = work);
        WindowView later = new(window.Object, scheduler.Object, platform.Object, controller.Object, observer.Object, themes.Object, deferred.Object);
        values["Width"] = new IntegerValue(400);

        later.Apply("Width", values);
        values["Width"] = new IntegerValue(999);
        queued!();

        platform.Verify(mock => mock.SetSize(400, 200), Times.Once);
    }
}
