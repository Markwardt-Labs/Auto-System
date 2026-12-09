namespace Markwardt.ControlScript.Tests;

public sealed class TrayEntityTests : IAsyncLifetime
{
    public TrayEntityTests()
        => harness.Trays = tray;

    private readonly EntityHarness harness = new();
    private readonly FakeTrayHost tray = new();

    private FakeTrayIcon Icon => tray.Icons.Single();

    public Task InitializeAsync()
        => Task.CompletedTask;

    public async Task DisposeAsync()
        => await harness.DisposeAsync();

    private async Task Show(string text)
    {
        await harness.Attach(text);
        await harness.OnScheduler(() => harness.Host.Launch());
    }

    [Fact]
    public async Task TheModelCarriesIconTooltipAndMenu()
    {
        await Show("state label = \"Play\"\n\ntray Status\n  Icon: \"media-playback-start\"\n  Tooltip: \"Media {label}\"\n\n  MenuItem \"Item {label}\"\n    Enabled: false\n\n  Separator\n\n  Menu \"Sub\"\n    MenuItem \"Inner\"\n");
        TrayModel model = Icon.Model;
        Assert.Equal("Status", model.Name);
        Assert.Equal("media-playback-start", model.Icon);
        Assert.Equal("Media Play", model.Tooltip);
        Assert.True(model.Visible);
        Assert.Equal(["Item Play", string.Empty, "Sub"], model.Items.Select(item => item.Label));
        Assert.False(model.Items[0].Enabled);
        Assert.True(model.Items[1].IsSeparator);
        Assert.Equal("Inner", model.Items[2].Children.Single().Label);
        Assert.Equal(["0", "1", "2"], model.Items.Select(item => item.Id));
        Assert.Equal("2.0", model.Items[2].Children[0].Id);
    }

    [Fact]
    public async Task PropertiesFollowState()
    {
        await Show("state tip = \"a\"\nstate shown = true\nstate ticked = false\n\ntray Status\n  Tooltip: tip\n  Visible: shown\n\n  MenuItem \"Check\"\n    Checked: ticked\n");
        Assert.Equal("a", Icon.Model.Tooltip);
        Assert.Null(Icon.Model.Items[0].Checked == true ? "" : null);
        await harness.OnScheduler(async () => await harness.Evaluator.Execute(((ModuleSyntax)new ISourceParser.Factory().Create().Parse(new SourceText("x", "tip = \"b\"\nticked = true\nshown = false\n"), ParseMode.Module).Tree).Statements, harness.Program.Entry.Scope));
        await harness.Scheduler.Settle();
        Assert.Equal("b", Icon.Model.Tooltip);
        Assert.True(Icon.Model.Items[0].Checked);
        Assert.False(Icon.Model.Visible);
        Assert.True(Icon.Updates >= 1);
    }

    [Fact]
    public async Task MembersAreReadableByScriptsAndTests()
    {
        await Show("tray Status\n  Icon: \"x\"\n  Tooltip: \"tip\"\n");
        Assert.Equal("\"x\"", harness.Member("Status", "Icon").Describe());
        Assert.Equal("\"tip\"", harness.Member("Status", "Tooltip").Describe());
        Assert.Equal("true", harness.Member("Status", "Visible").Describe());
        Assert.Equal("true", harness.Member("Status", "IsRunning").Describe());
        Assert.Equal("ReferenceError", Assert.Throws<ScriptException>(() => harness.Member("Status", "Bogus")).Error.Kind.Name);
    }

    [Fact]
    public async Task ClicksRunTheHandlers()
    {
        await Show("state log = \"\"\n\ntray Status\n  on Click => log += \"c\"\n  on RightClick => log += \"r\"\n  on Scroll(event) => log += \"s{event.Delta}\"\n");
        Icon.Raise(new TrayEvent { Kind = TrayEventKind.Click });
        Icon.Raise(new TrayEvent { Kind = TrayEventKind.RightClick });
        Icon.Raise(new TrayEvent { Kind = TrayEventKind.Scroll, Delta = 3 });
        await harness.Scheduler.Settle();
        string log = harness.State("log").ToText();
        Assert.Equal(3, log.Length - log.Replace("c", string.Empty, StringComparison.Ordinal).Length + log.Length - log.Replace("r", string.Empty, StringComparison.Ordinal).Length + log.Length - log.Replace("s", string.Empty, StringComparison.Ordinal).Length);
        Assert.Contains("s3", log);
    }

    [Fact]
    public async Task MenuItemsRunTheirOwnHandlers()
    {
        await Show("state log = \"\"\n\ntray Status\n  MenuItem \"One\" => log += \"1\"\n\n  MenuItem \"Two\"\n    on Click => log += \"2\"\n\n  Menu \"More\"\n    MenuItem \"Three\" => log += \"3\"\n");
        Icon.Raise(new TrayEvent { Kind = TrayEventKind.MenuItem, ItemId = "0" });
        Icon.Raise(new TrayEvent { Kind = TrayEventKind.MenuItem, ItemId = "1" });
        Icon.Raise(new TrayEvent { Kind = TrayEventKind.MenuItem, ItemId = "2.0" });
        Icon.Raise(new TrayEvent { Kind = TrayEventKind.MenuItem, ItemId = "9" });
        await harness.Scheduler.Settle();
        Assert.Equal(3, harness.State("log").ToText().Length);
    }

    [Fact]
    public async Task EventsWithoutHandlersAreIgnored()
    {
        await Show("tray Status\n  Icon: \"x\"\n");
        Icon.Raise(new TrayEvent { Kind = TrayEventKind.Click });
        Icon.Raise(new TrayEvent { Kind = TrayEventKind.MenuItem, ItemId = "5" });
        Icon.Raise(new TrayEvent { Kind = TrayEventKind.MenuItem });
        await harness.Scheduler.Settle();
        Assert.Empty(harness.Failures);
    }

    [Fact]
    public async Task AVisibleTrayKeepsTheInstanceAlive()
    {
        await Show("tray Status\n  Icon: \"x\"\n");
        Assert.True(harness.Scheduler.ActivityCount >= 1);
        await harness.OnScheduler(async () => await harness.Host.Find("Status")!.Stop());
        Assert.True(Icon.IsDisposed);
        Assert.Equal(0, harness.Scheduler.ActivityCount);
    }

    [Fact]
    public async Task AnUnsupportedDesktopShowsNothingAndWarnsOnce()
    {
        tray.IsSupported = false;
        await Show("tray Status\n  Icon: \"x\"\n");
        Assert.Empty(tray.Icons);
        Assert.Single(harness.Warnings);
        Assert.Contains("notification area", harness.Warnings[0]);
        Assert.Equal("false", harness.Member("Status", "IsRunning").Describe());
    }

    [Fact]
    public async Task NoTrayHostAtAllWarnsToo()
    {
        harness.Trays = null;
        await Show("tray Status\n  Icon: \"x\"\n");
        Assert.Single(harness.Warnings);
    }

    [Fact]
    public async Task ABindingErrorIsReported()
    {
        await Show("state items = [1]\n\ntray Status\n  Tooltip: \"{items[5]}\"\n");
        Assert.Single(tray.Icons);
        Assert.Contains(harness.Errors, error => error.Source.Contains("Tooltip", StringComparison.Ordinal));
        Assert.Null(Icon.Model.Tooltip);
    }

    [Fact]
    public async Task LaunchTwiceShowsOneIcon()
    {
        await Show("tray Status\n  Icon: \"x\"\n");
        await harness.OnScheduler(() => harness.Host.Launch());
        Assert.Single(tray.Icons);
    }
}
