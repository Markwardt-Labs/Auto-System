namespace Markwardt.ControlScript.Tests;

public sealed class UiAutomationTests : IDisposable
{
    private readonly TemporaryFolder folder = new();
    private readonly Mock<IUiRuntime> runtime = new();
    private readonly Mock<IWindowManager> manager = new();
    private readonly Mock<IWindowRegistry> registry = new();
    private readonly Mock<IUiInspector> inspector = new();
    private readonly List<(IWindowInstance? Window, UiInputAction Action)> inputs = [];
    private readonly List<IWindowInstance> windows = [];
    private readonly Dictionary<SceneNode, NodeBehavior> behaviors = [];
    private readonly SceneQuery query = new();

    public UiAutomationTests()
    {
        runtime.SetupGet(item => item.Windows).Returns(manager.Object);
        runtime.SetupGet(item => item.Inspector).Returns(inspector.Object);
        manager.SetupGet(item => item.Registry).Returns(registry.Object);
        registry.SetupGet(item => item.Windows).Returns(() => windows);
        inspector.Setup(item => item.Input(It.IsAny<IWindowInstance?>(), It.IsAny<UiInputAction>(), It.IsAny<CancellationToken>())).Callback<IWindowInstance?, UiInputAction, CancellationToken>((window, action, _) => inputs.Add((window, action))).Returns(ValueTask.CompletedTask);
        inspector.Setup(item => item.Outline(It.IsAny<IWindowInstance?>(), It.IsAny<InspectOptions?>(), It.IsAny<CancellationToken>())).Returns<IWindowInstance?, InspectOptions?, CancellationToken>((window, _, _) => ValueTask.FromResult($"window {window?.Definition.Name}\n"));
        inspector.Setup(item => item.Screenshot(It.IsAny<IWindowInstance?>(), It.IsAny<CancellationToken>())).ReturnsAsync((ReadOnlyMemory<byte>)new byte[] { 1, 2, 3 });
    }

    public void Dispose()
        => folder.Dispose();

    private UiAutomation Create(bool withRuntime = true)
        => new(() => withRuntime ? runtime.Object : null, folder.Combine("shots"), query);

    private WindowDefinition Definition(string name)
    {
        SourceSpan span = new SourceText("/a.ctrl", "window").GetSpan(0, 6);
        return new WindowDefinition { Name = name, ModulePath = "/a.ctrl", Scope = new Mock<IScriptScope>().Object, Span = span, Syntax = new WindowSyntax { Name = name, Span = span } };
    }

    private (IWindowInstance Window, SceneNode Root) Window(string name = "MainWindow")
    {
        SceneNode root = new("root", SceneWidgetKind.Window);
        Mock<IWindowInstance> window = new();
        window.SetupGet(item => item.Root).Returns(root);
        window.SetupGet(item => item.Definition).Returns(Definition(name));
        window.SetupGet(item => item.Handle).Returns(new WindowHandle(window.Object));
        window.Setup(item => item.FindBehavior(It.IsAny<SceneNode>())).Returns<SceneNode>(node => behaviors.GetValueOrDefault(node));
        windows.Add(window.Object);
        return (window.Object, root);
    }

    private SceneNode Add(SceneNode parent, SceneWidgetKind kind, string? name = null, string? text = null)
    {
        SceneNode node = new($"n{parent.Children.Count}", kind) { Name = name };
        if (text is not null)
        {
            node.Text = text;
        }

        parent.AddChild(node);
        return node;
    }

    private NodeHandle Handle(IWindowInstance window, SceneNode node)
        => new(window, node);

    private NodeBehavior Behavior(SceneNode node, ListValue? items = null)
    {
        NodeBehavior behavior = new(node, null, new Mock<IScriptScope>().Object);
        if (items is not null)
        {
            behavior.Values["Items"] = items;
        }

        behaviors[node] = behavior;
        return behavior;
    }

    [Theory]
    [InlineData("Click")]
    [InlineData("DoubleClick")]
    [InlineData("RightClick")]
    [InlineData("Hover")]
    [InlineData("Focus")]
    public async Task PointerActionsAddressTheNodeByPath(string name)
    {
        UiInputKind kind = Enum.Parse<UiInputKind>(name);
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode button = Add(root, SceneWidgetKind.Button, "Ok", "Ok");
        UiAutomation automation = Create();

        if (kind == UiInputKind.Focus)
        {
            await automation.Focus(Handle(window, button));
        }
        else
        {
            await automation.Pointer(kind, Handle(window, button));
        }

        (IWindowInstance? target, UiInputAction action) = Assert.Single(inputs);
        Assert.Same(window, target);
        Assert.Equal(kind, action.Kind);
        Assert.Equal(query.GetPath(button), action.Target);
    }

    [Fact]
    public async Task AnActionRefreshesTheOutlineFirst()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode button = Add(root, SceneWidgetKind.Button);

        await Create().Pointer(UiInputKind.Click, Handle(window, button));

        inspector.Verify(item => item.Outline(window, null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ANodeReferenceResolvesToItsFirstNode()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode button = Add(root, SceneWidgetKind.Button, "SaveButton");
        NameScope names = new();
        names.Register("SaveButton", button, false);
        NodeRefValue reference = new(window, names, "SaveButton");

        await Create().Pointer(UiInputKind.Click, reference);

        Assert.Equal(query.GetPath(button), inputs[0].Action.Target);
    }

    [Fact]
    public async Task ANodeReferenceToNothingIsNotFound()
    {
        (IWindowInstance window, _) = Window();
        NodeRefValue reference = new(window, new NameScope(), "Ghost");

        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Create().Pointer(UiInputKind.Click, reference));

        Assert.Equal("NotFoundError", failure.Error.Kind.Name);
        Assert.Contains("Ghost", failure.Message);
    }

    [Fact]
    public async Task ANonNodeArgumentIsATypeError()
    {
        Window();

        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Create().Pointer(UiInputKind.Click, new StringValue("Ok")));

        Assert.Equal("TypeError", failure.Error.Kind.Name);
        Assert.Contains("String", failure.Message);
    }

    [Fact]
    public async Task ANodeOfAClosedWindowIsNotFound()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode button = Add(root, SceneWidgetKind.Button);
        NodeHandle handle = Handle(window, button);
        windows.Clear();

        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Create().Pointer(UiInputKind.Click, handle));

        Assert.Equal("NotFoundError", failure.Error.Kind.Name);
    }

    [Fact]
    public async Task ActionsWithoutAWindowsRuntimeAreUnsupported()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode button = Add(root, SceneWidgetKind.Button);

        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Create(false).Pointer(UiInputKind.Click, Handle(window, button)));

        Assert.Equal("UnsupportedError", failure.Error.Kind.Name);
    }

    [Fact]
    public async Task TheNodeIsFoundInTheCorrectOfSeveralWindows()
    {
        (IWindowInstance first, SceneNode firstRoot) = Window("First");
        (IWindowInstance second, SceneNode secondRoot) = Window("Second");
        Add(firstRoot, SceneWidgetKind.Button);
        SceneNode other = Add(secondRoot, SceneWidgetKind.Button);

        await Create().Pointer(UiInputKind.Click, Handle(second, other));

        Assert.Same(second, inputs[0].Window);
        Assert.NotSame(first, inputs[0].Window);
    }

    [Fact]
    public async Task TypeTextReplacesAndCarriesTheText()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode input = Add(root, SceneWidgetKind.Input, "Draft");

        await Create().TypeText(Handle(window, input), "Buy milk", true);

        UiInputAction action = inputs[0].Action;
        Assert.Equal(UiInputKind.Type, action.Kind);
        Assert.Equal("Buy milk", action.Text);
        Assert.True(action.Replace);
    }

    [Fact]
    public async Task TypeTextCanAppend()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode input = Add(root, SceneWidgetKind.Input, "Draft");

        await Create().TypeText(Handle(window, input), "x", false);

        Assert.False(inputs[0].Action.Replace);
    }

    [Fact]
    public async Task ScrollCarriesTheDeltas()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode list = Add(root, SceneWidgetKind.ScrollView);

        await Create().Scroll(Handle(window, list), 1.5, -3);

        Assert.Equal(UiInputKind.Scroll, inputs[0].Action.Kind);
        Assert.Equal(1.5, inputs[0].Action.DeltaX);
        Assert.Equal(-3, inputs[0].Action.DeltaY);
    }

    [Fact]
    public void ScrollViewHandleReadsTheLiveScrollOffsets()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode scroller = Add(root, SceneWidgetKind.ScrollView, "Scroller");
        Behavior(scroller).Values["ScrollY"] = new FloatValue(1);
        NodeHandle handle = Handle(window, scroller);

        scroller.ScrollX = 4.5;
        scroller.ScrollY = 30;

        Assert.Equal(4.5, ((FloatValue)handle.GetMember("ScrollX")).Value);
        Assert.Equal(30, ((FloatValue)handle.GetMember("ScrollY")).Value);
    }

    [Theory]
    [InlineData("ListView")]
    [InlineData("TableView")]
    [InlineData("Column")]
    [InlineData("Button")]
    public void WidgetsWithoutScrollPropertiesRejectScrollReads(string kind)
    {
        (IWindowInstance window, SceneNode root) = Window();
        NodeHandle handle = Handle(window, Add(root, Enum.Parse<SceneWidgetKind>(kind), "Other"));

        Assert.Throws<ScriptException>(() => handle.GetMember("ScrollX"));
        Assert.Throws<ScriptException>(() => handle.GetMember("ScrollY"));
    }

    [Fact]
    public async Task PressKeyParsesTheKeyAndSendsItToTheCurrentWindow()
    {
        Window();

        await Create().PressKey(BuiltinEnumerations.Key.Member("Enter"), new ListValue());

        (IWindowInstance? target, UiInputAction action) = Assert.Single(inputs);
        Assert.Null(target);
        Assert.Equal(UiInputKind.Key, action.Kind);
        Assert.Equal(Key.Enter, action.Key);
        Assert.Equal(ModifierKey.None, action.Modifiers);
    }

    [Fact]
    public async Task PressKeyCombinesModifiers()
    {
        EnumerationType modifierType = BuiltinEnumerations.Find("ModifierKey")!;

        await Create().PressKey(BuiltinEnumerations.Key.Member("A"), ListValue.Of([modifierType.Member("Control"), modifierType.Member("Shift")]));

        Assert.Equal(Key.A, inputs[0].Action.Key);
        Assert.Equal(ModifierKey.Control | ModifierKey.Shift, inputs[0].Action.Modifiers);
    }

    [Fact]
    public async Task PressKeyAcceptsANullModifierList()
    {
        await Create().PressKey(BuiltinEnumerations.Key.Member("Tab"), NullValue.Instance);

        Assert.Equal(ModifierKey.None, inputs[0].Action.Modifiers);
    }

    [Fact]
    public async Task PressKeyRejectsAStringKey()
    {
        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Create().PressKey(new StringValue("Enter"), new ListValue()));

        Assert.Equal("TypeError", failure.Error.Kind.Name);
    }

    [Fact]
    public async Task PressKeyRejectsAMemberOfAnotherEnumeration()
    {
        EnumerationMember other = BuiltinEnumerations.Find("ModifierKey")!.Member("Control");

        await Assert.ThrowsAsync<ScriptException>(async () => await Create().PressKey(other, new ListValue()));
    }

    [Fact]
    public async Task PressKeyRejectsAModifierThatIsNotAModifier()
        => await Assert.ThrowsAsync<ScriptException>(async () => await Create().PressKey(BuiltinEnumerations.Key.Member("A"), ListValue.Of([new StringValue("Control")])));

    [Fact]
    public async Task PressKeyRejectsAModifierThatIsNotAList()
        => await Assert.ThrowsAsync<ScriptException>(async () => await Create().PressKey(BuiltinEnumerations.Key.Member("A"), new IntegerValue(1)));

    [Fact]
    public async Task SetValueForACheckBoxSendsTrueOrFalse()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode box = Add(root, SceneWidgetKind.CheckBox, "Urgent");

        await Create().SetValue(Handle(window, box), BooleanValue.True);
        await Create().SetValue(Handle(window, box), BooleanValue.False);

        Assert.Equal(["true", "false"], inputs.Select(input => input.Action.Text));
        Assert.All(inputs, input => Assert.Equal(UiInputKind.SetValue, input.Action.Kind));
    }

    [Fact]
    public async Task SetValueForASwitchSendsABoolean()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode toggle = Add(root, SceneWidgetKind.Switch);

        await Create().SetValue(Handle(window, toggle), BooleanValue.True);

        Assert.Equal("true", inputs[0].Action.Text);
    }

    [Fact]
    public async Task SetValueForACheckBoxRejectsANonBoolean()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode box = Add(root, SceneWidgetKind.CheckBox);

        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Create().SetValue(Handle(window, box), new IntegerValue(1)));

        Assert.Equal("TypeError", failure.Error.Kind.Name);
    }

    [Theory]
    [InlineData(3, "3")]
    [InlineData(-2, "-2")]
    public async Task SetValueForASliderSendsAnIntegerInvariantly(long value, string expected)
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode slider = Add(root, SceneWidgetKind.Slider);

        await Create().SetValue(Handle(window, slider), new IntegerValue(value));

        Assert.Equal(expected, inputs[0].Action.Text);
    }

    [Fact]
    public async Task SetValueForASliderSendsAFloatInvariantly()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode slider = Add(root, SceneWidgetKind.Slider);
        CultureInfo previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            await Create().SetValue(Handle(window, slider), new FloatValue(2.5));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }

        Assert.Equal("2.5", inputs[0].Action.Text);
    }

    [Fact]
    public async Task SetValueForASliderRejectsText()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode slider = Add(root, SceneWidgetKind.Slider);

        await Assert.ThrowsAsync<ScriptException>(async () => await Create().SetValue(Handle(window, slider), new StringValue("3")));
    }

    [Fact]
    public async Task SetValueForADatePickerSendsMilliseconds()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode picker = Add(root, SceneWidgetKind.DatePicker);

        await Create().SetValue(Handle(window, picker), new IntegerValue(1700000000000));

        Assert.Equal("1700000000000", inputs[0].Action.Text);
    }

    [Fact]
    public async Task SetValueForADatePickerRejectsText()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode picker = Add(root, SceneWidgetKind.DatePicker);

        await Assert.ThrowsAsync<ScriptException>(async () => await Create().SetValue(Handle(window, picker), new StringValue("today")));
    }

    [Theory]
    [InlineData("Input")]
    [InlineData("TextArea")]
    public async Task SetValueForATextWidgetSendsItsText(string name)
    {
        SceneWidgetKind kind = Enum.Parse<SceneWidgetKind>(name);
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode node = Add(root, kind);

        await Create().SetValue(Handle(window, node), new StringValue("hello"));

        Assert.Equal("hello", inputs[0].Action.Text);
    }

    [Fact]
    public async Task SetValueOnAButtonIsUnsupported()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode button = Add(root, SceneWidgetKind.Button);

        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Create().SetValue(Handle(window, button), new IntegerValue(1)));

        Assert.Equal("UnsupportedError", failure.Error.Kind.Name);
    }

    [Fact]
    public async Task SelectInADropdownByItemSendsTheLabelAtItsIndex()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode dropdown = Add(root, SceneWidgetKind.Dropdown, "Sections");
        dropdown.Properties.Set("Items", new List<string> { "Food", "Home" });
        Behavior(dropdown, ListValue.Of([new StringValue("Food"), new StringValue("Home")]));

        await Create().Select(Handle(window, dropdown), new StringValue("Home"));

        Assert.Equal("Home", inputs[0].Action.Text);
        Assert.Equal(UiInputKind.Select, inputs[0].Action.Kind);
    }

    [Fact]
    public async Task SelectInADropdownWithoutBehaviorUsesTheText()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode dropdown = Add(root, SceneWidgetKind.Dropdown);

        await Create().Select(Handle(window, dropdown), new StringValue("Home"));

        Assert.Equal("Home", inputs[0].Action.Text);
    }

    [Fact]
    public async Task SelectInADropdownOfEnumerationMembersFindsTheIndex()
    {
        EnumerationType sections = new("Section", [new KeyValuePair<string, ScriptValue?>("Food", null), new KeyValuePair<string, ScriptValue?>("Home", null)]);
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode dropdown = Add(root, SceneWidgetKind.Dropdown);
        dropdown.Properties.Set("Items", new List<string> { "Food", "Home" });
        Behavior(dropdown, ListValue.Of([sections.Member("Food"), sections.Member("Home")]));

        await Create().Select(Handle(window, dropdown), sections.Member("Home"));

        Assert.Equal("Home", inputs[0].Action.Text);
    }

    [Fact]
    public async Task SelectInAListSendsTheIndexOfTheItem()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode list = Add(root, SceneWidgetKind.ListView, "ItemList");
        Behavior(list, ListValue.Of([new StringValue("a"), new StringValue("b"), new StringValue("c")]));

        await Create().Select(Handle(window, list), new StringValue("c"));

        Assert.Equal("2", inputs[0].Action.Text);
    }

    [Fact]
    public async Task SelectInATableSendsTheIndexOfTheItem()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode table = Add(root, SceneWidgetKind.TableView);
        Behavior(table, ListValue.Of([MapValue.Of([new("n", new IntegerValue(1))]), MapValue.Of([new("n", new IntegerValue(2))])]));

        await Create().Select(Handle(window, table), MapValue.Of([new("n", new IntegerValue(2))]));

        Assert.Equal("1", inputs[0].Action.Text);
    }

    [Fact]
    public async Task SelectInAListFallsBackToAnIndex()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode list = Add(root, SceneWidgetKind.ListView);
        Behavior(list, ListValue.Of([new StringValue("a"), new StringValue("b")]));

        await Create().Select(Handle(window, list), new IntegerValue(1));

        Assert.Equal("1", inputs[0].Action.Text);
    }

    [Fact]
    public async Task SelectingAnItemThatIsNotThereListsTheItems()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode list = Add(root, SceneWidgetKind.ListView);
        Behavior(list, ListValue.Of([new StringValue("a")]));

        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Create().Select(Handle(window, list), new StringValue("zzz")));

        Assert.Equal("NotFoundError", failure.Error.Kind.Name);
        Assert.Contains("\"a\"", failure.Message);
    }

    [Fact]
    public async Task SelectingFromAListWithoutItemsIsNotFound()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode list = Add(root, SceneWidgetKind.ListView);

        await Assert.ThrowsAsync<ScriptException>(async () => await Create().Select(Handle(window, list), new StringValue("a")));
    }

    [Fact]
    public async Task SelectInATabViewSendsTheTabTitle()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode tabs = Add(root, SceneWidgetKind.TabView);

        await Create().Select(Handle(window, tabs), new StringValue("Settings"));

        Assert.Equal("Settings", inputs[0].Action.Text);
    }

    [Fact]
    public async Task SelectOnAButtonIsUnsupported()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode button = Add(root, SceneWidgetKind.Button);

        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Create().Select(Handle(window, button), new StringValue("a")));

        Assert.Equal("UnsupportedError", failure.Error.Kind.Name);
    }

    [Fact]
    public async Task TextReadsTheNodeText()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode label = Add(root, SceneWidgetKind.Text, "Status", "Count: 1");

        Assert.Equal("Count: 1", await Create().Text(Handle(window, label)));
    }

    [Fact]
    public async Task TextReadsTheValueOfAnInput()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode input = Add(root, SceneWidgetKind.Input);
        input.Properties.Set("Value", "typed");

        Assert.Equal("typed", await Create().Text(Handle(window, input)));
    }

    [Fact]
    public async Task TextOfANodeWithoutTextIsEmpty()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode column = Add(root, SceneWidgetKind.Column);

        Assert.Equal(string.Empty, await Create().Text(Handle(window, column)));
    }

    [Fact]
    public async Task TextOfASecretNodeIsEmpty()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode input = Add(root, SceneWidgetKind.Input);
        input.Properties.Set("Value", "hunter2");
        input.Properties.Set("Secret", true);

        Assert.Equal(string.Empty, await Create().Text(Handle(window, input)));
    }

    [Fact]
    public async Task FindTextReturnsTheFirstNodeWithTheExactText()
    {
        (IWindowInstance window, SceneNode root) = Window();
        Add(root, SceneWidgetKind.Text, null, "Milk and more");
        SceneNode exact = Add(root, SceneWidgetKind.Text, null, "Milk");

        ScriptValue found = await Create().FindText("Milk", null);

        Assert.Same(exact, ((NodeHandle)found).Node);
        Assert.NotNull(window);
    }

    [Fact]
    public async Task FindTextSearchesEveryOpenWindow()
    {
        Window("First");
        (_, SceneNode secondRoot) = Window("Second");
        SceneNode target = Add(secondRoot, SceneWidgetKind.Text, null, "Here");

        ScriptValue found = await Create().FindText("Here", null);

        Assert.Same(target, ((NodeHandle)found).Node);
    }

    [Fact]
    public async Task FindTextCanBeLimitedToAWindow()
    {
        (IWindowInstance first, SceneNode firstRoot) = Window("First");
        (IWindowInstance second, SceneNode secondRoot) = Window("Second");
        Add(firstRoot, SceneWidgetKind.Text, null, "Here");
        Add(secondRoot, SceneWidgetKind.Text, null, "Elsewhere");

        await Assert.ThrowsAsync<ScriptException>(async () => await Create().FindText("Here", second.Handle));
        Assert.NotNull(await Create().FindText("Here", first.Handle));
    }

    [Fact]
    public async Task FindTextMatchesAnInputValueAndPlaceholder()
    {
        (_, SceneNode root) = Window();
        SceneNode input = Add(root, SceneWidgetKind.Input);
        input.Properties.Set("Value", "typed");
        input.Properties.Set("Placeholder", "Item name");

        Assert.Same(input, ((NodeHandle)await Create().FindText("typed", null)).Node);
        Assert.Same(input, ((NodeHandle)await Create().FindText("Item name", null)).Node);
    }

    [Fact]
    public async Task FindTextDoesNotMatchSecrets()
    {
        (_, SceneNode root) = Window();
        SceneNode input = Add(root, SceneWidgetKind.Input);
        input.Properties.Set("Value", "hunter2");
        input.Properties.Set("Secret", true);

        await Assert.ThrowsAsync<ScriptException>(async () => await Create().FindText("hunter2", null));
    }

    [Fact]
    public async Task FindTextListsTheTextsThatExist()
    {
        (_, SceneNode root) = Window();
        Add(root, SceneWidgetKind.Text, null, "Alpha");
        Add(root, SceneWidgetKind.Text, null, "Beta");

        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Create().FindText("Gamma", null));

        Assert.Equal("NotFoundError", failure.Error.Kind.Name);
        Assert.Contains("\"Alpha\"", failure.Message);
        Assert.Contains("\"Beta\"", failure.Message);
        Assert.Contains("\"Gamma\"", failure.Message);
    }

    [Fact]
    public async Task FindTextOfNoWindowSaysNothingIsDisplayed()
    {
        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Create().FindText("x", null));

        Assert.Contains("no node displays any text", failure.Message);
    }

    [Fact]
    public async Task FindTextRejectsANonWindow()
    {
        Window();

        await Assert.ThrowsAsync<ScriptException>(async () => await Create().FindText("x", new IntegerValue(1)));
    }

    [Fact]
    public async Task FindTextTreatsANullWindowAsAll()
    {
        (_, SceneNode root) = Window();
        Add(root, SceneWidgetKind.Text, null, "x");

        Assert.NotNull(await Create().FindText("x", NullValue.Instance));
    }

    [Fact]
    public void WindowsListsTheHandlesOfTheOpenWindows()
    {
        (IWindowInstance first, _) = Window("First");
        (IWindowInstance second, _) = Window("Second");

        ListValue list = Create().Windows();

        Assert.Equal([first.Handle, second.Handle], list.Items);
    }

    [Fact]
    public void WindowsIsEmptyWithoutARuntime()
        => Assert.Empty(Create(false).Windows().Items);

    [Fact]
    public async Task ScreenshotWritesAPngInTheScreenshotFolder()
    {
        Window("MainWindow");

        string path = await Create().Screenshot(null, null);

        Assert.StartsWith(folder.Combine("shots"), path);
        Assert.EndsWith("MainWindow.png", path);
        Assert.Equal([1, 2, 3], await File.ReadAllBytesAsync(path));
    }

    [Fact]
    public async Task ScreenshotNumbersItsFiles()
    {
        Window("MainWindow");
        UiAutomation automation = Create();

        string first = await automation.Screenshot(null, null);
        string second = await automation.Screenshot(null, null);

        Assert.NotEqual(first, second);
    }

    [Fact]
    public async Task ScreenshotHonorsAnExplicitPath()
    {
        Window();
        string target = folder.Combine("out", "a.png");

        string path = await Create().Screenshot(null, target);

        Assert.Equal(target, path);
        Assert.True(File.Exists(target));
    }

    [Fact]
    public async Task ScreenshotOfAGivenWindowRendersThatWindow()
    {
        Window("First");
        (IWindowInstance second, _) = Window("Second");

        await Create().Screenshot(second.Handle, null);

        inspector.Verify(item => item.Screenshot(second, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ScreenshotWithoutAWindowIsNotFound()
    {
        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Create().Screenshot(null, null));

        Assert.Equal("NotFoundError", failure.Error.Kind.Name);
    }

    [Fact]
    public async Task ScreenshotOfAClosedWindowIsNotFound()
    {
        (IWindowInstance closed, _) = Window("Closed");
        windows.Clear();

        await Assert.ThrowsAsync<ScriptException>(async () => await Create().Screenshot(closed.Handle, null));
    }

    [Fact]
    public async Task TreeJoinsTheOutlinesOfAllWindows()
    {
        Window("First");
        Window("Second");

        string tree = await Create().Tree(null);

        Assert.Equal("window First\nwindow Second\n", tree);
    }

    [Fact]
    public async Task TreeOfOneWindowOutlinesOnlyThatWindow()
    {
        Window("First");
        (IWindowInstance second, _) = Window("Second");

        Assert.Equal("window Second\n", await Create().Tree(second.Handle));
    }

    [Fact]
    public async Task TreeOfAClosedWindowIsNotFound()
    {
        (IWindowInstance closed, _) = Window("Closed");
        windows.Clear();

        await Assert.ThrowsAsync<ScriptException>(async () => await Create().Tree(closed.Handle));
    }

    [Fact]
    public async Task TreeWithoutWindowsIsEmpty()
        => Assert.Equal(string.Empty, await Create().Tree(null));

    [Fact]
    public async Task SaveScreenshotsWritesOneFilePerWindow()
    {
        Window("First");
        Window("Second");

        IReadOnlyList<string> paths = await Create().SaveScreenshots("Test_A");

        Assert.Equal(2, paths.Count);
        Assert.EndsWith("Test_A-First.png", paths[0]);
        Assert.EndsWith("Test_A-Second.png", paths[1]);
        Assert.All(paths, path => Assert.True(File.Exists(path)));
    }

    [Fact]
    public async Task SaveScreenshotsWithoutWindowsWritesNothing()
        => Assert.Empty(await Create().SaveScreenshots("T"));

    [Fact]
    public async Task SaveScreenshotsWithoutARuntimeWritesNothing()
        => Assert.Empty(await Create(false).SaveScreenshots("T"));

    [Fact]
    public async Task CancellationReachesTheInspector()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode button = Add(root, SceneWidgetKind.Button);
        using CancellationTokenSource source = new();

        await Create().Pointer(UiInputKind.Click, Handle(window, button), source.Token);

        inspector.Verify(item => item.Input(window, It.IsAny<UiInputAction>(), source.Token), Times.Once);
    }

    [Fact]
    public async Task InspectorErrorsReachTheCaller()
    {
        (IWindowInstance window, SceneNode root) = Window();
        SceneNode button = Add(root, SceneWidgetKind.Button);
        inspector.Setup(item => item.Input(It.IsAny<IWindowInstance?>(), It.IsAny<UiInputAction>(), It.IsAny<CancellationToken>())).ThrowsAsync(ScriptException.ValueError("not visible"));

        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Create().Pointer(UiInputKind.Click, Handle(window, button)));

        Assert.Equal("not visible", failure.Message);
    }
}
