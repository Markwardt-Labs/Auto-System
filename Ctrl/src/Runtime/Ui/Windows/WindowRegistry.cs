namespace Markwardt.ControlScript;

/// <summary>
/// What the instance manager is told when the last window of an instance closed.
/// </summary>
internal sealed record WindowRegistryEvent
{
    /// <summary>
    /// Gets the window that closed last.
    /// </summary>
    public required IWindowInstance Window { get; init; }

    /// <summary>
    /// Gets whether the application declared <c>KeepAlive</c>, which keeps the instance running without windows.
    /// </summary>
    public required bool KeepAlive { get; init; }

    /// <summary>
    /// Gets whether the policy says the instance should end now: no window is left and <c>KeepAlive</c> is false.
    /// </summary>
    public bool ShouldStop => !KeepAlive;
}

/// <summary>
/// The open windows of an instance. Every open window is an activity of the scheduler, so an instance with a window is never idle. Closing the last window raises <see cref="LastWindowClosed"/>, which the instance manager consumes to apply the <c>KeepAlive</c> policy.
/// </summary>
internal interface IWindowRegistry
{
    /// <summary>
    /// Occurs after a window opened.
    /// </summary>
    event Action<IWindowInstance>? Opened;

    /// <summary>
    /// Occurs after a window closed.
    /// </summary>
    event Action<IWindowInstance>? Closed;

    /// <summary>
    /// Occurs after the last open window closed, with the keep-alive policy.
    /// </summary>
    event Action<WindowRegistryEvent>? LastWindowClosed;

    /// <summary>
    /// Gets or sets whether the instance keeps running with no windows (the <c>KeepAlive</c> of the <c>application</c>).
    /// </summary>
    bool KeepAlive { get; set; }

    /// <summary>
    /// Gets the open windows in opening order.
    /// </summary>
    IReadOnlyList<IWindowInstance> Windows { get; }

    /// <summary>
    /// Gets the window scripts most plausibly mean: the focused one, else the last opened.
    /// </summary>
    IWindowInstance? Current { get; }

    /// <summary>
    /// Adds an open window.
    /// </summary>
    /// <param name="window">The window.</param>
    void Add(IWindowInstance window);

    /// <summary>
    /// Removes a closed window.
    /// </summary>
    /// <param name="window">The window.</param>
    void Remove(IWindowInstance window);
}

/// <inheritdoc />
internal sealed class WindowRegistry(IInstanceScheduler scheduler) : IWindowRegistry
{
    private readonly List<IWindowInstance> windows = [];
    private readonly Dictionary<IWindowInstance, IDisposable> activities = new(ReferenceEqualityComparer.Instance);
    private readonly object gate = new();

    /// <inheritdoc />
    public event Action<IWindowInstance>? Opened;

    /// <inheritdoc />
    public event Action<IWindowInstance>? Closed;

    /// <inheritdoc />
    public event Action<WindowRegistryEvent>? LastWindowClosed;

    /// <inheritdoc />
    public bool KeepAlive { get; set; }

    /// <inheritdoc />
    public IReadOnlyList<IWindowInstance> Windows
    {
        get
        {
            lock (gate)
            {
                return [.. windows];
            }
        }
    }

    /// <inheritdoc />
    public IWindowInstance? Current
    {
        get
        {
            IReadOnlyList<IWindowInstance> open = Windows;
            return open.LastOrDefault(window => window.Surface?.IsFocused == true) ?? open.LastOrDefault();
        }
    }

    /// <inheritdoc />
    public void Add(IWindowInstance window)
    {
        lock (gate)
        {
            windows.Add(window);
            activities[window] = scheduler.KeepAlive($"window {window.Definition.Name}");
        }

        Opened?.Invoke(window);
    }

    /// <inheritdoc />
    public void Remove(IWindowInstance window)
    {
        bool last;
        lock (gate)
        {
            if (!windows.Remove(window))
            {
                return;
            }

            if (activities.Remove(window, out IDisposable? activity))
            {
                activity.Dispose();
            }

            last = windows.Count == 0;
        }

        Closed?.Invoke(window);
        if (last)
        {
            LastWindowClosed?.Invoke(new WindowRegistryEvent { Window = window, KeepAlive = KeepAlive });
        }
    }
}
