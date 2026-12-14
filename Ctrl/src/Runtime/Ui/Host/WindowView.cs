namespace Markwardt.ControlScript;

/// <summary>
/// Everything the host holds for one open window: the window instance of the script side and, on the UI side, the platform window and the controller that renders it.
/// </summary>
internal sealed class WindowView : IWindowSurface
{
    /// <summary>
    /// Creates a view.
    /// </summary>
    /// <param name="window">The window instance.</param>
    /// <param name="scheduler">The scheduler of the owning instance.</param>
    /// <param name="platformWindow">The platform window.</param>
    /// <param name="controller">The controller.</param>
    /// <param name="observer">The observer that receives the window's UI events.</param>
    /// <param name="themes">The theme service of the owning instance.</param>
    /// <param name="ui">The UI thread.</param>
    public WindowView(IWindowInstance window, IInstanceScheduler scheduler, IPlatformWindow platformWindow, IWindowController controller, IWindowObserver observer, IUiThemeService themes, IUiThread ui)
    {
        Window = window;
        Scheduler = scheduler;
        Platform = platformWindow;
        Controller = controller;
        Observer = observer;
        Themes = themes;
        this.ui = ui;
    }

    private readonly IUiThread ui;
    private readonly HashSet<string> reported = new(StringComparer.Ordinal);
    private long retryAt;
    private int delay;

    /// <summary>
    /// Gets the window instance.
    /// </summary>
    public IWindowInstance Window { get; }

    /// <summary>
    /// Gets the scheduler of the owning instance.
    /// </summary>
    public IInstanceScheduler Scheduler { get; }

    /// <summary>
    /// Gets the controller that renders the window and feeds it events.
    /// </summary>
    public IWindowController Controller { get; }

    /// <summary>
    /// Gets the observer that receives the window's UI events.
    /// </summary>
    public IWindowObserver Observer { get; }

    /// <summary>
    /// Gets the theme service of the owning instance.
    /// </summary>
    public IUiThemeService Themes { get; }

    /// <inheritdoc />
    public IPlatformWindow Platform { get; }

    /// <summary>
    /// Gets whether the window may be drawn now; false for a while after drawing it failed.
    /// </summary>
    public bool IsDue => delay == 0 || Environment.TickCount64 >= retryAt;

    /// <inheritdoc />
    public int Width => Platform.Width;

    /// <inheritdoc />
    public int Height => Platform.Height;

    /// <inheritdoc />
    public bool IsMaximized => Platform.IsMaximized;

    /// <inheritdoc />
    public bool IsMinimized => Platform.IsMinimized;

    /// <inheritdoc />
    public bool IsFocused => Platform.IsFocused;

    /// <inheritdoc />
    public void Apply(string name, IReadOnlyDictionary<string, ScriptValue> values)
    {
        Dictionary<string, ScriptValue> snapshot = new(values);
        Post("window property " + name, () => ApplyNow(name, snapshot));
    }

    /// <inheritdoc />
    public void Minimize()
        => Post("minimize", Platform.Minimize);

    /// <inheritdoc />
    public void Maximize()
        => Post("maximize", Platform.Maximize);

    /// <inheritdoc />
    public void Restore()
        => Post("restore", Platform.Restore);

    /// <inheritdoc />
    public void Focus()
        => Post("focus", Platform.Focus);

    /// <inheritdoc />
    public void FocusNode(SceneNode node)
        => Post("focus", () =>
        {
            // The change that shows the node may still be queued, and only what is shown can take focus.
            if (Window.Updates.Drain() > 0)
            {
                Controller.Invalidate();
            }

            Controller.Focus(node);
        });

    /// <inheritdoc />
    public async ValueTask Destroy()
    {
        try
        {
            await ui.Invoke(Controller.Close).AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (TimeoutException)
        {
        }
    }

    /// <inheritdoc />
    public void Invalidate()
        => Post("redraw", Controller.Invalidate);

    /// <summary>
    /// Tells the owning instance about a failure of the UI thread's work for this window. Each different failure is told once, so one that repeats every frame does not flood the instance.
    /// </summary>
    /// <param name="source">What failed.</param>
    /// <param name="error">The error.</param>
    public void Fail(string source, Exception error)
    {
        int limit = 20;
        lock (reported)
        {
            if (reported.Count >= limit || !reported.Add($"{source}|{error.GetType().Name}|{error.Message}"))
            {
                return;
            }
        }

        Window.RecordError(source, error);
        Scheduler.ReportFailure(source, error);
    }

    /// <summary>
    /// Holds off drawing the window after it failed, for longer each time it fails again.
    /// </summary>
    public void Suspend()
    {
        delay = Math.Clamp(delay * 2, 100, 5000);
        retryAt = Environment.TickCount64 + delay;
    }

    /// <summary>
    /// Lets the window be drawn at once again, because it was drawn or something changed.
    /// </summary>
    public void Resume()
        => delay = 0;

    private void Post(string source, Action work)
        => ui.Post(() =>
        {
            try
            {
                work();
            }
            catch (Exception exception)
            {
                Fail(source, exception);
            }
        });

    private void ApplyNow(string name, Dictionary<string, ScriptValue> values)
    {
        if (Platform.IsClosed)
        {
            return;
        }

        switch (name)
        {
            case "Title":
                Platform.SetTitle(Window.Title);
                break;
            case "Width" or "Height":
                Platform.SetSize(Whole(values, "Width", Platform.Width), Whole(values, "Height", Platform.Height));
                break;
            case "MinimumWidth" or "MinimumHeight" or "MaximumWidth" or "MaximumHeight":
                Platform.SetSizeLimits(Optional(values, "MinimumWidth"), Optional(values, "MinimumHeight"), Optional(values, "MaximumWidth"), Optional(values, "MaximumHeight"));
                break;
            case "Resizable":
                Platform.SetResizable(Flag(values, name, true));
                break;
            case "Decorated":
                Platform.SetDecorated(Flag(values, name, true));
                break;
            case "AlwaysOnTop":
                Platform.SetAlwaysOnTop(Flag(values, name, false));
                break;
            case "FullScreen":
                Platform.SetFullScreen(Flag(values, name, false));
                break;
            case "Icon":
                Platform.SetIcon(values.TryGetValue(name, out ScriptValue? icon) && icon is TextValue path ? path.Text : null);
                break;
        }

        Controller.Invalidate();
    }

    private bool Flag(Dictionary<string, ScriptValue> values, string name, bool fallback)
        => values.TryGetValue(name, out ScriptValue? value) && value is ConditionValue boolean ? boolean.Value : fallback;

    private int Whole(Dictionary<string, ScriptValue> values, string name, int fallback)
        => Optional(values, name) ?? fallback;

    private int? Optional(Dictionary<string, ScriptValue> values, string name)
        => values.TryGetValue(name, out ScriptValue? value) ? value switch
        {
            IntegerValue integer => (int)integer.Value,
            NumberValue number => (int)number.Value,
            _ => null,
        }
        : null;
}
