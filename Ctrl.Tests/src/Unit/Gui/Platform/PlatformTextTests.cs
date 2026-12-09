namespace Markwardt.ControlScript.Tests;

public sealed class PlatformTextTests : IDisposable
{
    public PlatformTextTests()
    {
        input = b.Node(SceneWidgetKind.Input).With("Width", 200.0);
        other = b.Node(SceneWidgetKind.Button, "Other");
        harness = new PlatformHarness(b.Window(b.Column(input, other)));
        harness.Focus(input);
    }

    private readonly SceneBuilder b = new();

    private readonly SceneNode input;

    private readonly SceneNode other;

    private readonly PlatformHarness harness;

    private string Value => input.Properties.Get("Value", string.Empty);

    private int Caret => input.Properties.Get("CaretIndex", Value.Length);

    private double CharacterWidth => input.Computed.TextStyle.Size * 0.5;

    public void Dispose()
        => harness.Dispose();

    [Fact]
    public void ClickingAnInputFocusesItAndStartsTextInput()
    {
        Assert.True(input.Focused);
        Assert.True(harness.Window.IsTextInputActive);
        harness.Observer.Verify(observer => observer.FocusChanged(input, true), Times.Once);
    }

    [Fact]
    public void TypingIntoAnInputUpdatesValueAndRaisesChange()
    {
        harness.Type("ab");
        harness.Type("c");

        Assert.Equal("abc", Value);
        harness.Observer.Verify(observer => observer.Changed(input, "Value", "ab"), Times.Once);
        harness.Observer.Verify(observer => observer.Changed(input, "Value", "abc"), Times.Once);
        harness.Observer.Verify(observer => observer.TextInput(input, "c"), Times.Once);
        Assert.Equal(3, Caret);
    }

    [Fact]
    public void BackspaceAndDeleteRemoveCharacters()
    {
        harness.Type("hello");
        harness.Press(Key.Backspace);
        Assert.Equal("hell", Value);

        harness.Press(Key.Home);
        harness.Press(Key.Delete);
        Assert.Equal("ell", Value);
        harness.Observer.Verify(observer => observer.Changed(input, "Value", "ell"), Times.Once);
    }

    [Fact]
    public void BackspaceAtTheStartChangesNothing()
    {
        harness.Press(Key.Backspace);

        harness.Observer.Verify(observer => observer.Changed(It.IsAny<SceneNode>(), "Value", It.IsAny<object?>()), Times.Never);
    }

    [Fact]
    public void ArrowKeysHomeAndEndMoveTheCaret()
    {
        harness.Type("hello");
        harness.Press(Key.Left);
        harness.Press(Key.Left);
        Assert.Equal(3, Caret);

        harness.Press(Key.Home);
        Assert.Equal(0, Caret);

        harness.Press(Key.End);
        Assert.Equal(5, Caret);
    }

    [Fact]
    public void ShiftArrowSelectsAndTypingReplacesTheSelection()
    {
        harness.Type("hello");
        harness.Press(Key.Left, ModifierKey.Shift);
        harness.Press(Key.Left, ModifierKey.Shift);
        Assert.Equal(5, input.Properties.Get("SelectionStart", -1));
        Assert.Equal(3, input.Properties.Get("SelectionEnd", -1));

        harness.Type("X");

        Assert.Equal("helX", Value);
        Assert.Equal(4, Caret);
    }

    [Fact]
    public void ControlLeftAndBackspaceWorkOnWords()
    {
        harness.Type("one two");
        harness.Press(Key.Left, ModifierKey.Control);
        Assert.Equal(4, Caret);

        harness.Press(Key.Backspace, ModifierKey.Control);
        Assert.Equal("two", Value);
    }

    [Fact]
    public void ControlACopyCutAndPasteUseTheClipboard()
    {
        harness.Type("hello world");
        harness.Press(Key.A, ModifierKey.Control);
        harness.Press(Key.C, ModifierKey.Control);
        Assert.Equal("hello world", harness.Platform.Clipboard.Read());

        harness.Press(Key.X, ModifierKey.Control);
        Assert.Equal(string.Empty, Value);

        harness.Press(Key.V, ModifierKey.Control);
        harness.Press(Key.V, ModifierKey.Control);
        Assert.Equal("hello worldhello world", Value);
    }

    [Fact]
    public void PastedLineBreaksBecomeSpacesInAnInput()
    {
        harness.Platform.Clipboard.Write("a\nb");

        harness.Press(Key.V, ModifierKey.Control);

        Assert.Equal("a b", Value);
    }

    [Fact]
    public void SecretInputsNeverCopyTheirText()
    {
        input.Properties.Set("Secret", true);
        harness.Type("hunter2");

        harness.Press(Key.A, ModifierKey.Control);
        harness.Press(Key.C, ModifierKey.Control);

        Assert.Equal(string.Empty, harness.Platform.Clipboard.Read());
    }

    [Fact]
    public void ReadOnlyInputsRefuseEditsButAllowCopy()
    {
        input.Properties.Set("Value", "fixed");
        input.Properties.Set("ReadOnly", true);
        harness.Controller.Invalidate();

        harness.Type("x");
        harness.Press(Key.Backspace);
        harness.Press(Key.A, ModifierKey.Control);
        harness.Press(Key.C, ModifierKey.Control);

        Assert.Equal("fixed", Value);
        Assert.Equal("fixed", harness.Platform.Clipboard.Read());
        harness.Observer.Verify(observer => observer.Changed(It.IsAny<SceneNode>(), "Value", It.IsAny<object?>()), Times.Never);
    }

    [Fact]
    public void MaximumLengthTruncatesTypedText()
    {
        input.Properties.Set("MaximumLength", 4);

        harness.Type("abcdefg");

        Assert.Equal("abcd", Value);
    }

    [Fact]
    public void NumericKindsOnlyAcceptDigitsAndASignAtTheStart()
    {
        input.Properties.Set("Kind", SceneInputKind.Integer);

        harness.Type("1a2-3");
        Assert.Equal("123", Value);

        harness.Press(Key.Home);
        harness.Type("-");
        harness.Type("-");
        Assert.Equal("-123", Value);
    }

    [Fact]
    public void DecimalKindsAcceptOneSeparator()
    {
        input.Properties.Set("Kind", SceneInputKind.Decimal);

        harness.Type("1.5.2");

        Assert.Equal("1.52", Value);
    }

    [Fact]
    public void EnterInAnInputRaisesSubmit()
    {
        harness.Type("go");

        harness.Press(Key.Enter);

        harness.Observer.Verify(observer => observer.Submit(input, "go"), Times.Once);
    }

    [Fact]
    public void ClickingInsideTheTextPlacesTheCaret()
    {
        harness.Type("hello");
        SceneRect content = input.Bounds.Deflate(input.Computed.ContentInsets);

        harness.Window.InjectClick(content.X + (3 * CharacterWidth) + 1, input.Bounds.Y + 5);

        Assert.Equal(3, Caret);
    }

    [Fact]
    public void DoubleClickSelectsAWordAndTripleClickEverything()
    {
        harness.Type("one two");
        SceneRect content = input.Bounds.Deflate(input.Computed.ContentInsets);
        double x = content.X + (5 * CharacterWidth);
        double y = input.Bounds.Y + 5;

        harness.Window.InjectClick(x, y, clickCount: 2);
        Assert.Equal(4, input.Properties.Get("SelectionStart", -1));
        Assert.Equal(7, input.Properties.Get("SelectionEnd", -1));

        harness.Window.InjectClick(x, y, clickCount: 3);
        Assert.Equal(0, input.Properties.Get("SelectionStart", -1));
        Assert.Equal(7, input.Properties.Get("SelectionEnd", -1));
    }

    [Fact]
    public void DraggingSelectsARange()
    {
        harness.Type("hello world");
        SceneRect content = input.Bounds.Deflate(input.Computed.ContentInsets);
        double y = input.Bounds.Y + 5;

        harness.Window.InjectPointerDown(content.X + CharacterWidth + 1, y);
        harness.Window.InjectPointerMove(content.X + (4 * CharacterWidth) + 1, y);
        harness.Window.InjectPointerUp(content.X + (4 * CharacterWidth) + 1, y);

        Assert.Equal(1, input.Properties.Get("SelectionStart", -1));
        Assert.Equal(4, input.Properties.Get("SelectionEnd", -1));
    }

    [Fact]
    public void CompositionTextIsStoredAndClearedByCommit()
    {
        harness.Window.InjectComposition("ka");
        Assert.Equal("ka", input.Properties.Get("Composition", string.Empty));

        harness.Type("か");

        Assert.False(input.Properties.Contains("Composition"));
        Assert.Equal("か", Value);
    }

    [Fact]
    public void TextAreaEnterInsertsLinesAndArrowsMoveBetweenThem()
    {
        SceneNode area = b.Node(SceneWidgetKind.TextArea);
        SceneNode root = b.Window(b.Column(area));
        using PlatformHarness areaHarness = new(root);
        areaHarness.Focus(area);

        areaHarness.Type("abc");
        areaHarness.Press(Key.Enter);
        areaHarness.Type("de");
        Assert.Equal("abc\nde", area.Properties.Get("Value", string.Empty));

        areaHarness.Press(Key.Up);
        Assert.Equal(2, area.Properties.Get("CaretIndex", -1));

        areaHarness.Press(Key.End);
        Assert.Equal(3, area.Properties.Get("CaretIndex", -1));

        areaHarness.Press(Key.Down);
        areaHarness.Press(Key.Home);
        Assert.Equal(4, area.Properties.Get("CaretIndex", -1));
        areaHarness.Observer.Verify(observer => observer.Submit(It.IsAny<SceneNode>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void TabLeavesTheInputAndStopsTextInput()
    {
        harness.Press(Key.Tab);

        Assert.True(other.Focused);
        Assert.False(harness.Window.IsTextInputActive);
        harness.Observer.Verify(observer => observer.FocusChanged(input, false), Times.Once);
    }

    [Fact]
    public void AKeyDownHandlerCanClaimAKeyBeforeEditing()
    {
        harness.Type("ab");
        harness.Observer.Setup(observer => observer.KeyDown(input, It.Is<UiKeyArgs>(args => args.Key == Key.Backspace))).Returns(true);

        harness.Press(Key.Backspace);

        Assert.Equal("ab", Value);
    }
}
