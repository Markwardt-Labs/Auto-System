namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class UiWindowObserverTests
{
    public UiWindowObserverTests()
    {
        window.SetupGet(mock => mock.Root).Returns(root);
        window.SetupGet(mock => mock.Shortcuts).Returns([]);
        subject = new UiWindowObserver(window.Object, dispatcher.Object, closer.Object, new UiEventFields(), new SceneValueConverter(), geometry.Object);
    }

    private readonly Mock<IWindowInstance> window = new();
    private readonly Mock<IUiEventDispatcher> dispatcher = new();
    private readonly Mock<IWindowCloser> closer = new();
    private readonly Mock<IWidgetGeometry> geometry = new();
    private readonly SceneNode root = new("window", SceneWidgetKind.Window);
    private readonly UiWindowObserver subject;
    private int counter;

    private UiPointerArgs Pointer(double windowX = 10, double windowY = 10)
        => new() { X = 1, Y = 2, WindowX = windowX, WindowY = windowY, Button = MouseButton.Left, ClickCount = 1, Modifiers = ModifierKey.None };

    private SceneNode Child(SceneWidgetKind kind)
    {
        SceneNode node = new("n" + counter++, kind);
        root.AddChild(node);
        return node;
    }

    private void Raised(SceneNode node, string name, Times times)
        => dispatcher.Verify(mock => mock.Raise(window.Object, node, name, It.IsAny<IReadOnlyList<KeyValuePair<string, ScriptValue>>>(), It.IsAny<Func<UiEvent, ValueTask>?>()), times);

    [Fact]
    public void PressReleaseAndHoverEventsAreRaisedOnTheNode()
    {
        SceneNode node = Child(SceneWidgetKind.Button);

        subject.Press(node, Pointer());
        subject.Release(node, Pointer());
        subject.PointerEnter(node, Pointer());
        subject.PointerLeave(node, Pointer());
        subject.PointerMove(node, Pointer());
        subject.DoubleClick(node, Pointer());

        Raised(node, "Press", Times.Once());
        Raised(node, "Release", Times.Once());
        Raised(node, "PointerEnter", Times.Once());
        Raised(node, "PointerLeave", Times.Once());
        Raised(node, "PointerMove", Times.Once());
        Raised(node, "DoubleClick", Times.Once());
    }

    [Fact]
    public void ClickRaisesClickWithPointerFields()
    {
        SceneNode node = Child(SceneWidgetKind.Button);

        subject.Click(node, Pointer());

        dispatcher.Verify(mock => mock.Raise(window.Object, node, "Click", It.Is<IReadOnlyList<KeyValuePair<string, ScriptValue>>>(fieldList => fieldList.Any(entry => entry.Key == "WindowX")), null), Times.Once);
    }

    [Fact]
    public void WheelRaisesWheelAndDoesNotConsumeTheEvent()
    {
        SceneNode node = Child(SceneWidgetKind.Column);

        bool consumed = subject.Wheel(node, new UiWheelArgs { X = 0, Y = 0, DeltaX = 0, DeltaY = 1, Modifiers = ModifierKey.None });

        Assert.False(consumed);
        Raised(node, "Wheel", Times.Once());
    }

    [Fact]
    public void KeyDownRaisesKeyDownWhenNoShortcutMatches()
    {
        SceneNode node = Child(SceneWidgetKind.Input);

        bool consumed = subject.KeyDown(node, new UiKeyArgs { Key = Key.A, Modifiers = ModifierKey.None, Repeat = false });

        Assert.False(consumed);
        Raised(node, "KeyDown", Times.Once());
    }

    [Fact]
    public void MatchingShortcutStartsATaskAndConsumesTheKey()
    {
        SceneNode node = Child(SceneWidgetKind.Input);
        Mock<IScriptCallable> action = new();
        window.SetupGet(mock => mock.Shortcuts).Returns([new ShortcutBinding { Key = Key.S, Modifiers = ModifierKey.Control, Action = action.Object, Owner = root }]);

        bool consumed = subject.KeyDown(node, new UiKeyArgs { Key = Key.S, Modifiers = ModifierKey.Control, Repeat = false });

        Assert.True(consumed);
        dispatcher.Verify(mock => mock.Start("shortcut S", window.Object, It.IsAny<Func<CancellationToken, ValueTask>>()), Times.Once);
        Raised(node, "KeyDown", Times.Never());
    }

    [Fact]
    public void ShortcutWithDifferentModifiersDoesNotMatch()
    {
        SceneNode node = Child(SceneWidgetKind.Input);
        Mock<IScriptCallable> action = new();
        window.SetupGet(mock => mock.Shortcuts).Returns([new ShortcutBinding { Key = Key.S, Modifiers = ModifierKey.Control, Action = action.Object, Owner = root }]);

        bool consumed = subject.KeyDown(node, new UiKeyArgs { Key = Key.S, Modifiers = ModifierKey.None, Repeat = false });

        Assert.False(consumed);
    }

    [Fact]
    public void ShortcutOfADisabledOwnerDoesNotRun()
    {
        SceneNode node = Child(SceneWidgetKind.Input);
        SceneNode item = Child(SceneWidgetKind.MenuItem);
        item.Enabled = false;
        Mock<IScriptCallable> action = new();
        window.SetupGet(mock => mock.Shortcuts).Returns([new ShortcutBinding { Key = Key.S, Modifiers = ModifierKey.Control, Action = action.Object, Owner = item }]);

        Assert.False(subject.KeyDown(node, new UiKeyArgs { Key = Key.S, Modifiers = ModifierKey.Control, Repeat = false }));
    }

    [Fact]
    public void KeyUpRaisesKeyUp()
    {
        SceneNode node = Child(SceneWidgetKind.Input);

        subject.KeyUp(node, new UiKeyArgs { Key = Key.A, Modifiers = ModifierKey.None, Repeat = false });

        Raised(node, "KeyUp", Times.Once());
    }

    [Fact]
    public void SubmitRaisesSubmitWithTheText()
    {
        SceneNode node = Child(SceneWidgetKind.Input);

        subject.Submit(node, "typed");

        dispatcher.Verify(mock => mock.Raise(window.Object, node, "Submit", It.Is<IReadOnlyList<KeyValuePair<string, ScriptValue>>>(list => list.Single().Value.ToText() == "typed"), null), Times.Once);
    }

    [Fact]
    public void FocusChangesRaiseGotAndLostFocus()
    {
        SceneNode node = Child(SceneWidgetKind.Input);

        subject.FocusChanged(node, true);
        subject.FocusChanged(node, false);

        Raised(node, "GotFocus", Times.Once());
        Raised(node, "LostFocus", Times.Once());
    }

    [Fact]
    public void WindowFocusChangesAreRaisedOnTheRoot()
    {
        subject.WindowFocusChanged(true);
        subject.WindowFocusChanged(false);

        Raised(root, "GotFocus", Times.Once());
        Raised(root, "LostFocus", Times.Once());
    }

    [Fact]
    public void ResizeRecordsTheSizeAndRaisesResize()
    {
        ConcurrentDictionary<string, ScriptValue> values = new();
        window.SetupGet(mock => mock.Values).Returns(values);

        subject.Resized(500, 300);

        Assert.Equal(500, ((IntegerValue)values["Width"]).Value);
        Assert.Equal(300, ((IntegerValue)values["Height"]).Value);
        Raised(root, "Resize", Times.Once());
    }

    [Fact]
    public void DropRaisesDropWithAListOfPaths()
    {
        subject.FilesDropped(["/a", "/b"], 1, 2);

        dispatcher.Verify(mock => mock.Raise(window.Object, root, "Drop", It.Is<IReadOnlyList<KeyValuePair<string, ScriptValue>>>(list => ((ListValue)list.Single().Value).Count == 2), null), Times.Once);
    }

    [Fact]
    public async Task CloseRequestIsDeferredAndGoesThroughTheCloser()
    {
        WindowCloseRequest request = new();
        Func<CancellationToken, ValueTask>? work = null;
        dispatcher.Setup(mock => mock.Start(It.IsAny<string>(), window.Object, It.IsAny<Func<CancellationToken, ValueTask>>())).Callback<string, IWindowInstance?, Func<CancellationToken, ValueTask>>((_, _, body) => work = body);

        subject.CloseRequested(request);

        Assert.True(request.IsDeferred);
        Assert.NotNull(work);
        await work!(CancellationToken.None);
        closer.Verify(mock => mock.Close(window.Object, null, false, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void ChangedWithoutABehaviorDoesNothing()
    {
        SceneNode node = Child(SceneWidgetKind.Input);

        subject.Changed(node, "Value", "x");

        dispatcher.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("Value", "Value")]
    [InlineData("Checked", "Checked")]
    [InlineData("SelectedIndex", "Index")]
    [InlineData("Ratio", "Value")]
    public void ChangedRaisesChangeWithTheMatchingPayloadField(string property, string field)
    {
        SceneNode node = Child(SceneWidgetKind.Slider);
        NodeBehavior behavior = new(node, null, new Mock<IScriptScope>().Object);
        window.Setup(mock => mock.FindBehavior(node)).Returns(behavior);

        subject.Changed(node, property, 1.0);

        dispatcher.Verify(mock => mock.Raise(window.Object, node, "Change", It.Is<IReadOnlyList<KeyValuePair<string, ScriptValue>>>(list => list.Single().Key == field), null), Times.Once);
    }

    [Fact]
    public async Task ChangedRecordsTheValueOnTheBehaviorAndRunsTheWriteBackFirst()
    {
        SceneNode node = Child(SceneWidgetKind.Input);
        NodeBehavior behavior = new(node, null, new Mock<IScriptScope>().Object);
        ScriptValue? written = null;
        behavior.WriteBack["Value"] = value =>
        {
            written = value;
            return ValueTask.CompletedTask;
        };
        window.Setup(mock => mock.FindBehavior(node)).Returns(behavior);
        Func<UiEvent, ValueTask>? before = null;
        dispatcher.Setup(mock => mock.Raise(window.Object, node, "Change", It.IsAny<IReadOnlyList<KeyValuePair<string, ScriptValue>>>(), It.IsAny<Func<UiEvent, ValueTask>?>())).Callback<IWindowInstance, SceneNode, string, IReadOnlyList<KeyValuePair<string, ScriptValue>>, Func<UiEvent, ValueTask>?>((_, _, _, _, callback) => before = callback);

        subject.Changed(node, "Value", "typed");

        Assert.Equal("typed", ((StringValue)behavior.Values["Value"]).Text);
        Assert.NotNull(before);
        await before!(null!);
        Assert.Equal("typed", ((StringValue)written!).Text);
    }

    [Fact]
    public void RightClickOpensTheNearestContextMenuAtTheClickPosition()
    {
        SceneNode row = Child(SceneWidgetKind.Row);
        SceneNode text = new("t", SceneWidgetKind.Text);
        row.AddChild(text);
        SceneNode menu = new("m", SceneWidgetKind.ContextMenu);
        row.AddChild(menu);

        subject.RightClick(text, Pointer(120, 80));

        Assert.True(menu.Properties.Get("Open", false));
        Assert.Equal(120, menu.Properties.Get("OpenX", 0.0), 3);
        Assert.Equal(80, menu.Properties.Get("OpenY", 0.0), 3);
        Raised(text, "RightClick", Times.Once());
    }

    [Fact]
    public void RightClickWithoutAContextMenuOpensNothing()
    {
        SceneNode text = Child(SceneWidgetKind.Text);

        subject.RightClick(text, Pointer());

        Assert.DoesNotContain(root.Descendants(), node => node.Properties.Get("Open", false));
    }

    [Fact]
    public void ClickingOutsideAnOpenContextMenuClosesIt()
    {
        SceneNode row = Child(SceneWidgetKind.Row);
        SceneNode menu = new("m", SceneWidgetKind.ContextMenu);
        row.AddChild(menu);
        menu.Properties.Set("Open", true);
        SceneNode other = Child(SceneWidgetKind.Button);

        subject.Click(other, Pointer());

        Assert.False(menu.Properties.Get("Open", true));
    }

    [Fact]
    public void ClickingInsideAnOpenContextMenuKeepsItOpenUntilAnItemIsChosen()
    {
        SceneNode row = Child(SceneWidgetKind.Row);
        SceneNode menu = new("m", SceneWidgetKind.ContextMenu);
        row.AddChild(menu);
        SceneNode item = new("i", SceneWidgetKind.MenuItem);
        menu.AddChild(item);
        menu.Properties.Set("Open", true);

        subject.Click(item, Pointer());

        Assert.False(menu.Properties.Get("Open", true));
        Raised(item, "Click", Times.Once());
    }

    [Fact]
    public void EscapeClosesOpenContextMenusAndConsumesTheKey()
    {
        SceneNode row = Child(SceneWidgetKind.Row);
        SceneNode menu = new("m", SceneWidgetKind.ContextMenu);
        row.AddChild(menu);
        menu.Properties.Set("Open", true);

        bool consumed = subject.KeyDown(row, new UiKeyArgs { Key = Key.Escape, Modifiers = ModifierKey.None, Repeat = false });

        Assert.True(consumed);
        Assert.False(menu.Properties.Get("Open", true));
    }

    [Fact]
    public void ClickingAMenuTitleTogglesThatMenuAndClosesItsSiblings()
    {
        SceneNode bar = Child(SceneWidgetKind.MenuBar);
        SceneNode first = new("a", SceneWidgetKind.Menu);
        SceneNode second = new("b", SceneWidgetKind.Menu);
        bar.AddChild(first);
        bar.AddChild(second);
        second.Properties.Set("Open", true);

        subject.Click(first, Pointer());

        Assert.True(first.Properties.Get("Open", false));
        Assert.False(second.Properties.Get("Open", true));
        subject.Click(first, Pointer());
        Assert.False(first.Properties.Get("Open", true));
    }

    [Fact]
    public void ScrolledRecordsThePositionAndRaisesScroll()
    {
        SceneNode node = Child(SceneWidgetKind.ScrollView);
        NodeBehavior behavior = new(node, null, new Mock<IScriptScope>().Object);
        window.Setup(mock => mock.FindBehavior(node)).Returns(behavior);

        subject.Scrolled(node, 3, 40);

        Assert.Equal(40, ((FloatValue)behavior.Values["ScrollY"]).Value);
        Assert.Equal(3, ((FloatValue)behavior.Values["ScrollX"]).Value);
        Raised(node, "Scroll", Times.Once());
    }

    [Fact]
    public void TextInputIsRaisedOnlyOnANodeThatAcceptsText()
    {
        SceneNode accepting = Child(SceneWidgetKind.Canvas);
        accepting.Properties.Set("AcceptsText", true);
        SceneNode other = Child(SceneWidgetKind.Canvas);

        subject.TextInput(accepting, "ab");
        subject.TextInput(other, "ab");

        Raised(accepting, "TextInput", Times.Once());
        Raised(other, "TextInput", Times.Never());
    }

    [Fact]
    public void CompositionIsRaisedOnTheNode()
    {
        SceneNode node = Child(SceneWidgetKind.Canvas);

        subject.Composition(node, "x");

        Raised(node, "Composition", Times.Once());
    }
}
