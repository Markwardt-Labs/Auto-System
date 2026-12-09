namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class WindowPropertyTests
{
    private async Task ClickTitleButton(UiHarness harness, SceneWindowButton button)
    {
        SceneNode bar = harness.Node("Bar");
        SceneRect rect = new GuiServices().Geometry.GetTitleBar(bar).Buttons.First(entry => entry.Key == button).Value;
        await harness.Inject(0, window => window.InjectClick(bar.Bounds.X + rect.X + (rect.Width / 2), bar.Bounds.Y + rect.Y + (rect.Height / 2)));
    }

    [Fact]
    public async Task TitleDefaultsToTheFileName()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Text "x"
            """);

        Assert.Equal("Main", harness.WindowInstance().Title);
        Assert.Equal("Main", harness.Window().Title);
    }

    [Fact]
    public async Task TitleAndSizeAreApplied()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Title: "Disk Usage"
              Width: 480
              Height: 320
              Column
                Text "x"
            """);

        Assert.Equal("Disk Usage", harness.Window().Title);
        Assert.Equal(480, harness.Window().Width);
        Assert.Equal(320, harness.Window().Height);
    }

    [Fact]
    public async Task DefaultSizeIs640By480()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Text "x"
            """);

        Assert.Equal(640, harness.Window().Width);
        Assert.Equal(480, harness.Window().Height);
    }

    [Fact]
    public async Task TitleBindingUpdatesThePlatformWindow()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state count = 0

            window MainWindow
              Title: "Count {count}"
              Column
                Button "Bump" => count += 1
            """);

        Assert.Equal("Count 0", harness.Window().Title);
        await harness.Click("BumpButton");
        Assert.Equal("Count 1", harness.Window().Title);
        Assert.Equal("Count 1", harness.WindowInstance().Title);
    }

    [Fact]
    public async Task SizeBindingsResizeTheWindow()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state wide = false

            window MainWindow
              Width: if wide then 700 else 400
              Height: 300
              Column
                Button "Widen" => wide = true
            """);

        Assert.Equal(400, harness.Window().Width);
        await harness.Click("WidenButton");
        Assert.Equal(700, harness.Window().Width);
        Assert.Equal(300, harness.Window().Height);
    }

    [Fact]
    public async Task WindowEntityReadsTheCurrentSizeAndTitle()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Title: "Hello"
              Width: 500
              Height: 250
              Column
                Text "x"

            function ReadWidth() => MainWindow.Width
            function ReadHeight() => MainWindow.Height
            function ReadTitle() => MainWindow.Title
            """);

        await harness.Inject(0, window => window.InjectResize(520, 260));
        await harness.Settle();
        await harness.OnScheduler(async () =>
        {
            Assert.Equal(520, ((IntegerValue)await harness.Program.CallFunction("ReadWidth", CallArguments.Empty)).Value);
            Assert.Equal(260, ((IntegerValue)await harness.Program.CallFunction("ReadHeight", CallArguments.Empty)).Value);
            Assert.Equal("Hello", ((StringValue)await harness.Program.CallFunction("ReadTitle", CallArguments.Empty)).Text);
        });
    }

    [Fact]
    public async Task ResizableAndDecoratedFlagsReachThePlatform()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Resizable: false
              Decorated: false
              Column
                Text "x"
            """);

        Assert.False(harness.Window().Resizable);
        Assert.False(harness.Window().Decorated);
    }

    [Fact]
    public async Task ResizableBindingChangesWhileRunning()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state fixed = false

            window MainWindow
              Resizable: !fixed
              Column
                Button "Lock" => fixed = true
            """);

        Assert.True(harness.Window().Resizable);
        await harness.Click("LockButton");
        Assert.False(harness.Window().Resizable);
    }

    [Fact]
    public async Task TransparentIsKeptOnTheRoot()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Decorated: false
              Transparent: true
              CornerRadius: 12
              Column
                Text "x"
            """);

        Assert.True(harness.WindowInstance().Root.Properties.Get("Transparent", false));
        Assert.False(harness.WindowInstance().Root.Properties.Get("Decorated", true));
    }

    [Fact]
    public async Task ResizeBorderReachesTheRoot()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Decorated: false
              ResizeBorder: 10
              Column
                Text "x"
            """);

        Assert.Equal(10, harness.WindowInstance().Root.Properties.Get("ResizeBorder", 6.0), 3);
    }

    [Fact]
    public async Task IconPathResolvesAgainstTheModuleDirectory()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Icon: "icon.png"
              Column
                Text "x"
            """);

        Assert.Equal("/app/icon.png", harness.Window().IconPath);
    }

    [Fact]
    public async Task MinimumAndMaximumSizesAreAccepted()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              MinimumWidth: 200
              MinimumHeight: 100
              MaximumWidth: 900
              MaximumHeight: 700
              Column
                Text "x"
            """);

        Assert.Empty(harness.Failures);
        Assert.Empty(harness.WindowInstance().Errors);
    }

    [Fact]
    public async Task KindDialogCreatesADialogWindowOwnedByItsParent()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window Ask hidden
              Kind: .Dialog
              Parent: MainWindow
              Column
                Text "sure?"

            window MainWindow
              Column
                Button "Ask" => Ask.Open()
            """);

        await harness.Click("AskButton");
        Assert.Equal(WindowKind.Dialog, harness.Window(1).Kind);
        Assert.Same(harness.WindowInstance(0), harness.WindowInstance(1).Parent);
    }

    [Fact]
    public async Task ParentGivenAsAWindowHandle()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window Ask(owner) hidden
              Kind: .Dialog
              Parent: owner
              Column
                Text "sure?"

            window MainWindow
              Column
                Button "Ask" => Ask.Open(thisWindow)
            """);

        await harness.Click("AskButton");
        Assert.Same(harness.WindowInstance(0), harness.WindowInstance(1).Parent);
    }

    [Fact]
    public async Task PopupWindowsAreBorderless()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window Menu2 hidden
              Kind: .Popup
              Column
                Text "x"

            window MainWindow
              Column
                Button "Pop" => Menu2.Open()
            """);

        await harness.Click("PopButton");
        Assert.Equal(WindowKind.Popup, harness.Window(1).Kind);
        Assert.False(harness.Window(1).Decorated);
    }

    [Fact]
    public async Task ScriptCannotTitleAWindowConsAndGetsTheFileNameInstead()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Title: "ctrl"
              Column
                Text "x"
            """);

        Assert.Equal("Main", harness.Window().Title);
    }

    [Theory]
    [InlineData("ctrl")]
    [InlineData("Ctrl")]
    [InlineData("  CTRL  ")]
    public async Task CtrlTitleIsRefusedInAnyCase(string title)
    {
        await using UiHarness harness = await UiHarness.Script($"window MainWindow\n  Title: \"{title}\"\n  Column\n    Text \"x\"\n");

        Assert.Equal("Main", harness.Window().Title);
    }

    [Fact]
    public async Task SetTitleCannotBeUsedToImpersonateCtrlEither()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "Spoof" => thisWindow.SetTitle("ctrl")
            """);

        await harness.Click("SpoofButton");
        Assert.Equal("Main", harness.Window().Title);
    }

    [Fact]
    public async Task SetTitleChangesTheTitle()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "Rename" => thisWindow.SetTitle("Renamed")
            """);

        await harness.Click("RenameButton");
        Assert.Equal("Renamed", harness.Window().Title);
    }

    [Fact]
    public async Task RuntimeHeaderStripIsFirstInTheWindowAndNotNamedForScripts()
    {
        await using UiHarness harness = await UiHarness.Script(
            """
            window MainWindow
              Column
                Text "body"
            """,
            new UiHarnessOptions { InstanceLabel = "instance 7: Main.ctrl" });

        SceneNode root = harness.WindowInstance().Root;
        Assert.Equal("instance 7: Main.ctrl", root.Children[0].Text);
        Assert.Equal(2, root.Children.Count);
        Assert.Equal(SceneWidgetKind.Column, root.Children[1].Kind);
    }

    [Fact]
    public async Task RuntimeHeaderStripIsRenderedAndSurvivesStructuralChanges()
    {
        await using UiHarness harness = await UiHarness.Script(
            """
            state shown = true

            window MainWindow
              if shown
                Text "extra"
              Column
                Button "Hide" => shown = false
            """,
            new UiHarnessOptions { InstanceLabel = "label" });

        await harness.Click("HideButton");
        SceneNode root = harness.WindowInstance().Root;
        Assert.Equal("label", root.Children[0].Text);
        string outline = await harness.Outline();
        Assert.Contains("label", outline, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RuntimeHeaderStripCannotBeRestyledByATypeStyle()
    {
        await using UiHarness harness = await UiHarness.Script(
            """
            style for Text
              Background: #ffffff
              Color: #ffffff

            window MainWindow
              Column
                Text "body"
            """,
            new UiHarnessOptions { InstanceLabel = "label" });

        await harness.Outline();
        SceneNode strip = harness.WindowInstance().Root.Children[0];
        Assert.NotEqual(new SceneColor(255, 255, 255, 255), strip.Computed.BackgroundColor);
        Assert.NotEqual(new SceneColor(255, 255, 255, 255), strip.Computed.Color);
    }

    [Fact]
    public async Task NoHeaderStripWithoutALabel()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Text "body"
            """);

        Assert.Single(harness.WindowInstance().Root.Children);
    }

    [Fact]
    public async Task TitleBarShowsTheWindowTitleAndItsButtons()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Title: "Chrome"
              Decorated: false
              Column
                TitleBar
                  Buttons: [.Minimize, .Close]
                Text "body"
            """);

        string outline = await harness.Outline();
        Assert.Contains("TitleBar", outline, StringComparison.Ordinal);
        Assert.Contains("Chrome", outline, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TitleBarCloseButtonClosesTheWindow()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Decorated: false
              Column
                TitleBar
                  Name: Bar
                  Buttons: [.Close]
                Text "body"
            """);

        await harness.Outline();
        await ClickTitleButton(harness, SceneWindowButton.Close);
        await harness.Settle();
        Assert.Empty(harness.Runtime.Windows.Registry.Windows);
    }

    [Fact]
    public async Task TitleBarMinimizeButtonMinimizesTheWindow()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Decorated: false
              Column
                TitleBar
                  Name: Bar
                  Buttons: [.Minimize]
                Text "body"
            """);

        await harness.Outline();
        await ClickTitleButton(harness, SceneWindowButton.Minimize);
        await harness.Settle();
        Assert.True(harness.Window().IsMinimized);
    }

    [Fact]
    public async Task TitleBarDefaultsToTheWindowButtonsAndTitle()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Title: "Named"
              Decorated: false
              Column
                TitleBar
                  Name: Bar
            """);

        await harness.Outline();
        Assert.Empty(harness.WindowInstance().Errors);
        Assert.True(harness.Node("Bar").Bounds.Width > 100);
    }

    [Fact]
    public async Task WindowDragRegionIsMarked()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Decorated: false
              Column
                Row
                  Name: Header
                  WindowDrag: true
                  Text "custom"
            """);

        Assert.True(harness.Node("Header").WindowDrag);
    }

    [Fact]
    public async Task ScaleAboveOneRendersLargerBitmaps()
    {
        await using UiHarness harness = await UiHarness.Script(
            """
            window MainWindow
              Width: 200
              Height: 100
              Column
                Text "x"
            """,
            new UiHarnessOptions { Scale = 2 });

        ReadOnlyMemory<byte> png = await harness.Screenshot();
        using SkiaSharp.SKBitmap bitmap = SkiaSharp.SKBitmap.Decode(png.Span);
        Assert.Equal(400, bitmap.Width);
        Assert.Equal(200, bitmap.Height);
    }
}
