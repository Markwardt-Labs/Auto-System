namespace Markwardt.ControlScript.Tests;

public sealed class StyledRenderTests
{
    private static void AssertColor(SKColor expected, SKColor actual, int tolerance = 3)
    {
        Assert.InRange(actual.Red, Math.Max(0, expected.Red - tolerance), expected.Red + tolerance);
        Assert.InRange(actual.Green, Math.Max(0, expected.Green - tolerance), expected.Green + tolerance);
        Assert.InRange(actual.Blue, Math.Max(0, expected.Blue - tolerance), expected.Blue + tolerance);
    }

    private readonly GuiServices services = new();

    private readonly SceneBuilder b = new();

    private SceneNode StyledSlider(out SceneNode slider)
    {
        slider = b.Node(SceneWidgetKind.Slider).With("Width", 200).With("Height", 40).With("Value", 50.0);
        slider.PartStyle("Track").Properties.Set("Height", 10);
        slider.PartStyle("Track").Properties.Set("Background", "#ff0000");
        slider.PartStyle("Fill").Properties.Set("Background", "#00ff00");
        slider.PartStyle("Thumb").Properties.Set("Width", 20);
        slider.PartStyle("Thumb").Properties.Set("Height", 20);
        slider.PartStyle("Thumb").Properties.Set("Background", "#0000ff");
        slider.PartStyle("Thumb").Properties.Set("BorderWidth", 0);
        return b.Window(b.Row(slider).With("Align", "Start"));
    }

    [Fact]
    public void StyledSliderPaintsTrackFillAndThumbFromItsParts()
    {
        SceneNode window = StyledSlider(out SceneNode slider);

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 300, 100);

        SceneRect track = services.Geometry.GetSliderTrack(slider);
        SceneRect thumb = services.Geometry.GetSliderThumb(slider);
        int y = (int)(slider.Bounds.Y + track.Y + (track.Height / 2));
        int originX = (int)slider.Bounds.X;
        AssertColor(new SKColor(0, 255, 0), bitmap.GetPixel(originX + (int)(track.X + (track.Width * 0.2)), y));
        AssertColor(new SKColor(255, 0, 0), bitmap.GetPixel(originX + (int)(track.X + (track.Width * 0.8)), y));
        AssertColor(new SKColor(0, 0, 255), bitmap.GetPixel(originX + (int)(thumb.X + (thumb.Width / 2)), (int)(slider.Bounds.Y + thumb.Y + (thumb.Height / 2))));
        AssertColor(new SKColor(0x1b, 0x1d, 0x23), bitmap.GetPixel(originX + (int)(track.X + (track.Width * 0.8)), (int)(slider.Bounds.Y + track.Y - 3)));
        Assert.Equal(10, track.Height);
    }

    [Fact]
    public void SliderThumbHoverStateChangesItsColor()
    {
        SceneNode window = StyledSlider(out SceneNode slider);
        slider.PartStyle("Thumb").State(SceneState.Hover).Set("Background", "#ffff00");
        slider.Hovered = true;

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 300, 100);

        SceneRect thumb = services.Geometry.GetSliderThumb(slider);
        AssertColor(new SKColor(255, 255, 0), bitmap.GetPixel((int)(slider.Bounds.X + thumb.X + (thumb.Width / 2)), (int)(slider.Bounds.Y + thumb.Y + (thumb.Height / 2))));
    }

    [Fact]
    public void DefaultSliderLooksTheSameWithoutPartStyles()
    {
        SceneNode slider = b.Node(SceneWidgetKind.Slider).With("Value", 50.0);
        SceneNode window = b.Window(b.Row(slider).With("Align", "Start"));

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 300, 100);

        SceneRect track = services.Geometry.GetSliderTrack(slider);
        int y = (int)(slider.Bounds.Y + track.Y + (track.Height / 2));
        AssertColor(new SKColor(0x4f, 0x8c, 0xff), bitmap.GetPixel((int)(slider.Bounds.X + track.X + (track.Width * 0.25)), y));
        AssertColor(new SKColor(0x3a, 0x3f, 0x4b), bitmap.GetPixel((int)(slider.Bounds.X + track.X + (track.Width * 0.75)), y));
        SceneRect thumb = services.Geometry.GetSliderThumb(slider);
        AssertColor(new SKColor(255, 255, 255), bitmap.GetPixel((int)(slider.Bounds.X + thumb.X + (thumb.Width / 2)), y));
    }

    [Fact]
    public void SwitchAndProgressAndCheckBoxPaintFromTheirParts()
    {
        SceneNode toggle = b.Node(SceneWidgetKind.Switch).With("Checked", true);
        toggle.PartStyle("Track").Properties.Set("Width", 60);
        toggle.PartStyle("Track").State(SceneState.Selected).Set("Background", "#ff8800");
        toggle.PartStyle("Thumb").Properties.Set("Background", "#00ffff");
        SceneNode progress = b.Node(SceneWidgetKind.Progress).With("Value", 0.5).With("Width", 100).With("Height", 20);
        progress.PartStyle("Track").Properties.Set("Background", "#111111");
        progress.PartStyle("Fill").Properties.Set("Background", "#22cc22");
        SceneNode box = b.Node(SceneWidgetKind.CheckBox).With("Checked", true);
        box.PartStyle("Box").State(SceneState.Selected).Set("Background", "#aa00aa");
        box.PartStyle("Mark").Properties.Set("Color", "#ffff00");
        SceneNode window = b.Window(b.Column(toggle, progress, box).With("Align", "Start").With("Gap", 10));

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 300, 200);

        SceneRect track = services.Geometry.GetIndicator(toggle);
        AssertColor(new SKColor(0xff, 0x88, 0), bitmap.GetPixel((int)(toggle.Bounds.X + track.X + 4), (int)(toggle.Bounds.Y + track.Y + (track.Height / 2))));
        AssertColor(new SKColor(0, 255, 255), bitmap.GetPixel((int)(toggle.Bounds.X + track.Right - (track.Height / 2)), (int)(toggle.Bounds.Y + track.Y + (track.Height / 2))));
        AssertColor(new SKColor(0x22, 0xcc, 0x22), bitmap.GetPixel((int)(progress.Bounds.X + 25), (int)(progress.Bounds.Y + 10)));
        AssertColor(new SKColor(0x11, 0x11, 0x11), bitmap.GetPixel((int)(progress.Bounds.X + 75), (int)(progress.Bounds.Y + 10)));
        SceneRect indicator = services.Geometry.GetIndicator(box);
        AssertColor(new SKColor(0xaa, 0, 0xaa), bitmap.GetPixel((int)(box.Bounds.X + indicator.X + 2), (int)(box.Bounds.Y + indicator.Y + 2)));
    }

    [Fact]
    public void ScrollbarThumbAndTabAndTableHeaderPaintFromTheirParts()
    {
        SceneNode scroll = b.Node(SceneWidgetKind.ScrollView).With("Width", 100).With("Height", 100).With("ScrollbarVisibility", "Always");
        scroll.PartStyle("Track").Properties.Set("Background", "#202020");
        scroll.PartStyle("Track").Properties.Set("Width", 12);
        scroll.PartStyle("Thumb").Properties.Set("Background", "#ff00ff");
        scroll.PartStyle("Thumb").Properties.Set("Margin", 0);
        scroll.PartStyle("Thumb").Properties.Set("CornerRadius", 0);
        scroll.Add(b.Box(50, 400));
        SceneNode window = b.Window(b.Row(scroll).With("Align", "Start"));

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 200, 200);

        ScrollbarGeometry bars = services.Geometry.GetScrollbars(scroll);
        Assert.Equal(12, bars.VerticalTrack!.Value.Width);
        SceneRect thumb = bars.VerticalThumb!.Value;
        AssertColor(new SKColor(255, 0, 255), bitmap.GetPixel((int)(scroll.Bounds.X + thumb.X + 6), (int)(scroll.Bounds.Y + thumb.Y + 6)));
    }

    [Fact]
    public void TabHeaderAndTableHeaderBackgroundsComeFromTheirParts()
    {
        SceneNode tab = b.Node(SceneWidgetKind.Tab, "Tab");
        SceneNode tabs = b.Node(SceneWidgetKind.TabView).Add(tab).With("Width", 200).With("Height", 100);
        tabs.PartStyle("Header").Properties.Set("Background", "#336699");
        tabs.PartStyle("Tab").Properties.Set("Background", "#993366");
        SceneNode table = b.Node(SceneWidgetKind.TableView).With("ItemCount", 0).With("Width", 200).With("Height", 100).Add(b.Node(SceneWidgetKind.TableColumn, "Name"));
        table.PartStyle("Header").Properties.Set("Background", "#669933");
        SceneNode window = b.Window(b.Column(tabs, table).With("Align", "Start").With("Gap", 10));

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 300, 300);

        SceneRect tabRect = services.Geometry.TabHeaderRects(tabs)[0].Value;
        AssertColor(new SKColor(0x99, 0x33, 0x66), bitmap.GetPixel((int)(tabs.Bounds.X + tabRect.X + 2), (int)(tabs.Bounds.Y + tabRect.Y + 2)));
        AssertColor(new SKColor(0x33, 0x66, 0x99), bitmap.GetPixel((int)(tabs.Bounds.X + 190), (int)(tabs.Bounds.Y + 5)));
        AssertColor(new SKColor(0x66, 0x99, 0x33), bitmap.GetPixel((int)(table.Bounds.X + 190), (int)(table.Bounds.Y + 10)));
    }

    [Fact]
    public void TitleBarPaintsItsBackgroundAndButtonPartHover()
    {
        SceneNode bar = b.Node(SceneWidgetKind.TitleBar).With("Background", "#202040");
        bar.PartStyle("Button").Properties.Set("Background", "#303060");
        bar.PartStyle("Button").State(SceneState.Hover).Set("Background", "#ff0000");
        SceneNode window = b.Window(b.Column(bar));
        window.Properties.Set("Title", "Notes");

        using SKBitmap normal = services.Offscreen.RenderBitmap(window, 300, 100);
        SceneRect close = services.Geometry.GetTitleBar(bar).Buttons[2].Value;
        SceneRect minimize = services.Geometry.GetTitleBar(bar).Buttons[0].Value;
        bar.HoveredButton = SceneWindowButton.Close;
        using SKBitmap hovered = services.Offscreen.RenderBitmap(window, 300, 100);

        AssertColor(new SKColor(0x20, 0x20, 0x40), normal.GetPixel(150, 3));
        AssertColor(new SKColor(0x30, 0x30, 0x60), normal.GetPixel((int)(close.X + 2), (int)(close.Y + 2)));
        AssertColor(new SKColor(0xff, 0, 0), hovered.GetPixel((int)(close.X + 2), (int)(close.Y + 2)));
        AssertColor(new SKColor(0x30, 0x30, 0x60), hovered.GetPixel((int)(minimize.X + 2), (int)(minimize.Y + 2)));
    }

    [Fact]
    public void TopLevelTypeStyleRestylesEveryButton()
    {
        SceneNode first = b.Node(SceneWidgetKind.Button, "").With("Width", 80).With("Height", 40);
        SceneNode second = b.Node(SceneWidgetKind.Button, "").With("Width", 80).With("Height", 40);
        SceneNode window = b.Window(b.Row(first, second).With("Align", "Start"));
        SceneStyle style = new(string.Empty, new SceneStyleTarget { Kind = SceneWidgetKind.Button });
        style.Properties.Set("Background", "#ff00ff");
        style.Properties.Set("CornerRadius", 0);
        style.Properties.Set("BorderWidth", 0);
        SceneStyleSheet sheet = new();
        sheet.TypeStyles.Add(style);

        using SKBitmap bitmap = services.Offscreen.Render(window, 200, 100, new OffscreenOptions { Styles = sheet }).Bitmap;

        AssertColor(new SKColor(255, 0, 255), bitmap.GetPixel(1, 1));
        AssertColor(new SKColor(255, 0, 255), bitmap.GetPixel(79, 39));
        AssertColor(new SKColor(255, 0, 255), bitmap.GetPixel(81, 20));
    }

    [Fact]
    public void ThemeTypeStyleRestylesButtonsAndASwitchedThemeRestylesThemAgain()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "").With("Width", 80).With("Height", 40);
        SceneNode window = b.Window(b.Row(button).With("Align", "Start"));
        SceneStyle style = new(string.Empty, new SceneStyleTarget { Kind = SceneWidgetKind.Button });
        style.Properties.Set("Background", "#00aa00");
        style.Properties.Set("CornerRadius", 0);
        style.Properties.Set("BorderWidth", 0);
        SceneTheme green = services.Themes.Dark.Extend("Green", new Dictionary<string, object>(), [style]);

        using SKBitmap styled = services.Offscreen.RenderBitmap(window, 200, 100, 1, green);
        using SKBitmap plain = services.Offscreen.RenderBitmap(window, 200, 100, 1, services.Themes.Dark);

        AssertColor(new SKColor(0, 0xaa, 0), styled.GetPixel(40, 20));
        AssertColor(new SKColor(0x26, 0x29, 0x32), plain.GetPixel(40, 20));
    }

    [Fact]
    public void LocalTypeStyleOfTheWindowBeatsTheTopLevelOneInPixels()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "").With("Width", 80).With("Height", 40);
        SceneNode window = b.Window(b.Row(button).With("Align", "Start"));
        SceneStyle local = new(string.Empty, new SceneStyleTarget { Kind = SceneWidgetKind.Button });
        local.Properties.Set("Background", "#0000ff");
        local.Properties.Set("BorderWidth", 0);
        window.LocalStyles.Add(local);
        SceneStyle top = new(string.Empty, new SceneStyleTarget { Kind = SceneWidgetKind.Button });
        top.Properties.Set("Background", "#ff0000");
        SceneStyleSheet sheet = new();
        sheet.TypeStyles.Add(top);

        using SKBitmap bitmap = services.Offscreen.Render(window, 200, 100, new OffscreenOptions { Styles = sheet }).Bitmap;

        AssertColor(new SKColor(0, 0, 255), bitmap.GetPixel(40, 20));
    }

    private SceneNode RoundedWindow(bool shadow)
    {
        SceneNode window = b.Window(b.Box(20, 20)).With("Background", "#336699").With("CornerRadius", 16);
        window.Properties.Set("Decorated", false);
        window.Properties.Set("Transparent", true);
        if (shadow)
        {
            window.Properties.Set("Shadow", new SceneShadow { X = 0, Y = 8, Blur = 24, Spread = 0, Color = SceneColor.Parse("#000000cc") });
        }

        return window;
    }

    [Fact]
    public void TransparentUndecoratedWindowRendersRoundedCornersAndABackground()
    {
        SceneNode window = RoundedWindow(false);

        using OffscreenResult result = services.Offscreen.Render(window, 200, 120, new OffscreenOptions { WindowEffects = true });

        Assert.Equal(200, result.Bitmap.Width);
        Assert.Equal(120, result.Bitmap.Height);
        Assert.Equal(0, result.Bitmap.GetPixel(0, 0).Alpha);
        Assert.Equal(0, result.Bitmap.GetPixel(199, 119).Alpha);
        AssertColor(new SKColor(0x33, 0x66, 0x99), result.Bitmap.GetPixel(100, 60));
        Assert.Equal(255, result.Bitmap.GetPixel(100, 60).Alpha);
        Assert.Equal(255, result.Bitmap.GetPixel(100, 0).Alpha);
    }

    [Fact]
    public void ShadowEnlargesTheBitmapByItsExtentAndIsSoft()
    {
        SceneNode window = RoundedWindow(true);

        using OffscreenResult result = services.Offscreen.Render(window, 200, 120, new OffscreenOptions { WindowEffects = true });

        Assert.Equal(new SceneInsets(16, 24, 32, 24), result.ContentInsets);
        Assert.Equal(200 + 48, result.Bitmap.Width);
        Assert.Equal(120 + 48, result.Bitmap.Height);
        SKBitmap bitmap = result.Bitmap;
        Assert.Equal(0, bitmap.GetPixel(0, 0).Alpha);
        AssertColor(new SKColor(0x33, 0x66, 0x99), bitmap.GetPixel(24 + 100, 16 + 60));
        SKColor below = bitmap.GetPixel(24 + 100, 16 + 120 + 6);
        SKColor farBelow = bitmap.GetPixel(24 + 100, 16 + 120 + 26);
        Assert.InRange(below.Alpha, 20, 254);
        Assert.True(below.Red < 10 && below.Green < 10 && below.Blue < 10);
        Assert.True(farBelow.Alpha < below.Alpha);
        SKColor corner = bitmap.GetPixel(24 + 1, 16 + 1);
        Assert.True(corner.Alpha < 255);
    }

    [Fact]
    public void WithoutACompositorTheWindowStaysSquareAndOpaque()
    {
        SceneNode window = RoundedWindow(true).With("Opacity", 0.5);
        window.Properties.Set("Background", "#33669980");

        using OffscreenResult result = services.Offscreen.Render(window, 200, 120, new OffscreenOptions { WindowEffects = false });

        Assert.Equal(200, result.Bitmap.Width);
        Assert.Equal(120, result.Bitmap.Height);
        Assert.Equal(default, result.ContentInsets);
        SKColor corner = result.Bitmap.GetPixel(0, 0);
        Assert.Equal(255, corner.Alpha);
        Assert.Equal(255, result.Bitmap.GetPixel(199, 119).Alpha);
        Assert.Equal(255, result.Bitmap.GetPixel(100, 60).Alpha);
    }

    [Fact]
    public void DecoratedWindowIsSquareAndOpaqueEvenWithEffectsRequested()
    {
        SceneNode window = b.Window().With("Background", "#336699").With("CornerRadius", 16);

        using OffscreenResult result = services.Offscreen.Render(window, 100, 100, new OffscreenOptions { WindowEffects = true });

        Assert.Equal(100, result.Bitmap.Width);
        Assert.Equal(255, result.Bitmap.GetPixel(0, 0).Alpha);
        AssertColor(new SKColor(0x33, 0x66, 0x99), result.Bitmap.GetPixel(0, 0));
    }

    [Fact]
    public void WindowOpacityAndBorderAreDrawnWhenEffectsApply()
    {
        SceneNode window = RoundedWindow(false).With("Opacity", 0.5).With("BorderWidth", 4).With("BorderColor", "#ff0000");

        using OffscreenResult result = services.Offscreen.Render(window, 200, 120, new OffscreenOptions { WindowEffects = true });

        SKColor border = result.Bitmap.GetPixel(100, 1);
        Assert.InRange(border.Alpha, 120, 135);
        Assert.True(border.Red > 200);
        Assert.InRange(result.Bitmap.GetPixel(100, 60).Alpha, 120, 135);
    }

    [Fact]
    public void TitleBarInAnUndecoratedWindowRendersItsTitleAndButtonGlyphs()
    {
        SceneNode bar = b.Node(SceneWidgetKind.TitleBar);
        SceneNode window = b.Window(b.Column(bar)).With("Title", "Disk Usage");
        window.Properties.Set("Decorated", false);

        using SKBitmap bitmap = services.Offscreen.RenderBitmap(window, 300, 60);

        SceneRect close = services.Geometry.GetTitleBar(bar).Buttons[2].Value;
        HashSet<uint> glyphColors = [];
        for (int y = (int)close.Y; y < (int)close.Bottom; y++)
        {
            for (int x = (int)close.X; x < (int)close.Right; x++)
            {
                glyphColors.Add((uint)bitmap.GetPixel(x, y));
            }
        }

        Assert.True(glyphColors.Count > 3);
        HashSet<uint> titleColors = [];
        for (int x = 12; x < 100; x++)
        {
            for (int y = 8; y < 28; y++)
            {
                titleColors.Add((uint)bitmap.GetPixel(x, y));
            }
        }

        Assert.True(titleColors.Count > 3);
    }
}
