namespace Markwardt.ControlScript.Tests;

public sealed class DesktopUiMembersTests
{
    private IBuiltinRegistry Create()
    {
        IBuiltinRegistry registry = new IBuiltinRegistry.Factory().Create();
        new DesktopUiMembers().Register(registry);
        return registry;
    }

    [Theory]
    [InlineData("Desktop", "Notify")]
    [InlineData("Desktop.Clipboard", "Read")]
    [InlineData("Desktop.Clipboard", "Write")]
    [InlineData("Desktop.Clipboard", "Clear")]
    public void TheUserInterfaceMembersOfDesktopAreDeclared(string owner, string name)
        => Assert.NotNull(Create().FindFunction(owner, name));

    [Fact]
    public void TheClipboardNamespaceConstantIsDeclared()
        => Assert.NotNull(Create().FindProperty("Desktop", "Clipboard"));

    [Fact]
    public void TheDeclarationsKeepTheirPermissions()
    {
        IBuiltinRegistry registry = Create();
        Assert.Equal("ClipboardRead", registry.FindFunction("Desktop.Clipboard", "Read")!.Permission);
        Assert.Equal("ClipboardWrite", registry.FindFunction("Desktop.Clipboard", "Write")!.Permission);
        Assert.Null(registry.FindFunction("Desktop", "Notify")!.Permission);
    }

    [Fact]
    public void NothingOutsideDesktopIsDeclared()
    {
        IBuiltinRegistry registry = Create();
        Assert.DoesNotContain("UserInterface", registry.Namespaces);
        Assert.All(registry.Functions, function => Assert.StartsWith("Desktop", function.Owner, StringComparison.Ordinal));
    }

    [Fact]
    public void ExistingDeclarationsAreLeftAlone()
    {
        IBuiltinRegistry registry = new IBuiltinRegistry.Factory().Create();
        registry.Function("Desktop", "Notify(title)", "Mine.", _ => NullValue.Instance);
        new DesktopUiMembers().Register(registry);
        Assert.Equal("Desktop.Notify(title)", registry.FindFunction("Desktop", "Notify")!.Signature);
    }

    [Fact]
    public void RegisteringTwiceDoesNotThrow()
    {
        IBuiltinRegistry registry = Create();
        new DesktopUiMembers().Register(registry);
        Assert.Single(registry.Functions, function => function.Owner == "Desktop" && function.Name == "Notify");
    }

    [Fact]
    public void TheHostDesktopLibraryAndTheDeclarationsTogetherDoNotClash()
    {
        UnitHost unit = new();
        IBuiltinRegistry registry = unit.Registry(new DesktopLibrary(unit.Accessor, new FixedDesktopProvider(new DesktopProfile { Session = new DesktopSession { Kind = "Headless" }, Backend = new FakeDesktopBackend(), Capabilities = new HashSet<string>() }), new Mock<IDesktopApplications>().Object, new Mock<IDesktopProcesses>().Object, new Mock<IDoNotDisturbControl>().Object), new DesktopUiMembers());
        Assert.NotNull(registry.FindFunction("Desktop", "Notify"));
        Assert.NotNull(registry.FindFunction("Desktop", "Windows"));
    }

    [Fact]
    public void AnalysisOfAScriptUsingDesktopNotifyReportsNothing()
    {
        using HostFixture host = new();
        IBuiltinRegistry registry = new RegistryComposer().Analysis(host.Services);
        Assert.NotNull(registry.FindFunction("Desktop", "Notify"));
        Assert.NotNull(registry.FindFunction("Desktop", "Windows"));
        Assert.NotNull(registry.FindFunction("Desktop.Clipboard", "Read"));
        Assert.DoesNotContain("UserInterface", registry.Namespaces);
    }
}
