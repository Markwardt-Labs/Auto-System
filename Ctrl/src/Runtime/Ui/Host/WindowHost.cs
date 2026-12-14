namespace Markwardt.ControlScript;

/// <summary>
/// The window run loop: owns the platform, creates platform windows with controllers, applies the scene updates the scripts posted, pumps platform events, renders the windows whose scene changed and ticks time-driven state. It is the UI thread; script code never runs on it.
/// </summary>
internal interface IWindowHost : IUiThread, IDisposable
{
    /// <summary>
    /// Occurs on the UI thread after a window was destroyed, by the script or by the platform.
    /// </summary>
    event Action<WindowView>? ViewClosed;

    /// <summary>
    /// Occurs once on the UI thread when the platform loses its display. The windows stay open, but are no longer drawn and receive no events.
    /// </summary>
    event Action? Lost;

    /// <summary>
    /// Gets the platform.
    /// </summary>
    IPlatform Platform { get; }

    /// <summary>
    /// Gets whether the loop thread is running.
    /// </summary>
    bool IsRunning { get; }

    /// <summary>
    /// Gets the open windows.
    /// </summary>
    IReadOnlyList<WindowView> Views { get; }

    /// <summary>
    /// Starts the loop on its own thread. Does nothing when it runs.
    /// </summary>
    void Start();

    /// <summary>
    /// Stops the loop and closes every window.
    /// </summary>
    /// <returns>A task completing when the loop thread ended.</returns>
    ValueTask Stop();

    /// <summary>
    /// Makes the loop run an iteration now, from any thread.
    /// </summary>
    void Wake();

    /// <summary>
    /// Creates the platform window and controller of a window instance and starts rendering it.
    /// </summary>
    /// <param name="window">The window instance, whose scene updates now travel through its queue.</param>
    /// <param name="scheduler">The scheduler of the owning instance, which runs redraws of canvases.</param>
    /// <param name="observer">Receives the window's UI events.</param>
    /// <param name="themes">The theme service of the instance.</param>
    /// <param name="options">The platform window settings.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The view of the new window.</returns>
    ValueTask<WindowView> Open(IWindowInstance window, IInstanceScheduler scheduler, IWindowObserver observer, IUiThemeService themes, PlatformWindowOptions options, CancellationToken cancellation = default);

    /// <summary>
    /// Shows a modal prompt window that asks for a line of text.
    /// </summary>
    /// <param name="options">The prompt settings.</param>
    /// <param name="cancellation">Cancels the wait, which closes the prompt.</param>
    /// <returns>The text, or <see langword="null" /> when the user cancelled.</returns>
    ValueTask<string?> Prompt(PromptOptions options, CancellationToken cancellation = default);

    /// <summary>
    /// Finds the view of a window instance.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <returns>The view, or <see langword="null" /> when the window is not shown.</returns>
    WindowView? Find(IWindowInstance window);

    /// <summary>
    /// Waits until the loop has run one whole iteration (updates applied, frames rendered) after the call.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>A task completing after the iteration.</returns>
    ValueTask Flush(CancellationToken cancellation = default);

    /// <summary>
    /// Waits until scripts and UI have both gone quiet: the scheduler has no queued work and the loop has applied every update the work produced.
    /// </summary>
    /// <param name="scheduler">The scheduler of the instance.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>A task completing when everything has settled.</returns>
    ValueTask Settle(IInstanceScheduler scheduler, CancellationToken cancellation = default);

    /// <summary>
    /// Moves the offscreen platform's virtual clock forward and ticks the windows; does nothing on a real platform.
    /// </summary>
    /// <param name="time">The time to move.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>A task completing after the windows ticked.</returns>
    ValueTask Advance(TimeSpan time, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class WindowHost : IWindowHost
{
    /// <summary>
    /// Creates a host over a platform that already exists and that the host does not dispose.
    /// </summary>
    /// <param name="platform">The platform.</param>
    /// <param name="controllers">Creates the controllers of windows.</param>
    public WindowHost(IPlatform platform, IWindowController.IFactory controllers)
    {
        this.platform = platform;
        this.controllers = controllers;
    }

    /// <summary>
    /// Creates a host that creates its platform on the loop thread when it starts and disposes it when the loop ends, because a real display platform belongs to the thread that runs its event loop.
    /// </summary>
    /// <param name="create">Creates the platform on the loop thread.</param>
    /// <param name="controllers">Creates the controllers of windows.</param>
    public WindowHost(Func<IPlatform> create, IWindowController.IFactory controllers)
    {
        this.create = create;
        this.controllers = controllers;
    }

    private readonly IWindowController.IFactory controllers;
    private readonly Func<IPlatform>? create;
    private readonly ConcurrentQueue<Action> posted = new();
    private readonly List<WindowView> views = [];
    private readonly List<PromptWindow> prompts = [];
    private readonly List<TaskCompletionSource> iterationWaiters = [];
    private readonly ManualResetEventSlim signal = new(false);
    private readonly object gate = new();
    private Thread? thread;
    private volatile bool stopping;
    private bool lossReported;
    private IPlatform? platform;
    private Exception? startFailure;
    private int uiThreadId = -1;
    private long postedCount;
    private int pendingInvocations;
    private string? lastLogged;

    /// <inheritdoc />
    public event Action<WindowView>? ViewClosed;

    /// <inheritdoc />
    public event Action? Lost;

    /// <summary>
    /// Gets where failures of the UI thread go that belong to no window. The same failure repeating is logged once.
    /// </summary>
    public Action<string> Log { get; init; } = message => Console.Error.WriteLine(message);

    /// <inheritdoc />
    public IPlatform Platform => platform ?? throw new InvalidOperationException("The window host has not started, so it has no platform yet");

    /// <inheritdoc />
    public bool IsRunning => thread is { IsAlive: true };

    /// <inheritdoc />
    public bool IsUiThread => Environment.CurrentManagedThreadId == Volatile.Read(ref uiThreadId);

    /// <inheritdoc />
    public IReadOnlyList<WindowView> Views
    {
        get
        {
            lock (gate)
            {
                return [.. views];
            }
        }
    }

    /// <inheritdoc />
    public void Start()
    {
        lock (gate)
        {
            if (thread is not null)
            {
                return;
            }

            stopping = false;
            startFailure = null;
            using ManualResetEventSlim ready = new(false);
            thread = new Thread(() => Loop(ready)) { Name = "ctrl-ui", IsBackground = true };
            thread.Start();
            ready.Wait();
            if (startFailure is not null)
            {
                thread = null;
                throw startFailure;
            }
        }
    }

    /// <inheritdoc />
    public async ValueTask Stop()
    {
        Thread? running;
        lock (gate)
        {
            running = thread;
            thread = null;
        }

        if (running is null)
        {
            return;
        }

        stopping = true;
        Wake();
        await Task.Run(() => running.Join(TimeSpan.FromSeconds(5)));
    }

    /// <inheritdoc />
    public void Wake()
    {
        signal.Set();
        platform?.Wake();
    }

    /// <inheritdoc />
    public void Post(Action work)
    {
        posted.Enqueue(work);
        Interlocked.Increment(ref postedCount);
        Wake();
    }

    /// <inheritdoc />
    public ValueTask Invoke(Action work, CancellationToken cancellation = default)
        => new(Invoke<bool>(
            () =>
            {
                work();
                return true;
            },
            cancellation).AsTask());

    /// <inheritdoc />
    public ValueTask<TResult> Invoke<TResult>(Func<TResult> work, CancellationToken cancellation = default)
    {
        if (IsUiThread)
        {
            return ValueTask.FromResult(work());
        }

        return new ValueTask<TResult>(InvokeOnUiThread(work, cancellation));
    }

    private async Task<TResult> InvokeOnUiThread<TResult>(Func<TResult> work, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        Interlocked.Increment(ref pendingInvocations);
        try
        {
            return await Dispatch(work).WaitAsync(cancellation);
        }
        finally
        {
            Interlocked.Decrement(ref pendingInvocations);
        }
    }

    private Task<TResult> Dispatch<TResult>(Func<TResult> work)
    {
        TaskCompletionSource<TResult> source = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Post(() =>
        {
            try
            {
                source.TrySetResult(work());
            }
            catch (Exception exception)
            {
                source.TrySetException(exception);
            }
        });
        return source.Task;
    }

    /// <inheritdoc />
    public async ValueTask<WindowView> Open(IWindowInstance window, IInstanceScheduler scheduler, IWindowObserver observer, IUiThemeService themes, PlatformWindowOptions options, CancellationToken cancellation = default)
        => await Invoke(
            () =>
            {
                IPlatformWindow platformWindow = Platform.CreateWindow(options);
                IWindowController controller = controllers.Create(Platform, platformWindow, window.Root, observer);
                controller.Theme = themes.Active;
                controller.Styles = themes.Sheet;
                themes.Manager.Attach(window.Root, themes.Sheet);
                WindowView view = new(window, scheduler, platformWindow, controller, observer, themes, this);
                lock (gate)
                {
                    views.Add(view);
                }

                controller.Invalidate();
                return view;
            },
            cancellation);

    /// <inheritdoc />
    public async ValueTask<string?> Prompt(PromptOptions options, CancellationToken cancellation = default)
    {
        PromptWindow prompt = await Invoke(
            () =>
            {
                PromptWindow created = new(Platform, controllers, options);
                lock (gate)
                {
                    prompts.Add(created);
                }

                return created;
            },
            cancellation);
        return await prompt.Answer.WaitAsync(cancellation);
    }

    /// <inheritdoc />
    public WindowView? Find(IWindowInstance window)
    {
        lock (gate)
        {
            return views.Find(view => ReferenceEquals(view.Window, window));
        }
    }

    /// <inheritdoc />
    public ValueTask Flush(CancellationToken cancellation = default)
    {
        TaskCompletionSource waiter = new(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (gate)
        {
            iterationWaiters.Add(waiter);
        }

        Wake();
        return new ValueTask(waiter.Task.WaitAsync(cancellation));
    }

    /// <inheritdoc />
    public async ValueTask Settle(IInstanceScheduler scheduler, CancellationToken cancellation = default)
    {
        for (int round = 0; round < 2000; round++)
        {
            long before = Interlocked.Read(ref postedCount);
            await scheduler.Settle(cancellation);
            await Flush(cancellation);
            int pending = Volatile.Read(ref pendingInvocations);
            if (pending == 0 && Interlocked.Read(ref postedCount) == before && !HasPendingUpdates())
            {
                await scheduler.Settle(cancellation);
                if (Interlocked.Read(ref postedCount) == before && Volatile.Read(ref pendingInvocations) == 0 && !HasPendingUpdates())
                {
                    break;
                }
            }

            if (pending > 0)
            {
                await Task.Delay(1, cancellation);
            }
        }

        await scheduler.Settle(cancellation);
    }

    /// <inheritdoc />
    public async ValueTask Advance(TimeSpan time, CancellationToken cancellation = default)
    {
        if (Platform is IOffscreenPlatform offscreen)
        {
            await Invoke(() => offscreen.Advance(time.TotalMilliseconds), cancellation);
        }

        await Flush(cancellation);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Stop().AsTask().GetAwaiter().GetResult();
        signal.Dispose();
    }

    /// <summary>
    /// Removes a destroyed view and tells the listeners.
    /// </summary>
    /// <param name="view">The view.</param>
    internal void Forget(WindowView view)
    {
        bool removed;
        lock (gate)
        {
            removed = views.Remove(view);
        }

        if (removed)
        {
            Guard(view, "close window", () =>
            {
                view.Themes.Manager.Detach(view.Window.Root);
                ViewClosed?.Invoke(view);
            });
        }
    }

    // Nothing may leave the loop thread: an unhandled exception there ends the process and with it every instance.
    private bool Guard(WindowView? view, string source, Action work)
    {
        try
        {
            work();
            return true;
        }
        catch (Exception exception)
        {
            if (view is null)
            {
                Report(source, exception);
            }
            else
            {
                try
                {
                    view.Fail(source, exception);
                }
                catch (Exception failure)
                {
                    Report(source, failure);
                }
            }

            return false;
        }
    }

    private void Report(string source, Exception error)
    {
        string message = $"ctrl: the UI thread failed to {source}: {error.GetType().Name}: {error.Message}";
        if (message != lastLogged)
        {
            lastLogged = message;
            Log(message);
        }
    }

    private void Loop(ManualResetEventSlim ready)
    {
        Volatile.Write(ref uiThreadId, Environment.CurrentManagedThreadId);
        bool owned = false;
        try
        {
            if (create is not null)
            {
                try
                {
                    platform = create();
                    owned = true;
                }
                catch (Exception exception)
                {
                    startFailure = exception;
                    return;
                }
                finally
                {
                    ready.Set();
                }
            }
            else
            {
                ready.Set();
            }

            while (!stopping)
            {
                bool worked = false;
                bool succeeded = Guard(null, "run its loop", () => worked = Iterate(Platform.IsHeadless ? 0 : 8));
                if (!succeeded || (!worked && (Platform.IsHeadless || Platform.IsLost)))
                {
                    signal.Wait(16);
                }

                signal.Reset();
            }
        }
        finally
        {
            ready.Set();
            if (platform is not null)
            {
                CloseAll();
            }

            if (owned && platform is IDisposable disposable)
            {
                platform = null;
                disposable.Dispose();
            }

            Volatile.Write(ref uiThreadId, -1);
            ReleaseWaiters();
        }
    }

    private bool Iterate(int timeoutMilliseconds)
    {
        bool worked = false;
        List<TaskCompletionSource> waiters;
        lock (gate)
        {
            waiters = [.. iterationWaiters];
            iterationWaiters.Clear();
        }

        Guard(null, "handle events", () => worked |= Platform.PumpEvents(0) > 0);
        if (Platform.IsLost && !lossReported)
        {
            lossReported = true;
            Guard(null, "report the lost display", () => Lost?.Invoke());
            worked = true;
        }

        while (posted.TryDequeue(out Action? action))
        {
            Guard(null, "run posted work", action);
            worked = true;
        }

        foreach (WindowView view in Views)
        {
            if (view.Window.Updates.Pending > 0)
            {
                // A failing update is gone from the queue, so the rest follow in the next iteration.
                Guard(view, "ui update", () => view.Window.Updates.Drain());
                Guard(view, "ui update", view.Controller.Invalidate);
                view.Resume();
                worked = true;
            }

            if (!view.Controller.IsClosed && !Platform.IsLost && view.IsDue)
            {
                if (Guard(view, "render", () =>
                {
                    worked |= view.Controller.Tick();
                    CheckCanvases(view);
                    CheckVirtualized(view);
                }))
                {
                    view.Resume();
                }
                else
                {
                    view.Suspend();
                }
            }
        }

        foreach (PromptWindow prompt in PromptsSnapshot())
        {
            try
            {
                prompt.Controller.Tick();
            }
            catch (Exception exception)
            {
                Report("draw a prompt", exception);
                prompt.Fail(exception);
            }

            if (prompt.Answer.IsCompleted)
            {
                Guard(null, "close a prompt", prompt.Controller.Close);
                lock (gate)
                {
                    prompts.Remove(prompt);
                }
            }

            worked = true;
        }

        foreach (WindowView closed in Views.Where(view => view.Controller.IsClosed || view.Platform.IsClosed))
        {
            Forget(closed);
        }

        if (!worked && timeoutMilliseconds > 0)
        {
            Guard(null, "handle events", () => Platform.PumpEvents(timeoutMilliseconds));
        }

        foreach (TaskCompletionSource waiter in waiters)
        {
            waiter.TrySetResult();
        }

        return worked;
    }

    private IReadOnlyList<PromptWindow> PromptsSnapshot()
    {
        lock (gate)
        {
            return [.. prompts];
        }
    }

    private void CheckCanvases(WindowView view)
    {
        foreach (NodeBehavior behavior in view.Window.Behaviors)
        {
            if (behavior.Redraw is { } redraw && (behavior.Node.Bounds.Width != behavior.DrawSize.Width || behavior.Node.Bounds.Height != behavior.DrawSize.Height) && behavior.Node.IsLaidOut)
            {
                behavior.DrawSize = (behavior.Node.Bounds.Width, behavior.Node.Bounds.Height);
                view.Scheduler.Post(redraw);
            }
        }
    }

    private bool HasPendingUpdates()
        => Views.Any(view => view.Window.Updates.Pending > 0);

    private void CheckVirtualized(WindowView view)
    {
        foreach (NodeBehavior behavior in view.Window.Behaviors)
        {
            if (behavior.Realize is not { } realize || !behavior.Node.IsLaidOut)
            {
                continue;
            }

            SceneNode node = behavior.Node;
            (int first, int count) = node.GetVisibleRange(node.Bounds.Height, node.GetRowHeight(28), 6);
            if (count == 0 || (behavior.Realized.First == first && behavior.Realized.Count == count) || !behavior.BeginRealize())
            {
                continue;
            }

            RealizedRange wanted = new(first, count);
            view.Scheduler.Post(() =>
            {
                behavior.EndRealize();
                realize(wanted);
            });
        }
    }

    private void CloseAll()
    {
        foreach (WindowView view in Views)
        {
            if (!Guard(view, "close window", view.Controller.Close))
            {
                Guard(view, "close window", view.Platform.Close);
            }

            Forget(view);
        }
    }

    private void ReleaseWaiters()
    {
        lock (gate)
        {
            foreach (TaskCompletionSource waiter in iterationWaiters)
            {
                waiter.TrySetResult();
            }

            iterationWaiters.Clear();
        }
    }
}
