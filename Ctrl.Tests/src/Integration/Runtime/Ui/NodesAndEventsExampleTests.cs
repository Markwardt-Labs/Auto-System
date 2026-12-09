namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class NodesAndEventsExampleTests
{
    private async Task<UiHarness> Start(IPlatformDialogs? dialogs = null)
        => await UiHarness.Example("Interface/NodesAndEvents.ctrl", new UiHarnessOptions { Dialogs = dialogs });

    private string[] CardTitles(UiHarness harness)
        => [.. harness.WindowInstance().Root.Descendants().Where(node => node.Kind == SceneWidgetKind.CheckBox).Select(node => node.Parent!.Children.First(child => child.Kind == SceneWidgetKind.Text).Text ?? string.Empty)];

    private SceneNode FirstCheckBox(UiHarness harness)
        => harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.CheckBox);

    [Fact]
    public async Task OpensTheMainWindowWithTwoCards()
    {
        await using UiHarness harness = await Start();

        Assert.Single(harness.Runtime.Windows.Registry.Windows);
        Assert.Equal("Cards (2)", harness.Window().Title);
        Assert.Equal(["Write report", "Call Sam"], CardTitles(harness));
        Assert.Empty(harness.Failures);
    }

    [Fact]
    public async Task ControlNAddsACardThroughTheWindowShortcut()
    {
        await using UiHarness harness = await Start();

        await harness.Press(Key.N, ModifierKey.Control);

        Assert.Equal("Cards (3)", harness.Window().Title);
        Assert.Equal(["Write report", "Call Sam", "New card 3"], CardTitles(harness));
    }

    [Fact]
    public async Task NewCardMenuItemDoesTheSameThroughTheMenu()
    {
        await using UiHarness harness = await Start();

        await harness.Click("File");
        await harness.Click("NewCardMenuItem");

        Assert.Equal("Cards (3)", harness.Window().Title);
    }

    [Fact]
    public async Task ExistingCardsKeepTheirNodesWhenACardIsAdded()
    {
        await using UiHarness harness = await Start();

        SceneNode first = harness.WindowInstance().Root.Descendants().First(node => node.Text == "Write report");
        await harness.Press(Key.N, ModifierKey.Control);

        Assert.Same(first, harness.WindowInstance().Root.Descendants().First(node => node.Text == "Write report"));
    }

    [Fact]
    public async Task SearchFiltersTheCardsAndTheTitleCountFollows()
    {
        await using UiHarness harness = await Start();

        await harness.Type("SearchBox", "call");

        Assert.Equal("Cards (1)", harness.Window().Title);
        Assert.Equal(["Call Sam"], CardTitles(harness));
        await harness.Type("SearchBox", "zzz");
        Assert.Equal("Cards (0)", harness.Window().Title);
        Assert.Contains(harness.WindowInstance().Root.Descendants(), node => node.Text == "Nothing to show");
    }

    [Fact]
    public async Task FocusedSearchBoxShowsTheAccentBorder()
    {
        await using UiHarness harness = await Start();

        await harness.Outline();
        SceneColor before = harness.Node("SearchBox").Computed.BorderColor;
        await harness.Input(UiInputKind.Focus, "SearchBox");
        await harness.Outline();
        Assert.NotEqual(before, harness.Node("SearchBox").Computed.BorderColor);
        Assert.Equal(harness.Runtime.Themes.Active.Color("Accent"), harness.Node("SearchBox").Computed.BorderColor);
    }

    [Fact]
    public async Task FilterPopupOpensAndPickingAChoiceCallsBackAndCloses()
    {
        await using UiHarness harness = await Start();

        await harness.Click("FilterButton");
        Assert.Equal(2, harness.Runtime.Windows.Registry.Windows.Count);
        Assert.Equal(WindowKind.Popup, harness.Window(1).Kind);
        await harness.Click("Done", 1);

        Assert.Single(harness.Runtime.Windows.Registry.Windows);
        Assert.Contains(harness.WindowInstance().Root.Descendants(), node => node.Text == "Done cards only");
        Assert.Empty(CardTitles(harness));
    }

    [Fact]
    public async Task EditOpensADialogOwnedByTheMainWindowAndSavesTheNewTitle()
    {
        await using UiHarness harness = await Start();

        await harness.Click("EditButton");
        Assert.Equal(2, harness.Runtime.Windows.Registry.Windows.Count);
        IWindowInstance editor = harness.WindowInstance(1);
        Assert.Equal("Edit Write report", editor.Title);
        Assert.Same(harness.WindowInstance(0), editor.Parent);
        Assert.Equal(WindowKind.Dialog, harness.Window(1).Kind);

        await harness.Type("TitleInput", "Write the report", window: 1);
        await harness.Click("SaveButton", 1);

        Assert.Single(harness.Runtime.Windows.Registry.Windows);
        Assert.Equal(["Write the report", "Call Sam"], CardTitles(harness));
    }

    [Fact]
    public async Task EnterInTheEditorSubmitsLikeTheCloseButton()
    {
        await using UiHarness harness = await Start();

        await harness.Click("EditButton");
        await harness.Type("TitleInput", "Edited", window: 1);
        await harness.Press(Key.Enter, window: 1);

        Assert.Single(harness.Runtime.Windows.Registry.Windows);
    }

    [Fact]
    public async Task EscapeClosesTheEditorThroughItsShortcut()
    {
        Mock<IPlatformDialogs> dialogs = new();
        await using UiHarness harness = await Start(dialogs.Object);

        await harness.Click("EditButton");
        await harness.Press(Key.Escape, window: 1);

        Assert.Single(harness.Runtime.Windows.Registry.Windows);
    }

    [Fact]
    public async Task ClosingTheEditorAfterAChangeAsksAndCancelKeepsItOpen()
    {
        Mock<IPlatformDialogs> dialogs = new();
        dialogs.Setup(mock => mock.ShowMessage(It.IsAny<MessageDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(DialogButton.No);
        await using UiHarness harness = await Start(dialogs.Object);

        await harness.Click("EditButton");
        await harness.Type("TitleInput", "Edited", window: 1);
        await harness.Inject(1, window => window.InjectCloseRequest());
        await harness.Settle();

        Assert.Equal(2, harness.Runtime.Windows.Registry.Windows.Count);
        dialogs.Verify(mock => mock.ShowMessage(It.Is<MessageDialogOptions>(options => options.Text == "Discard your edit?"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ClosingTheEditorAfterAChangeAndConfirmingDiscards()
    {
        Mock<IPlatformDialogs> dialogs = new();
        dialogs.Setup(mock => mock.ShowMessage(It.IsAny<MessageDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(DialogButton.Yes);
        await using UiHarness harness = await Start(dialogs.Object);

        await harness.Click("EditButton");
        await harness.Type("TitleInput", "Edited", window: 1);
        await harness.Inject(1, window => window.InjectCloseRequest());
        await harness.Runtime.Inspector.WaitFor(() => harness.Runtime.Windows.Registry.Windows.Count == 1);

        Assert.Equal(["Write report", "Call Sam"], CardTitles(harness));
    }

    [Fact]
    public async Task CheckingACardAndClearingDoneRemovesIt()
    {
        await using UiHarness harness = await Start();

        await harness.ClickAt(FirstCheckBox(harness));
        await harness.Click("Clear done");

        Assert.Equal("Cards (1)", harness.Window().Title);
        Assert.Equal(["Call Sam"], CardTitles(harness));
    }

    [Fact]
    public async Task OpenFilterHidesFinishedCards()
    {
        await using UiHarness harness = await Start();

        await harness.ClickAt(FirstCheckBox(harness));
        await harness.Click("FilterButton");
        await harness.Click("Open", 1);

        Assert.Equal(["Call Sam"], CardTitles(harness));
    }

    [Fact]
    public async Task HoveringARowHighlightsItAndLeavingRestoresIt()
    {
        await using UiHarness harness = await Start();

        await harness.Outline();
        SceneNode row = harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.CheckBox).Parent!;
        SceneColor before = row.Computed.BackgroundColor!.Value;
        await harness.Inject(0, window => window.InjectPointerMove(row.Bounds.X + 5, row.Bounds.Y + 5));
        await harness.Settle();
        await harness.Outline();
        Assert.NotEqual(before, row.Computed.BackgroundColor!.Value);
        await harness.Inject(0, window => window.InjectPointerMove(1, 1));
        await harness.Settle();
        await harness.Outline();
        Assert.Equal(before, row.Computed.BackgroundColor!.Value);
    }

    [Fact]
    public async Task DoubleClickingARowOpensTheEditor()
    {
        await using UiHarness harness = await Start();

        await harness.Input(UiInputKind.DoubleClick, "Write report");

        Assert.Equal(2, harness.Runtime.Windows.Registry.Windows.Count);
    }

    [Fact]
    public async Task RightClickOnARowOpensItsContextMenu()
    {
        await using UiHarness harness = await Start();

        await harness.Input(UiInputKind.RightClick, "Call Sam");
        await harness.Outline();

        List<string?> reachable = [.. harness.WindowInstance().Root.Descendants().Where(node => node.Kind == SceneWidgetKind.MenuItem && node.IsReachable && node.Parent?.Kind == SceneWidgetKind.ContextMenu).Select(node => node.Text)];
        Assert.Equal(["Edit", "Remove"], reachable);
        await harness.Press(Key.Escape);
        await harness.Outline();
        Assert.DoesNotContain(harness.WindowInstance().Root.Descendants(), node => node.Kind == SceneWidgetKind.MenuItem && node.IsReachable && node.Parent?.Kind == SceneWidgetKind.ContextMenu);
    }

    [Fact]
    public async Task CompactRowsMenuItemChangesThePadding()
    {
        await using UiHarness harness = await Start();

        await harness.Outline();
        SceneNode row = harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.CheckBox).Parent!;
        double before = row.Computed.Padding.Top;
        await harness.Click("View");
        await harness.Click("CompactRowsMenuItem");
        await harness.Outline();

        Assert.Equal(8, before, 3);
        Assert.Equal(2, row.Computed.Padding.Top, 3);
    }

    [Fact]
    public async Task OwnerInputIsTwoWayBoundToAMapEntry()
    {
        await using UiHarness harness = await Start();

        await harness.Type("OwnerInput", "Ada");

        Assert.Equal("Ada", ((MapValue)harness.State("settings")).Get("owner").ToText());
    }

    [Fact]
    public async Task WheelOverTheSizeTextChangesTheZoom()
    {
        await using UiHarness harness = await Start();

        await harness.Runtime.Inspector.Input(harness.WindowInstance(), new UiInputAction { Kind = UiInputKind.Scroll, Target = "Size 14, click to reset, wheel to change", DeltaY = 2 });

        Assert.NotEqual("14", harness.State("zoom").ToText());
    }

    [Fact]
    public async Task ClickOnTheFooterRowRecordsTheClickPosition()
    {
        await using UiHarness harness = await Start();

        await harness.Click("Last click none");

        Assert.NotEqual("none", ((StringValue)harness.State("lastClick")).Text);
    }

    [Fact]
    public async Task QuitMenuItemClosesTheMainWindow()
    {
        await using UiHarness harness = await Start();

        await harness.Click("File");
        await harness.Click("QuitMenuItem");

        Assert.Empty(harness.Runtime.Windows.Registry.Windows);
    }

    [Fact]
    public async Task WindowRendersWithoutAnErrorStrip()
    {
        await using UiHarness harness = await Start();

        string outline = await harness.Outline();
        Assert.DoesNotContain("error ", outline, StringComparison.Ordinal);
    }
}
