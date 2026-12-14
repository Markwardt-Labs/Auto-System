namespace Markwardt.ControlScript;

/// <summary>
/// Connects one platform window to one scene: feeds window events to the interaction tracker and focus manager, applies the built-in behavior of widgets (slider, scroll bar and splitter dragging, scrolling, text editing, check boxes, tabs, tab order), reports high-level UI events to an <see cref="IWindowObserver" />, and re-styles, lays out, paints and presents the scene when something changed. Time comes from the platform clock, so a virtual clock drives caret blink and tooltips in tests.
/// </summary>
internal interface IWindowController : IDisposable
{
    /// <summary>
    /// Gets the window the controller drives.
    /// </summary>
    IPlatformWindow Window { get; }

    /// <summary>
    /// Gets the scene root, normally a window node.
    /// </summary>
    SceneNode Root { get; }

    /// <summary>
    /// Gets the innermost node under the pointer, or null.
    /// </summary>
    SceneNode? Hovered { get; }

    /// <summary>
    /// Gets the node with keyboard focus, or null.
    /// </summary>
    SceneNode? Focused { get; }

    /// <summary>
    /// Gets the node whose tooltip is showing, or null.
    /// </summary>
    SceneNode? TooltipNode { get; }

    /// <summary>
    /// Gets a value indicating whether the caret of the focused text widget is in the visible phase of its blink. The controller also stores it in the node's <c>CaretVisible</c> property.
    /// </summary>
    bool CaretVisible { get; }

    /// <summary>
    /// Gets a value indicating whether the window was closed through this controller or by the platform.
    /// </summary>
    bool IsClosed { get; }

    /// <summary>
    /// Gets or sets the theme used to style and paint the scene.
    /// </summary>
    SceneTheme Theme { get; set; }

    /// <summary>
    /// Gets or sets the top-level style sheet applied to the scene, or null.
    /// </summary>
    SceneStyleSheet? Styles { get; set; }

    /// <summary>
    /// Gets or sets how long the pointer must rest on a node with a tooltip before it shows.
    /// </summary>
    double TooltipDelayMilliseconds { get; set; }

    /// <summary>
    /// Gets or sets the duration of each phase of the caret blink.
    /// </summary>
    double CaretBlinkMilliseconds { get; set; }

    /// <summary>
    /// Gets or sets the scroll distance of one wheel notch in logical pixels.
    /// </summary>
    double WheelStepPixels { get; set; }

    /// <summary>
    /// Tells the controller that the scene changed from outside, so the next <see cref="Render" /> styles, lays out and paints again.
    /// </summary>
    void Invalidate();

    /// <summary>
    /// Moves keyboard focus to a node, or clears it, reporting the change to the observer.
    /// </summary>
    /// <param name="node">The node, or null.</param>
    void Focus(SceneNode? node);

    /// <summary>
    /// Styles and lays out the scene when needed, then paints and presents it when something changed.
    /// </summary>
    /// <returns>True when a frame was presented.</returns>
    bool Render();

    /// <summary>
    /// Advances time-driven state (caret blink, tooltip delay, animations) from the platform clock and renders.
    /// </summary>
    /// <returns>True when a frame was presented.</returns>
    bool Tick();

    /// <summary>
    /// Asks the observer whether the window may close and closes it unless the request is cancelled or deferred.
    /// </summary>
    void RequestClose();

    /// <summary>
    /// Closes the window without asking.
    /// </summary>
    void Close();

    /// <summary>
    /// Creates controllers.
    /// </summary>
    interface IFactory
    {
        /// <summary>
        /// Creates a controller and starts listening to the window.
        /// </summary>
        /// <param name="platform">The platform, for the clipboard and the clock.</param>
        /// <param name="window">The window.</param>
        /// <param name="root">The scene root.</param>
        /// <param name="observer">The receiver of UI events.</param>
        /// <returns>The controller.</returns>
        IWindowController Create(IPlatform platform, IPlatformWindow window, SceneNode root, IWindowObserver observer);
    }

    /// <summary>
    /// Creates controllers from the GUI foundation services.
    /// </summary>
    /// <param name="services">The services.</param>
    sealed class Factory(GuiServices services) : IFactory
    {
        /// <inheritdoc />
        public IWindowController Create(IPlatform platform, IPlatformWindow window, SceneNode root, IWindowObserver observer)
            => new WindowController(platform, window, root, observer, services.StyleResolver, services.LayoutEngine, services.Renderer, services.HitTester, services.Focus, new InteractionTracker(services.HitTester, services.Focus), services.Geometry, new TextEditor(services.Measurer), services.Metrics, services.ThemeManager.Active);
    }
}

/// <inheritdoc />
internal sealed class WindowController : IWindowController, IWindowHitTest
{
    /// <summary>
    /// Initializes the controller and starts listening to the window.
    /// </summary>
    /// <param name="platform">The platform, for the clipboard and the clock.</param>
    /// <param name="window">The window.</param>
    /// <param name="root">The scene root.</param>
    /// <param name="observer">The receiver of UI events.</param>
    /// <param name="resolver">The style resolver.</param>
    /// <param name="layout">The layout engine.</param>
    /// <param name="renderer">The scene renderer.</param>
    /// <param name="hitTester">The hit tester.</param>
    /// <param name="focus">The focus manager.</param>
    /// <param name="tracker">The interaction tracker, which holds per-window state.</param>
    /// <param name="geometry">The widget geometry.</param>
    /// <param name="editor">The text editor.</param>
    /// <param name="metrics">The widget metrics.</param>
    /// <param name="theme">The theme.</param>
    public WindowController(IPlatform platform, IPlatformWindow window, SceneNode root, IWindowObserver observer, IStyleResolver resolver, ILayoutEngine layout, ISceneRenderer renderer, IHitTester hitTester, IFocusManager focus, IInteractionTracker tracker, IWidgetGeometry geometry, ITextEditor editor, SceneMetrics metrics, SceneTheme theme)
    {
        this.platform = platform;
        Window = window;
        Root = root;
        this.observer = observer;
        this.resolver = resolver;
        this.layout = layout;
        this.renderer = renderer;
        this.hitTester = hitTester;
        this.focus = focus;
        this.tracker = tracker;
        this.geometry = geometry;
        this.editor = editor;
        this.metrics = metrics;
        Theme = theme;
        blinkStart = platform.NowMilliseconds;
        lastAnimationPaint = blinkStart;
        window.EventReceived += Handle;
        if (!window.Decorated)
        {
            window.SetHitTest(this);
        }
    }

    private readonly IPlatform platform;

    private readonly IWindowObserver observer;

    private readonly IStyleResolver resolver;

    private readonly ILayoutEngine layout;

    private readonly ISceneRenderer renderer;

    private readonly IHitTester hitTester;

    private readonly IFocusManager focus;

    private readonly IInteractionTracker tracker;

    private readonly IWidgetGeometry geometry;

    private readonly ITextEditor editor;

    private readonly SceneMetrics metrics;

    private bool needsLayout = true;

    private bool needsPaint = true;

    private bool laidOut;

    private int layoutWidth;

    private int layoutHeight;

    private double pointerX;

    private double pointerY;

    private WindowDragKind drag;

    private SceneNode? dragNode;

    private double dragGrab;

    private double dragStartX;

    private double dragStartY;

    private SceneCursorShape cursor;

    private SceneWindowButton? pressedTitleButton;

    private double blinkStart;

    private ModifierKey heldModifiers;

    private SceneNode? tooltipCandidate;

    private double hoverSince;

    private double lastAnimationPaint;

    /// <inheritdoc />
    public IPlatformWindow Window { get; }

    /// <inheritdoc />
    public SceneNode Root { get; }

    /// <inheritdoc />
    public SceneNode? Hovered => tracker.Hovered;

    /// <inheritdoc />
    public SceneNode? Focused => focus.GetFocused(Root);

    /// <inheritdoc />
    public SceneNode? TooltipNode { get; private set; }

    /// <inheritdoc />
    public bool CaretVisible { get; private set; } = true;

    /// <inheritdoc />
    public bool IsClosed { get; private set; }

    /// <inheritdoc />
    public SceneTheme Theme { get; set; }

    /// <inheritdoc />
    public SceneStyleSheet? Styles { get; set; }

    /// <inheritdoc />
    public double TooltipDelayMilliseconds { get; set; } = 500;

    /// <inheritdoc />
    public double CaretBlinkMilliseconds { get; set; } = 530;

    /// <inheritdoc />
    public double WheelStepPixels { get; set; } = 48;

    /// <inheritdoc />
    public void Invalidate()
    {
        needsLayout = true;
        needsPaint = true;
    }

    /// <inheritdoc />
    public void Focus(SceneNode? node)
    {
        EnsureLayout();

        // What is typed must not go to a node nobody can see, such as one on a tab that is not selected.
        if (node is not null && !node.IsReachable)
        {
            return;
        }

        SceneNode? before = Focused;
        focus.SetFocus(Root, node);
        NotifyFocus(before);
    }

    /// <inheritdoc />
    public bool Render()
    {
        if (IsClosed || Window.IsClosed)
        {
            return false;
        }

        EnsureLayout();
        if (!needsPaint && !Window.NeedsRedraw)
        {
            return false;
        }

        double now = platform.NowMilliseconds;
        double scale = Window.Scale;
        int pixelWidth = Math.Max(1, (int)Math.Round(layoutWidth * scale));
        int pixelHeight = Math.Max(1, (int)Math.Round(layoutHeight * scale));
        using SKBitmap bitmap = new(new SKImageInfo(pixelWidth, pixelHeight, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (SKCanvas canvas = new(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            canvas.Scale((float)scale);
            renderer.Render(Root, canvas, Theme, now);
            PaintTooltip(canvas);
        }

        Window.Present(bitmap);
        needsPaint = false;
        lastAnimationPaint = now;
        return true;
    }

    /// <inheritdoc />
    public bool Tick()
    {
        if (IsClosed || Window.IsClosed)
        {
            return false;
        }

        double now = platform.NowMilliseconds;
        TickCaret(now);
        TickTooltip(now);
        TickAnimation(now);
        return Render();
    }

    /// <inheritdoc />
    public void RequestClose()
    {
        if (IsClosed)
        {
            return;
        }

        WindowCloseRequest request = new();
        observer.CloseRequested(request);
        if (!request.IsCancelled && !request.IsDeferred)
        {
            Close();
        }
    }

    /// <inheritdoc />
    public void Close()
    {
        if (IsClosed)
        {
            return;
        }

        IsClosed = true;
        Window.EventReceived -= Handle;
        Window.Close();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (!IsClosed)
        {
            Window.EventReceived -= Handle;
            IsClosed = true;
        }
    }

    /// <inheritdoc />
    WindowHitArea IWindowHitTest.HitTest(double x, double y)
    {
        if (Window.Decorated || !laidOut)
        {
            return WindowHitArea.Normal;
        }

        SceneWindowHit hit = hitTester.HitWindow(Root, x, y);
        return hit.Kind switch
        {
            SceneWindowHitKind.Drag => WindowHitArea.Draggable,
            SceneWindowHitKind.Resize when Window.Resizable && !Window.IsMaximized => ResizeArea(hit.Edge),
            _ => WindowHitArea.Normal,
        };
    }

    private void Handle(WindowEvent windowEvent)
    {
        switch (windowEvent)
        {
            case PointerMoveEvent move:
                OnPointerMove(move);
                break;
            case PointerButtonEvent button when button.Pressed:
                OnPointerDown(button);
                break;
            case PointerButtonEvent button:
                OnPointerUp(button);
                break;
            case PointerLeaveEvent:
                OnPointerLeave();
                break;
            case WheelEvent wheel:
                OnWheel(wheel);
                break;
            case KeyEvent key:
                OnKey(key);
                break;
            case TextInputEvent text:
                OnText(text);
                break;
            case TextEditingEvent composition:
                OnComposition(composition);
                break;
            case ResizeEvent resize:
                Invalidate();
                observer.Resized(resize.Width, resize.Height);
                break;
            case FocusEvent focusEvent:
                OnWindowFocus(focusEvent);
                break;
            case CloseRequestEvent:
                RequestClose();
                break;
            case FileDropEvent drop:
                observer.FilesDropped(drop.Paths, drop.X, drop.Y);
                break;
            case ScaleChangedEvent scale:
                Invalidate();
                observer.ScaleChanged(scale.Scale);
                break;
            case ExposeEvent:
                needsPaint = true;
                break;
        }
    }

    private void EnsureLayout()
    {
        int width = Math.Max(1, Window.Width);
        int height = Math.Max(1, Window.Height);
        if (laidOut && !needsLayout && !Root.IsDirty && width == layoutWidth && height == layoutHeight)
        {
            return;
        }

        resolver.Resolve(Root, Theme, Styles);
        layout.Layout(Root, width, height);
        layoutWidth = width;
        layoutHeight = height;
        laidOut = true;
        needsLayout = false;
        needsPaint = true;
    }

    private void MarkStateChanged()
    {
        needsLayout = true;
        needsPaint = true;
    }

    private UiPointerArgs Args(SceneNode node, double x, double y, MouseButton button, int clickCount, ModifierKey modifiers)
        => new() { X = x - node.Bounds.X, Y = y - node.Bounds.Y, WindowX = x, WindowY = y, Button = button, ClickCount = clickCount, Modifiers = modifiers };

    private List<SceneNode> Chain(SceneNode? node)
    {
        List<SceneNode> chain = [];
        for (SceneNode? current = node; current is not null; current = current.Parent)
        {
            chain.Add(current);
        }

        return chain;
    }

    private bool IsInteractive(SceneNode node)
        => Chain(node).All(candidate => candidate.Enabled);

    private WindowHitArea ResizeArea(SceneResizeEdge? edge)
        => edge switch
        {
            SceneResizeEdge.North => WindowHitArea.ResizeTop,
            SceneResizeEdge.South => WindowHitArea.ResizeBottom,
            SceneResizeEdge.East => WindowHitArea.ResizeRight,
            SceneResizeEdge.West => WindowHitArea.ResizeLeft,
            SceneResizeEdge.NorthEast => WindowHitArea.ResizeTopRight,
            SceneResizeEdge.NorthWest => WindowHitArea.ResizeTopLeft,
            SceneResizeEdge.SouthEast => WindowHitArea.ResizeBottomRight,
            SceneResizeEdge.SouthWest => WindowHitArea.ResizeBottomLeft,
            _ => WindowHitArea.Normal,
        };

    private SceneNode? TitleBarOf(SceneNode? node)
    {
        for (SceneNode? current = node; current is not null; current = current.Parent)
        {
            if (current.Kind == SceneWidgetKind.TitleBar)
            {
                return current;
            }
        }

        return null;
    }

    private void PressWindowButton(SceneWindowButton button)
    {
        if (observer.WindowButtonPressed(button))
        {
            return;
        }

        switch (button)
        {
            case SceneWindowButton.Minimize:
                Window.Minimize();
                break;
            case SceneWindowButton.Maximize when Window.IsMaximized:
                Window.Restore();
                break;
            case SceneWindowButton.Maximize:
                Window.Maximize();
                break;
            case SceneWindowButton.Close:
                RequestClose();
                break;
        }
    }

    private void OnPointerMove(PointerMoveEvent move)
    {
        EnsureLayout();
        pointerX = move.X;
        pointerY = move.Y;
        List<SceneNode> before = Chain(tracker.Hovered);
        if (tracker.PointerMove(Root, move.X, move.Y))
        {
            List<SceneNode> after = Chain(tracker.Hovered);
            foreach (SceneNode node in before.Where(node => !after.Contains(node)))
            {
                observer.PointerLeave(node, Args(node, move.X, move.Y, MouseButton.Left, 0, move.Modifiers));
            }

            foreach (SceneNode node in Enumerable.Reverse(after).Where(node => !before.Contains(node)))
            {
                observer.PointerEnter(node, Args(node, move.X, move.Y, MouseButton.Left, 0, move.Modifiers));
            }

            MarkStateChanged();
            HideTooltip();
            hoverSince = platform.NowMilliseconds;
        }

        if (drag != WindowDragKind.None)
        {
            ContinueDrag(move.X, move.Y);
        }
        else if (tracker.Hovered is { } hovered)
        {
            observer.PointerMove(hovered, Args(hovered, move.X, move.Y, MouseButton.Left, 0, move.Modifiers));
        }

        UpdateCursor(move.X, move.Y);
    }

    private void OnPointerLeave()
    {
        EnsureLayout();
        List<SceneNode> before = Chain(tracker.Hovered);
        tracker.PointerLeave(Root);
        foreach (SceneNode node in before)
        {
            observer.PointerLeave(node, Args(node, pointerX, pointerY, MouseButton.Left, 0, ModifierKey.None));
        }

        HideTooltip();
        MarkStateChanged();
    }

    private void OnPointerDown(PointerButtonEvent button)
    {
        EnsureLayout();
        pointerX = button.X;
        pointerY = button.Y;
        SceneNode? before = Focused;
        SceneNode? node = tracker.PointerDown(Root, button.X, button.Y);
        NotifyFocus(before);
        HideTooltip();
        MarkStateChanged();
        if (node is null)
        {
            return;
        }

        pressedTitleButton = button.Button == MouseButton.Left ? TitleBarOf(node) is { } bar ? hitTester.HitTitleButton(bar, button.X, button.Y) : null : null;
        observer.Press(node, Args(node, button.X, button.Y, button.Button, button.ClickCount, button.Modifiers));
        if (button.Button == MouseButton.Left)
        {
            BeginDrag(node, button);
        }
    }

    private void OnPointerUp(PointerButtonEvent button)
    {
        EnsureLayout();
        SceneNode? pressed = tracker.Pressed;
        WindowDragKind ended = drag;
        drag = WindowDragKind.None;
        dragNode = null;
        SceneNode? clicked = tracker.PointerUp(Root, button.X, button.Y);
        MarkStateChanged();
        if (pressed is not null)
        {
            observer.Release(pressed, Args(pressed, button.X, button.Y, button.Button, button.ClickCount, button.Modifiers));
        }

        if (clicked is null || ended is WindowDragKind.Slider or WindowDragKind.ScrollVertical or WindowDragKind.ScrollHorizontal or WindowDragKind.Splitter)
        {
            return;
        }

        UiPointerArgs args = Args(clicked, button.X, button.Y, button.Button, button.ClickCount, button.Modifiers);
        SceneWindowButton? windowButton = pressedTitleButton;
        pressedTitleButton = null;
        if (button.Button == MouseButton.Left && windowButton is { } titleButton && TitleBarOf(clicked) is { } titleBar && hitTester.HitTitleButton(titleBar, button.X, button.Y) == titleButton)
        {
            PressWindowButton(titleButton);
            return;
        }

        switch (button.Button)
        {
            case MouseButton.Left:
                ToggleCheckable(clicked);
                observer.Click(clicked, args);
                if (button.ClickCount == 2)
                {
                    observer.DoubleClick(clicked, args);
                }

                break;
            case MouseButton.Right:
                observer.RightClick(clicked, args);
                break;
        }
    }

    private void BeginDrag(SceneNode node, PointerButtonEvent button)
    {
        List<SceneNode> chain = Chain(node);
        foreach (SceneNode candidate in chain.Where(candidate => candidate.Kind is SceneWidgetKind.ScrollView or SceneWidgetKind.ListView or SceneWidgetKind.TableView))
        {
            if (TryBeginScrollbarDrag(candidate, button.X, button.Y))
            {
                return;
            }
        }

        if (!IsInteractive(node))
        {
            return;
        }

        foreach (SceneNode candidate in chain)
        {
            switch (candidate.Kind)
            {
                case SceneWidgetKind.Slider:
                    StartDrag(WindowDragKind.Slider, candidate, 0);
                    ApplySlider(candidate, button.X);
                    return;
                case SceneWidgetKind.Splitter when candidate == node:
                    StartDrag(WindowDragKind.Splitter, candidate, 0);
                    ApplySplitter(candidate, button.X, button.Y);
                    return;
                case SceneWidgetKind.Input or SceneWidgetKind.TextArea:
                    StartDrag(WindowDragKind.Text, candidate, 0);
                    editor.PlaceCaret(candidate, button.X, button.Y, button.Modifiers.HasFlag(ModifierKey.Shift), button.ClickCount);
                    ResetBlink();
                    UpdateImeArea(candidate);
                    MarkStateChanged();
                    return;
                case SceneWidgetKind.Tab when candidate == node:
                    SelectTab(candidate);
                    return;
            }
        }
    }

    private void StartDrag(WindowDragKind kind, SceneNode node, double grab)
    {
        drag = kind;
        dragNode = node;
        dragGrab = grab;
        dragStartX = pointerX;
        dragStartY = pointerY;
    }

    private bool TryBeginScrollbarDrag(SceneNode container, double x, double y)
    {
        ScrollbarGeometry bars = geometry.GetScrollbars(container);
        double localX = x - container.Bounds.X;
        double localY = y - container.Bounds.Y;
        if (bars.VerticalTrack is { } verticalTrack && bars.VerticalThumb is { } verticalThumb && verticalTrack.Contains(localX, localY))
        {
            bool onThumb = verticalThumb.Contains(localX, localY);
            StartDrag(WindowDragKind.ScrollVertical, container, onThumb ? localY - verticalThumb.Y : verticalThumb.Height / 2);
            if (!onThumb)
            {
                ContinueDrag(x, y);
            }

            return true;
        }

        if (bars.HorizontalTrack is { } horizontalTrack && bars.HorizontalThumb is { } horizontalThumb && horizontalTrack.Contains(localX, localY))
        {
            bool onThumb = horizontalThumb.Contains(localX, localY);
            StartDrag(WindowDragKind.ScrollHorizontal, container, onThumb ? localX - horizontalThumb.X : horizontalThumb.Width / 2);
            if (!onThumb)
            {
                ContinueDrag(x, y);
            }

            return true;
        }

        return false;
    }

    private void ContinueDrag(double x, double y)
    {
        if (dragNode is not { } node)
        {
            return;
        }

        switch (drag)
        {
            case WindowDragKind.Slider:
                ApplySlider(node, x);
                break;
            case WindowDragKind.ScrollVertical:
                DragScrollbar(node, y, false);
                break;
            case WindowDragKind.ScrollHorizontal:
                DragScrollbar(node, x, true);
                break;
            case WindowDragKind.Splitter:
                ApplySplitter(node, x, y);
                break;
            case WindowDragKind.Text when x != dragStartX || y != dragStartY:
                editor.PlaceCaret(node, x, y, true, 1);
                ResetBlink();
                UpdateImeArea(node);
                MarkStateChanged();
                break;
        }
    }

    private void DragScrollbar(SceneNode node, double position, bool horizontal)
    {
        ScrollbarGeometry bars = geometry.GetScrollbars(node);
        SceneRect? track = horizontal ? bars.HorizontalTrack : bars.VerticalTrack;
        SceneRect? thumb = horizontal ? bars.HorizontalThumb : bars.VerticalThumb;
        if (track is null || thumb is null)
        {
            return;
        }

        double range = horizontal ? track.Value.Width - thumb.Value.Width : track.Value.Height - thumb.Value.Height;
        if (range <= 0)
        {
            return;
        }

        double origin = horizontal ? node.Bounds.X + track.Value.X : node.Bounds.Y + track.Value.Y;
        double fraction = Math.Clamp((position - dragGrab - origin) / range, 0, 1);
        SceneRect viewport = geometry.GetViewport(node);
        if (horizontal)
        {
            SetScroll(node, fraction * Math.Max(0, node.ContentSize.Width - viewport.Width), node.ScrollY);
        }
        else
        {
            SetScroll(node, node.ScrollX, fraction * Math.Max(0, node.ContentSize.Height - viewport.Height));
        }
    }

    private void SetScroll(SceneNode node, double x, double y)
    {
        SceneRect viewport = geometry.GetViewport(node);
        double clampedX = Math.Clamp(x, 0, Math.Max(0, node.ContentSize.Width - viewport.Width));
        double clampedY = Math.Clamp(y, 0, Math.Max(0, node.ContentSize.Height - viewport.Height));
        if (Math.Abs(clampedX - node.ScrollX) < 1e-9 && Math.Abs(clampedY - node.ScrollY) < 1e-9)
        {
            return;
        }

        node.ScrollX = clampedX;
        node.ScrollY = clampedY;
        MarkStateChanged();
        observer.Scrolled(node, clampedX, clampedY);
    }

    private void ApplySlider(SceneNode slider, double x)
    {
        double value = geometry.GetSliderValue(slider, x - slider.Bounds.X);
        SetProperty(slider, "Value", value, slider.Properties.Get("Value", slider.Properties.Get("Minimum", 0.0)));
    }

    private void ApplySplitter(SceneNode splitter, double x, double y)
    {
        bool horizontal = splitter.Properties.Get("Orientation", SceneOrientation.Horizontal) == SceneOrientation.Horizontal;
        SceneRect content = splitter.Bounds.Deflate(splitter.Computed.ContentInsets);
        double total = (horizontal ? content.Width : content.Height) - metrics.SplitterThickness;
        if (total <= 0)
        {
            return;
        }

        double position = (horizontal ? x - content.X : y - content.Y) - (metrics.SplitterThickness / 2);
        SetProperty(splitter, "Ratio", Math.Clamp(position / total, 0, 1), splitter.Properties.Get("Ratio", 0.5));
    }

    private void SetProperty(SceneNode node, string name, double value, double current)
    {
        if (Math.Abs(value - current) < 1e-9)
        {
            return;
        }

        node.Properties.Set(name, value);
        MarkStateChanged();
        observer.Changed(node, name, value);
    }

    private void SelectTab(SceneNode tab)
    {
        if (tab.Parent is not { Kind: SceneWidgetKind.TabView } tabView || !tab.Enabled)
        {
            return;
        }

        int index = tabView.Children.Where(child => child.Kind == SceneWidgetKind.Tab && child.Visible).ToList().IndexOf(tab);
        if (index >= 0 && index != tabView.Properties.Get("SelectedIndex", 0))
        {
            tabView.Properties.Set("SelectedIndex", index);
            MarkStateChanged();
            observer.Changed(tabView, "SelectedIndex", index);
        }
    }

    private void ToggleCheckable(SceneNode clicked)
    {
        for (SceneNode? node = clicked; node is not null; node = node.Parent)
        {
            if (node.Kind is SceneWidgetKind.CheckBox or SceneWidgetKind.Switch)
            {
                bool next = !node.Properties.Get("Checked", false);
                node.Properties.Set("Checked", next);
                MarkStateChanged();
                observer.Changed(node, "Checked", next);
                return;
            }
        }
    }

    private void OnWheel(WheelEvent wheel)
    {
        EnsureLayout();
        SceneNode? hit = hitTester.HitTest(Root, wheel.X, wheel.Y);
        SceneNode target = hit ?? Root;
        if (observer.Wheel(target, new UiWheelArgs { X = wheel.X - target.Bounds.X, Y = wheel.Y - target.Bounds.Y, DeltaX = wheel.DeltaX, DeltaY = wheel.DeltaY, Modifiers = wheel.Modifiers }))
        {
            return;
        }

        double deltaX = wheel.DeltaX;
        double deltaY = wheel.DeltaY;
        if (wheel.Modifiers.HasFlag(ModifierKey.Shift) && deltaX == 0)
        {
            (deltaX, deltaY) = (deltaY, 0);
        }

        foreach (SceneNode node in Chain(hit).Where(node => node.Kind is SceneWidgetKind.ScrollView or SceneWidgetKind.ListView or SceneWidgetKind.TableView))
        {
            SceneScrollAxis axis = node.Kind == SceneWidgetKind.ScrollView ? node.Properties.Get("Axis", SceneScrollAxis.Vertical) : SceneScrollAxis.Both;
            SceneRect viewport = geometry.GetViewport(node);
            double newX = axis != SceneScrollAxis.Vertical ? node.ScrollX - (deltaX * WheelStepPixels) : node.ScrollX;
            double newY = axis != SceneScrollAxis.Horizontal ? node.ScrollY - (deltaY * WheelStepPixels) : node.ScrollY;
            double clampedX = Math.Clamp(newX, 0, Math.Max(0, node.ContentSize.Width - viewport.Width));
            double clampedY = Math.Clamp(newY, 0, Math.Max(0, node.ContentSize.Height - viewport.Height));
            if (Math.Abs(clampedX - node.ScrollX) > 1e-9 || Math.Abs(clampedY - node.ScrollY) > 1e-9)
            {
                SetScroll(node, clampedX, clampedY);
                return;
            }
        }
    }

    private void OnKey(KeyEvent key)
    {
        EnsureLayout();
        SceneNode target = Focused ?? Root;
        heldModifiers = key.Pressed ? key.Modifiers : ModifierKey.None;
        UiKeyArgs args = new() { Key = key.Key, Modifiers = key.Modifiers, Repeat = key.Repeat };
        if (!key.Pressed)
        {
            observer.KeyUp(target, args);
            return;
        }

        HideTooltip();
        if (observer.KeyDown(target, args))
        {
            return;
        }

        SceneNode? before = Focused;
        DefaultKeyDown(key);
        NotifyFocus(before);
    }

    private void DefaultKeyDown(KeyEvent key)
    {
        bool plain = !key.Modifiers.HasFlag(ModifierKey.Control) && !key.Modifiers.HasFlag(ModifierKey.Alternate) && !key.Modifiers.HasFlag(ModifierKey.Super);
        if (key.Key == Key.Tab && plain)
        {
            if (Focused is { AcceptsText: true })
            {
                return;
            }

            tracker.FocusNext(Root, key.Modifiers.HasFlag(ModifierKey.Shift));
            MarkStateChanged();
            return;
        }

        if (Focused is not { } focused || !focused.Enabled)
        {
            return;
        }

        if (editor.IsTextWidget(focused))
        {
            TextEditOutcome outcome = editor.KeyDown(focused, key.Key, key.Modifiers, platform.Clipboard);
            if (outcome.Changed)
            {
                observer.Changed(focused, "Value", focused.Properties.Get("Value", string.Empty));
            }

            if (outcome.Handled)
            {
                ResetBlink();
                UpdateImeArea(focused);
                MarkStateChanged();
            }
            else if (key.Key == Key.Enter && focused.Kind == SceneWidgetKind.Input && plain)
            {
                observer.Submit(focused, focused.Properties.Get("Value", string.Empty));
            }

            return;
        }

        switch (focused.Kind)
        {
            case SceneWidgetKind.Button when key.Key is Key.Enter or Key.Space && plain:
                observer.Click(focused, Args(focused, focused.Bounds.X + (focused.Bounds.Width / 2), focused.Bounds.Y + (focused.Bounds.Height / 2), MouseButton.Left, 1, key.Modifiers));
                break;
            case SceneWidgetKind.CheckBox or SceneWidgetKind.Switch when key.Key == Key.Space && plain:
                ToggleCheckable(focused);
                break;
            case SceneWidgetKind.Slider:
                StepSlider(focused, key.Key);
                break;
        }
    }

    private void StepSlider(SceneNode slider, Key key)
    {
        double minimum = slider.Properties.Get("Minimum", 0.0);
        double maximum = slider.Properties.Get("Maximum", 100.0);
        double step = slider.Properties.Get("Step", 0.0);
        double unit = step > 0 ? step : (maximum - minimum) / 100;
        double current = slider.Properties.Get("Value", minimum);
        double? target = key switch
        {
            Key.Left or Key.Down => current - unit,
            Key.Right or Key.Up => current + unit,
            Key.PageDown => current - (10 * unit),
            Key.PageUp => current + (10 * unit),
            Key.Home => minimum,
            Key.End => maximum,
            _ => null,
        };
        if (target is { } value)
        {
            SetProperty(slider, "Value", Math.Clamp(value, Math.Min(minimum, maximum), Math.Max(minimum, maximum)), current);
        }
    }

    private void OnText(TextInputEvent text)
    {
        EnsureLayout();
        SceneNode? focused = Focused;
        if (focused is { AcceptsText: true } && heldModifiers.HasFlag(ModifierKey.Control))
        {
            return;
        }

        observer.TextInput(focused ?? Root, text.Text);
        if (focused is null || !focused.Enabled || !editor.IsTextWidget(focused))
        {
            return;
        }

        TextEditOutcome outcome = editor.Insert(focused, text.Text);
        editor.SetComposition(focused, string.Empty);
        if (outcome.Changed)
        {
            observer.Changed(focused, "Value", focused.Properties.Get("Value", string.Empty));
        }

        ResetBlink();
        UpdateImeArea(focused);
        MarkStateChanged();
    }

    private void OnComposition(TextEditingEvent composition)
    {
        if (Focused is { } focused && editor.IsTextWidget(focused))
        {
            editor.SetComposition(focused, composition.Text);
            MarkStateChanged();
        }
        else if (Focused is { AcceptsText: true } accepting)
        {
            observer.Composition(accepting, composition.Text);
        }
    }

    private void OnWindowFocus(FocusEvent focusEvent)
    {
        observer.WindowFocusChanged(focusEvent.Gained);
        if (focusEvent.Gained)
        {
            UpdateTextInput(Focused);
            ResetBlink();
        }
        else if (Window.Kind == WindowKind.Popup)
        {
            RequestClose();
        }
    }

    private void NotifyFocus(SceneNode? before)
    {
        SceneNode? after = Focused;
        if (before == after)
        {
            return;
        }

        if (before is not null)
        {
            before.Properties.Remove("CaretVisible");
            observer.FocusChanged(before, false);
        }

        if (after is not null)
        {
            observer.FocusChanged(after, true);
        }

        UpdateTextInput(after);
        ResetBlink();
        MarkStateChanged();
    }

    private void UpdateTextInput(SceneNode? focused)
    {
        if (focused is { AcceptsText: true })
        {
            Window.StartTextInput();
            Window.SetTextInputArea((int)focused.Bounds.X, (int)focused.Bounds.Y, (int)Math.Max(1, focused.Bounds.Width), (int)Math.Max(1, focused.Bounds.Height));
        }
        else if (focused is not null && editor.IsTextWidget(focused))
        {
            Window.StartTextInput();
            UpdateImeArea(focused);
        }
        else
        {
            Window.StopTextInput();
        }
    }

    private void UpdateImeArea(SceneNode node)
    {
        SceneRect caret = editor.GetCaretRect(node);
        Window.SetTextInputArea((int)caret.X, (int)caret.Y, (int)Math.Max(1, caret.Width), (int)Math.Max(1, caret.Height));
    }

    private void ResetBlink()
    {
        blinkStart = platform.NowMilliseconds;
        SetCaretVisible(true);
    }

    private void SetCaretVisible(bool visible)
    {
        if (CaretVisible == visible)
        {
            return;
        }

        CaretVisible = visible;
        needsPaint = true;
        if (Focused is { } focused && editor.IsTextWidget(focused))
        {
            focused.Properties.Set("CaretVisible", visible);
        }
    }

    private void TickCaret(double now)
    {
        if (Focused is { } focused && editor.IsTextWidget(focused))
        {
            SetCaretVisible((now - blinkStart) % (2 * CaretBlinkMilliseconds) < CaretBlinkMilliseconds);
        }
    }

    private void TickTooltip(double now)
    {
        SceneNode? candidate = null;
        for (SceneNode? node = tracker.Hovered; node is not null && candidate is null; node = node.Parent)
        {
            candidate = string.IsNullOrEmpty(node.Tooltip) ? null : node;
        }

        if (candidate != tooltipCandidate)
        {
            tooltipCandidate = candidate;
            HideTooltip();
        }

        if (candidate is not null && TooltipNode is null && tracker.Pressed is null && now - hoverSince >= TooltipDelayMilliseconds)
        {
            TooltipNode = candidate;
            needsPaint = true;
            observer.TooltipChanged(candidate);
        }
    }

    private void HideTooltip()
    {
        if (TooltipNode is null)
        {
            return;
        }

        TooltipNode = null;
        needsPaint = true;
        observer.TooltipChanged(null);
    }

    private void TickAnimation(double now)
    {
        bool animating = Root.Descendants().Any(node => node.Kind == SceneWidgetKind.Progress && node.IsReachable
            && (node.Properties.Get("Variant", SceneProgressVariant.Bar) == SceneProgressVariant.Spinner || !node.Properties.TryGet("Value", out object? value) || value is null));
        if (animating && now - lastAnimationPaint >= 16)
        {
            needsPaint = true;
        }
    }

    private void UpdateCursor(double x, double y)
    {
        SceneCursorShape shape = hitTester.GetCursor(Root, x, y);
        SceneNode? hit = drag == WindowDragKind.Splitter ? dragNode : hitTester.HitTest(Root, x, y);
        if (shape == SceneCursorShape.Default && hit is not null)
        {
            shape = hit.Kind switch
            {
                SceneWidgetKind.Input or SceneWidgetKind.TextArea => SceneCursorShape.Text,
                SceneWidgetKind.Splitter => hit.Properties.Get("Orientation", SceneOrientation.Horizontal) == SceneOrientation.Horizontal ? SceneCursorShape.ResizeHorizontal : SceneCursorShape.ResizeVertical,
                _ => SceneCursorShape.Default,
            };
        }

        if (!Window.Decorated && Window.Resizable && !Window.IsMaximized)
        {
            SceneWindowHit edge = hitTester.HitWindow(Root, x, y);
            if (edge.Kind == SceneWindowHitKind.Resize)
            {
                shape = edge.Edge is SceneResizeEdge.East or SceneResizeEdge.West ? SceneCursorShape.ResizeHorizontal : SceneCursorShape.ResizeVertical;
            }
        }

        if (shape != cursor)
        {
            cursor = shape;
            Window.SetCursor(shape);
        }
    }

    private void PaintTooltip(SKCanvas canvas)
    {
        if (TooltipNode?.Tooltip is not { Length: > 0 } text)
        {
            return;
        }

        using SKFont font = new(SKTypeface.Default, 12);
        float width = font.MeasureText(text) + 16;
        float height = 24;
        float left = (float)Math.Clamp(pointerX + 12, 0, Math.Max(0, layoutWidth - width));
        float top = (float)Math.Clamp(pointerY + 18, 0, Math.Max(0, layoutHeight - height));
        SKRect box = new(left, top, left + width, top + height);
        using SKPaint fill = new() { Color = new SKColor(32, 32, 36, 240), IsAntialias = true };
        using SKPaint border = new() { Color = new SKColor(96, 96, 104), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1 };
        using SKPaint ink = new() { Color = SKColors.White, IsAntialias = true };
        canvas.DrawRoundRect(box, 4, 4, fill);
        canvas.DrawRoundRect(box, 4, 4, border);
        canvas.DrawText(text, left + 8, top + 16, font, ink);
    }
}
