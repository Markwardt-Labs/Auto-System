namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class RenderTests
{
    private static SKColor Pixel(SKBitmap bitmap, int x, int y)
        => bitmap.GetPixel(x, y);

    private static void AssertColor(SKColor expected, SKColor actual, int tolerance = 2)
    {
        Assert.InRange(actual.Red, Math.Max(0, expected.Red - tolerance), expected.Red + tolerance);
        Assert.InRange(actual.Green, Math.Max(0, expected.Green - tolerance), expected.Green + tolerance);
        Assert.InRange(actual.Blue, Math.Max(0, expected.Blue - tolerance), expected.Blue + tolerance);
    }

    private readonly GuiServices services = new();

    private readonly SceneBuilder b = new();

    private SceneNode ColoredBox(double width, double height, string color)
        => b.Box(width, height).With("Background", color);

    private SceneNode BuildWindow()
    {
        SceneNode swatch = ColoredBox(60, 40, "#ff0000").Named("Swatch");
        SceneNode row = b.Row(swatch, b.Node(SceneWidgetKind.Spacer), b.Node(SceneWidgetKind.Button, "Save").With("Variant", "Primary")).With("Gap", 8).With("Align", "Start");
        SceneNode column = b.Column(
            b.Text("Hello Control Script").With("FontWeight", "Bold"),
            row,
            b.Node(SceneWidgetKind.Input).With("Placeholder", "Search").With("Value", "abc"),
            b.Node(SceneWidgetKind.CheckBox, "Pause").With("Checked", true),
            b.Node(SceneWidgetKind.Switch, "Dark").With("Checked", true),
            b.Node(SceneWidgetKind.Slider).With("Value", 30.0),
            b.Node(SceneWidgetKind.Progress).With("Value", 0.5),
            b.Node(SceneWidgetKind.Progress).With("Variant", "Spinner"),
            b.Node(SceneWidgetKind.Dropdown).With("Placeholder", "Pick"),
            b.Node(SceneWidgetKind.TextArea).With("Placeholder", "Notes")).With("Padding", 16).With("Gap", 8);
        return b.Window(column).Named("MainWindow");
    }

    [Fact]
    public void WindowWithWidgetsRendersToABitmapOfTheRequestedSize()
    {
        SceneNode window = BuildWindow();

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 480, 600);

        Assert.Equal(480, bitmap.Width);
        Assert.Equal(600, bitmap.Height);
        AssertColor(new SKColor(0x1b, 0x1d, 0x23), Pixel(bitmap, 479, 599));
        SceneNode swatch = services.Query.FindByName(window, "Swatch")!;
        AssertColor(new SKColor(255, 0, 0), Pixel(bitmap, (int)(swatch.Bounds.X + 30), (int)(swatch.Bounds.Y + 20)));
    }

    [Fact]
    public void ScaleMultipliesThePixelSizeButKeepsTheLayout()
    {
        SceneNode window = BuildWindow();

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 480, 600, 2);

        Assert.Equal(960, bitmap.Width);
        Assert.Equal(1200, bitmap.Height);
        SceneNode swatch = services.Query.FindByName(window, "Swatch")!;
        AssertColor(new SKColor(255, 0, 0), Pixel(bitmap, (int)((swatch.Bounds.X + 30) * 2), (int)((swatch.Bounds.Y + 20) * 2)));
    }

    [Fact]
    public void RenderedWindowIsNotBlankAndContainsDrawnContent()
    {
        SceneNode window = BuildWindow();

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 480, 600);

        HashSet<uint> colors = [];
        for (int y = 0; y < bitmap.Height; y += 3)
        {
            for (int x = 0; x < bitmap.Width; x += 3)
            {
                colors.Add((uint)bitmap.GetPixel(x, y));
            }
        }

        Assert.True(colors.Count > 8, $"only {colors.Count} distinct colors");
    }

    [Fact]
    public void PngOutputHasThePngSignatureAndDecodesToTheSameSize()
    {
        ReadOnlyMemory<byte> png = services.Offscreen.RenderPng(BuildWindow(), 300, 200);

        Assert.True(png.Length > 100);
        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], png.Span[..4].ToArray());
        using SKBitmap decoded = SKBitmap.Decode(png.Span);
        Assert.Equal(300, decoded.Width);
        Assert.Equal(200, decoded.Height);
    }

    [Fact]
    public void PrimaryButtonUsesTheAccentColor()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "").With("Variant", "Primary").With("Width", 80).With("Height", 40);
        SceneNode window = b.Window(b.Row(button).With("Align", "Start"));

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 200, 100);

        AssertColor(new SKColor(0x4f, 0x8c, 0xff), Pixel(bitmap, 5, 20), 3);
    }

    [Fact]
    public void LightThemeChangesTheBackground()
    {
        SceneNode window = b.Window();

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 50, 50, 1, services.Themes.Light);

        AssertColor(new SKColor(0xf5, 0xf6, 0xf8), Pixel(bitmap, 25, 25));
    }

    [Fact]
    public void GradientBackgroundBlendsBetweenItsStops()
    {
        SceneGradient gradient = new() { Angle = 90, Stops = [new SceneGradientStop(0, new SceneColor(255, 0, 0)), new SceneGradientStop(1, new SceneColor(0, 0, 255))] };
        SceneNode box = b.Box(200, 20).With("Background", gradient);
        SceneNode window = b.Window(b.Row(box).With("Align", "Start"));

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 200, 40);

        Assert.True(Pixel(bitmap, 5, 10).Red > 200);
        Assert.True(Pixel(bitmap, 195, 10).Blue > 200);
        SKColor middle = Pixel(bitmap, 100, 10);
        Assert.InRange(middle.Red, 100, 155);
        Assert.InRange(middle.Blue, 100, 155);
    }

    [Fact]
    public void CornerRadiusLeavesTheCornerTransparent()
    {
        SceneNode box = b.Box(100, 100).With("Background", "#00ff00").With("CornerRadius", 40);
        SceneNode window = b.Window(b.Row(box).With("Align", "Start"));
        window.Properties.Set("Background", SceneColor.Transparent);

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 120, 120);

        Assert.Equal(0, Pixel(bitmap, 1, 1).Alpha);
        AssertColor(new SKColor(0, 255, 0), Pixel(bitmap, 50, 50));
    }

    [Fact]
    public void BorderIsPaintedInsideTheBox()
    {
        SceneNode box = b.Box(100, 100).With("Background", "#000000").With("BorderWidth", 4).With("BorderColor", "#ffff00");
        SceneNode window = b.Window(b.Row(box).With("Align", "Start"));

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 120, 120);

        AssertColor(new SKColor(255, 255, 0), Pixel(bitmap, 2, 50));
        AssertColor(new SKColor(0, 0, 0), Pixel(bitmap, 50, 50));
    }

    [Fact]
    public void OpacityBlendsAgainstTheBackground()
    {
        SceneNode box = b.Box(100, 100).With("Background", "#ffffff").With("Opacity", 0.5);
        SceneNode window = b.Window(b.Row(box).With("Align", "Start"));

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 120, 120);

        SKColor pixel = Pixel(bitmap, 50, 50);
        Assert.InRange(pixel.Red, 130, 150);
    }

    [Fact]
    public void ShadowDarkensThePixelsAroundTheBox()
    {
        SceneNode box = b.Box(60, 60).With("Background", "#ffffff")
            .With("Shadow", new SceneShadow { X = 0, Y = 0, Blur = 16, Spread = 4, Color = new SceneColor(255, 0, 0, 255) });
        SceneNode window = b.Window(b.Row(box).With("Padding", 40).With("Align", "Start"));

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 160, 160);

        SKColor beside = Pixel(bitmap, 40 - 3, 70);
        Assert.True(beside.Red > beside.Blue + 20);
    }

    [Fact]
    public void OverflowHiddenClipsChildren()
    {
        SceneNode big = b.Box(200, 200).With("Background", "#ff00ff").With("Shrink", 0);
        SceneNode clip = b.Row(big).With("Width", 50).With("Height", 50).With("Overflow", "Hidden");
        SceneNode window = b.Window(b.Row(clip).With("Align", "Start"));

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 150, 150);

        AssertColor(new SKColor(255, 0, 255), Pixel(bitmap, 25, 25));
        AssertColor(new SKColor(0x1b, 0x1d, 0x23), Pixel(bitmap, 100, 100));
    }

    [Fact]
    public void CanvasCommandsDrawAtTheirPositions()
    {
        CanvasRecorder recorder = new(200, 100);
        recorder.FillRectangle(10, 10, 50, 30, new SceneColor(255, 0, 0));
        recorder.Save();
        recorder.Translate(100, 50);
        recorder.FillCircle(0, 0, 20, new SceneColor(0, 255, 0));
        recorder.Restore();
        recorder.DrawLine(0, 90, 200, 90, new SceneColor(0, 0, 255), 4);
        recorder.FillPolygon([new ScenePoint(150, 10), new ScenePoint(190, 10), new ScenePoint(170, 40)], new SceneColor(255, 255, 0));
        SceneNode canvas = b.Node(SceneWidgetKind.Canvas).With("Width", 200).With("Height", 100);
        canvas.SetCanvasCommands(recorder.Commands);
        SceneNode window = b.Window(b.Row(canvas).With("Align", "Start"));

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 220, 120);

        AssertColor(new SKColor(255, 0, 0), Pixel(bitmap, 30, 25));
        AssertColor(new SKColor(0, 255, 0), Pixel(bitmap, 100, 50));
        AssertColor(new SKColor(0, 0, 255), Pixel(bitmap, 100, 90));
        AssertColor(new SKColor(255, 255, 0), Pixel(bitmap, 170, 20));
        AssertColor(new SKColor(0x1b, 0x1d, 0x23), Pixel(bitmap, 215, 115));
    }

    [Fact]
    public void CanvasClipRestrictsDrawing()
    {
        CanvasRecorder recorder = new(100, 100);
        recorder.Save();
        recorder.Clip(0, 0, 20, 20);
        recorder.FillRectangle(0, 0, 100, 100, new SceneColor(255, 0, 0));
        recorder.Restore();
        SceneNode canvas = b.Node(SceneWidgetKind.Canvas).With("Width", 100).With("Height", 100);
        canvas.SetCanvasCommands(recorder.Commands);

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(b.Window(b.Row(canvas).With("Align", "Start")), 120, 120);

        AssertColor(new SKColor(255, 0, 0), Pixel(bitmap, 10, 10));
        AssertColor(new SKColor(0x1b, 0x1d, 0x23), Pixel(bitmap, 60, 60));
    }

    [Fact]
    public void TableRendersHeaderRowsAndSelection()
    {
        SceneNode name = b.Node(SceneWidgetKind.TableColumn, "Name").With("Width", 120);
        SceneNode size = b.Node(SceneWidgetKind.TableColumn, "Size");
        SceneNode[] rows = [.. Enumerable.Range(0, 4).Select(index => b.Node(SceneWidgetKind.TableRow).With("Index", index).Add(b.Node(SceneWidgetKind.TableCell, "file" + index), b.Node(SceneWidgetKind.TableCell, (index * 10).ToString())))];
        rows[1].Selected = true;
        SceneNode table = b.Node(SceneWidgetKind.TableView).With("ItemCount", 4).With("Height", 200).With("Striped", true).With("SortColumn", 0).Add(name, size).Add(rows);
        SceneNode window = b.Window(b.Column(table));

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 300, 240);

        SKColor header = Pixel(bitmap, 280, 15);
        AssertColor(new SKColor(0x30, 0x34, 0x3f), header, 3);
        SceneNode selected = rows[1];
        SKColor selectedPixel = Pixel(bitmap, (int)selected.Bounds.Right - 4, (int)selected.Bounds.Y + 4);
        Assert.NotEqual(new SKColor(0x26, 0x29, 0x32), selectedPixel);
        AssertColor(new SKColor(0x26, 0x29, 0x32), Pixel(bitmap, 280, 150), 3);
    }

    [Fact]
    public void TabViewScrollViewSplitterAndListRenderWithoutError()
    {
        SceneNode tab1 = b.Node(SceneWidgetKind.Tab, "One").Add(b.Text("first"));
        SceneNode tab2 = b.Node(SceneWidgetKind.Tab, "Two").Add(b.Text("second"));
        SceneNode tabs = b.Node(SceneWidgetKind.TabView).With("Height", 100).Add(tab1, tab2);
        SceneNode scroll = b.Node(SceneWidgetKind.ScrollView).With("Height", 80).Add(b.Box(100, 300).With("Shrink", 0));
        SceneNode splitter = b.Node(SceneWidgetKind.Splitter).With("Height", 60).Add(b.Row().With("Background", "#112233"), b.Row().With("Background", "#332211"));
        SceneNode list = b.Node(SceneWidgetKind.ListView).With("ItemHeight", 20).With("ItemCount", 50).With("Height", 80)
            .Add(b.Node(SceneWidgetKind.ListItem, "row 0").With("Index", 0), b.Node(SceneWidgetKind.ListItem, "row 1").With("Index", 1));
        SceneNode bar = b.Node(SceneWidgetKind.MenuBar).Add(b.Node(SceneWidgetKind.Menu, "File").With("Open", true).Add(b.Node(SceneWidgetKind.MenuItem, "Open").With("Shortcut", "Ctrl+O"), b.Node(SceneWidgetKind.Separator), b.Node(SceneWidgetKind.MenuItem, "Quit")));
        SceneNode window = b.Window(bar, tabs, scroll, splitter, list);

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 320, 480);

        Assert.Equal(320, bitmap.Width);
        SceneNode left = splitter.Children[0];
        AssertColor(new SKColor(0x11, 0x22, 0x33), Pixel(bitmap, (int)left.Bounds.X + 5, (int)left.Bounds.Y + 5));
    }

    [Fact]
    public void FontFallbackAndTextMeasurementUseRealFonts()
    {
        ITextMeasurer measurer = services.Measurer;
        SceneTextStyle style = new() { Size = 20 };

        double narrow = measurer.MeasureWidth("i", style);
        double wide = measurer.MeasureWidth("WWWWWWWW", style);
        SceneFontMetrics metrics = measurer.GetMetrics(style);

        Assert.True(narrow > 0);
        Assert.True(wide > narrow * 6);
        Assert.True(metrics.Ascent > 10 && metrics.Descent > 2);
        Assert.True(measurer.MeasureWidth("bold", style with { Weight = 700 }) >= measurer.MeasureWidth("bold", style));
    }

    [Fact]
    public void TextPixelsAppearWhereTextIsLaidOut()
    {
        SceneNode text = b.Text("MMMMMMMM").With("FontSize", 30).With("Color", "#ffffff");
        SceneNode window = b.Window(b.Row(text).With("Align", "Start"));

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 300, 80);

        bool found = false;
        for (int y = (int)text.Bounds.Y; y < text.Bounds.Bottom && !found; y++)
        {
            for (int x = 0; x < text.Bounds.Right && !found; x++)
            {
                found = Pixel(bitmap, x, y).Red > 200;
            }
        }

        Assert.True(found);
    }

    [Fact]
    public void SpinnerFrameDependsOnTheAnimationClock()
    {
        SceneNode spinner = b.Node(SceneWidgetKind.Progress).With("Variant", "Spinner").With("Color", "#ffffff");
        SceneNode window = b.Window(b.Row(spinner).With("Align", "Start"));

        using SKBitmap first = services.Offscreen.RenderBitmap(window, 40, 40, 1, null, 0);
        using SKBitmap second = services.Offscreen.RenderBitmap(window, 40, 40, 1, null, 500);

        Assert.NotEqual(first.Bytes, second.Bytes);
    }
}
