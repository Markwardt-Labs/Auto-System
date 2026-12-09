namespace Markwardt.ControlScript.Tests;

public sealed class PlatformDragTests : IDisposable
{
    public PlatformDragTests()
    {
        slider = b.Node(SceneWidgetKind.Slider).With("Width", 200.0).With("Minimum", 0.0).With("Maximum", 100.0);
        splitter = b.Node(SceneWidgetKind.Splitter).With("Width", 300.0).With("Height", 80.0).Add(b.Box(10, 10), b.Box(10, 10));
        check = b.Node(SceneWidgetKind.CheckBox, "Check");
        secondTab = b.Node(SceneWidgetKind.Tab, "Second").Add(b.Text("two"));
        tabs = b.Node(SceneWidgetKind.TabView).With("Width", 300.0).With("Height", 120.0).Add(b.Node(SceneWidgetKind.Tab, "First").Add(b.Text("one")), secondTab);
        harness = new PlatformHarness(b.Window(b.Column(slider, splitter, check, tabs)), 400, 500);
    }

    private readonly SceneBuilder b = new();

    private readonly SceneNode slider;

    private readonly SceneNode splitter;

    private readonly SceneNode check;

    private readonly SceneNode tabs;

    private readonly SceneNode secondTab;

    private readonly PlatformHarness harness;

    public void Dispose()
        => harness.Dispose();

    private double SliderTrackX(double fraction)
    {
        SceneRect track = harness.Services.Geometry.GetSliderTrack(slider);
        return slider.Bounds.X + track.X + (track.Width * fraction);
    }

    [Fact]
    public void ClickingASliderSetsTheValueUnderThePointer()
    {
        harness.Window.InjectClick(SliderTrackX(0.5), slider.Bounds.Y + 10);

        Assert.Equal(50, slider.Properties.Get("Value", -1.0), 1);
        harness.Observer.Verify(observer => observer.Changed(slider, "Value", It.IsAny<object?>()), Times.AtLeastOnce);
    }

    [Fact]
    public void DraggingASliderChangesItsValueContinuously()
    {
        double y = slider.Bounds.Y + 10;

        harness.Window.InjectPointerDown(SliderTrackX(0.1), y);
        harness.Window.InjectPointerMove(SliderTrackX(0.4), y);
        Assert.Equal(40, slider.Properties.Get("Value", -1.0), 1);

        harness.Window.InjectPointerMove(SliderTrackX(0.9), y);
        Assert.Equal(90, slider.Properties.Get("Value", -1.0), 1);

        harness.Window.InjectPointerMove(SliderTrackX(2), y + 200);
        Assert.Equal(100, slider.Properties.Get("Value", -1.0), 3);

        harness.Window.InjectPointerUp(SliderTrackX(2), y + 200);
        harness.Observer.Verify(observer => observer.Changed(slider, "Value", 100.0), Times.Once);
        harness.Observer.Verify(observer => observer.Click(slider, It.IsAny<UiPointerArgs>()), Times.Never);
    }

    [Fact]
    public void SliderStepsSnapTheValue()
    {
        slider.Properties.Set("Step", 25.0);
        harness.Controller.Invalidate();
        harness.Controller.Render();

        harness.Window.InjectClick(SliderTrackX(0.6), slider.Bounds.Y + 10);

        Assert.Equal(50, slider.Properties.Get("Value", -1.0), 3);
    }

    [Fact]
    public void ArrowKeysStepAFocusedSlider()
    {
        slider.Properties.Set("Value", 10.0);
        harness.Controller.Focus(slider);

        harness.Press(Key.Right);
        harness.Press(Key.Right);
        harness.Press(Key.Left);
        harness.Press(Key.End);

        Assert.Equal(100, slider.Properties.Get("Value", -1.0), 3);
        harness.Observer.Verify(observer => observer.Changed(slider, "Value", 11.0), Times.Exactly(2));
    }

    [Fact]
    public void DraggingTheSplitterDividerChangesTheRatio()
    {
        SceneRect content = splitter.Bounds.Deflate(splitter.Computed.ContentInsets);
        double thickness = harness.Services.Metrics.SplitterThickness;
        double total = content.Width - thickness;
        double dividerX = content.X + (total * 0.5) + (thickness / 2);
        double y = splitter.Bounds.Y + 40;

        harness.Window.InjectPointerDown(dividerX, y);
        harness.Window.InjectPointerMove(content.X + (total * 0.25) + (thickness / 2), y);
        harness.Window.InjectPointerUp(content.X + (total * 0.25) + (thickness / 2), y);

        Assert.Equal(0.25, splitter.Properties.Get("Ratio", -1.0), 3);
        harness.Observer.Verify(observer => observer.Changed(splitter, "Ratio", It.IsAny<object?>()), Times.AtLeastOnce);
        Assert.Equal(SceneCursorShape.ResizeHorizontal, harness.Window.Cursor);
    }

    [Fact]
    public void SplitterRatioIsClampedToTheContainer()
    {
        SceneRect content = splitter.Bounds.Deflate(splitter.Computed.ContentInsets);
        double thickness = harness.Services.Metrics.SplitterThickness;
        double dividerX = content.X + ((content.Width - thickness) * 0.5) + (thickness / 2);
        double y = splitter.Bounds.Y + 40;

        harness.Window.InjectPointerDown(dividerX, y);
        harness.Window.InjectPointerMove(-500, y);
        harness.Window.InjectPointerUp(-500, y);

        Assert.Equal(0, splitter.Properties.Get("Ratio", -1.0), 3);
    }

    [Fact]
    public void ClickingACheckBoxTogglesItAndRaisesChange()
    {
        harness.Click(check);
        Assert.True(check.Properties.Get("Checked", false));

        harness.Click(check);
        Assert.False(check.Properties.Get("Checked", true));
        harness.Observer.Verify(observer => observer.Changed(check, "Checked", true), Times.Once);
        harness.Observer.Verify(observer => observer.Changed(check, "Checked", false), Times.Once);
        harness.Observer.Verify(observer => observer.Click(check, It.IsAny<UiPointerArgs>()), Times.Exactly(2));
    }

    [Fact]
    public void ClickingATabHeaderSelectsTheTab()
    {
        harness.Controller.Render();
        IReadOnlyList<KeyValuePair<SceneNode, SceneRect>> headers = harness.Services.Geometry.TabHeaderRects(tabs);
        SceneRect header = headers.First(entry => entry.Key == secondTab).Value;

        harness.Window.InjectClick(tabs.Bounds.X + header.X + (header.Width / 2), tabs.Bounds.Y + header.Y + (header.Height / 2));

        Assert.Equal(1, tabs.Properties.Get("SelectedIndex", 0));
        harness.Observer.Verify(observer => observer.Changed(tabs, "SelectedIndex", 1), Times.Once);
    }
}
