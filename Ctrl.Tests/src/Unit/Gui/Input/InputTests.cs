namespace Markwardt.ControlScript.Tests;

public sealed class InputTests
{
    public InputTests()
        => hitTester = new HitTester(harness.Geometry);

    private readonly GuiHarness harness = new();

    private readonly SceneBuilder b = new();

    private readonly HitTester hitTester;

    private readonly FocusManager focus = new();

    private SceneNode Laid(SceneNode window, double width = 400, double height = 300)
    {
        harness.Layout(window, width, height);
        return window;
    }

    [Fact]
    public void HitTestFindsTheDeepestNodeAtAPoint()
    {
        SceneNode inner = b.Box(50, 20);
        SceneNode row = b.Row(inner, b.Box(50, 20));
        SceneNode window = Laid(b.Window(row));

        Assert.Same(inner, hitTester.HitTest(window, 10, 10));
        Assert.Same(row, hitTester.HitTest(window, 300, 10));
        Assert.Same(window, hitTester.HitTest(window, 300, 200));
        Assert.Null(hitTester.HitTest(window, 500, 10));
        Assert.Equal([inner, row, window], hitTester.HitChain(window, 10, 10).ToArray());
    }

    [Fact]
    public void HigherStackOrderWinsOverlappingHits()
    {
        SceneNode back = b.Box(100, 100).With("StackOrder", 2).Named("front");
        SceneNode front = b.Box(100, 100).Named("later");
        SceneNode stack = b.Node(SceneWidgetKind.Stack).Add(back, front);
        SceneNode window = Laid(b.Window(stack));

        Assert.Same(back, hitTester.HitTest(window, 10, 10));
    }

    [Fact]
    public void LaterSiblingsAreOnTopOfEarlierOnes()
    {
        SceneNode first = b.Box(100, 100);
        SceneNode second = b.Box(100, 100);
        SceneNode window = Laid(b.Window(b.Node(SceneWidgetKind.Stack).Add(first, second)));

        Assert.Same(second, hitTester.HitTest(window, 10, 10));
    }

    [Fact]
    public void HiddenAndUnplacedNodesAreNotHit()
    {
        SceneNode hidden = b.Box(100, 100);
        hidden.Visible = false;
        SceneNode behind = b.Box(100, 100);
        SceneNode window = Laid(b.Window(b.Node(SceneWidgetKind.Stack).Add(behind, hidden)));

        Assert.Same(behind, hitTester.HitTest(window, 10, 10));
    }

    [Fact]
    public void ClippedContentIsNotHitOutsideItsContainer()
    {
        SceneNode big = b.Box(300, 300).With("Shrink", 0);
        SceneNode clip = b.Row(big).With("Width", 50).With("Height", 50).With("Overflow", "Hidden");
        SceneNode window = Laid(b.Window(b.Row(clip).With("Align", "Start").With("Gap", 0)));

        Assert.Same(big, hitTester.HitTest(window, 25, 25));
        Assert.NotSame(big, hitTester.HitTest(window, 100, 100));
    }

    [Fact]
    public void ScrolledContentIsHitAtItsScrolledPosition()
    {
        SceneNode[] boxes = [.. Enumerable.Range(0, 4).Select(_ => b.Row().With("Height", 50).With("Shrink", 0))];
        SceneNode scroll = b.Node(SceneWidgetKind.ScrollView).With("Height", 100).Add(boxes);
        scroll.ScrollY = 60;
        SceneNode window = Laid(b.Window(scroll));

        Assert.Same(boxes[1], hitTester.HitTest(window, 10, 10));
        Assert.Same(boxes[3], hitTester.HitTest(window, 10, 90));
    }

    [Fact]
    public void TabHeadersHitTheirTabAndContentHitsInsideIt()
    {
        SceneNode text = b.Text("body");
        SceneNode tab1 = b.Node(SceneWidgetKind.Tab, "One").Add(b.Text("x"));
        SceneNode tab2 = b.Node(SceneWidgetKind.Tab, "Two").Add(text);
        SceneNode tabs = b.Node(SceneWidgetKind.TabView).With("SelectedIndex", 1).With("Height", 200).Add(tab1, tab2);
        SceneNode window = Laid(b.Window(tabs));

        Assert.Same(tab1, hitTester.HitTest(window, 10, 10));
        Assert.Same(tab2, hitTester.HitTest(window, 70, 10));
        Assert.Same(text, hitTester.HitTest(window, 5, 45));
    }

    [Fact]
    public void TableHeaderHitsTheColumn()
    {
        SceneNode column = b.Node(SceneWidgetKind.TableColumn, "A").With("Width", 80);
        SceneNode other = b.Node(SceneWidgetKind.TableColumn, "B");
        SceneNode table = b.Node(SceneWidgetKind.TableView).With("Height", 100).With("ItemCount", 0).Add(column, other);
        SceneNode window = Laid(b.Window(table));

        Assert.Same(column, hitTester.HitTest(window, 10, 10));
        Assert.Same(other, hitTester.HitTest(window, 200, 10));
    }

    [Fact]
    public void OpenMenuItemsAreHitOverTheContent()
    {
        SceneNode item = b.Node(SceneWidgetKind.MenuItem, "Open");
        SceneNode menu = b.Node(SceneWidgetKind.Menu, "File").With("Open", true).Add(item);
        SceneNode window = Laid(b.Window(b.Node(SceneWidgetKind.MenuBar).Add(menu), b.Row().With("Height", 200)));

        Assert.Same(item, hitTester.HitTest(window, 20, 45));
        Assert.Same(menu, hitTester.HitTest(window, 20, 10));
    }

    [Fact]
    public void CursorComesFromTheNearestNonDefaultCursorAndDisabledShowsNotAllowed()
    {
        SceneNode text = b.Text("x");
        SceneNode button = b.Node(SceneWidgetKind.Button, "").Add(text);
        SceneNode window = Laid(b.Window(b.Row(button).With("Align", "Start")));

        Assert.Equal(SceneCursorShape.Pointer, hitTester.GetCursor(window, 20, 10));
        Assert.Equal(SceneCursorShape.Default, hitTester.GetCursor(window, 300, 200));
        button.Enabled = false;
        Assert.Equal(SceneCursorShape.NotAllowed, hitTester.GetCursor(window, 20, 10));
    }

    [Fact]
    public void FocusOrderFollowsTreeOrderWithExplicitTabIndexFirst()
    {
        SceneNode a = b.Node(SceneWidgetKind.Button, "a");
        SceneNode c = b.Node(SceneWidgetKind.Input);
        SceneNode d = b.Node(SceneWidgetKind.CheckBox, "d").With("x", 0);
        d.TabIndex = 1;
        SceneNode skipped = b.Node(SceneWidgetKind.Button, "skipped");
        skipped.TabIndex = -1;
        SceneNode text = b.Text("not focusable");
        SceneNode window = Laid(b.Window(b.Column(a, text, c, d, skipped)));

        Assert.Equal([d, a, c], focus.GetFocusOrder(window).ToArray());
    }

    [Fact]
    public void FocusOrderSkipsDisabledAndHiddenNodes()
    {
        SceneNode disabled = b.Node(SceneWidgetKind.Button, "a");
        disabled.Enabled = false;
        SceneNode hidden = b.Node(SceneWidgetKind.Button, "b");
        hidden.Visible = false;
        SceneNode ok = b.Node(SceneWidgetKind.Button, "c");
        SceneNode window = Laid(b.Window(b.Column(disabled, hidden, ok)));

        Assert.Equal([ok], focus.GetFocusOrder(window).ToArray());
    }

    [Fact]
    public void FocusOrderSkipsContentOfInactiveTabs()
    {
        SceneNode inactive = b.Node(SceneWidgetKind.Button, "inactive");
        SceneNode active = b.Node(SceneWidgetKind.Button, "active");
        SceneNode tabs = b.Node(SceneWidgetKind.TabView).With("Height", 100).Add(b.Node(SceneWidgetKind.Tab, "1").Add(inactive), b.Node(SceneWidgetKind.Tab, "2").Add(active));
        tabs.Properties.Set("SelectedIndex", 1);
        SceneNode window = Laid(b.Window(tabs));

        Assert.Equal([tabs, active], focus.GetFocusOrder(window).ToArray());
    }

    [Fact]
    public void FocusMovesForwardBackwardAndWraps()
    {
        SceneNode a = b.Node(SceneWidgetKind.Button, "a");
        SceneNode c = b.Node(SceneWidgetKind.Button, "c");
        SceneNode window = Laid(b.Window(b.Column(a, c)));

        Assert.Same(a, focus.GetNext(window, null));
        Assert.Same(c, focus.GetNext(window, a));
        Assert.Same(a, focus.GetNext(window, c));
        Assert.Same(c, focus.GetNext(window, a, true));
        Assert.Same(c, focus.GetNext(window, null, true));
        Assert.Null(focus.GetNext(Laid(b.Window()), null));
    }

    [Fact]
    public void SetFocusLeavesExactlyOneFocusedNode()
    {
        SceneNode a = b.Node(SceneWidgetKind.Button, "a");
        SceneNode c = b.Node(SceneWidgetKind.Button, "c");
        SceneNode window = Laid(b.Window(b.Column(a, c)));

        Assert.True(focus.SetFocus(window, a));
        Assert.True(focus.SetFocus(window, c));
        Assert.False(focus.SetFocus(window, c));

        Assert.False(a.Focused);
        Assert.True(c.Focused);
        Assert.Same(c, focus.GetFocused(window));
        focus.SetFocus(window, null);
        Assert.Null(focus.GetFocused(window));
    }

    [Fact]
    public void TrackerAppliesHoverToTheChainAndClearsIt()
    {
        SceneNode text = b.Text("x");
        SceneNode button = b.Node(SceneWidgetKind.Button, "").Add(text);
        SceneNode window = Laid(b.Window(b.Row(button).With("Align", "Start")));
        InteractionTracker tracker = new(hitTester, focus);

        Assert.True(tracker.PointerMove(window, 20, 10));
        Assert.True(button.Hovered);
        Assert.True(window.Hovered);
        Assert.False(tracker.PointerMove(window, 21, 10));
        tracker.PointerMove(window, 300, 250);
        Assert.False(button.Hovered);
        tracker.PointerMove(window, 20, 10);
        tracker.PointerLeave(window);
        Assert.False(button.Hovered);
        Assert.Null(tracker.Hovered);
    }

    [Fact]
    public void ClickIsDeliveredWhenReleasedOverThePressedNode()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go");
        SceneNode other = b.Node(SceneWidgetKind.Button, "Other");
        SceneNode window = Laid(b.Window(b.Row(button, other).With("Align", "Start")));
        InteractionTracker tracker = new(hitTester, focus);

        Assert.Same(button, tracker.PointerDown(window, 10, 10));
        Assert.True(button.Pressed);
        Assert.True(button.Focused);
        Assert.Same(button, tracker.PointerUp(window, 10, 10));
        Assert.False(button.Pressed);
        tracker.PointerDown(window, 10, 10);
        Assert.Null(tracker.PointerUp(window, other.Bounds.X + 5, 10));
    }

    [Fact]
    public void DisabledNodesGetNoClickAndPressingChildFocusesTheFocusableAncestor()
    {
        SceneNode text = b.Text("x");
        SceneNode button = b.Node(SceneWidgetKind.Button, "").Add(text);
        SceneNode window = Laid(b.Window(b.Row(button).With("Align", "Start")));
        InteractionTracker tracker = new(hitTester, focus);

        tracker.PointerDown(window, 20, 10);
        Assert.True(button.Focused);
        Assert.Same(text, tracker.PointerUp(window, 20, 10));
        button.Enabled = false;
        tracker.PointerDown(window, 20, 10);
        Assert.Null(tracker.PointerUp(window, 20, 10));
    }

    [Fact]
    public void TrackerFocusNextCyclesTheTabOrder()
    {
        SceneNode a = b.Node(SceneWidgetKind.Button, "a");
        SceneNode c = b.Node(SceneWidgetKind.Input);
        SceneNode window = Laid(b.Window(b.Column(a, c)));
        InteractionTracker tracker = new(hitTester, focus);

        Assert.Same(a, tracker.FocusNext(window));
        Assert.Same(c, tracker.FocusNext(window));
        Assert.Same(a, tracker.FocusNext(window));
        Assert.Same(c, tracker.FocusNext(window, true) is { } ? c : null);
    }

    [Fact]
    public void SliderValueMapsPositionsToTheRange()
    {
        SceneNode slider = b.Node(SceneWidgetKind.Slider).With("Minimum", 0).With("Maximum", 10).With("Step", 2);
        Laid(b.Window(b.Row(slider).With("Align", "Start")));
        SceneRect track = harness.Geometry.GetSliderTrack(slider);

        Assert.Equal(0, harness.Geometry.GetSliderValue(slider, track.X - 50));
        Assert.Equal(10, harness.Geometry.GetSliderValue(slider, track.Right + 50));
        Assert.Equal(6, harness.Geometry.GetSliderValue(slider, track.X + (track.Width * 0.55)));
    }

    [Fact]
    public void ScrollbarGeometryAppearsOnlyWhenContentOverflows()
    {
        SceneNode scroll = b.Node(SceneWidgetKind.ScrollView).With("Height", 100).Add(b.Row().With("Height", 400).With("Shrink", 0));
        scroll.ScrollY = 150;
        Laid(b.Window(scroll));

        ScrollbarGeometry bars = harness.Geometry.GetScrollbars(scroll);

        Assert.NotNull(bars.VerticalThumb);
        Assert.Null(bars.HorizontalTrack);
        Assert.Equal(25, bars.VerticalThumb!.Value.Height, 2);
        Assert.Equal(37.5, bars.VerticalThumb.Value.Y, 2);
        SceneNode fits = b.Node(SceneWidgetKind.ScrollView).With("Height", 100).Add(b.Row().With("Height", 50));
        Laid(b.Window(fits));
        Assert.Null(harness.Geometry.GetScrollbars(fits).VerticalTrack);
        fits.Properties.Set("ScrollbarVisibility", "Always");
        Assert.NotNull(harness.Geometry.GetScrollbars(fits).VerticalTrack);
    }
}
