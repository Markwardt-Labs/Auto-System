namespace Markwardt.ControlScript.Tests;

public sealed class X11OutputParserTests
{
    private readonly X11OutputParser parser = new();

    private readonly string wmctrl = """
        0x01e00003  0 2218   0    0    1920 1080 gnome-shell.Gnome-shell  host Top bar
        0x04200003  0 5030   50   100  800  600  gnome-terminal-server.Gnome-terminal  host Terminal - bash
        0x03a00004 -1 0      0    0    1920 1080 N/A  N/A Desktop
        0x05000007  1 777   -20  -30   300  200  a.b  host
        """;

    [Fact]
    public void WmctrlOutputIsParsedOneWindowPerLine()
        => Assert.Equal(4, parser.ParseWindows(wmctrl).Count);

    [Fact]
    public void AWindowCarriesItsIdProcessGeometryClassAndTitle()
    {
        DesktopWindowInfo window = parser.ParseWindows(wmctrl)[1];
        Assert.Equal("0x04200003", window.Identifier);
        Assert.Equal(5030, window.ProcessId);
        Assert.Equal(50, window.X);
        Assert.Equal(100, window.Y);
        Assert.Equal(800, window.Width);
        Assert.Equal(600, window.Height);
        Assert.Equal("gnome-terminal-server.Gnome-terminal", window.ApplicationName);
        Assert.Equal("Terminal - bash", window.Title);
    }

    [Fact]
    public void NegativeCoordinatesAreKept()
    {
        DesktopWindowInfo window = parser.ParseWindows(wmctrl)[3];
        Assert.Equal(-20, window.X);
        Assert.Equal(-30, window.Y);
    }

    [Fact]
    public void ATitleMayBeEmpty()
        => Assert.Equal(string.Empty, parser.ParseWindows(wmctrl)[3].Title);

    [Fact]
    public void ATitleKeepsItsInnerSpaces()
        => Assert.Equal("My  Document   (draft)", parser.ParseWindows("0x1 0 1 0 0 10 10 a.B host My  Document   (draft)")[0].Title);

    [Theory]
    [InlineData("")]
    [InlineData("\n\n")]
    [InlineData("Cannot get client list properties. (_NET_CLIENT_LIST or _WIN_CLIENT_LIST)")]
    [InlineData("garbage")]
    public void UnrecognizedOutputGivesNoWindows(string output)
        => Assert.Empty(parser.ParseWindows(output));

    [Fact]
    public void WindowsLinesWithCarriageReturnsAreParsed()
        => Assert.Equal("T", parser.ParseWindows("0x1 0 1 0 0 10 10 a.B host T\r\n")[0].Title);

    [Fact]
    public void PropertiesAreParsedByName()
    {
        IReadOnlyDictionary<string, string> properties = parser.ParseProperties("""
            _NET_WM_STATE(ATOM) = _NET_WM_STATE_MAXIMIZED_VERT, _NET_WM_STATE_MAXIMIZED_HORZ
            WM_CLASS(STRING) = "gnome-terminal-server", "Gnome-terminal"
            _NET_WM_PID(CARDINAL) = 5030
            """);
        Assert.Equal(3, properties.Count);
        Assert.Equal("_NET_WM_STATE_MAXIMIZED_VERT, _NET_WM_STATE_MAXIMIZED_HORZ", properties["_NET_WM_STATE"]);
        Assert.Equal("\"gnome-terminal-server\", \"Gnome-terminal\"", properties["WM_CLASS"]);
        Assert.Equal("5030", properties["_NET_WM_PID"]);
    }

    [Fact]
    public void PropertiesThatAreNotFoundAreLeftOut()
    {
        IReadOnlyDictionary<string, string> properties = parser.ParseProperties("_NET_WM_STATE:  not found.\nWM_CLASS(STRING) = \"a\", \"B\"\n_NET_WM_WINDOW_TYPE(ATOM):  not found.");
        Assert.Equal(["WM_CLASS"], properties.Keys);
    }

    [Fact]
    public void AnUnknownAtomIsLeftOut()
        => Assert.Empty(parser.ParseProperties("_FOO:  no such atom on any window."));

    [Fact]
    public void ColonStylePropertiesAreParsed()
        => Assert.Equal("window id # 0x4200003", parser.ParseProperties("_NET_ACTIVE_WINDOW(WINDOW): window id # 0x4200003")["_NET_ACTIVE_WINDOW"]);

    [Fact]
    public void ContinuationLinesExtendTheValue()
    {
        IReadOnlyDictionary<string, string> properties = parser.ParseProperties("WM_COMMAND(STRING) = \"a\",\n\t\"b\"\nWM_CLASS(STRING) = \"x\", \"Y\"");
        Assert.Contains("\"b\"", properties["WM_COMMAND"]);
        Assert.Equal("\"x\", \"Y\"", properties["WM_CLASS"]);
    }

    [Fact]
    public void BlankOutputHasNoProperties()
        => Assert.Empty(parser.ParseProperties("\n\n"));

    [Theory]
    [InlineData("\"a\", \"B\"", "a|B")]
    [InlineData("A, B, C", "A|B|C")]
    [InlineData("\"a, b\", \"c\"", "a, b|c")]
    [InlineData("\"x\"", "x")]
    [InlineData("\"quote\\\"d\", \"z\"", "quote\"d|z")]
    [InlineData("", "")]
    [InlineData("A", "A")]
    public void ListsAreSplitOutsideQuotes(string value, string expected)
        => Assert.Equal(expected, string.Join('|', parser.ParseList(value)));

    [Theory]
    [InlineData("window id # 0x4200003", 0x4200003L)]
    [InlineData("window id # 0x0", null)]
    [InlineData("window id # 0x04200003", 0x4200003L)]
    [InlineData("nothing", null)]
    [InlineData("", null)]
    public void WindowIdsAreReadFromXpropValues(string value, long? expected)
        => Assert.Equal(expected, parser.ParseWindowId(value));

    [Theory]
    [InlineData("0x04200003", 0x4200003L)]
    [InlineData("0x4200003", 0x4200003L)]
    [InlineData("0X1F", 0x1FL)]
    [InlineData("12345", 12345L)]
    [InlineData(" 77 ", 77L)]
    [InlineData("0", null)]
    [InlineData("0x0", null)]
    [InlineData("0x", null)]
    [InlineData("-1", null)]
    [InlineData("--help", null)]
    [InlineData("1; rm", null)]
    [InlineData("", null)]
    [InlineData("abc", null)]
    public void IdentifiersAreValidated(string identifier, long? expected)
        => Assert.Equal(expected, parser.ParseIdentifier(identifier));

    [Fact]
    public void XrandrOutputListsConnectedDisplaysWithAGeometry()
    {
        IReadOnlyList<DesktopDisplayInfo> displays = parser.ParseDisplays("""
            Screen 0: minimum 320 x 200, current 3840 x 1080, maximum 16384 x 16384
            HDMI-1 connected primary 1920x1080+0+0 (normal left inverted right x axis y axis) 527mm x 296mm
               1920x1080     60.00*+
            DP-1 connected 1280x1024+1920+0 (normal left inverted right x axis y axis) 527mm x 296mm
            DP-2 disconnected (normal left inverted right x axis y axis)
            eDP-1 connected (normal left inverted right x axis y axis)
            """);
        Assert.Equal(2, displays.Count);
        Assert.Equal("HDMI-1", displays[0].Name);
        Assert.True(displays[0].IsPrimary);
        Assert.Equal((1920, 1080, 0, 0), (displays[0].Width, displays[0].Height, displays[0].X, displays[0].Y));
        Assert.Equal("DP-1", displays[1].Name);
        Assert.False(displays[1].IsPrimary);
        Assert.Equal((1280, 1024, 1920, 0), (displays[1].Width, displays[1].Height, displays[1].X, displays[1].Y));
    }

    [Fact]
    public void WithoutAPrimaryTheFirstDisplayIsPrimary()
    {
        IReadOnlyList<DesktopDisplayInfo> displays = parser.ParseDisplays("A connected 100x100+0+0 (x)\nB connected 200x200+100+0 (x)");
        Assert.True(displays[0].IsPrimary);
        Assert.False(displays[1].IsPrimary);
    }

    [Fact]
    public void DisplaysMayHaveNegativeOrigins()
    {
        DesktopDisplayInfo display = parser.ParseDisplays("L connected 100x100+-1920+-10 (x)")[0];
        Assert.Equal(-1920, display.X);
        Assert.Equal(-10, display.Y);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Can't open display")]
    [InlineData("DP-2 disconnected (normal)")]
    public void NoDisplaysAreFoundInUnrelatedOutput(string output)
        => Assert.Empty(parser.ParseDisplays(output));

    [Fact]
    public void XwininfoRootGivesTheScreenSize()
    {
        DesktopDisplayInfo? root = parser.ParseRootWindow("xwininfo: Window id: 0x2a5 (the root window) (has no name)\n\n  Absolute upper-left X:  0\n  Width: 1280\n  Height: 800\n  Depth: 24");
        Assert.NotNull(root);
        Assert.Equal((1280, 800), (root.Width, root.Height));
        Assert.True(root.IsPrimary);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Width: 100")]
    [InlineData("Height: 100")]
    [InlineData("Width: x\nHeight: y")]
    public void IncompleteXwininfoOutputGivesNothing(string output)
        => Assert.Null(parser.ParseRootWindow(output));

    [Fact]
    public void MouseLocationIsParsed()
        => Assert.Equal(new DesktopPoint(123, 456), parser.ParsePointer("X=123\nY=456\nSCREEN=0\nWINDOW=1234"));

    [Fact]
    public void MouseLocationMayBeNegative()
        => Assert.Equal(new DesktopPoint(-5, 7), parser.ParsePointer("X=-5\nY=7\n"));

    [Theory]
    [InlineData("")]
    [InlineData("X=1")]
    [InlineData("Y=1")]
    [InlineData("X=a\nY=b")]
    public void IncompleteMouseLocationGivesNothing(string output)
        => Assert.Null(parser.ParsePointer(output));
}
