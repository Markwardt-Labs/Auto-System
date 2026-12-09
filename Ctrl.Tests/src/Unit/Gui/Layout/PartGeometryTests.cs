namespace Markwardt.ControlScript.Tests;

public sealed class PartGeometryTests
{
    private readonly GuiHarness harness = new();

    private readonly SceneBuilder b = new();

    [Fact]
    public void SliderThumbAndTrackSizesComeFromTheirParts()
    {
        SceneNode slider = b.Node(SceneWidgetKind.Slider).With("Width", 200).With("Height", 40).With("Value", 50.0);
        slider.PartStyle("Track").Properties.Set("Height", 10);
        slider.PartStyle("Thumb").Properties.Set("Width", 24);
        slider.PartStyle("Thumb").Properties.Set("Height", 20);
        harness.Layout(b.Window(b.Row(slider).With("Align", "Start")), 400, 200);

        SceneRect track = harness.Geometry.GetSliderTrack(slider);
        SceneRect thumb = harness.Geometry.GetSliderThumb(slider);

        Assert.Equal(10, track.Height);
        Assert.Equal(12, track.X, 3);
        Assert.Equal(176, track.Width, 3);
        Assert.Equal(15, track.Y, 3);
        Assert.Equal(24, thumb.Width);
        Assert.Equal(20, thumb.Height);
        Assert.Equal(track.X + (track.Width / 2), thumb.X + (thumb.Width / 2), 3);
        Assert.Equal(track.Y + (track.Height / 2), thumb.Y + (thumb.Height / 2), 3);
    }

    [Fact]
    public void SliderValueMappingFollowsTheThumbSizeInset()
    {
        SceneNode slider = b.Node(SceneWidgetKind.Slider).With("Width", 200).With("Height", 20);
        slider.PartStyle("Thumb").Properties.Set("Width", 40);
        harness.Layout(b.Window(b.Row(slider).With("Align", "Start")), 400, 200);

        Assert.Equal(0, harness.Geometry.GetSliderValue(slider, 20), 3);
        Assert.Equal(100, harness.Geometry.GetSliderValue(slider, 180), 3);
        Assert.Equal(50, harness.Geometry.GetSliderValue(slider, 100), 3);
    }

    [Fact]
    public void DefaultSliderGeometryKeepsTheMetrics()
    {
        SceneNode slider = b.Node(SceneWidgetKind.Slider);
        harness.Layout(b.Window(b.Row(slider).With("Align", "Start")), 400, 200);

        Assert.Equal(harness.Metrics.SliderTrackHeight, harness.Geometry.SliderTrackHeight(slider));
        Assert.Equal(harness.Metrics.SliderThumbSize, harness.Geometry.SliderThumbSize(slider).Width);
        slider.AssertFrame(0, 0, harness.Metrics.SliderWidth, harness.Metrics.SliderHeight);
    }

    [Fact]
    public void TallThumbEnlargesTheIntrinsicSliderHeight()
    {
        SceneNode slider = b.Node(SceneWidgetKind.Slider);
        slider.PartStyle("Thumb").Properties.Set("Height", 36);
        harness.Layout(b.Window(b.Row(slider).With("Align", "Start")), 400, 200);

        Assert.Equal(36, slider.Frame.Height);
    }

    [Fact]
    public void CheckBoxBoxAndSwitchTrackSizesComeFromTheirParts()
    {
        SceneNode box = b.Node(SceneWidgetKind.CheckBox).With("Checked", true);
        box.PartStyle("Box").Properties.Set("Width", 30);
        box.PartStyle("Box").Properties.Set("Height", 30);
        SceneNode toggle = b.Node(SceneWidgetKind.Switch);
        toggle.PartStyle("Track").Properties.Set("Width", 60);
        harness.Layout(b.Window(b.Column(box, toggle).With("Align", "Start")), 400, 200);

        Assert.Equal(new SceneSize(30, 30), harness.Geometry.IndicatorSize(box));
        Assert.Equal(new SceneSize(60, harness.Metrics.SwitchHeight), harness.Geometry.IndicatorSize(toggle));
        Assert.Equal(30, box.Frame.Width);
        Assert.Equal(30, box.Frame.Height);
        Assert.Equal(60, toggle.Frame.Width);
    }

    [Fact]
    public void ButtonLabelPartChangesTheMeasuredText()
    {
        SceneNode plain = b.Node(SceneWidgetKind.Button, "Go");
        SceneNode big = b.Node(SceneWidgetKind.Button, "Go");
        big.PartStyle("Label").Properties.Set("FontSize", 40);
        harness.Layout(b.Window(b.Column(plain, big).With("Align", "Start")), 400, 400);

        Assert.True(big.Frame.Width > plain.Frame.Width);
        Assert.True(big.Frame.Height > plain.Frame.Height);
    }

    [Fact]
    public void TableHeaderHeightComesFromTheHeaderPart()
    {
        SceneNode table = b.Node(SceneWidgetKind.TableView).With("ItemCount", 3).With("Width", 200).With("Height", 200);
        table.Add(b.Node(SceneWidgetKind.TableColumn, "A"));
        table.PartStyle("Header").Properties.Set("Height", 50);
        harness.Layout(b.Window(b.Row(table).With("Align", "Start")), 400, 400);

        Assert.Equal(50, harness.Geometry.TableHeaderHeight(table));
        Assert.Equal(50, harness.Geometry.TableHeaderRects(table)[0].Value.Height);
        Assert.Equal(50 + 1, harness.Geometry.GetViewport(table).Y, 3);
    }

    [Fact]
    public void SplitterHandleWidthSetsTheDividerThickness()
    {
        SceneNode left = b.Box(10, 10);
        SceneNode right = b.Box(10, 10);
        SceneNode splitter = b.Node(SceneWidgetKind.Splitter).Add(left, right).With("Width", 206).With("Height", 50);
        splitter.PartStyle("Handle").Properties.Set("Width", 16);
        harness.Layout(b.Window(b.Row(splitter).With("Align", "Start")), 400, 200);

        Assert.Equal(95, left.Frame.Width, 3);
        Assert.Equal(95, right.Frame.Width, 3);
        Assert.Equal(111, right.Frame.X, 3);
    }

    [Fact]
    public void ScrollbarThicknessComesFromTheTrackPart()
    {
        SceneNode scroll = b.Node(SceneWidgetKind.ScrollView).With("Width", 100).With("Height", 100).With("ScrollbarVisibility", "Always");
        scroll.PartStyle("Track").Properties.Set("Width", 14);
        scroll.Add(b.Box(50, 500));
        harness.Layout(b.Window(b.Row(scroll).With("Align", "Start")), 400, 400);

        ScrollbarGeometry bars = harness.Geometry.GetScrollbars(scroll);

        Assert.Equal(14, bars.VerticalTrack!.Value.Width);
    }

    [Fact]
    public void TabHeaderUsesTheTabPartPadding()
    {
        SceneNode tab = b.Node(SceneWidgetKind.Tab, "AB");
        SceneNode tabs = b.Node(SceneWidgetKind.TabView).Add(tab);
        tabs.PartStyle("Tab").Properties.Set("PaddingHorizontal", 30);
        tabs.PartStyle("Tab").Properties.Set("PaddingVertical", 2);
        harness.Layout(b.Window(b.Row(tabs).With("Align", "Start")), 400, 400);

        SceneRect header = harness.Geometry.TabHeaderRects(tabs)[0].Value;

        Assert.Equal(20 + 60, header.Width, 3);
        Assert.Equal(25 + 4, header.Height, 3);
        Assert.Equal(29, harness.Geometry.TabHeaderHeight(tabs), 3);
    }

    [Fact]
    public void WindowClientPaddingInsetsTheContent()
    {
        SceneNode box = b.Box(50, 50);
        SceneNode window = b.Window(b.Column(box).With("Align", "Start"));
        window.PartStyle("Client").Properties.Set("Padding", 10);

        harness.Layout(window, 300, 200);

        box.Parent!.AssertFrame(10, 10, 280, 50);
    }

    [Fact]
    public void WindowPaddingAndBorderAreHonoredByTheWindowRoot()
    {
        SceneNode box = b.Box(50, 50);
        SceneNode window = b.Window(b.Column(box).With("Align", "Start")).With("Padding", 8).With("BorderWidth", 2);

        harness.Layout(window, 300, 200);

        box.Parent!.AssertFrame(10, 10, 280, 50);
    }

    [Fact]
    public void WindowTextPropertiesAreInheritedByItsContent()
    {
        SceneNode text = b.Text("hi");
        SceneNode window = b.Window(text).With("Color", "#abcdef").With("FontSize", 31).With("Font", "Inter");

        harness.Layout(window, 300, 200);

        Assert.Equal(SceneColor.Parse("#abcdef"), text.Computed.Color);
        Assert.Equal(31, text.Computed.FontSize);
        Assert.Equal(["Inter"], text.Computed.Font.ToArray());
    }

    [Fact]
    public void WindowStyleListAppliesToTheWindowItself()
    {
        SceneStyle style = new("Dark");
        style.Properties.Set("Background", "#010203");
        style.Properties.Set("CornerRadius", 12);
        style.Properties.Set("Opacity", 0.9);
        SceneNode window = b.Window();
        window.Styles.Add(style);

        harness.Layout(window, 100, 100);

        Assert.Equal(SceneColor.Parse("#010203"), window.Computed.BackgroundColor);
        Assert.Equal(12, window.Computed.CornerRadius.TopLeft);
        Assert.Equal(0.9, window.Computed.Opacity);
    }
}
