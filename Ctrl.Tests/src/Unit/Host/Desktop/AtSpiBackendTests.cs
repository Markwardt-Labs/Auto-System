namespace Markwardt.ControlScript.Tests;

public sealed class AtSpiBackendTests
{
    private readonly int ownPid = 4242;
    private readonly FakeDbusTransport transport = new();
    private readonly Dictionary<string, Func<DbusCall, IReadOnlyList<DbusValue>>> handlers = [];
    private readonly Dictionary<string, AccessibleRef> parents = [];
    private readonly string registry = "org.a11y.atspi.Registry|/org/a11y/atspi/accessible/root";

    public AtSpiBackendTests()
    {
        transport.Handler = Dispatch;
        On("org.a11y.Bus|/org/a11y/bus|org.a11y.Bus.GetAddress", _ => [DbusValue.String("unix:path=/tmp/a11y,guid=1")]);
        Tree();
    }

    private AtSpiBackend Create()
        => new(transport, new AtSpiRoles(), ownPid);

    private IReadOnlyList<DbusValue> Dispatch(string bus, DbusCall call)
    {
        string key = $"{call.Destination}|{call.Path}|{call.Interface}.{call.Member}";
        if (call.Interface == "org.freedesktop.DBus.Properties")
        {
            key = $"{call.Destination}|{call.Path}|prop:{call.Arguments[0].Scalar}.{call.Arguments[1].Scalar}";
        }
        else if (call.Destination == "org.freedesktop.DBus")
        {
            key = $"bus|{call.Member}|{call.Arguments.FirstOrDefault()?.Scalar}";
        }

        return handlers.TryGetValue(key, out Func<DbusCall, IReadOnlyList<DbusValue>>? handler) ? handler(call) : throw new DbusException("org.freedesktop.DBus.Error.UnknownObject", $"no handler for {key}");
    }

    private void On(string key, Func<DbusCall, IReadOnlyList<DbusValue>> handler)
        => handlers[key] = handler;

    private DbusValue Pair(string bus, string path)
        => DbusValue.Struct([DbusValue.String(bus), DbusValue.ObjectPath(path)]);

    private DbusValue States(params int[] bits)
    {
        uint low = 0;
        uint high = 0;
        foreach (int bit in bits)
        {
            if (bit < 32)
            {
                low |= 1u << bit;
            }
            else
            {
                high |= 1u << (bit - 32);
            }
        }

        return DbusValue.Array("u", [DbusValue.UInt32(low), DbusValue.UInt32(high)]);
    }

    private void Node(string bus, string path, string name, uint role, int[]? states = null, params (string Bus, string Path)[] children)
    {
        string prefix = $"{bus}|{path}|";
        On(prefix + "prop:org.a11y.atspi.Accessible.Name", _ => [DbusValue.Variant(DbusValue.String(name))]);
        On(prefix + "org.a11y.atspi.Accessible.GetRole", _ => [DbusValue.UInt32(role)]);
        On(prefix + "org.a11y.atspi.Accessible.GetState", _ => [States(states ?? [])]);
        On(prefix + "org.a11y.atspi.Accessible.GetChildren", _ => [DbusValue.Array("(so)", children.Select(child => Pair(child.Bus, child.Path)))]);
        On(prefix + "org.a11y.atspi.Component.GetExtents", _ => [DbusValue.Struct([DbusValue.Int32(10), DbusValue.Int32(20), DbusValue.Int32(100), DbusValue.Int32(30)])]);
        foreach ((string childBus, string childPath) in children)
        {
            parents[$"{childBus}|{childPath}"] = new AccessibleRef(bus, path);
        }

        On(prefix + "prop:org.a11y.atspi.Accessible.Parent", _ => parents.TryGetValue($"{bus}|{path}", out AccessibleRef? parent) ? [DbusValue.Variant(Pair(parent.Bus, parent.Path))] : [DbusValue.Variant(Pair(":1.1", "/org/a11y/atspi/null"))]);
    }

    private void Tree()
    {
        On(registry + "|org.a11y.atspi.Accessible.GetChildren", _ => [DbusValue.Array("(so)", [Pair(":1.10", "/root"), Pair(":1.20", "/root")])]);
        On("bus|GetConnectionUnixProcessID|:1.10", _ => [DbusValue.UInt32(1000)]);
        On("bus|GetConnectionUnixProcessID|:1.20", _ => [DbusValue.UInt32((uint)ownPid)]);
        Node(":1.10", "/root", "gedit", 75, null, (":1.10", "/w1"));
        Node(":1.20", "/root", "ctrl", 75, null, (":1.20", "/w9"));
        Node(":1.20", "/w9", "Control Script", 23);
        Node(":1.10", "/w1", "Untitled - gedit", 23, [8], (":1.10", "/b1"), (":1.10", "/b2"), (":1.10", "/t1"), (":1.10", "/c1"), (":1.10", "/s1"), (":1.10", "/p1"));
        Node(":1.10", "/b1", "Save", 43, [8, 12]);
        Node(":1.10", "/b2", "Cancel", 43);
        Node(":1.10", "/t1", "Body", 61, [8]);
        Node(":1.10", "/c1", "Wrap", 7, [24]);
        Node(":1.10", "/s1", "Volume", 51, [8]);
        Node(":1.10", "/p1", "Password", 40, [8]);
        On(":1.10|/t1|prop:org.a11y.atspi.Text.CharacterCount", _ => [DbusValue.Variant(DbusValue.Int32(5))]);
        On(":1.10|/t1|org.a11y.atspi.Text.GetText", _ => [DbusValue.String("hello")]);
        On(":1.10|/p1|prop:org.a11y.atspi.Text.CharacterCount", _ => [DbusValue.Variant(DbusValue.Int32(6))]);
        On(":1.10|/p1|org.a11y.atspi.Text.GetText", _ => [DbusValue.String("secret")]);
        On(":1.10|/s1|prop:org.a11y.atspi.Value.CurrentValue", _ => [DbusValue.Variant(DbusValue.Double(3.5))]);
        On(":1.10|/b1|org.a11y.atspi.Action.DoAction", _ => [DbusValue.Boolean(true)]);
        On(":1.10|/b2|org.a11y.atspi.Action.DoAction", _ => [DbusValue.Boolean(false)]);
        On(":1.10|/c1|org.a11y.atspi.Action.DoAction", _ => [DbusValue.Boolean(true)]);
        On(":1.10|/t1|org.a11y.atspi.Component.GrabFocus", _ => [DbusValue.Boolean(true)]);
        On(":1.10|/b2|org.a11y.atspi.Component.GrabFocus", _ => [DbusValue.Boolean(false)]);
        On(":1.10|/t1|org.a11y.atspi.EditableText.SetTextContents", _ => [DbusValue.Boolean(true)]);
        On(":1.10|/b1|org.a11y.atspi.Accessible.GetIndexInParent", _ => [DbusValue.Int32(0)]);
        On(":1.10|/w1|org.a11y.atspi.Selection.SelectChild", _ => [DbusValue.Boolean(true)]);
    }

    private AccessibleRef Ref(string path)
        => new(":1.10", path);

    [Fact]
    public async Task ProbeSucceedsWhenTheRegistryAnswers()
        => Assert.True(await Create().Probe());

    [Fact]
    public async Task AnElementWithoutTextOrValueHasNoneRatherThanFailing()
    {
        On(":1.10|/b1|prop:org.a11y.atspi.Text.CharacterCount", _ => throw new DbusException("org.freedesktop.DBus.Error.InvalidArgs", "No such interface"));
        On(":1.10|/b1|prop:org.a11y.atspi.Value.CurrentValue", _ => throw new DbusException("org.freedesktop.DBus.Error.InvalidArgs", "No such interface"));
        AtSpiBackend backend = Create();

        Assert.Equal(string.Empty, await backend.Text(Ref("/b1")));
        Assert.Null(await backend.Value(Ref("/b1")));
    }

    [Fact]
    public async Task ProbeFailsWhenTheBusHasNoAddress()
    {
        handlers.Remove("org.a11y.Bus|/org/a11y/bus|org.a11y.Bus.GetAddress");
        AtSpiBackend backend = Create();
        Assert.False(await backend.Probe());
        Assert.Contains("accessibility bus", backend.Reason);
    }

    [Fact]
    public async Task ProbeFailsWhenTheRegistryDoesNotAnswer()
    {
        handlers.Remove(registry + "|org.a11y.atspi.Accessible.GetChildren");
        AtSpiBackend backend = Create();
        Assert.False(await backend.Probe());
        Assert.NotNull(backend.Reason);
    }

    [Fact]
    public async Task CallsGoToTheAddressFoundThroughTheSessionBus()
    {
        await Create().Applications();
        Assert.Equal("Session", transport.Calls[0].Bus);
        Assert.Equal("Address:unix:path=/tmp/a11y,guid=1", transport.Calls[1].Bus);
    }

    [Fact]
    public async Task TheAddressIsLookedUpOnce()
    {
        AtSpiBackend backend = Create();
        await backend.Applications();
        await backend.Applications();
        Assert.Single(transport.Calls, entry => entry.Call.Member == "GetAddress");
    }

    [Fact]
    public async Task ApplicationsListsNamesAndHidesTheRuntimesOwn()
        => Assert.Equal(["gedit"], await Create().Applications());

    [Fact]
    public async Task FindReturnsTheFirstMatchByRoleAndName()
    {
        IReadOnlyList<AccessibleInfo> found = await Create().Find(new AccessibleQuery { Role = "Button", Name = "save" });
        AccessibleInfo save = Assert.Single(found);
        Assert.Equal("Save", save.Name);
        Assert.Equal("Button", save.Role);
        Assert.Equal(Ref("/b1"), save.Reference);
    }

    [Fact]
    public async Task FindMatchesTheNameAsAnIgnoreCaseSubstring()
        => Assert.Equal("Cancel", Assert.Single(await Create().Find(new AccessibleQuery { Name = "ANC" })).Name);

    [Fact]
    public async Task FindCanRestrictToAnApplication()
    {
        Assert.Single(await Create().Find(new AccessibleQuery { Application = "GED", Role = "Button" }));
        Assert.Empty(await Create().Find(new AccessibleQuery { Application = "other", Role = "Button" }));
    }

    [Fact]
    public async Task FindNeverReachesTheRuntimesOwnWindows()
        => Assert.Empty(await Create().Find(new AccessibleQuery { Name = "Control Script" }));

    [Fact]
    public async Task FindAllCollectsEveryMatchInTreeOrder()
    {
        IReadOnlyList<AccessibleInfo> buttons = await Create().Find(new AccessibleQuery { Role = "Button", All = true });
        Assert.Equal(["Save", "Cancel"], buttons.Select(button => button.Name));
    }

    [Fact]
    public async Task FindWithoutCriteriaMatchesTheFirstElement()
        => Assert.Equal("gedit", Assert.Single(await Create().Find(new AccessibleQuery())).Name);

    [Fact]
    public async Task FindReturnsNothingWhenNoElementMatches()
        => Assert.Empty(await Create().Find(new AccessibleQuery { Name = "nonexistent" }));

    [Fact]
    public async Task FindUnderAnElementSearchesOnlyItsSubtree()
    {
        IReadOnlyList<AccessibleInfo> found = await Create().Find(new AccessibleQuery { Root = Ref("/w1"), All = true, Role = "Button" });
        Assert.Equal(2, found.Count);
        Assert.Empty(await Create().Find(new AccessibleQuery { Root = Ref("/b1"), All = true, Role = "Button" }));
    }

    [Fact]
    public async Task TheRootOfASubtreeSearchIsNotItselfAMatch()
        => Assert.Empty(await Create().Find(new AccessibleQuery { Root = Ref("/w1"), Role = "Window" }));

    [Fact]
    public async Task ElementsCarryStateAndGeometry()
    {
        AccessibleInfo save = Assert.Single(await Create().Find(new AccessibleQuery { Name = "Save" }));
        Assert.True(save.IsEnabled);
        Assert.True(save.IsFocused);
        Assert.Equal((10, 20, 100, 30), (save.X, save.Y, save.Width, save.Height));
        AccessibleInfo cancel = Assert.Single(await Create().Find(new AccessibleQuery { Name = "Cancel" }));
        Assert.False(cancel.IsEnabled);
        Assert.False(cancel.IsFocused);
    }

    [Fact]
    public async Task TheSensitiveStateCountsAsEnabled()
        => Assert.True(Assert.Single(await Create().Find(new AccessibleQuery { Name = "Wrap" })).IsEnabled);

    [Fact]
    public async Task PasswordFieldsAreMarked()
        => Assert.True(Assert.Single(await Create().Find(new AccessibleQuery { Role = "TextField", Name = "Password" })).IsPassword);

    [Fact]
    public async Task AMissingComponentInterfaceLeavesZeroGeometry()
    {
        handlers.Remove(":1.10|/b2|org.a11y.atspi.Component.GetExtents");
        AccessibleInfo cancel = Assert.Single(await Create().Find(new AccessibleQuery { Name = "Cancel" }));
        Assert.Equal((0, 0, 0, 0), (cancel.X, cancel.Y, cancel.Width, cancel.Height));
    }

    [Fact]
    public async Task ChildrenListsTheDirectChildren()
    {
        IReadOnlyList<AccessibleInfo> children = await Create().Children(Ref("/w1"));
        Assert.Equal(["Save", "Cancel", "Body", "Wrap", "Volume", "Password"], children.Select(child => child.Name));
    }

    [Fact]
    public async Task ChildrenSkipsStaleChildren()
    {
        handlers.Remove(":1.10|/b2|org.a11y.atspi.Accessible.GetRole");
        Assert.DoesNotContain(await Create().Children(Ref("/w1")), child => child.Name == "Cancel");
    }

    [Fact]
    public async Task ParentReturnsTheContainer()
        => Assert.Equal("Untitled - gedit", (await Create().Parent(Ref("/b1")))!.Name);

    [Fact]
    public async Task ParentOfAnApplicationWindowIsTheApplicationRootWhichIsAnElementToo()
        => Assert.Equal("gedit", (await Create().Parent(Ref("/w1")))!.Name);

    [Fact]
    public async Task ParentOfTheApplicationRootIsNull()
        => Assert.Null(await Create().Parent(Ref("/root")));

    [Fact]
    public async Task TextIsReadThroughTheTextInterface()
        => Assert.Equal("hello", await Create().Text(Ref("/t1")));

    [Fact]
    public async Task ElementsWithoutTextGiveAnEmptyString()
        => Assert.Equal(string.Empty, await Create().Text(Ref("/b1")));

    [Fact]
    public async Task PasswordTextIsReadLikeAnyOther()
        => Assert.Equal("secret", await Create().Text(Ref("/p1")));

    [Fact]
    public async Task ValueIsReadThroughTheValueInterface()
    {
        Assert.Equal(3.5, await Create().Value(Ref("/s1")));
        Assert.Null(await Create().Value(Ref("/b1")));
    }

    [Fact]
    public async Task ClickPerformsTheDefaultAction()
    {
        await Create().Click(Ref("/b1"));
        DbusCall call = transport.Last;
        Assert.Equal("DoAction", call.Member);
        Assert.Equal(0, call.Arguments[0].Scalar);
    }

    [Fact]
    public async Task ARefusedActionIsAProcessError()
        => Assert.Equal("ProcessError", (await Assert.ThrowsAsync<ScriptException>(async () => await Create().Click(Ref("/b2")))).Error.Kind.Name);

    [Fact]
    public async Task ToggleIsTheDefaultAction()
    {
        await Create().Toggle(Ref("/c1"));
        Assert.Equal("DoAction", transport.Last.Member);
    }

    [Fact]
    public async Task SelectUsesTheParentsSelectionInterface()
    {
        await Create().Select(Ref("/b1"));
        DbusCall call = transport.Last;
        Assert.Equal("/w1", call.Path);
        Assert.Equal("org.a11y.atspi.Selection", call.Interface);
        Assert.Equal("SelectChild", call.Member);
        Assert.Equal(0, call.Arguments[0].Scalar);
    }

    [Fact]
    public async Task SelectingAnApplicationRootIsAValueError()
        => Assert.Equal("ValueError", (await Assert.ThrowsAsync<ScriptException>(async () => await Create().Select(Ref("/root")))).Error.Kind.Name);

    [Fact]
    public async Task FocusGrabsTheFocus()
    {
        await Create().Focus(Ref("/t1"));
        Assert.Equal("GrabFocus", transport.Last.Member);
        await Assert.ThrowsAsync<ScriptException>(async () => await Create().Focus(Ref("/b2")));
    }

    [Fact]
    public async Task SetTextReplacesTheContents()
    {
        await Create().SetText(Ref("/t1"), "new text");
        Assert.Equal("SetTextContents", transport.Last.Member);
        Assert.Equal("new text", transport.Last.Arguments[0].Scalar);
    }

    [Fact]
    public async Task SetTextWorksOnPasswordFields()
    {
        On(":1.10|/p1|org.a11y.atspi.EditableText.SetTextContents", _ => [DbusValue.Boolean(true)]);

        await Create().SetText(Ref("/p1"), "typed");

        Assert.Equal("SetTextContents", transport.Last.Member);
        Assert.Equal("typed", transport.Last.Arguments[0].Scalar);
    }

    [Theory]
    [InlineData("org.freedesktop.DBus.Error.ServiceUnknown")]
    [InlineData("org.freedesktop.DBus.Error.UnknownObject")]
    [InlineData("org.freedesktop.DBus.Error.NoReply")]
    [InlineData("org.freedesktop.DBus.Error.Disconnected")]
    public async Task AStaleElementThrowsNotFoundError(string error)
    {
        On(":1.10|/b1|org.a11y.atspi.Action.DoAction", _ => throw new DbusException(error, "gone"));
        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await Create().Click(Ref("/b1")));
        Assert.Equal("NotFoundError", exception.Error.Kind.Name);
    }

    [Fact]
    public async Task OtherBusErrorsPropagate()
    {
        On(":1.10|/b1|org.a11y.atspi.Action.DoAction", _ => throw new DbusException("org.example.Weird", "x"));
        await Assert.ThrowsAsync<DbusException>(async () => await Create().Click(Ref("/b1")));
    }
}
