namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class WidgetsExampleTests
{
    private async Task<UiHarness> Start()
        => await UiHarness.Example("Interface/Widgets.ctrl");

    private async Task Open(UiHarness harness, string tab)
        => await harness.Input(UiInputKind.Select, "Window/Column[0]/TabView[0]", tab);

    private string PathOf(UiHarness harness, SceneWidgetKind kind)
        => new SceneQuery().GetPath(harness.WindowInstance().Root.Descendants().First(node => node.Kind == kind));

    [Fact]
    public async Task StartsOnTheTextTabWithoutErrors()
    {
        await using UiHarness harness = await Start();

        Assert.Equal("Widget gallery", harness.Window().Title);
        Assert.Empty(harness.Failures);
        Assert.Contains("Tab 0", await harness.Outline(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ChoosingATabUpdatesTheSelectedIndexState()
    {
        await using UiHarness harness = await Start();

        await Open(harness, "Input");

        Assert.Equal(2, ((IntegerValue)harness.State("tab")).Value);
        Assert.Contains("Tab 2", await harness.Outline(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TypingANameShowsItInTheSummaryStrip()
    {
        await using UiHarness harness = await Start();

        await Open(harness, "Input");
        await harness.Type("YourNameInput", "Ada");

        Assert.Equal("Ada", ((StringValue)harness.State("name")).Text);
        Assert.Contains("Tab 2, Ada, x1", await harness.Outline(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SubmittingTheNameRunsTheSubmitHandler()
    {
        await using UiHarness harness = await Start();

        await Open(harness, "Input");
        await harness.Type("YourNameInput", "Ada");
        await harness.Press(Key.Enter);

        Assert.Equal("Ada pressed Enter", ((StringValue)harness.State("notes")).Text);
    }

    [Fact]
    public async Task IntegerInputKindOnlyAcceptsDigits()
    {
        await using UiHarness harness = await Start();

        await Open(harness, "Input");
        await harness.Type("QuantityInput", "12ab3");

        Assert.Equal("123", ((StringValue)harness.State("quantity")).Text);
    }

    [Fact]
    public async Task PasswordsAreMaskedAndNeverInTheOutline()
    {
        await using UiHarness harness = await Start();

        await Open(harness, "Input");
        await harness.Type("PasswordInput", "hunter2");

        Assert.Equal("hunter2", ((StringValue)harness.State("password")).Text);
        Assert.DoesNotContain("hunter2", await harness.Outline(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ChoicesTabControlsFeedTheSummary()
    {
        await using UiHarness harness = await Start();

        await Open(harness, "Choices");
        await harness.Click("IAgreeCheckBox");
        await harness.Click("NotificationsSwitch");
        await harness.Input(UiInputKind.SetValue, PathOf(harness, SceneWidgetKind.Slider), "75");

        Assert.True(((BooleanValue)harness.State("agreed")).Value);
        Assert.False(((BooleanValue)harness.State("notifications")).Value);
        Assert.Equal(75, ((FloatValue)harness.State("volume")).Value, 3);
        string outline = await harness.Outline();
        Assert.Contains("agreed, alerts false, 75", outline, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DropdownShowsPriorityLabelsAndWritesTheMemberValue()
    {
        await using UiHarness harness = await Start();

        await Open(harness, "Choices");
        SceneNode dropdown = harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.Dropdown);
        Assert.Equal(["Low priority", "Normal priority", "High priority"], dropdown.Properties.Get("Items", new List<string>()));
        await harness.Input(UiInputKind.Select, PathOf(harness, SceneWidgetKind.Dropdown), "High priority");

        Assert.Equal("High", harness.State("urgency").ToText());
    }

    [Fact]
    public async Task DatePickerWritesBackUnixMilliseconds()
    {
        await using UiHarness harness = await Start();

        await Open(harness, "Choices");
        long millis = new DateTimeOffset(2026, 3, 9, 0, 0, 0, TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026, 3, 9))).ToUnixTimeMilliseconds();
        await harness.Input(UiInputKind.SetValue, PathOf(harness, SceneWidgetKind.DatePicker), millis.ToString(System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(millis, ((IntegerValue)harness.State("due")).Value);
        Assert.Contains("2026", await harness.Outline(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task VariantButtonsChangeTheVariantState()
    {
        await using UiHarness harness = await Start();

        await Open(harness, "Buttons");
        await harness.Click("Primary");

        Assert.Equal("Primary", harness.State("variant").ToText());
    }

    [Fact]
    public async Task DisabledButtonCannotBeClickedAndAppearsDisabled()
    {
        await using UiHarness harness = await Start();

        await Open(harness, "Buttons");
        await harness.Outline();

        Assert.False(harness.Node("DisabledButton").Enabled);
    }

    [Fact]
    public async Task MediaTabProgressTracksTheVolume()
    {
        await using UiHarness harness = await Start();

        await Open(harness, "Media");
        await harness.Outline();
        SceneNode bar = harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.Progress);
        Assert.Equal(40, bar.Properties.Get("Value", -1.0), 3);
    }

    [Fact]
    public async Task ListsTabListAndTableShareTheSelection()
    {
        await using UiHarness harness = await Start();

        await Open(harness, "Lists");
        await harness.Outline();
        SceneNode list = harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.ListView);
        SceneNode second = list.Children.First(child => child.Kind == SceneWidgetKind.ListItem && child.Properties.Get("ItemIndex", -1) == 1);
        await harness.ClickAt(second);

        Assert.Equal(1, ((IntegerValue)harness.State("selected")).Value);
        Assert.Contains("Review code", await harness.Outline(), StringComparison.Ordinal);
        SceneNode table = harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.TableView);
        Assert.Equal(1, table.Properties.Get("SelectedIndex", -1));
    }

    [Fact]
    public async Task TableCellTemplateColorsHighUrgencyRows()
    {
        await using UiHarness harness = await Start();

        await Open(harness, "Lists");
        await harness.Outline();
        SceneNode high = harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.Text && node.Text == "High");
        Assert.Equal(harness.Runtime.Themes.Active.Color("Danger"), high.Computed.Color);
    }

    [Fact]
    public async Task TableSortKeyFunctionsSortByHoursWhenTheHeaderIsClicked()
    {
        await using UiHarness harness = await Start();

        await Open(harness, "Lists");
        await harness.Outline();
        SceneNode table = harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.TableView);
        double[] columns = [.. table.ColumnWidths];
        await harness.Inject(0, window => window.InjectClick(table.Bounds.X + columns[0] + 10, table.Bounds.Y + 8));
        await harness.Settle();
        await harness.Outline();
        List<string?> order = [.. table.Children.Where(child => child.Kind == SceneWidgetKind.TableRow).OrderBy(child => child.Bounds.Y).Select(child => child.Children[0].Text)];
        Assert.Equal(["Water plants", "Review code", "Write report"], order);
    }

    [Fact]
    public async Task CanvasTabDrawsBarsThatFollowTheVolume()
    {
        await using UiHarness harness = await Start();

        await Open(harness, "Choices");
        await harness.Input(UiInputKind.SetValue, PathOf(harness, SceneWidgetKind.Slider), "80");
        await Open(harness, "Canvas");
        await harness.Outline();
        await harness.Settle();
        SceneNode canvas = harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.Canvas);
        Assert.True(canvas.CanvasCommands.Count >= 5);
        CanvasCommand circle = canvas.CanvasCommands[^1];
        await Open(harness, "Choices");
        await harness.Input(UiInputKind.SetValue, PathOf(harness, SceneWidgetKind.Slider), "20");
        await Open(harness, "Canvas");
        await harness.Outline();
        await harness.Settle();
        Assert.NotEqual(circle, canvas.CanvasCommands[^1]);
    }

    [Fact]
    public async Task EveryTabCanBeVisitedWithoutAnyError()
    {
        await using UiHarness harness = await Start();

        foreach (string tab in new[] { "Text", "Buttons", "Input", "Choices", "Media", "Lists", "Canvas" })
        {
            await Open(harness, tab);
            await harness.Outline();
        }

        Assert.Empty(harness.WindowInstance().Errors);
        Assert.Empty(harness.Failures);
    }
}
