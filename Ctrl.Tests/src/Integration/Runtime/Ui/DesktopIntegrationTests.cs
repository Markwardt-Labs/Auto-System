namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class DesktopIntegrationTests
{
    private string[] Log(UiHarness harness)
        => [.. ((ListValue)harness.State("log")).Items.Select(item => item.ToText())];

    private string Script(string handler)
        => $"state log = []\n\nwindow MainWindow\n  Column\n    Button \"Go\"\n      on Click\n{string.Join('\n', handler.Split('\n').Select(line => "        " + line))}\n";

    [Fact]
    public async Task NotifyShowsADesktopNotification()
    {
        await using UiHarness harness = await UiHarness.Script(Script("Desktop.Notify(\"Done\", \"The backup finished\")"));

        await harness.Click("GoButton");
        Notification sent = Assert.Single(harness.Notifier.Sent);
        Assert.Equal("Done", sent.Title);
        Assert.Equal("The backup finished", sent.Body);
        Assert.Equal("Normal", sent.Urgency);
        Assert.Null(sent.Icon);
    }

    [Fact]
    public async Task NotifyTakesUrgencyAndIcon()
    {
        await using UiHarness harness = await UiHarness.Script(Script("Desktop.Notify(\"Disk\", \"Almost full\", urgency: NotificationUrgency.Critical, icon: \"dialog-warning\")"));

        await harness.Click("GoButton");
        Notification sent = Assert.Single(harness.Notifier.Sent);
        Assert.Equal("Critical", sent.Urgency);
        Assert.Equal("dialog-warning", sent.Icon);
    }

    [Fact]
    public async Task NotifyNeedsNoPermission()
    {
        await using UiHarness harness = await UiHarness.Script(
            Script("Desktop.Notify(\"Hello\")"),
            new UiHarnessOptions { Grant = new PermissionGrant { Permissions = new HashSet<string>(), ApplicationName = "Quiet" } });

        await harness.Click("GoButton");
        Assert.Single(harness.Notifier.Sent);
        Assert.Empty(harness.Failures);
    }

    [Fact]
    public async Task NotifyUsesTheNotifierAbstraction()
    {
        Mock<INotifier> notifier = new();
        notifier.SetupGet(mock => mock.IsSupported).Returns(true);
        List<Notification> sent = [];
        notifier.Setup(mock => mock.Notify(It.IsAny<Notification>(), It.IsAny<CancellationToken>())).Callback<Notification, CancellationToken>((notification, _) => sent.Add(notification)).Returns(ValueTask.CompletedTask);
        await using UiHarness harness = await UiHarness.Script(Script("Desktop.Notify(\"x\")"), new UiHarnessOptions { Notifier = notifier.Object });

        await harness.Click("GoButton");
        Assert.Single(sent);
        Assert.Empty(harness.Notifier.Sent);
    }

    [Fact]
    public async Task ClipboardWriteThenReadRoundTrips()
    {
        await using UiHarness harness = await UiHarness.Script(Script("Desktop.Clipboard.Write(\"copied text\")\nlog.Add(Desktop.Clipboard.Read())"));

        await harness.Click("GoButton");
        Assert.Equal(["copied text"], Log(harness));
        Assert.Equal("copied text", harness.Platform.Clipboard.Read());
    }

    [Fact]
    public async Task ClipboardClearEmptiesIt()
    {
        await using UiHarness harness = await UiHarness.Script(Script("Desktop.Clipboard.Write(\"x\")\nDesktop.Clipboard.Clear()\nlog.Add(\"[{Desktop.Clipboard.Read()}]\")"));

        await harness.Click("GoButton");
        Assert.True(Log(harness).Length == 1, string.Join(";", harness.Failures.Select(failure => failure.Error.Message)));
        Assert.Equal(["[]"], Log(harness));
    }

    [Fact]
    public async Task ClipboardReadNeedsClipboardRead()
    {
        await using UiHarness harness = await UiHarness.Script(
            Script("try\n  log.Add(Desktop.Clipboard.Read())\ncatch failure\n  log.Add(\"{failure.Kind}\")"),
            new UiHarnessOptions { Grant = new PermissionGrant { Permissions = new HashSet<string> { "ClipboardWrite" }, ApplicationName = "Writer" } });

        await harness.Click("GoButton");
        Assert.Equal(["PermissionError"], Log(harness));
    }

    [Fact]
    public async Task ClipboardWriteNeedsClipboardWrite()
    {
        await using UiHarness harness = await UiHarness.Script(
            Script("try\n  Desktop.Clipboard.Write(\"x\")\ncatch failure\n  log.Add(\"{failure.Kind}\")"),
            new UiHarnessOptions { Grant = new PermissionGrant { Permissions = new HashSet<string> { "ClipboardRead" }, ApplicationName = "Reader" } });

        await harness.Click("GoButton");
        Assert.Equal(["PermissionError"], Log(harness));
        Assert.Equal(string.Empty, harness.Platform.Clipboard.Read());
    }

    [Fact]
    public async Task ClipboardClearNeedsClipboardWrite()
    {
        await using UiHarness harness = await UiHarness.Script(
            Script("try\n  Desktop.Clipboard.Clear()\ncatch failure\n  log.Add(\"{failure.Kind}\")"),
            new UiHarnessOptions { Grant = new PermissionGrant { Permissions = new HashSet<string> { "ClipboardRead" }, ApplicationName = "Reader" } });

        await harness.Click("GoButton");
        Assert.Equal(["PermissionError"], Log(harness));
    }

    [Fact]
    public async Task ClipboardWorksWhenBothPermissionsAreGranted()
    {
        await using UiHarness harness = await UiHarness.Script(
            Script("Desktop.Clipboard.Write(\"ok\")\nlog.Add(Desktop.Clipboard.Read())"),
            new UiHarnessOptions { Grant = new PermissionGrant { Permissions = new HashSet<string> { "ClipboardRead", "ClipboardWrite" }, ApplicationName = "Both" } });

        await harness.Click("GoButton");
        Assert.Equal(["ok"], Log(harness));
    }

    [Fact]
    public async Task PermissionGateIsConsultedWithTheClipboardPermissionNames()
    {
        await using UiHarness harness = await UiHarness.Script(Script("Desktop.Clipboard.Write(\"x\")\nlog.Add(Desktop.Clipboard.Read())\nDesktop.Clipboard.Clear()"));

        await harness.Click("GoButton");
        harness.Gate.Verify(gate => gate.Require("ClipboardWrite", It.IsAny<string>()), Times.Exactly(2));
        harness.Gate.Verify(gate => gate.Require("ClipboardRead", It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task DeniedPermissionPropagatesTheGateException()
    {
        await using UiHarness harness = await UiHarness.Script(Script("try\n  Desktop.Clipboard.Write(\"x\")\ncatch failure\n  log.Add(failure.Message)"));
        harness.Gate.Setup(gate => gate.Require("ClipboardWrite", It.IsAny<string>())).Throws(ScriptException.PermissionError("no clipboard for you"));

        await harness.Click("GoButton");
        Assert.Equal(["no clipboard for you"], Log(harness));
    }

    [Fact]
    public async Task ClipboardFunctionsAreListedInTheRegistryWithTheirPermissions()
    {
        await using UiHarness harness = await UiHarness.Script("window MainWindow\n  Column\n    Text \"x\"\n");

        Assert.Equal("ClipboardRead", harness.Registry.FindFunction("Desktop.Clipboard", "Read")!.Permission);
        Assert.Equal("ClipboardWrite", harness.Registry.FindFunction("Desktop.Clipboard", "Write")!.Permission);
        Assert.Equal("ClipboardWrite", harness.Registry.FindFunction("Desktop.Clipboard", "Clear")!.Permission);
        Assert.Null(harness.Registry.FindFunction("Desktop", "Notify")!.Permission);
    }

    [Fact]
    public async Task EveryUserInterfaceFunctionOfTheLibraryIsRegistered()
    {
        await using UiHarness harness = await UiHarness.Script("window MainWindow\n  Column\n    Text \"x\"\n");

        foreach ((string owner, string name) in new[]
        {
            ("UserInterface", "SetTheme"), ("UserInterface", "Open"), ("UserInterface", "Windows"),
            ("UserInterface.Dialog", "Open"), ("UserInterface.Dialog", "Save"), ("UserInterface.Dialog", "Folder"),
            ("UserInterface.Dialog", "Message"), ("UserInterface.Dialog", "Confirm"), ("UserInterface.Dialog", "Error"), ("UserInterface.Dialog", "Prompt"),
            ("Desktop", "Notify"), ("Desktop.Clipboard", "Read"), ("Desktop.Clipboard", "Write"), ("Desktop.Clipboard", "Clear"),
        })
        {
            Assert.NotNull(harness.Registry.FindFunction(owner, name));
        }
    }

    [Fact]
    public async Task DialogFunctionsAreMarkedAsSuspending()
    {
        await using UiHarness harness = await UiHarness.Script("window MainWindow\n  Column\n    Text \"x\"\n");

        foreach (string name in new[] { "Open", "Save", "Folder", "Message", "Confirm", "Error", "Prompt" })
        {
            Assert.True(harness.Registry.FindFunction("UserInterface.Dialog", name)!.Suspends, name);
        }
    }

    [Fact]
    public async Task EnumerationsOfTheInterfaceAreAvailableToScripts()
    {
        await using UiHarness harness = await UiHarness.Script(Script("log.Add(\"{WindowButton.Close}\")\nlog.Add(\"{DialogButton.Save}\")\nlog.Add(\"{NotificationUrgency.Low}\")"));

        await harness.Click("GoButton");
        Assert.Equal(["Close", "Save", "Low"], Log(harness));
    }
}
