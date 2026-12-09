namespace Markwardt.ControlScript.Tests;

public sealed class TextLayoutTests
{
    private readonly GuiHarness harness = new();

    private readonly SceneBuilder b = new();

    [Fact]
    public void TextSizesToItsContentWhenNotStretched()
    {
        SceneNode text = b.Text("hello");
        harness.Layout(b.Window(b.Row(text).With("Align", "Start")), 400, 300);

        text.AssertFrame(0, 0, 50, 25);
    }

    [Fact]
    public void TextWrapsAtTheAvailableWidth()
    {
        SceneNode text = b.Text("hello world foo");
        harness.Layout(b.Window(b.Column(text).With("Width", 100)), 400, 300);

        text.AssertFrame(0, 0, 100, 50);
    }

    [Fact]
    public void TextWithWrapDisabledStaysOnOneLine()
    {
        SceneNode text = b.Text("hello world foo").With("WrapText", false).With("Align", "Start");
        harness.Layout(b.Window(b.Column(text).With("Width", 100).With("Align", "Start")), 400, 300);

        text.AssertFrame(0, 0, 150, 25);
    }

    [Fact]
    public void MaximumLinesCapsTheHeight()
    {
        SceneNode text = b.Text("a b c d e f g h i j").With("MaximumLines", 2);
        harness.Layout(b.Window(b.Column(text).With("Width", 40)), 400, 300);

        text.AssertFrame(0, 0, 40, 50);
    }

    [Fact]
    public void ExplicitLineBreaksStartNewLines()
    {
        SceneNode text = b.Text("ab\ncdef");
        harness.Layout(b.Window(b.Row(text).With("Align", "Start")), 400, 300);

        text.AssertFrame(0, 0, 40, 50);
    }

    [Fact]
    public void TextInheritsFontSizeFromItsParent()
    {
        SceneNode text = b.Text("ab");
        harness.Layout(b.Window(b.Column(text).With("FontSize", 10).With("LineHeight", 2).With("Align", "Start")), 400, 300);

        text.AssertFrame(0, 0, 10, 20);
    }

    [Fact]
    public void ButtonSizesToLabelPlusPaddingAndBorder()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "OK");
        harness.Layout(b.Window(b.Row(button).With("Align", "Start")), 400, 300);

        button.AssertFrame(0, 0, 50, 41);
    }

    [Fact]
    public void ButtonWithChildrenLaysThemOutInsteadOfItsLabel()
    {
        SceneNode child = b.Box(30, 10);
        SceneNode button = b.Node(SceneWidgetKind.Button, "ignored").Add(child);
        harness.Layout(b.Window(b.Row(button).With("Align", "Start")), 400, 300);

        button.AssertFrame(0, 0, 60, 26);
        child.AssertFrame(15, 8, 30, 10);
    }

    [Fact]
    public void InputHasADefaultWidthAndLineHeight()
    {
        SceneNode input = b.Node(SceneWidgetKind.Input);
        harness.Layout(b.Window(b.Row(input).With("Align", "Start")), 400, 300);

        input.AssertFrame(0, 0, 182, 39);
    }

    [Fact]
    public void CheckBoxIncludesIndicatorAndLabel()
    {
        SceneNode box = b.Node(SceneWidgetKind.CheckBox, "Pause");
        harness.Layout(b.Window(b.Row(box).With("Align", "Start")), 400, 300);

        box.AssertFrame(0, 0, 18 + 8 + 50, 25);
    }

    [Fact]
    public void ProgressBarAndSpinnerHaveFixedIntrinsicSizes()
    {
        SceneNode bar = b.Node(SceneWidgetKind.Progress);
        SceneNode spinner = b.Node(SceneWidgetKind.Progress).With("Variant", "Spinner");
        harness.Layout(b.Window(b.Row(bar, spinner).With("Align", "Start")), 400, 300);

        bar.AssertFrame(0, 0, 160, 8);
        spinner.AssertFrame(160, 0, 24, 24);
    }

    [Fact]
    public void ImageUsesItsNaturalSizeAndShrinksToTheAvailableWidth()
    {
        Mock<IImageProvider> images = new();
        images.Setup(provider => provider.GetSize("photo.png")).Returns(new SceneSize(200, 100));
        GuiHarness custom = new();
        LayoutEngine engine = new(new LayoutAlgorithmSelector(new FlexEngine()), custom.Layouter, images.Object, custom.Geometry, custom.Metrics);
        SceneNode image = b.Node(SceneWidgetKind.Image).With("Source", "photo.png");
        SceneNode window = b.Window(b.Column(image).With("Align", "Start").With("Width", 120));
        custom.Resolver.Resolve(window, custom.Theme);
        engine.Layout(window, 400, 300);

        image.AssertFrame(0, 0, 120, 60);
    }

    [Fact]
    public void MissingImageGetsAPlaceholderSize()
    {
        SceneNode image = b.Node(SceneWidgetKind.Image).With("Source", "missing.png");
        harness.Layout(b.Window(b.Row(image).With("Align", "Start")), 400, 300);

        image.AssertFrame(0, 0, 48, 48);
    }

    [Fact]
    public void LayouterBreaksLongWordsByCharacter()
    {
        TextLayoutResult result = harness.Layouter.Layout("abcdefghij", new SceneTextStyle { Size = 20 }, 40);

        Assert.Equal(["abcd", "efgh", "ij"], result.Lines.Select(line => line.Text).ToArray());
    }

    [Fact]
    public void LayouterTruncatesWithAnEllipsis()
    {
        TextLayoutResult result = harness.Layouter.Layout("hello world", new SceneTextStyle { Size = 20 }, 60, wrap: false, ellipsis: true);

        Assert.Equal("hello…", result.Lines[0].Text);
        Assert.Equal(60, result.Lines[0].Width, 2);
    }

    [Fact]
    public void MinimumWidthIsTheLongestWord()
        => Assert.Equal(50, harness.Layouter.MeasureMinimumWidth("hi there world", new SceneTextStyle { Size = 20 }), 2);
}
