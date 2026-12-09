namespace Markwardt.ControlScript.Tests;

public sealed class GrantFactoryTests
{
    private readonly IPermissionCatalog catalog = new PermissionCatalog();

    private ApplicationDefinition Application(string? permissions = null, string? paths = null, string? store = null)
    {
        Dictionary<string, ScriptValue> values = [];
        if (permissions is not null)
        {
            values["Permissions"] = ListValue.Of(permissions.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(name => (ScriptValue)BuiltinEnumerations.Permission.Member(name)));
        }

        if (paths is not null)
        {
            values["Paths"] = ListValue.Of(paths.Split(',').Select(path => (ScriptValue)new StringValue(path)));
        }

        if (store is not null)
        {
            values["StorePaths"] = ListValue.Of(store.Split(',').Select(path => (ScriptValue)new StringValue(path)));
        }

        return new ApplicationDefinition { Name = "application", ModulePath = "/a.ctrl", Scope = new ScriptScope(), Span = default, Syntax = null!, Values = values };
    }

    private TrustDecision Decision(IReadOnlySet<string>? ceiling = null, params string[] extra)
        => new() { Modules = [], NeedsApproval = false, Ceiling = ceiling, Extra = extra.ToHashSet() };

    private StartRequest Request(bool headless = false, IReadOnlySet<string>? ceiling = null, IReadOnlySet<string>? allow = null)
        => new() { File = "/a.ctrl", Headless = headless, Ceiling = ceiling, Allow = allow };

    [Fact]
    public void ADeclaredListBecomesThePermissionSet()
    {
        PermissionGrant grant = new GrantFactory(catalog, false, new HashSet<string>()).Create(Application("Shell,Network"), Decision(), Request(), "app");
        Assert.Equal(["Network", "Shell"], grant.Permissions!.Order());
        Assert.Null(grant.Ceiling);
        Assert.Empty(grant.Denied);
        Assert.Equal("app", grant.ApplicationName);
    }

    [Fact]
    public void NoDeclarationMeansNoPermissionSet()
        => Assert.Null(new GrantFactory(catalog, false, new HashSet<string>()).Create(Application(), Decision(), Request(), "app").Permissions);

    [Fact]
    public void NoApplicationMeansNoPermissionSetAndNoScopes()
    {
        PermissionGrant grant = new GrantFactory(catalog, false, new HashSet<string>()).Create(null, Decision(), Request(), "x");
        Assert.Null(grant.Permissions);
        Assert.Null(grant.Paths);
        Assert.Null(grant.StorePaths);
    }

    [Fact]
    public void PathsAndStorePathsComeFromTheApplication()
    {
        PermissionGrant grant = new GrantFactory(catalog, false, new HashSet<string>()).Create(Application(paths: "~/a,/b", store: "settings/"), Decision(), Request(), "app");
        Assert.Equal(["~/a", "/b"], grant.Paths);
        Assert.Equal(["settings/"], grant.StorePaths);
    }

    [Fact]
    public void TheCeilingOfTheTrustedDirectoryIsKept()
    {
        PermissionGrant grant = new GrantFactory(catalog, false, new HashSet<string>()).Create(Application(), Decision(new HashSet<string> { "Network" }), Request(), "app");
        Assert.Equal(["Network"], grant.Ceiling!);
    }

    [Fact]
    public void AParentsCeilingIsIntersectedWithTheDirectoryCeiling()
    {
        PermissionGrant grant = new GrantFactory(catalog, false, new HashSet<string>()).Create(Application(), Decision(new HashSet<string> { "Network", "ReadFiles" }), Request(ceiling: new HashSet<string> { "ReadFiles", "Shell" }), "app");
        Assert.Equal(["ReadFiles"], grant.Ceiling!);
    }

    [Fact]
    public void AParentsCeilingAloneBecomesTheCeiling()
    {
        PermissionGrant grant = new GrantFactory(catalog, false, new HashSet<string>()).Create(Application(), Decision(), Request(ceiling: new HashSet<string> { "RunScripts" }), "app");
        Assert.Equal(["RunScripts"], grant.Ceiling!);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AHeadlessRuntimeOrInstanceDeniesTheRiskyPermissions(bool runtime, bool instance)
    {
        PermissionGrant grant = new GrantFactory(catalog, runtime, new HashSet<string>()).Create(Application(), Decision(), Request(instance), "app");
        Assert.Equal(catalog.HeadlessDenied.Order(), grant.Denied.Order());
    }

    [Fact]
    public void AllowReturnsADeniedPermission()
    {
        PermissionGrant grant = new GrantFactory(catalog, true, new HashSet<string> { "Power" }).Create(Application(), Decision(), Request(), "app");
        Assert.DoesNotContain("Power", grant.Denied);
        Assert.Contains("ClipboardRead", grant.Denied);
    }

    [Fact]
    public void ARequestsAllowReturnsADeniedPermission()
    {
        PermissionGrant grant = new GrantFactory(catalog, true, new HashSet<string>()).Create(Application(), Decision(), Request(allow: new HashSet<string> { "Dbus" }), "app");
        Assert.DoesNotContain("Dbus", grant.Denied);
    }

    [Fact]
    public void ApprovedExtrasReturnADeniedPermission()
    {
        PermissionGrant grant = new GrantFactory(catalog, true, new HashSet<string>()).Create(Application(), Decision(null, "CaptureScreen"), Request(), "app");
        Assert.DoesNotContain("CaptureScreen", grant.Denied);
    }

    [Fact]
    public void ANormalRuntimeDeniesNothing()
        => Assert.Empty(new GrantFactory(catalog, false, new HashSet<string>()).Create(Application(), Decision(), Request(), "app").Denied);

    [Fact]
    public void NarrowKeepsTheCeilingAndDenialsAndTakesNewScopes()
    {
        PermissionGrant current = new() { Permissions = new HashSet<string> { "Shell" }, Ceiling = new HashSet<string> { "Shell" }, Denied = new HashSet<string> { "Power" }, Paths = ["/old"], ApplicationName = "app" };
        PermissionGrant narrowed = new GrantFactory(catalog, false, new HashSet<string>()).Narrow(current, Application(paths: "/new", store: "x/"));
        Assert.Equal(["Shell"], narrowed.Permissions!);
        Assert.Equal(["Shell"], narrowed.Ceiling!);
        Assert.Equal(["Power"], narrowed.Denied);
        Assert.Equal(["/new"], narrowed.Paths);
        Assert.Equal(["x/"], narrowed.StorePaths);
        Assert.Equal("app", narrowed.ApplicationName);
    }
}
