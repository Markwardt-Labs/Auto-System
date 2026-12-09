namespace Markwardt.ControlScript.Tests;

public sealed class DesktopLibraryTests : IDisposable
{
    private readonly UnitHost unit = new();
    private readonly Mock<IDesktopApplications> applications = new();
    private readonly Mock<IDesktopProcesses> processes = new();
    private readonly Mock<IDoNotDisturbControl> dnd = new();
    private readonly FakeDesktopBackend backend;
    private readonly IBuiltinRegistry registry;
    private readonly List<string> temporary = [];
    private readonly DesktopProfile profile;
    private readonly string[] allCapabilities = ["ListWindows", "ControlWindows", "SendInput", "CaptureScreen", "GlobalHotkeys", "Notifications", "Clipboard", "DoNotDisturb", "Accessibility", "TrayIcon"];

    public DesktopLibraryTests()
    {
        backend = new FakeDesktopBackend("ListWindows", "ControlWindows", "SendInput", "CaptureScreen", "GlobalHotkeys");
        backend.WindowList.Add(new DesktopWindowInfo { Identifier = "0x10", Title = "Notes - editor", ApplicationName = "Gedit", ProcessId = 100, X = 1, Y = 2, Width = 300, Height = 200, IsFocused = true });
        backend.WindowList.Add(new DesktopWindowInfo { Identifier = "0x20", Title = "Browser", ApplicationName = "Firefox", ProcessId = 200, IsMinimized = true, IsMaximized = true });
        backend.WindowList.Add(new DesktopWindowInfo { Identifier = "0x30", Title = "Control Script", ApplicationName = "ctrl", ProcessId = 999 });
        backend.DisplayList.Add(new DesktopDisplayInfo { Name = "HDMI-1", Width = 1920, Height = 1080, IsPrimary = true });
        processes.SetupGet(item => item.OwnProcessId).Returns(999);
        processes.Setup(item => item.CommandLine(100)).Returns("/usr/bin/gedit file.txt");
        profile = new DesktopProfile
        {
            Session = new DesktopSession { Kind = "X11", Environment = "Gnome" },
            Backend = backend,
            Capabilities = new HashSet<string>(allCapabilities),
        };
        registry = Create(profile);
    }

    public void Dispose()
    {
        foreach (string path in temporary)
        {
            File.Delete(path);
        }
    }

    private IBuiltinRegistry Create(DesktopProfile desktopProfile)
        => unit.Registry(new DesktopLibrary(unit.Accessor, new FixedDesktopProvider(desktopProfile), applications.Object, processes.Object, dnd.Object));

    private DesktopProfile Without(params string[] missing)
        => profile with { Capabilities = new HashSet<string>(allCapabilities.Except(missing)), Reasons = missing.ToDictionary(name => name, name => $"{name} is gone") };

    private IInstanceContext Context(params string[] permissions)
        => unit.Context(new PermissionGrant { Permissions = UnitHost.Set(permissions) });

    private Task<ScriptValue> Call(IInstanceContext context, string name, params ScriptValue[] arguments)
        => unit.Call(registry, context, "Desktop", name, arguments);

    private ScriptValue Text(string text)
        => new StringValue(text);

    private ScriptValue Number(long value)
        => new IntegerValue(value);

    private ScriptValue Member(string enumeration, string name)
        => BuiltinEnumerations.Find(enumeration)!.Member(name);

    private ScriptValue Key(string name)
        => BuiltinEnumerations.Key.Member(name);

    private ScriptValue Modifiers(params string[] names)
        => ListValue.Of(names.Select(name => Member("ModifierKey", name)));

    private ScriptValue Window(string identifier)
        => DesktopRecords.DesktopWindow.Create([Text(identifier), Text("T"), Text("A"), Number(1), NullValue.Instance, Number(0), Number(0), Number(1), Number(1), BooleanValue.False, BooleanValue.False, BooleanValue.False, BooleanValue.False], []);

    private async Task<ScriptException> Error(Task<ScriptValue> call)
        => await Assert.ThrowsAsync<ScriptException>(async () => await call);

    public static TheoryData<string, string> Permissioned()
        => new()
        {
            { "Windows", "ReadWindows" },
            { "FindWindow", "ReadWindows" },
            { "FindApplication", "ReadWindows" },
            { "PointerPosition", "ReadWindows" },
            { "FocusWindow", "ControlWindows" },
            { "CloseWindow", "ControlWindows" },
            { "MinimizeWindow", "ControlWindows" },
            { "MaximizeWindow", "ControlWindows" },
            { "RestoreWindow", "ControlWindows" },
            { "MoveWindow", "ControlWindows" },
            { "Launch", "ControlWindows" },
            { "SendKey", "ControlInput" },
            { "TypeText", "ControlInput" },
            { "MovePointer", "ControlInput" },
            { "ClickPointer", "ControlInput" },
            { "ScrollPointer", "ControlInput" },
            { "Screenshot", "CaptureScreen" },
            { "RegisterHotkey", "GlobalHotkeys" },
        };

    public static TheoryData<string> Unpermissioned()
        => new() { "Supports", "Capabilities", "Displays", "Applications", "GetDoNotDisturb", "SetDoNotDisturb" };

    [Theory]
    [MemberData(nameof(Permissioned))]
    public void FunctionsCarryTheirPermissionAnnotation(string name, string permission)
        => Assert.Equal(permission, registry.FindFunction("Desktop", name)!.Permission);

    [Theory]
    [MemberData(nameof(Unpermissioned))]
    public void OtherFunctionsNeedNoPermission(string name)
        => Assert.Null(registry.FindFunction("Desktop", name)!.Permission);

    [Theory]
    [InlineData("Supports", false)]
    [InlineData("Capabilities", false)]
    [InlineData("Windows", true)]
    [InlineData("FindWindow", true)]
    [InlineData("FocusWindow", true)]
    [InlineData("SendKey", true)]
    [InlineData("TypeText", true)]
    [InlineData("MovePointer", true)]
    [InlineData("Screenshot", true)]
    [InlineData("RegisterHotkey", true)]
    [InlineData("Displays", true)]
    [InlineData("Applications", true)]
    [InlineData("Launch", true)]
    [InlineData("GetDoNotDisturb", true)]
    [InlineData("PointerPosition", true)]
    public void OnlyTheCapabilityFunctionsAreSynchronous(string name, bool suspends)
        => Assert.Equal(suspends, registry.FindFunction("Desktop", name)!.Suspends);

    [Theory]
    [InlineData("Supports(capability: DesktopCapability)")]
    [InlineData("Capabilities()")]
    [InlineData("Displays()")]
    [InlineData("Applications()")]
    [InlineData("Launch(application)")]
    [InlineData("Windows(includeOwn = false)")]
    [InlineData("FindApplication(window)")]
    [InlineData("FindWindow(title = null, applicationName = null)")]
    [InlineData("FocusWindow(window)")]
    [InlineData("CloseWindow(window)")]
    [InlineData("MinimizeWindow(window)")]
    [InlineData("MaximizeWindow(window)")]
    [InlineData("RestoreWindow(window)")]
    [InlineData("MoveWindow(window, x, y, width = null, height = null)")]
    [InlineData("SendKey(key: Key, modifiers: List<ModifierKey> = [])")]
    [InlineData("TypeText(text)")]
    [InlineData("MovePointer(x, y)")]
    [InlineData("ClickPointer(button = MouseButton.Left, count = 1)")]
    [InlineData("ScrollPointer(deltaX = 0, deltaY = 0)")]
    [InlineData("PointerPosition()")]
    [InlineData("Screenshot(window = null, x = null, y = null, width = null, height = null, path = null)")]
    [InlineData("RegisterHotkey(key: Key, modifiers: List<ModifierKey>, action)")]
    [InlineData("GetDoNotDisturb()")]
    [InlineData("SetDoNotDisturb(enabled)")]
    public void SignaturesFollowTheSpecification(string signature)
        => Assert.Equal("Desktop." + signature, registry.Functions.Single(function => function.Owner == "Desktop" && !function.IsMethod && signature.StartsWith(function.Name + "(", StringComparison.Ordinal)).Signature);

    [Fact]
    public void SessionKindAndEnvironmentAreNamespaceProperties()
    {
        Assert.Equal("X11", ((EnumerationMember)registry.FindProperty("Desktop", "SessionKind")!.Getter(null)).Name);
        Assert.Equal("Gnome", ((EnumerationMember)registry.FindProperty("Desktop", "Environment")!.Getter(null)).Name);
    }

    [Theory]
    [InlineData("Headless")]
    [InlineData("Wayland")]
    public void SessionKindFollowsTheProfile(string kind)
    {
        IBuiltinRegistry other = Create(profile with { Session = new DesktopSession { Kind = kind, Environment = "Kde" } });
        Assert.Equal(kind, ((EnumerationMember)other.FindProperty("Desktop", "SessionKind")!.Getter(null)).Name);
        Assert.Equal("Kde", ((EnumerationMember)other.FindProperty("Desktop", "Environment")!.Getter(null)).Name);
    }

    [Theory]
    [InlineData("ListWindows", true)]
    [InlineData("Notifications", true)]
    [InlineData("TrayIcon", true)]
    public async Task SupportsTellsWhetherTheCapabilityIsPresent(string capability, bool expected)
        => Assert.Equal(expected, ((BooleanValue)await Call(Context(), "Supports", Member("DesktopCapability", capability))).Value);

    [Fact]
    public async Task SupportsIsFalseForAMissingCapability()
    {
        IBuiltinRegistry other = Create(Without("ListWindows"));
        Assert.False(((BooleanValue)await unit.Call(other, Context(), "Desktop", "Supports", Member("DesktopCapability", "ListWindows"))).Value);
    }

    [Fact]
    public async Task SupportsNeedsNoPermission()
        => Assert.True(((BooleanValue)await Call(Context(), "Supports", Member("DesktopCapability", "SendInput"))).Value);

    [Fact]
    public async Task CapabilitiesListsTheMembersInEnumerationOrder()
    {
        ListValue list = Assert.IsType<ListValue>(await Call(Context(), "Capabilities"));
        Assert.Equal(BuiltinEnumerations.Find("DesktopCapability")!.Members.Select(member => member.Name), list.Items.Cast<EnumerationMember>().Select(member => member.Name));
    }

    [Fact]
    public async Task CapabilitiesOmitsTheMissingOnes()
    {
        IBuiltinRegistry other = Create(Without("GlobalHotkeys", "Accessibility"));
        ListValue list = Assert.IsType<ListValue>(await unit.Call(other, Context(), "Desktop", "Capabilities"));
        Assert.DoesNotContain(list.Items, item => ((EnumerationMember)item).Name is "GlobalHotkeys" or "Accessibility");
        Assert.Equal(allCapabilities.Length - 2, list.Count);
    }

    [Theory]
    [MemberData(nameof(Permissioned))]
    public async Task WithoutThePermissionEveryFunctionIsDeniedBeforeTouchingTheBackend(string name, string permission)
    {
        ScriptValue[] arguments = name switch
        {
            "FindApplication" or "FocusWindow" or "CloseWindow" or "MinimizeWindow" or "MaximizeWindow" or "RestoreWindow" => [Window("0x10")],
            "Launch" => [Text("a.desktop")],
            "MoveWindow" => [Window("0x10"), Number(1), Number(2)],
            "SendKey" => [Key("S")],
            "TypeText" => [Text("x")],
            "MovePointer" => [Number(1), Number(2)],
            "RegisterHotkey" => [Key("S"), Modifiers("Control"), new FunctionValue(new NativeCallable("f", (_, _) => ValueTask.FromResult<ScriptValue>(NullValue.Instance)))],
            _ => [],
        };
        string other = new[] { "Dbus", "ReadWindows", "ControlWindows", "ControlInput", "CaptureScreen", "GlobalHotkeys" }.First(candidate => candidate != permission);
        ScriptException error = await Error(Call(Context(other), name, arguments));
        Assert.Equal("PermissionError", error.Error.Kind.Name);
        Assert.Contains(permission, error.Message);
        Assert.Empty(backend.Log);
    }

    [Theory]
    [InlineData("Windows", "ListWindows", "ReadWindows")]
    [InlineData("FindWindow", "ListWindows", "ReadWindows")]
    [InlineData("PointerPosition", "SendInput", "ReadWindows")]
    [InlineData("FocusWindow", "ControlWindows", "ControlWindows")]
    [InlineData("MoveWindow", "ControlWindows", "ControlWindows")]
    [InlineData("SendKey", "SendInput", "ControlInput")]
    [InlineData("TypeText", "SendInput", "ControlInput")]
    [InlineData("MovePointer", "SendInput", "ControlInput")]
    [InlineData("ClickPointer", "SendInput", "ControlInput")]
    [InlineData("ScrollPointer", "SendInput", "ControlInput")]
    [InlineData("Screenshot", "CaptureScreen", "CaptureScreen")]
    [InlineData("RegisterHotkey", "GlobalHotkeys", "GlobalHotkeys")]
    public async Task AMissingCapabilityThrowsUnsupportedErrorNamingIt(string name, string capability, string permission)
    {
        IBuiltinRegistry other = Create(Without(capability));
        ScriptValue[] arguments = name switch
        {
            "FocusWindow" => [Window("0x10")],
            "MoveWindow" => [Window("0x10"), Number(1), Number(2)],
            "SendKey" => [Key("S")],
            "TypeText" => [Text("x")],
            "MovePointer" => [Number(1), Number(2)],
            "RegisterHotkey" => [Key("S"), Modifiers("Control"), new FunctionValue(new NativeCallable("f", (_, _) => ValueTask.FromResult<ScriptValue>(NullValue.Instance)))],
            _ => [],
        };
        ScriptException error = await Error(unit.Call(other, Context(permission), "Desktop", name, arguments));
        Assert.Equal("UnsupportedError", error.Error.Kind.Name);
        Assert.Contains(capability, error.Message);
        Assert.Contains($"{capability} is gone", error.Message);
        Assert.Equal(capability, ((StringValue)((MapValue)error.Error.Data).Get("Capability")).Text);
        Assert.Empty(backend.Log);
    }

    [Fact]
    public async Task WindowsReturnsRecordsWithoutOwnWindows()
    {
        ListValue windows = Assert.IsType<ListValue>(await Call(Context("ReadWindows"), "Windows"));
        Assert.Equal(2, windows.Count);
        RecordValue first = (RecordValue)windows[0];
        Assert.Equal("DesktopWindow", first.Type.Name);
        Assert.Equal("0x10", ((StringValue)first.Get("Identifier")).Text);
        Assert.Equal("Notes - editor", ((StringValue)first.Get("Title")).Text);
        Assert.Equal("Gedit", ((StringValue)first.Get("ApplicationName")).Text);
        Assert.Equal(100, ((IntegerValue)first.Get("ProcessId")).Value);
        Assert.Equal("/usr/bin/gedit file.txt", ((StringValue)first.Get("CommandLine")).Text);
        Assert.Equal((1, 2, 300, 200), (((IntegerValue)first.Get("X")).Value, ((IntegerValue)first.Get("Y")).Value, ((IntegerValue)first.Get("Width")).Value, ((IntegerValue)first.Get("Height")).Value));
        Assert.True(((BooleanValue)first.Get("IsFocused")).Value);
        Assert.False(((BooleanValue)first.Get("IsOwn")).Value);
        RecordValue second = (RecordValue)windows[1];
        Assert.True(((BooleanValue)second.Get("IsMinimized")).Value);
        Assert.True(((BooleanValue)second.Get("IsMaximized")).Value);
        Assert.IsType<NullValue>(second.Get("CommandLine"));
    }

    [Fact]
    public async Task WindowsCanIncludeTheRuntimesOwnWindows()
    {
        ListValue windows = Assert.IsType<ListValue>(await Call(Context("ReadWindows"), "Windows", BooleanValue.True));
        Assert.Equal(3, windows.Count);
        Assert.True(((BooleanValue)((RecordValue)windows[2]).Get("IsOwn")).Value);
    }

    [Fact]
    public async Task FindWindowMatchesTheTitleIgnoringCase()
    {
        RecordValue found = Assert.IsType<RecordValue>(await Call(Context("ReadWindows"), "FindWindow", Text("notes")));
        Assert.Equal("0x10", ((StringValue)found.Get("Identifier")).Text);
    }

    [Fact]
    public async Task FindWindowMatchesTheApplication()
    {
        RecordValue found = Assert.IsType<RecordValue>(await Call(Context("ReadWindows"), "FindWindow", NullValue.Instance, Text("firefox")));
        Assert.Equal("0x20", ((StringValue)found.Get("Identifier")).Text);
    }

    [Fact]
    public async Task FindWindowMatchesTheProcessProgramName()
    {
        RecordValue found = Assert.IsType<RecordValue>(await Call(Context("ReadWindows"), "FindWindow", NullValue.Instance, Text("gedit")));
        Assert.Equal("0x10", ((StringValue)found.Get("Identifier")).Text);
    }

    [Fact]
    public async Task FindWindowRequiresBothCriteria()
        => Assert.IsType<NullValue>(await Call(Context("ReadWindows"), "FindWindow", Text("Notes"), Text("firefox")));

    [Fact]
    public async Task FindWindowReturnsNullWhenNothingMatches()
        => Assert.IsType<NullValue>(await Call(Context("ReadWindows"), "FindWindow", Text("zzz")));

    [Fact]
    public async Task FindWindowWithoutCriteriaReturnsTheFirstForeignWindow()
        => Assert.Equal("0x10", ((StringValue)((RecordValue)await Call(Context("ReadWindows"), "FindWindow")).Get("Identifier")).Text);

    [Fact]
    public async Task FindWindowSkipsOwnWindows()
        => Assert.IsType<NullValue>(await Call(Context("ReadWindows"), "FindWindow", Text("Control Script")));

    [Theory]
    [InlineData("FocusWindow", "focus 0x10")]
    [InlineData("CloseWindow", "close 0x10")]
    [InlineData("MinimizeWindow", "minimize 0x10")]
    [InlineData("MaximizeWindow", "maximize 0x10")]
    [InlineData("RestoreWindow", "restore 0x10")]
    public async Task WindowFunctionsTakeARecord(string name, string expected)
    {
        await Call(Context("ControlWindows"), name, Window("0x10"));
        Assert.Equal(expected, backend.Log.Single());
    }

    [Theory]
    [InlineData("FocusWindow", "focus 0x77")]
    [InlineData("CloseWindow", "close 0x77")]
    public async Task WindowFunctionsTakeAnIdentifierString(string name, string expected)
    {
        await Call(Context("ControlWindows"), name, Text("0x77"));
        Assert.Equal(expected, backend.Log.Single());
    }

    [Theory]
    [InlineData("FocusWindow")]
    [InlineData("MoveWindow")]
    public async Task WindowFunctionsRejectOtherTypes(string name)
    {
        ScriptValue[] arguments = name == "MoveWindow" ? [Number(5), Number(1), Number(2)] : [Number(5)];
        Assert.Equal("TypeError", (await Error(Call(Context("ControlWindows"), name, arguments))).Error.Kind.Name);
        Assert.Empty(backend.Log);
    }

    [Fact]
    public async Task WindowFunctionsRejectOtherRecords()
        => Assert.Equal("TypeError", (await Error(Call(Context("ControlWindows"), "FocusWindow", DesktopRecords.Point.Create([Number(1), Number(2)], [])))).Error.Kind.Name);

    [Fact]
    public async Task MoveWindowPassesTheGeometry()
    {
        await Call(Context("ControlWindows"), "MoveWindow", Window("0x10"), Number(10), Number(-20), Number(640), Number(480));
        Assert.Equal("move 0x10 10 -20 640 480", backend.Log.Single());
    }

    [Fact]
    public async Task MoveWindowSizeIsOptional()
    {
        await Call(Context("ControlWindows"), "MoveWindow", Window("0x10"), Number(10), Number(20));
        Assert.Equal("move 0x10 10 20 - -", backend.Log.Single());
    }

    [Fact]
    public async Task SendKeyPassesTheKeyAndModifiers()
    {
        await Call(Context("ControlInput"), "SendKey", Key("S"), Modifiers("Control", "Shift"));
        Assert.Equal("key Control+Shift+S", backend.Log.Single());
    }

    [Fact]
    public async Task SendKeyModifiersDefaultToNone()
    {
        await Call(Context("ControlInput"), "SendKey", Key("F5"));
        Assert.Equal("key F5", backend.Log.Single());
    }

    [Fact]
    public async Task SendKeyRejectsNonModifierMembers()
        => Assert.Equal("TypeError", (await Error(Call(Context("ControlInput"), "SendKey", Key("S"), ListValue.Of([Key("A")])))).Error.Kind.Name);

    [Fact]
    public async Task SendKeyRejectsANonKey()
        => await Error(Call(Context("ControlInput"), "SendKey", Text("S")));

    [Fact]
    public async Task TypeTextTypes()
    {
        await Call(Context("ControlInput"), "TypeText", Text("héllo"));
        Assert.Equal("type héllo", backend.Log.Single());
    }

    [Fact]
    public async Task MovePointerMoves()
    {
        await Call(Context("ControlInput"), "MovePointer", Number(5), Number(-6));
        Assert.Equal("pointer 5 -6", backend.Log.Single());
    }

    [Fact]
    public async Task ClickPointerDefaultsToOneLeftClick()
    {
        await Call(Context("ControlInput"), "ClickPointer");
        Assert.Equal("click Left 1", backend.Log.Single());
    }

    [Fact]
    public async Task ClickPointerTakesAButtonAndCount()
    {
        await Call(Context("ControlInput"), "ClickPointer", Member("MouseButton", "Right"), Number(2));
        Assert.Equal("click Right 2", backend.Log.Single());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public async Task ClickPointerNeedsAPositiveCount(long count)
        => Assert.Equal("ValueError", (await Error(Call(Context("ControlInput"), "ClickPointer", Member("MouseButton", "Left"), Number(count)))).Error.Kind.Name);

    [Fact]
    public async Task ScrollPointerDefaultsToNoScrolling()
    {
        await Call(Context("ControlInput"), "ScrollPointer");
        Assert.Equal("scroll 0 0", backend.Log.Single());
    }

    [Fact]
    public async Task ScrollPointerPassesTheDeltas()
    {
        await Call(Context("ControlInput"), "ScrollPointer", Number(2), Number(-5));
        Assert.Equal("scroll 2 -5", backend.Log.Single());
    }

    [Fact]
    public async Task PointerPositionReturnsAPointRecord()
    {
        RecordValue point = Assert.IsType<RecordValue>(await Call(Context("ReadWindows"), "PointerPosition"));
        Assert.Equal("Point", point.Type.Name);
        Assert.Equal(7, ((IntegerValue)point.Get("X")).Value);
        Assert.Equal(9, ((IntegerValue)point.Get("Y")).Value);
    }

    [Fact]
    public async Task DisplaysNeedNoPermission()
    {
        RecordValue display = (RecordValue)Assert.Single(((ListValue)await Call(Context(), "Displays")).Items);
        Assert.Equal("DisplayInformation", display.Type.Name);
        Assert.Equal("HDMI-1", ((StringValue)display.Get("Name")).Text);
        Assert.Equal((1920, 1080), (((IntegerValue)display.Get("Width")).Value, ((IntegerValue)display.Get("Height")).Value));
        Assert.True(((BooleanValue)display.Get("IsPrimary")).Value);
        Assert.Equal(1.0, ((FloatValue)display.Get("Scale")).Value);
    }

    [Fact]
    public async Task ApplicationsNeedNoPermissionAndReturnRecords()
    {
        applications.Setup(item => item.List()).Returns([new DesktopEntry { Id = "a.desktop", Name = "A", Comment = "d", Icon = "i" }]);
        RecordValue entry = (RecordValue)Assert.Single(((ListValue)await Call(Context(), "Applications")).Items);
        Assert.Equal("ApplicationInformation", entry.Type.Name);
        Assert.Equal("a.desktop", ((StringValue)entry.Get("Identifier")).Text);
        Assert.Equal("A", ((StringValue)entry.Get("Name")).Text);
        Assert.Equal("d", ((StringValue)entry.Get("Description")).Text);
        Assert.Equal("i", ((StringValue)entry.Get("Icon")).Text);
    }

    private DesktopEntry Entry()
        => new() { Id = "a.desktop", Name = "A", Comment = "d", Icon = "i" };

    [Fact]
    public async Task LaunchTakesAnIdentifier()
    {
        applications.Setup(item => item.Find("a.desktop")).Returns(Entry());
        await Call(Context("ControlWindows"), "Launch", Text("a.desktop"));
        applications.Verify(item => item.Launch(It.Is<DesktopEntry>(entry => entry.Id == "a.desktop"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task LaunchTakesTheRecordFromApplications()
    {
        applications.Setup(item => item.Find("a.desktop")).Returns(Entry());
        applications.Setup(item => item.List()).Returns([Entry()]);
        ScriptValue record = ((ListValue)await Call(Context(), "Applications"))[0];
        await Call(Context("ControlWindows"), "Launch", record);
        applications.Verify(item => item.Launch(It.IsAny<DesktopEntry>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task LaunchRejectsAHandBuiltRecord()
    {
        applications.Setup(item => item.Find("a.desktop")).Returns(Entry());
        ScriptValue forged = DesktopRecords.ApplicationInformation.Create([Text("a.desktop"), Text("Totally Different"), Text(string.Empty), Text(string.Empty)], []);
        ScriptException error = await Error(Call(Context("ControlWindows"), "Launch", forged));
        Assert.Equal("ValueError", error.Error.Kind.Name);
        applications.Verify(item => item.Launch(It.IsAny<DesktopEntry>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task LaunchOfAnUnknownApplicationIsNotFound()
        => Assert.Equal("NotFoundError", (await Error(Call(Context("ControlWindows"), "Launch", Text("nothing.desktop")))).Error.Kind.Name);

    [Fact]
    public async Task LaunchRejectsOtherTypes()
        => Assert.Equal("TypeError", (await Error(Call(Context("ControlWindows"), "Launch", Number(1)))).Error.Kind.Name);

    [Fact]
    public async Task LaunchRejectsAnArgumentListInsteadOfAnIdentifier()
        => Assert.Equal("TypeError", (await Error(Call(Context("ControlWindows"), "Launch", ListValue.Of([Text("rm"), Text("-rf")])))).Error.Kind.Name);

    [Fact]
    public async Task LaunchWorksWithoutAnyCapability()
    {
        applications.Setup(item => item.Find("a.desktop")).Returns(Entry());
        IBuiltinRegistry other = Create(Without("ListWindows", "ControlWindows", "SendInput"));
        await unit.Call(other, Context("ControlWindows"), "Desktop", "Launch", Text("a.desktop"));
        applications.Verify(item => item.Launch(It.IsAny<DesktopEntry>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task FindApplicationFromARecordUsesItsApplicationName()
    {
        applications.Setup(item => item.ForWindow("Gedit", "/usr/bin/gedit file.txt")).Returns(Entry());
        ScriptValue window = ((ListValue)await Call(Context("ReadWindows"), "Windows"))[0];
        RecordValue application = Assert.IsType<RecordValue>(await Call(Context("ReadWindows"), "FindApplication", window));
        Assert.Equal("a.desktop", ((StringValue)application.Get("Identifier")).Text);
    }

    [Fact]
    public async Task FindApplicationFromAnIdentifierLooksTheWindowUp()
    {
        applications.Setup(item => item.ForWindow("Firefox", null)).Returns(Entry());
        Assert.IsType<RecordValue>(await Call(Context("ReadWindows"), "FindApplication", Text("0x20")));
    }

    [Fact]
    public async Task FindApplicationReturnsNullWithoutAMatch()
        => Assert.IsType<NullValue>(await Call(Context("ReadWindows"), "FindApplication", Window("0x10")));

    [Fact]
    public async Task FindApplicationOfAnUnknownWindowIdentifierIsNotFound()
        => Assert.Equal("NotFoundError", (await Error(Call(Context("ReadWindows"), "FindApplication", Text("0x999")))).Error.Kind.Name);

    private string Temporary(string name)
    {
        string path = Path.Combine(Path.GetTempPath(), $"ctrl-test-{Guid.NewGuid():N}-{name}");
        temporary.Add(path);
        return path;
    }

    [Fact]
    public async Task ScreenshotWithoutAPathReturnsTheTemporaryFile()
    {
        string path = ((StringValue)await Call(Context("CaptureScreen"), "Screenshot")).Text;
        temporary.Add(path);
        Assert.True(File.Exists(path));
        Assert.False(backend.LastCapture!.HasRegion);
        Assert.Null(backend.LastCapture.Window);
    }

    [Fact]
    public async Task ScreenshotPassesTheWindowAndRegion()
    {
        string path = ((StringValue)await Call(Context("CaptureScreen"), "Screenshot", Window("0x10"), Number(1), Number(2), Number(30), Number(40))).Text;
        temporary.Add(path);
        Assert.Equal("0x10", backend.LastCapture!.Window);
        Assert.Equal((1, 2, 30, 40), (backend.LastCapture.X, backend.LastCapture.Y, backend.LastCapture.Width, backend.LastCapture.Height));
    }

    [Fact]
    public async Task ScreenshotWithAPathNeedsWriteFilesAndMovesTheFile()
    {
        string target = Temporary("shot.png");
        ScriptException error = await Error(Call(Context("CaptureScreen"), "Screenshot", NullValue.Instance, NullValue.Instance, NullValue.Instance, NullValue.Instance, NullValue.Instance, Text(target)));
        Assert.Equal("PermissionError", error.Error.Kind.Name);
        Assert.Contains("WriteFiles", error.Message);
        Assert.False(File.Exists(target));
        string result = ((StringValue)await Call(Context("CaptureScreen", "WriteFiles"), "Screenshot", NullValue.Instance, NullValue.Instance, NullValue.Instance, NullValue.Instance, NullValue.Instance, Text(target))).Text;
        Assert.Equal(target, result);
        Assert.Equal("png", File.ReadAllText(target));
    }

    [Fact]
    public async Task ScreenshotOverwritesAnExistingFile()
    {
        string target = Temporary("existing.png");
        File.WriteAllText(target, "old");
        await Call(Context("CaptureScreen", "WriteFiles"), "Screenshot", NullValue.Instance, NullValue.Instance, NullValue.Instance, NullValue.Instance, NullValue.Instance, Text(target));
        Assert.Equal("png", File.ReadAllText(target));
    }

    [Fact]
    public async Task ScreenshotToAMissingFolderIsAnInputOutputErrorAndLeavesNoTemporaryFile()
    {
        string target = Path.Combine(Path.GetTempPath(), $"ctrl-missing-{Guid.NewGuid():N}", "x.png");
        backend.CaptureFile = Temporary("captured.png");
        ScriptException error = await Error(Call(Context("CaptureScreen", "WriteFiles"), "Screenshot", NullValue.Instance, NullValue.Instance, NullValue.Instance, NullValue.Instance, NullValue.Instance, Text(target)));
        Assert.Equal("InputOutputError", error.Error.Kind.Name);
        Assert.False(File.Exists(backend.CaptureFile));
    }

    [Fact]
    public async Task ARelativeScreenshotPathResolvesAgainstTheWorkingDirectory()
    {
        ScriptException error = await Error(Call(Context("CaptureScreen", "WriteFiles"), "Screenshot", NullValue.Instance, NullValue.Instance, NullValue.Instance, NullValue.Instance, NullValue.Instance, Text("shot.png")));
        Assert.Equal("InputOutputError", error.Error.Kind.Name);
        Assert.Contains("/work/shot.png", error.Message);
    }

    private ScriptValue Action(Func<ValueTask<ScriptValue>> body)
        => new FunctionValue(new NativeCallable("action", (_, _) => body()));

    [Fact]
    public async Task RegisterHotkeyReturnsAHandleAndPassesTheCombination()
    {
        ScriptValue handle = await Call(Context("GlobalHotkeys"), "RegisterHotkey", Key("Space"), Modifiers("Control", "Alternate"), Action(() => ValueTask.FromResult<ScriptValue>(NullValue.Instance)));
        Assert.IsType<HotkeyValue>(handle);
        Assert.Equal("Hotkey", handle.TypeName);
        Assert.Equal("hotkey Control+Alternate+Space", backend.Log.Single());
    }

    [Fact]
    public async Task APressedHotkeyCallsTheFunction()
    {
        TaskCompletionSource called = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await Call(Context("GlobalHotkeys"), "RegisterHotkey", Key("S"), Modifiers("Control"), Action(() =>
        {
            called.TrySetResult();
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        }));
        await backend.Hotkeys[0]();
        await called.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task AHotkeyNeedsAModifierUnlessItIsAFunctionKey()
    {
        ScriptException error = await Error(Call(Context("GlobalHotkeys"), "RegisterHotkey", Key("S"), Modifiers(), Action(() => ValueTask.FromResult<ScriptValue>(NullValue.Instance))));
        Assert.Equal("ValueError", error.Error.Kind.Name);
        Assert.Empty(backend.Log);
    }

    [Theory]
    [InlineData("F1")]
    [InlineData("F12")]
    [InlineData("F24")]
    public async Task FunctionKeysNeedNoModifier(string key)
    {
        await Call(Context("GlobalHotkeys"), "RegisterHotkey", Key(key), Modifiers(), Action(() => ValueTask.FromResult<ScriptValue>(NullValue.Instance)));
        Assert.Equal($"hotkey {key}", backend.Log.Single());
    }

    [Fact]
    public async Task AnInstanceCanHoldAtMostSixteenHotkeys()
    {
        IInstanceContext context = Context("GlobalHotkeys");
        for (int index = 0; index < 16; index++)
        {
            await Call(context, "RegisterHotkey", Key("F" + (index + 1)), Modifiers(), Action(() => ValueTask.FromResult<ScriptValue>(NullValue.Instance)));
        }

        ScriptException error = await Error(Call(context, "RegisterHotkey", Key("A"), Modifiers("Control"), Action(() => ValueTask.FromResult<ScriptValue>(NullValue.Instance))));
        Assert.Equal("ValueError", error.Error.Kind.Name);
        Assert.Contains("16", error.Message);
        Assert.Equal(16, backend.Log.Count);
    }

    [Fact]
    public async Task UnregisteringFreesASlotAndReleasesTheGrab()
    {
        IInstanceContext context = Context("GlobalHotkeys");
        ScriptValue first = ScriptValueNull();
        for (int index = 0; index < 16; index++)
        {
            ScriptValue handle = await Call(context, "RegisterHotkey", Key("F" + (index + 1)), Modifiers(), Action(() => ValueTask.FromResult<ScriptValue>(NullValue.Instance)));
            first = index == 0 ? handle : first;
        }

        await unit.Call(registry, context, "Desktop", "RegisterHotkey", Key("A"), Modifiers("Control"), Action(() => ValueTask.FromResult<ScriptValue>(NullValue.Instance))).ContinueWith(_ => { });
        BuiltinFunction unregister = registry.FindMethod("Hotkey", "Unregister")!;
        using (unit.Accessor.Enter(context))
        {
            await unregister.Invoke(first, CallArguments.Empty);
            await unregister.Invoke(first, CallArguments.Empty);
        }

        Assert.Equal(1, backend.Unregistered);
        await Call(context, "RegisterHotkey", Key("A"), Modifiers("Control"), Action(() => ValueTask.FromResult<ScriptValue>(NullValue.Instance)));
        Assert.Equal("hotkey Control+A", backend.Log[^1]);
    }

    private ScriptValue ScriptValueNull()
        => NullValue.Instance;

    [Fact]
    public async Task StoppingTheInstanceReleasesItsHotkeys()
    {
        IInstanceContext context = Context("GlobalHotkeys");
        await Call(context, "RegisterHotkey", Key("S"), Modifiers("Control"), Action(() => ValueTask.FromResult<ScriptValue>(NullValue.Instance)));
        await context.Stop();
        Assert.Equal(1, backend.Unregistered);
    }

    [Fact]
    public async Task HotkeyLimitsApplyPerInstance()
    {
        for (int index = 0; index < 16; index++)
        {
            await Call(Context("GlobalHotkeys"), "RegisterHotkey", Key("F" + (index + 1)), Modifiers(), Action(() => ValueTask.FromResult<ScriptValue>(NullValue.Instance)));
        }

        Assert.Equal(16, backend.Log.Count);
    }

    [Fact]
    public async Task GetDoNotDisturbReadsTheMode()
    {
        dnd.Setup(item => item.Get(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        Assert.True(((BooleanValue)await Call(Context(), "GetDoNotDisturb")).Value);
    }

    [Fact]
    public async Task SetDoNotDisturbSetsTheMode()
    {
        await Call(Context(), "SetDoNotDisturb", BooleanValue.True);
        dnd.Verify(item => item.Set(true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("GetDoNotDisturb")]
    [InlineData("SetDoNotDisturb")]
    public async Task DoNotDisturbNeedsItsCapability(string name)
    {
        IBuiltinRegistry other = Create(Without("DoNotDisturb"));
        ScriptException error = await Error(unit.Call(other, Context(), "Desktop", name, name == "SetDoNotDisturb" ? [BooleanValue.True] : []));
        Assert.Equal("UnsupportedError", error.Error.Kind.Name);
        Assert.Contains("DoNotDisturb", error.Message);
        dnd.VerifyNoOtherCalls();
    }

    [Fact]
    public void TheRecordsAreRegistered()
    {
        foreach (string name in new[] { "DesktopWindow", "DisplayInformation", "ApplicationInformation" })
        {
            Assert.NotNull(registry.FindRecord(name));
        }
    }

    [Fact]
    public void PointIsNotRegisteredBecauseItsNameWouldBeSuggestedForPrint()
        => Assert.Null(registry.FindRecord("Point"));

    [Fact]
    public void RecordsAlreadyRegisteredAreNotRegisteredTwice()
    {
        IBuiltinRegistry other = new IBuiltinRegistry.Factory().Create();
        other.Register(DesktopRecords.DesktopWindow);
        new DesktopLibrary(unit.Accessor, new FixedDesktopProvider(profile), applications.Object, processes.Object, dnd.Object).Register(other);
        Assert.Single(other.Records, record => record.Name == "DesktopWindow");
    }
}
