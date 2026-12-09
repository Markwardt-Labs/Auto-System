namespace Markwardt.AutoSystem;

/// <summary>The shell's view of the desktop: windows, outputs, mode and focus, kept current from compositor events.</summary>
public interface IDesktopState : IAsyncDisposable
{
    /// <summary>Raised on the thread that applied a change after any part of the state changed.</summary>
    event Action? Changed;

    /// <summary>Raised when a new thumbnail of a window is available.</summary>
    event Action<ThumbnailEvent>? ThumbnailUpdated;

    /// <summary>Gets the compositor connection used to send commands.</summary>
    ICompositorClient Client { get; }

    /// <summary>Gets the current mode.</summary>
    DesktopMode Mode { get; }

    /// <summary>Gets the application windows, front to back.</summary>
    IReadOnlyList<WindowInfo> Applications { get; }

    /// <summary>Gets the outputs.</summary>
    IReadOnlyList<OutputInfo> Outputs { get; }

    /// <summary>Gets the compositor's greeting.</summary>
    CompositorHello? Hello { get; }

    /// <summary>Connects, subscribes and loads the initial state.</summary>
    /// <param name="socketPath">The compositor's control socket.</param>
    /// <param name="cancellation">Cancels the start.</param>
    Task Start(string socketPath, CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class DesktopState(ICompositorClient client) : IDesktopState
{
    private readonly object gate = new();
    private readonly Dictionary<int, WindowInfo> windows = [];
    private readonly List<int> order = [];
    private IReadOnlyList<WindowInfo> applications = [];
    private IReadOnlyList<OutputInfo> outputs = [];

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public event Action<ThumbnailEvent>? ThumbnailUpdated;

    /// <inheritdoc />
    public ICompositorClient Client { get; } = client;

    /// <inheritdoc />
    public DesktopMode Mode { get; private set; } = DesktopMode.Control;

    /// <inheritdoc />
    public IReadOnlyList<WindowInfo> Applications
    {
        get
        {
            lock (gate)
            {
                return applications;
            }
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<OutputInfo> Outputs
    {
        get
        {
            lock (gate)
            {
                return outputs;
            }
        }
    }

    /// <inheritdoc />
    public CompositorHello? Hello { get; private set; }

    /// <inheritdoc />
    public async Task Start(string socketPath, CancellationToken cancellation = default)
    {
        Client.EventReceived += OnEvent;
        await Client.Connect(socketPath, cancellation);
        await Client.Subscribe(cancellation);
        Hello = await Client.Hello(cancellation);
        Mode = await Client.GetMode(cancellation);
        await Reload(cancellation);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Client.EventReceived -= OnEvent;
        await Client.DisposeAsync();
    }

    private async Task Reload(CancellationToken cancellation)
    {
        IReadOnlyList<WindowInfo> all = await Client.ListWindows(cancellation);
        IReadOnlyList<OutputInfo> listed = await Client.ListOutputs(cancellation);
        lock (gate)
        {
            windows.Clear();
            order.Clear();
            foreach (WindowInfo window in all)
            {
                windows[window.Id] = window;
                order.Add(window.Id);
            }

            outputs = listed;
            Rebuild();
        }

        Changed?.Invoke();
    }

    private void Rebuild()
        => applications = [.. order.Where(windows.ContainsKey).Select(id => windows[id]).Where(w => w.Role == WindowRole.Normal)];

    private void OnEvent(CompositorEvent compositorEvent)
    {
        switch (compositorEvent)
        {
            case WindowOpenedEvent opened:
                lock (gate)
                {
                    windows[opened.Window.Id] = opened.Window;
                    order.Remove(opened.Window.Id);
                    order.Insert(0, opened.Window.Id);
                    Rebuild();
                }

                break;
            case WindowChangedEvent changed:
                lock (gate)
                {
                    windows[changed.Window.Id] = changed.Window;
                    Rebuild();
                }

                break;
            case WindowClosedEvent closed:
                lock (gate)
                {
                    windows.Remove(closed.Id);
                    order.Remove(closed.Id);
                    Rebuild();
                }

                break;
            case FocusChangedEvent focus:
                lock (gate)
                {
                    order.Remove(focus.Id);
                    order.Insert(0, focus.Id);
                    foreach (int id in windows.Keys.ToList())
                    {
                        windows[id] = windows[id] with { Focused = id == focus.Id };
                    }

                    Rebuild();
                }

                break;
            case ModeChangedEvent mode:
                Mode = mode.Mode;
                break;
            case ThumbnailEvent thumbnail:
                ThumbnailUpdated?.Invoke(thumbnail);
                return;
            case OutputsChangedEvent:
                _ = Reload(CancellationToken.None);
                return;
        }

        Changed?.Invoke();
    }
}
