namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class DesktopScriptTests : IDisposable
{
    private readonly UnitHost unit = new();
    private readonly ScriptHarness harness = new();
    private readonly FakeDesktopBackend backend = new("ListWindows", "ControlWindows", "SendInput", "CaptureScreen", "GlobalHotkeys");
    private readonly FakeDbusTransport transport = new();
    private readonly Mock<IAccessibilityBackend> accessibility = new();
    private readonly Mock<IDesktopApplications> applications = new();
    private readonly Mock<IDesktopProcesses> processes = new();
    private readonly Mock<IDoNotDisturbControl> dnd = new();
    private readonly string playerXml = "<node><interface name=\"org.mpris.MediaPlayer2.Player\"><method name=\"PlayPause\"/><method name=\"Seek\"><arg direction=\"in\" type=\"x\"/></method><property name=\"Volume\" type=\"d\" access=\"readwrite\"/><property name=\"Metadata\" type=\"a{sv}\" access=\"read\"/></interface></node>";
    private IInstanceContext context;

    public DesktopScriptTests()
    {
        backend.WindowList.Add(new DesktopWindowInfo { Identifier = "0x10", Title = "Notes", ApplicationName = "Gedit", ProcessId = 5 });
        backend.WindowList.Add(new DesktopWindowInfo { Identifier = "0x20", Title = "Browser", ApplicationName = "Firefox", ProcessId = 6 });
        processes.SetupGet(item => item.OwnProcessId).Returns(1);
        DesktopProfile profile = new()
        {
            Session = new DesktopSession { Kind = "X11", Environment = "Gnome" },
            Backend = backend,
            Capabilities = new HashSet<string> { "ListWindows", "ControlWindows", "SendInput", "CaptureScreen", "GlobalHotkeys", "Accessibility", "Notifications" },
            Reasons = new Dictionary<string, string> { ["TrayIcon"] = "no tray" },
        };
        FixedDesktopProvider provider = new(profile);
        Mock<IClock> clock = new();
        clock.SetupGet(item => item.Monotonic).Returns(TimeSpan.FromSeconds(1));
        new DesktopLibrary(unit.Accessor, provider, applications.Object, processes.Object, dnd.Object).Register(harness.Registry);
        new DbusLibrary(unit.Accessor, transport, new DbusIntrospector(transport, clock.Object), new DbusConverter(), new DbusPolicy(transport)).Register(harness.Registry);
        new AccessibilityLibrary(unit.Accessor, provider, accessibility.Object).Register(harness.Registry);
        transport.Handler = (_, call) => call.Member switch
        {
            "Introspect" => [DbusValue.String(playerXml)],
            "ListNames" => [DbusValue.Array("s", new[] { "org.mpris.MediaPlayer2.vlc", "org.freedesktop.DBus" }.Select(DbusValue.String))],
            "Get" => [DbusValue.Variant(DbusValue.Dictionary([new("xesam:title", DbusValue.String("Song"))]))],
            _ => [],
        };
        context = unit.Context(new PermissionGrant());
    }

    public void Dispose()
        => context.Stop().AsTask().GetAwaiter().GetResult();

    private async Task<ScriptValue> Run(string body, params string[] declarations)
    {
        using IDisposable scope = unit.Accessor.Enter(context);
        return await harness.Run(body, declarations);
    }

    [Fact]
    public async Task SupportsAcceptsTheShorthandMemberSyntax()
    {
        Assert.True(((BooleanValue)await Run("return Desktop.Supports(.ListWindows)")).Value);
        Assert.False(((BooleanValue)await Run("return Desktop.Supports(.TrayIcon)")).Value);
    }

    [Fact]
    public async Task SessionKindAndEnvironmentCompareWithTheEnumerations()
    {
        Assert.True(((BooleanValue)await Run("return Desktop.SessionKind == SessionKind.X11")).Value);
        Assert.True(((BooleanValue)await Run("return Desktop.Environment == DesktopEnvironment.Gnome")).Value);
    }

    [Fact]
    public async Task CapabilitiesIsAListOfMembers()
        => Assert.True(((BooleanValue)await Run("return Desktop.Capabilities().Contains(DesktopCapability.SendInput)")).Value);

    [Fact]
    public async Task WindowsCanBeIteratedAndFiltered()
    {
        ScriptValue titles = await Run("return Desktop.Windows().Where(window => window.ApplicationName == \"Gedit\").Select(window => window.Title)");
        Assert.Equal(["Notes"], ((ListValue)titles).Items.Select(item => ((StringValue)item).Text));
    }

    [Fact]
    public async Task FindWindowAndFocusWork()
    {
        await Run("constant found = Desktop.FindWindow(applicationName: \"fire\")\nDesktop.FocusWindow(found)\nDesktop.CloseWindow(found.Identifier)");
        Assert.Equal(["focus 0x20", "close 0x20"], backend.Log);
    }

    [Fact]
    public async Task InputFunctionsAcceptEnumerationShorthands()
    {
        await Run("Desktop.SendKey(.S, [.Control, .Shift])\nDesktop.ClickPointer(.Right, 2)\nDesktop.MovePointer(10, 20)\nDesktop.ScrollPointer(deltaY: 3)\nDesktop.TypeText(\"hi\")");
        Assert.Equal(["key Control+Shift+S", "click Right 2", "pointer 10 20", "scroll 0 3", "type hi"], backend.Log);
    }

    [Fact]
    public async Task APointerPositionIsAPointRecord()
        => Assert.Equal(7, ((IntegerValue)await Run("return Desktop.PointerPosition().X")).Value);

    [Fact]
    public async Task AMissingCapabilityIsCatchableAsUnsupportedError()
    {
        FakeDesktopBackend none = new();
        DesktopProfile profile = new() { Session = new DesktopSession { Kind = "Wayland" }, Backend = none, Capabilities = new HashSet<string>(), Reasons = new Dictionary<string, string> { ["SendInput"] = "Wayland" } };
        UnitHost other = new();
        ScriptHarness otherHarness = new();
        new DesktopLibrary(other.Accessor, new FixedDesktopProvider(profile), applications.Object, processes.Object, dnd.Object).Register(otherHarness.Registry);
        using IDisposable scope = other.Accessor.Enter(other.Context(new PermissionGrant()));
        ScriptValue result = await otherHarness.Run("try\n  Desktop.TypeText(\"x\")\n  return \"no error\"\ncatch error\n  return \"{error.Kind}: {error.Message}\"");
        Assert.Contains("UnsupportedError", ((StringValue)result).Text);
        Assert.Contains("SendInput", ((StringValue)result).Text);
    }

    [Fact]
    public async Task APermissionDeniedIsCatchableAsPermissionError()
    {
        context = unit.Context(new PermissionGrant { Permissions = UnitHost.Set("ReadWindows") });
        ScriptValue result = await Run("try\n  Desktop.FocusWindow(\"0x10\")\n  return \"no error\"\ncatch error\n  return error.Message");
        Assert.Contains("ControlWindows", ((StringValue)result).Text);
        Assert.Empty(backend.Log);
    }

    [Fact]
    public async Task RegisterHotkeyTakesAFunctionAndReturnsAHandle()
    {
        ScriptValue result = await Run("constant hotkey = Desktop.RegisterHotkey(.Space, [.Control, .Alternate], () => Print(\"pressed\"))\nhotkey.Unregister()\nreturn hotkey");
        Assert.Equal("Hotkey", result.TypeName);
        Assert.Equal(["hotkey Control+Alternate+Space"], backend.Log);
        Assert.Equal(1, backend.Unregistered);
    }

    [Fact]
    public async Task DbusCallUsesTheBusShorthandAndIntrospection()
    {
        await Run("Dbus.Call(.Session, \"org.mpris.MediaPlayer2.vlc\", \"/org/mpris/MediaPlayer2\", \"org.mpris.MediaPlayer2.Player\", \"Seek\", [5000])");
        DbusCall call = transport.Calls[^1].Call;
        Assert.Equal("Seek", call.Member);
        Assert.Equal("x", call.Arguments[0].Signature);
    }

    [Fact]
    public async Task ADbusProxyDrivesAPlayerLikeTheMediaControllerExample()
    {
        ScriptValue result = await Run("""
            constant name = Dbus.ListServices(.Session).Find(_.StartsWith("org.mpris.MediaPlayer2."))
            constant player = Dbus.Proxy(.Session, name, "/org/mpris/MediaPlayer2", "org.mpris.MediaPlayer2.Player")
            player.Call("PlayPause")
            constant metadata = player.GetProperty("Metadata")
            return metadata.Get("xesam:title") ?? "Unknown"
            """);
        Assert.Equal("Song", ((StringValue)result).Text);
        Assert.Contains(transport.Calls, entry => entry.Call.Member == "PlayPause" && entry.Call.Destination == "org.mpris.MediaPlayer2.vlc");
    }

    [Fact]
    public async Task ASubscriptionStreamCanBeIteratedWithFor()
    {
        transport.Subscription.Messages.Writer.TryWrite(new DbusMessage { Kind = DbusMessageKind.Signal, Sender = ":1.2", Path = "/p", Interface = "a.b", Member = "One", Body = [DbusValue.Int32(1)] });
        transport.Subscription.Messages.Writer.TryWrite(new DbusMessage { Kind = DbusMessageKind.Signal, Sender = ":1.2", Path = "/p", Interface = "a.b", Member = "Two", Body = [DbusValue.Int32(2)] });
        transport.Subscription.Messages.Writer.TryComplete();
        ScriptValue result = await Run("""
            let members = []
            for change in Dbus.Subscribe(.Session, "a.b", objectPath: "/p")
              members.Add("{change.Member}:{change.Arguments[0]}")
            return members
            """);
        Assert.Equal(["One:1", "Two:2"], ((ListValue)result).Items.Select(item => ((StringValue)item).Text));
        Assert.True(transport.Subscription.Disposed);
    }

    [Fact]
    public async Task ADbusErrorIsCatchableAsProcessError()
    {
        transport.Handler = (_, call) => call.Member == "Introspect" ? [DbusValue.String(playerXml)] : throw new DbusException("org.example.Error.Busy", "busy");
        ScriptValue result = await Run("try\n  Dbus.Call(.Session, \"a.b\", \"/x\", \"org.mpris.MediaPlayer2.Player\", \"PlayPause\")\n  return \"none\"\ncatch error\n  return \"{error.Kind} {error.Message}\"");
        Assert.Equal("ProcessError org.example.Error.Busy: busy", ((StringValue)result).Text);
    }

    [Fact]
    public async Task AccessibilityFindUsesRoleShorthandLikeTheClickSaveExample()
    {
        AccessibleInfo save = new() { Reference = new AccessibleRef(":1.1", "/b"), Name = "Save", Role = "Button", IsEnabled = true };
        accessibility.Setup(item => item.Find(It.Is<AccessibleQuery>(query => query.Role == "Button" && query.Name == "Save" && query.Application == "gedit"), It.IsAny<CancellationToken>())).ReturnsAsync([save]);
        ScriptValue result = await Run("""
            constant button = Accessibility.Find(application: "gedit", role: .Button, name: "Save")
            button.Click()
            return "{button.Name} {button.IsEnabled} {button.Role}"
            """);
        Assert.Equal("Save true Button", ((StringValue)result).Text);
        accessibility.Verify(item => item.Click(save.Reference, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AccessibilityFindReturnsNullWhenNothingMatches()
    {
        accessibility.Setup(item => item.Find(It.IsAny<AccessibleQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        Assert.True(((BooleanValue)await Run("return Accessibility.Find(role: .Button) == null")).Value);
    }

    [Fact]
    public async Task DoNotDisturbRoundTrips()
    {
        DesktopProfile profile = new() { Session = new DesktopSession { Kind = "X11" }, Backend = backend, Capabilities = new HashSet<string> { "DoNotDisturb" } };
        UnitHost other = new();
        ScriptHarness otherHarness = new();
        dnd.Setup(item => item.Get(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        new DesktopLibrary(other.Accessor, new FixedDesktopProvider(profile), applications.Object, processes.Object, dnd.Object).Register(otherHarness.Registry);
        using IDisposable scope = other.Accessor.Enter(other.Context(new PermissionGrant()));
        Assert.True(((BooleanValue)await otherHarness.Run("Desktop.SetDoNotDisturb(true)\nreturn Desktop.GetDoNotDisturb()")).Value);
        dnd.Verify(item => item.Set(true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DisplaysAndApplicationsAreListsOfRecords()
    {
        backend.DisplayList.Add(new DesktopDisplayInfo { Name = "A", Width = 800, Height = 600, IsPrimary = true });
        applications.Setup(item => item.List()).Returns([new DesktopEntry { Id = "a.desktop", Name = "App A" }]);
        Assert.Equal(800, ((IntegerValue)await Run("return Desktop.Displays()[0].Width")).Value);
        Assert.Equal("App A", ((StringValue)await Run("return Desktop.Applications()[0].Name")).Text);
    }

    [Fact]
    public async Task ALaunchedApplicationComesFromTheList()
    {
        DesktopEntry entry = new() { Id = "a.desktop", Name = "App A", Comment = "c", Icon = "i" };
        applications.Setup(item => item.List()).Returns([entry]);
        applications.Setup(item => item.Find("a.desktop")).Returns(entry);
        await Run("Desktop.Launch(Desktop.Applications()[0])\nDesktop.Launch(\"a.desktop\")");
        applications.Verify(item => item.Launch(entry, It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task ABuiltRecordCannotLaunchAnythingElse()
    {
        applications.Setup(item => item.Find("a.desktop")).Returns(new DesktopEntry { Id = "a.desktop", Name = "App A" });
        ScriptValue result = await Run("try\n  Desktop.Launch(ApplicationInformation(Identifier: \"a.desktop\", Name: \"rm -rf\", Description: \"\", Icon: \"\"))\n  return \"launched\"\ncatch error\n  return \"{error.Kind}\"");
        Assert.Equal("ValueError", ((StringValue)result).Text);
        applications.Verify(item => item.Launch(It.IsAny<DesktopEntry>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ADesktopWindowRecordCanBeBuiltByNameLikeInTests()
    {
        ScriptValue result = await Run("return DesktopWindow(Identifier: \"0x1\", Title: \"T\", ApplicationName: \"A\", ProcessId: 1, X: 0, Y: 0, Width: 1, Height: 1, IsFocused: false, IsMinimized: false, IsMaximized: false).IsOwn");
        Assert.False(((BooleanValue)result).Value);
    }
}
