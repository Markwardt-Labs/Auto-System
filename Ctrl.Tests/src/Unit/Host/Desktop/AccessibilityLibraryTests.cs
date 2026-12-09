namespace Markwardt.ControlScript.Tests;

public sealed class AccessibilityLibraryTests
{
    private readonly UnitHost unit = new();
    private readonly Mock<IAccessibilityBackend> backend = new();
    private readonly IBuiltinRegistry registry;
    private readonly DesktopProfile profile;
    private readonly AccessibleInfo save = new() { Reference = new AccessibleRef(":1.10", "/b1"), Name = "Save", Role = "Button", IsEnabled = true, IsFocused = false, X = 5, Y = 6, Width = 70, Height = 20 };

    public AccessibilityLibraryTests()
    {
        profile = new DesktopProfile { Session = new DesktopSession { Kind = "X11" }, Backend = new FakeDesktopBackend(), Capabilities = new HashSet<string> { "Accessibility" } };
        registry = Create(profile);
    }

    private IBuiltinRegistry Create(DesktopProfile desktopProfile)
        => unit.Registry(new AccessibilityLibrary(unit.Accessor, new FixedDesktopProvider(desktopProfile), backend.Object));

    private IInstanceContext Context(params string[] permissions)
        => unit.Context(new PermissionGrant { Permissions = UnitHost.Set(permissions) });

    private Task<ScriptValue> Call(IInstanceContext context, string name, params ScriptValue[] arguments)
        => unit.Call(registry, context, "Accessibility", name, arguments);

    private async Task<ScriptValue> Method(IInstanceContext context, ScriptValue receiver, string name, params ScriptValue[] arguments)
    {
        BuiltinFunction function = registry.FindMethod("AccessibleElement", name) ?? throw new InvalidOperationException(name);
        using IDisposable scope = unit.Accessor.Enter(context);
        return await function.Invoke(receiver, CallArguments.Of(arguments));
    }

    private ScriptValue Property(ScriptValue element, string name)
        => registry.FindInstanceProperty("AccessibleElement", name)!.Getter(element);

    private ScriptValue Role(string name)
        => BuiltinEnumerations.Find("AccessibleRole")!.Member(name);

    private ScriptValue Text(string text)
        => new StringValue(text);

    private async Task<ScriptValue> FoundSave()
    {
        backend.Setup(item => item.Find(It.IsAny<AccessibleQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync([save]);
        return await Call(Context("ReadWindows"), "Find");
    }

    [Theory]
    [InlineData("Applications")]
    [InlineData("Find")]
    [InlineData("FindAll")]
    public void ReadingFunctionsCarryReadWindows(string name)
        => Assert.Equal("ReadWindows", registry.FindFunction("Accessibility", name)!.Permission);

    [Theory]
    [InlineData("Applications()")]
    [InlineData("Find(application = null, role: AccessibleRole? = null, name = null)")]
    [InlineData("FindAll(application = null, role: AccessibleRole? = null, name = null)")]
    public void SignaturesFollowTheSpecification(string signature)
        => Assert.Equal("Accessibility." + signature, registry.Functions.Single(function => function.Owner == "Accessibility" && signature.StartsWith(function.Name + "(", StringComparison.Ordinal)).Signature);

    [Theory]
    [InlineData("Applications")]
    [InlineData("Find")]
    [InlineData("FindAll")]
    public void AllAccessibilityFunctionsSuspend(string name)
        => Assert.True(registry.FindFunction("Accessibility", name)!.Suspends);

    [Theory]
    [InlineData("Applications")]
    [InlineData("Find")]
    [InlineData("FindAll")]
    public async Task ReadingNeedsReadWindows(string name)
    {
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await Call(Context("ControlInput"), name));
        Assert.Equal("PermissionError", error.Error.Kind.Name);
        Assert.Contains("ReadWindows", error.Message);
        backend.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("Applications")]
    [InlineData("Find")]
    [InlineData("FindAll")]
    public async Task WithoutTheCapabilityTheFunctionsThrowUnsupportedErrorAccessibility(string name)
    {
        IBuiltinRegistry other = Create(profile with { Capabilities = new HashSet<string>(), Reasons = new Dictionary<string, string> { ["Accessibility"] = "the accessibility bus is off" } });
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await unit.Call(other, Context("ReadWindows"), "Accessibility", name));
        Assert.Equal("UnsupportedError", error.Error.Kind.Name);
        Assert.Contains("Accessibility", error.Message);
        Assert.Contains("accessibility bus is off", error.Message);
        backend.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ApplicationsReturnsTheNames()
    {
        backend.Setup(item => item.Applications(It.IsAny<CancellationToken>())).ReturnsAsync(["gedit", "firefox"]);
        ListValue list = Assert.IsType<ListValue>(await Call(Context("ReadWindows"), "Applications"));
        Assert.Equal(["gedit", "firefox"], list.Items.Select(item => ((StringValue)item).Text));
    }

    [Fact]
    public async Task FindBuildsTheQueryFromTheArguments()
    {
        AccessibleQuery? query = null;
        backend.Setup(item => item.Find(It.IsAny<AccessibleQuery>(), It.IsAny<CancellationToken>())).Callback<AccessibleQuery, CancellationToken>((given, _) => query = given).ReturnsAsync([]);
        await Call(Context("ReadWindows"), "Find", Text("gedit"), Role("Button"), Text("Save"));
        Assert.Equal("gedit", query!.Application);
        Assert.Equal("Button", query.Role);
        Assert.Equal("Save", query.Name);
        Assert.False(query.All);
        Assert.Null(query.Root);
    }

    [Fact]
    public async Task FindAllAsksForEveryMatch()
    {
        AccessibleQuery? query = null;
        backend.Setup(item => item.Find(It.IsAny<AccessibleQuery>(), It.IsAny<CancellationToken>())).Callback<AccessibleQuery, CancellationToken>((given, _) => query = given).ReturnsAsync([save, save]);
        ListValue list = Assert.IsType<ListValue>(await Call(Context("ReadWindows"), "FindAll", Text("gedit")));
        Assert.True(query!.All);
        Assert.Equal(2, list.Count);
        Assert.All(list.Items, item => Assert.IsType<AccessibleElementValue>(item));
    }

    [Fact]
    public async Task FindReturnsNullWithoutAMatch()
    {
        backend.Setup(item => item.Find(It.IsAny<AccessibleQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        Assert.IsType<NullValue>(await Call(Context("ReadWindows"), "Find"));
    }

    [Fact]
    public async Task FindRejectsARoleThatIsNotAnAccessibleRole()
        => await Assert.ThrowsAsync<ScriptException>(async () => await Call(Context("ReadWindows"), "Find", NullValue.Instance, Text("Button")));

    [Fact]
    public async Task AnElementHasTheTypeNameAccessibleElement()
        => Assert.Equal("AccessibleElement", (await FoundSave()).TypeName);

    [Fact]
    public async Task ElementPropertiesComeFromTheSnapshot()
    {
        ScriptValue element = await FoundSave();
        Assert.Equal("Save", ((StringValue)Property(element, "Name")).Text);
        Assert.Equal("Button", ((EnumerationMember)Property(element, "Role")).Name);
        Assert.True(((BooleanValue)Property(element, "IsEnabled")).Value);
        Assert.False(((BooleanValue)Property(element, "IsFocused")).Value);
        Assert.Equal(5, ((IntegerValue)Property(element, "X")).Value);
        Assert.Equal(6, ((IntegerValue)Property(element, "Y")).Value);
        Assert.Equal(70, ((IntegerValue)Property(element, "Width")).Value);
        Assert.Equal(20, ((IntegerValue)Property(element, "Height")).Value);
    }

    [Fact]
    public async Task ARoleWithoutAMemberIsNull()
    {
        backend.Setup(item => item.Find(It.IsAny<AccessibleQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync([save with { Role = null }]);
        ScriptValue element = await Call(Context("ReadWindows"), "Find");
        Assert.IsType<NullValue>(Property(element, "Role"));
    }

    [Fact]
    public async Task TextIsReadOnDemand()
    {
        ScriptValue element = await FoundSave();
        backend.Setup(item => item.Text(save.Reference, It.IsAny<CancellationToken>())).ReturnsAsync("hello");
        using IDisposable scope = unit.Accessor.Enter(Context("ReadWindows"));
        Assert.Equal("hello", ((StringValue)Property(element, "Text")).Text);
    }

    [Fact]
    public async Task ValueIsReadOnDemandAndMayBeNull()
    {
        ScriptValue element = await FoundSave();
        backend.Setup(item => item.Value(save.Reference, It.IsAny<CancellationToken>())).ReturnsAsync(2.5);
        using IDisposable scope = unit.Accessor.Enter(Context("ReadWindows"));
        Assert.Equal(2.5, ((FloatValue)Property(element, "Value")).Value);
        backend.Setup(item => item.Value(save.Reference, It.IsAny<CancellationToken>())).ReturnsAsync((double?)null);
        Assert.IsType<NullValue>(Property(element, "Value"));
    }

    [Fact]
    public async Task TextNeedsReadWindows()
    {
        ScriptValue element = await FoundSave();
        using IDisposable scope = unit.Accessor.Enter(Context("ControlInput"));
        Assert.Equal("PermissionError", Assert.Throws<ScriptException>(() => Property(element, "Text")).Error.Kind.Name);
    }

    [Fact]
    public async Task ParentIsReadOnDemand()
    {
        ScriptValue element = await FoundSave();
        AccessibleInfo window = save with { Name = "Window", Role = "Window", Reference = new AccessibleRef(":1.10", "/w1") };
        backend.Setup(item => item.Parent(save.Reference, It.IsAny<CancellationToken>())).ReturnsAsync(window);
        using IDisposable scope = unit.Accessor.Enter(Context("ReadWindows"));
        Assert.Equal("Window", ((StringValue)Property(Assert.IsType<AccessibleElementValue>(Property(element, "Parent")), "Name")).Text);
        backend.Setup(item => item.Parent(save.Reference, It.IsAny<CancellationToken>())).ReturnsAsync((AccessibleInfo?)null);
        Assert.IsType<NullValue>(Property(element, "Parent"));
    }

    [Fact]
    public async Task ChildrenWrapsTheBackendResult()
    {
        ScriptValue element = await FoundSave();
        backend.Setup(item => item.Children(save.Reference, It.IsAny<CancellationToken>())).ReturnsAsync([save]);
        ListValue children = Assert.IsType<ListValue>(await Method(Context("ReadWindows"), element, "Children"));
        Assert.Single(children.Items);
    }

    [Fact]
    public async Task ElementFindSearchesItsSubtree()
    {
        ScriptValue element = await FoundSave();
        AccessibleQuery? query = null;
        backend.Setup(item => item.Find(It.IsAny<AccessibleQuery>(), It.IsAny<CancellationToken>())).Callback<AccessibleQuery, CancellationToken>((given, _) => query = given).ReturnsAsync([]);
        Assert.IsType<NullValue>(await Method(Context("ReadWindows"), element, "Find", Role("Label"), Text("x")));
        Assert.Equal(save.Reference, query!.Root);
        Assert.Equal("Label", query.Role);
        Assert.Equal("x", query.Name);
    }

    [Fact]
    public async Task ElementFindAllSearchesItsSubtreeForEveryMatch()
    {
        ScriptValue element = await FoundSave();
        AccessibleQuery? query = null;
        backend.Setup(item => item.Find(It.IsAny<AccessibleQuery>(), It.IsAny<CancellationToken>())).Callback<AccessibleQuery, CancellationToken>((given, _) => query = given).ReturnsAsync([save]);
        Assert.IsType<ListValue>(await Method(Context("ReadWindows"), element, "FindAll"));
        Assert.True(query!.All);
        Assert.Equal(save.Reference, query.Root);
    }

    [Theory]
    [InlineData("Click")]
    [InlineData("Toggle")]
    [InlineData("Select")]
    [InlineData("Focus")]
    public async Task ActionsNeedControlInput(string action)
    {
        ScriptValue element = await FoundSave();
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await Method(Context("ReadWindows"), element, action));
        Assert.Equal("PermissionError", error.Error.Kind.Name);
        Assert.Contains("ControlInput", error.Message);
    }

    [Fact]
    public async Task SetTextNeedsControlInput()
    {
        ScriptValue element = await FoundSave();
        await Assert.ThrowsAsync<ScriptException>(async () => await Method(Context("ReadWindows"), element, "SetText", Text("x")));
        backend.Verify(item => item.SetText(It.IsAny<AccessibleRef>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ActionsCallTheBackend()
    {
        ScriptValue element = await FoundSave();
        IInstanceContext context = Context("ReadWindows", "ControlInput");
        await Method(context, element, "Click");
        await Method(context, element, "Toggle");
        await Method(context, element, "Select");
        await Method(context, element, "Focus");
        await Method(context, element, "SetText", Text("typed"));
        backend.Verify(item => item.Click(save.Reference, It.IsAny<CancellationToken>()), Times.Once);
        backend.Verify(item => item.Toggle(save.Reference, It.IsAny<CancellationToken>()), Times.Once);
        backend.Verify(item => item.Select(save.Reference, It.IsAny<CancellationToken>()), Times.Once);
        backend.Verify(item => item.Focus(save.Reference, It.IsAny<CancellationToken>()), Times.Once);
        backend.Verify(item => item.SetText(save.Reference, "typed", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AStaleElementSurfacesAsNotFoundError()
    {
        ScriptValue element = await FoundSave();
        backend.Setup(item => item.Click(It.IsAny<AccessibleRef>(), It.IsAny<CancellationToken>())).Throws(ScriptException.NotFoundError("gone"));
        Assert.Equal("NotFoundError", (await Assert.ThrowsAsync<ScriptException>(async () => await Method(Context("ReadWindows", "ControlInput"), element, "Click"))).Error.Kind.Name);
    }

    [Fact]
    public async Task OnlyElementsCanBeUsedAsElements()
        => await Assert.ThrowsAnyAsync<Exception>(async () => await Method(Context("ReadWindows"), Text("not an element"), "Children"));
}
