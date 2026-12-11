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

    /// <summary>
    /// Gets or sets the test that tells whether an approval is pending, while which <c>AlwaysOnTop</c> and <c>FullScreen</c> are ignored.
    /// </summary>
    public Func<bool>? ApprovalPending { get; set; }

    /// <inheritdoc />
    public IPlatformWindow Platform { get; }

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
        ui.Post(() => ApplyNow(name, snapshot));
    }

    /// <inheritdoc />
    public void Minimize()
        => ui.Post(Platform.Minimize);

    /// <inheritdoc />
    public void Maximize()
        => ui.Post(Platform.Maximize);

    /// <inheritdoc />
    public void Restore()
        => ui.Post(Platform.Restore);

    /// <inheritdoc />
    public void Focus()
        => ui.Post(Platform.Focus);

    /// <inheritdoc />
    public void FocusNode(SceneNode node)
        => ui.Post(() => Controller.Focus(node));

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
        => ui.Post(Controller.Invalidate);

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
                Platform.SetAlwaysOnTop(Flag(values, name, false) && ApprovalPending?.Invoke() != true);
                break;
            case "FullScreen":
                Platform.SetFullScreen(Flag(values, name, false) && ApprovalPending?.Invoke() != true);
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
