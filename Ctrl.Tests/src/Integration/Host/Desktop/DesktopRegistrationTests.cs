namespace Markwardt.ControlScript.Tests;

public sealed class DesktopRegistrationTests : IDisposable
{
    private readonly HostFixture fixture = new();

    public void Dispose()
        => fixture.Dispose();

    public static TheoryData<string, string> Functions()
        => new()
        {
            { "Desktop", "Supports" },
            { "Desktop", "Capabilities" },
            { "Desktop", "Displays" },
            { "Desktop", "Applications" },
            { "Desktop", "Launch" },
            { "Desktop", "Windows" },
            { "Desktop", "FindApplication" },
            { "Desktop", "FindWindow" },
            { "Desktop", "FocusWindow" },
            { "Desktop", "CloseWindow" },
            { "Desktop", "MinimizeWindow" },
            { "Desktop", "MaximizeWindow" },
            { "Desktop", "RestoreWindow" },
            { "Desktop", "MoveWindow" },
            { "Desktop", "SendKey" },
            { "Desktop", "TypeText" },
            { "Desktop", "MovePointer" },
            { "Desktop", "ClickPointer" },
            { "Desktop", "ScrollPointer" },
            { "Desktop", "PointerPosition" },
            { "Desktop", "Screenshot" },
            { "Desktop", "RegisterHotkey" },
            { "Desktop", "GetDoNotDisturb" },
            { "Desktop", "SetDoNotDisturb" },
            { "Dbus", "Call" },
            { "Dbus", "GetProperty" },
            { "Dbus", "SetProperty" },
            { "Dbus", "Subscribe" },
            { "Dbus", "ListServices" },
            { "Dbus", "Describe" },
            { "Dbus", "Introspect" },
            { "Dbus", "Proxy" },
            { "Accessibility", "Applications" },
            { "Accessibility", "Find" },
            { "Accessibility", "FindAll" },
        };

    [Theory]
    [MemberData(nameof(Functions))]
    public void EveryDocumentedFunctionIsRegistered(string owner, string name)
        => Assert.NotNull(fixture.Registry.FindFunction(owner, name));

    [Theory]
    [InlineData("Desktop", "SessionKind")]
    [InlineData("Desktop", "Environment")]
    public void NamespaceMembersAreRegistered(string owner, string name)
        => Assert.True(fixture.Registry.FindProperty(owner, name) is not null || fixture.Registry.FindFunction(owner, name) is not null);

    [Theory]
    [InlineData("DbusProxy", "Call")]
    [InlineData("DbusProxy", "GetProperty")]
    [InlineData("DbusProxy", "SetProperty")]
    [InlineData("DbusProxy", "Subscribe")]
    [InlineData("Hotkey", "Unregister")]
    [InlineData("AccessibleElement", "Children")]
    [InlineData("AccessibleElement", "Find")]
    [InlineData("AccessibleElement", "FindAll")]
    [InlineData("AccessibleElement", "Click")]
    [InlineData("AccessibleElement", "Toggle")]
    [InlineData("AccessibleElement", "Select")]
    [InlineData("AccessibleElement", "Focus")]
    [InlineData("AccessibleElement", "SetText")]
    public void HandleMethodsAreRegistered(string type, string name)
        => Assert.NotNull(fixture.Registry.FindMethod(type, name));

    [Theory]
    [InlineData("AccessibleElement", "Name")]
    [InlineData("AccessibleElement", "Role")]
    [InlineData("AccessibleElement", "Text")]
    [InlineData("AccessibleElement", "Value")]
    [InlineData("AccessibleElement", "IsEnabled")]
    [InlineData("AccessibleElement", "IsFocused")]
    [InlineData("AccessibleElement", "X")]
    [InlineData("AccessibleElement", "Y")]
    [InlineData("AccessibleElement", "Width")]
    [InlineData("AccessibleElement", "Height")]
    [InlineData("AccessibleElement", "Parent")]
    public void AccessibleElementPropertiesAreRegistered(string type, string name)
        => Assert.NotNull(fixture.Registry.FindInstanceProperty(type, name));

    [Theory]
    [InlineData("Desktop", "Notify")]
    [InlineData("Desktop.Clipboard", "Read")]
    public void NothingIsRegisteredTwiceWithTheUiLibrary(string owner, string name)
        => Assert.True(fixture.Registry.Functions.Count(function => function.Owner == owner && function.Name == name) <= 1);

    [Fact]
    public async Task RegisteringTheHostLibrariesNeverProbesTheDesktop()
    {
        Mock<IDesktopProber> prober = new();
        HostServices services = new(fixture.Folders, new SystemClock(), "probe", desktop: new DesktopServices(new InstanceContextAccessor(), new ProcessRunner(new SignalSender()), new SystemClock(), new Dictionary<string, string>(), prober: prober.Object));
        IBuiltinRegistry registry = new IBuiltinRegistry.Factory().Create();
        services.Libraries.Register(registry);
        prober.Verify(item => item.Probe(It.IsAny<CancellationToken>()), Times.Never);
        await services.Store.DisposeAsync();
    }

    [Fact]
    public void TheHostServicesExposeTheDesktopServices()
    {
        Assert.NotNull(fixture.Services.Desktop);
        Assert.NotNull(fixture.Services.Desktop.Notifier);
        Assert.NotNull(fixture.Services.Desktop.Transport);
        Assert.Equal(4, fixture.Services.Desktop.Libraries.Count);
    }

    [Fact]
    public async Task ADesktopSuppliedToTheHostServicesIsUsed()
    {
        Mock<IDesktopServices> desktop = new();
        desktop.SetupGet(item => item.Libraries).Returns([]);
        HostServices services = new(fixture.Folders, new SystemClock(), "custom", desktop: desktop.Object);
        Assert.Same(desktop.Object, services.Desktop);
        await services.Store.DisposeAsync();
    }

    [Fact]
    public async Task ADesktopFunctionWithoutPermissionIsDeniedByTheRealHostServices()
    {
        IInstanceContext context = fixture.Context(new PermissionGrant { Permissions = UnitHost.Set("Dbus") });
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await fixture.Call(context, "Desktop", "TypeText", new StringValue("x")));
        Assert.Equal("PermissionError", error.Error.Kind.Name);
    }

    [Fact]
    public async Task TheTestSessionBusIsNeverTheRealOne()
    {
        IInstanceContext context = fixture.Context(new PermissionGrant { Permissions = UnitHost.Set("Dbus") });
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await fixture.Call(context, "Dbus", "ListServices", BuiltinEnumerations.Find("MessageBus")!.Member("Session")));
        Assert.Equal("ProcessError", error.Error.Kind.Name);
        Assert.Contains("NoServer", error.Message);
    }
}
