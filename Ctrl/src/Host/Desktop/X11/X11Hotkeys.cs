namespace Markwardt.ControlScript;

/// <summary>
/// Global hotkeys through X11 key grabs.
/// </summary>
internal interface IX11Hotkeys
{
    /// <summary>
    /// Gets whether Xlib loads and the display can be opened.
    /// </summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Gets why hotkeys are not available, or <see langword="null" /> when they are.
    /// </summary>
    string? UnavailableReason { get; }

    /// <summary>
    /// Grabs a key combination.
    /// </summary>
    /// <param name="keysym">The X keysym name.</param>
    /// <param name="modifiers">The modifier mask.</param>
    /// <param name="pressed">Called on a background thread for each press.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The registration; disposing it releases the grab.</returns>
    /// <exception cref="ScriptException">A <c>ValueError</c> for an unknown key, or an <c>UnsupportedError</c> when another application already holds the combination.</exception>
    ValueTask<IAsyncDisposable> Register(string keysym, uint modifiers, Func<ValueTask> pressed, CancellationToken cancellation = default);
}

/// <summary>
/// The default implementation: one thread owns a display connection, grabs keys on request and polls for key presses.
/// </summary>
/// <param name="display">The display name, such as <c>:0</c>.</param>
internal sealed class X11Hotkeys(string? display) : IX11Hotkeys, IAsyncDisposable
{
    private readonly uint[] lockMasks = [0, 2, 16, 18];
    private readonly Channel<Action<IntPtr>> commands = Channel.CreateUnbounded<Action<IntPtr>>();
    private readonly Dictionary<(int Keycode, uint Modifiers), List<Func<ValueTask>>> registrations = [];
    private readonly Lock gate = new();
    private X11Native.ErrorHandler? errorHandler;
    private IntPtr errorPointer;
    private (bool Available, string? Reason)? probed;
    private Thread? thread;
    private volatile bool stopping;
    private volatile bool grabFailed;

    private (bool Available, string? Reason) Probe()
    {
        lock (gate)
        {
            return probed ??= ProbeNow();
        }
    }

    private (bool Available, string? Reason) ProbeNow()
    {
        if (string.IsNullOrWhiteSpace(display))
        {
            return (false, "there is no X display");
        }

        if (!NativeLibrary.TryLoad(X11Native.Library, out IntPtr handle))
        {
            return (false, $"{X11Native.Library} is not installed");
        }

        NativeLibrary.Free(handle);
        try
        {
            IntPtr opened = X11Native.XOpenDisplay(display);
            if (opened == IntPtr.Zero)
            {
                return (false, $"cannot open the X display {display}");
            }

            X11Native.XCloseDisplay(opened);
            return (true, null);
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            return (false, exception.Message);
        }
    }

    /// <inheritdoc />
    public bool IsAvailable => Probe().Available;

    /// <inheritdoc />
    public string? UnavailableReason => Probe().Reason;

    private IntPtr Handler()
    {
        if (errorHandler is null)
        {
            errorHandler = OnError;
            errorPointer = Marshal.GetFunctionPointerForDelegate(errorHandler);
        }

        return errorPointer;
    }

    private int OnError(IntPtr failedDisplay, IntPtr error)
    {
        grabFailed = true;
        return 0;
    }

    private void Grab(IntPtr connection, int keycode, uint modifiers, bool release)
    {
        IntPtr root = X11Native.XDefaultRootWindow(connection);
        foreach (uint lockMask in lockMasks)
        {
            if (release)
            {
                X11Native.XUngrabKey(connection, keycode, modifiers | lockMask, root);
            }
            else
            {
                X11Native.XGrabKey(connection, keycode, modifiers | lockMask, root, 0, 1, 1);
            }
        }
    }

    private void Loop()
    {
        IntPtr connection = X11Native.XOpenDisplay(display);
        IntPtr buffer = Marshal.AllocHGlobal(192);
        try
        {
            while (!stopping)
            {
                while (commands.Reader.TryRead(out Action<IntPtr>? command))
                {
                    command(connection);
                }

                while (X11Native.XPending(connection) > 0)
                {
                    X11Native.XNextEvent(connection, buffer);
                    if (Marshal.ReadInt32(buffer, 0) == 2)
                    {
                        uint state = (uint)Marshal.ReadInt32(buffer, 80) & 0x4D;
                        int keycode = Marshal.ReadInt32(buffer, 84);
                        Dispatch(keycode, state);
                    }
                }

                Thread.Sleep(10);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
            if (connection != IntPtr.Zero)
            {
                X11Native.XCloseDisplay(connection);
            }
        }
    }

    private void Dispatch(int keycode, uint state)
    {
        List<Func<ValueTask>> actions;
        lock (gate)
        {
            actions = registrations.TryGetValue((keycode, state), out List<Func<ValueTask>>? found) ? [.. found] : [];
        }

        foreach (Func<ValueTask> action in actions)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await action();
                }
                catch (Exception exception) when (exception is not OutOfMemoryException)
                {
                    Trace.TraceWarning($"A hotkey action failed: {exception.Message}");
                }
            });
        }
    }

    private void EnsureThread()
    {
        lock (gate)
        {
            if (thread is null)
            {
                thread = new Thread(Loop) { IsBackground = true, Name = "ctrl-x11-hotkeys" };
                thread.Start();
            }
        }
    }

    private async ValueTask Execute(Action<IntPtr> work, CancellationToken cancellation = default)
    {
        TaskCompletionSource done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await commands.Writer.WriteAsync(connection =>
        {
            try
            {
                work(connection);
                done.TrySetResult();
            }
            catch (Exception exception)
            {
                done.TrySetException(exception);
            }
        }, cancellation);
        EnsureThread();
        await done.Task.WaitAsync(cancellation);
    }

    /// <inheritdoc />
    public async ValueTask<IAsyncDisposable> Register(string keysym, uint modifiers, Func<ValueTask> pressed, CancellationToken cancellation = default)
    {
        if (!IsAvailable)
        {
            throw ScriptException.UnsupportedError($"The GlobalHotkeys capability is not available: {UnavailableReason}", MapValue.Of([new("Capability", "GlobalHotkeys")]));
        }

        int keycode = 0;
        await Execute(connection =>
        {
            ulong symbol = X11Native.XStringToKeysym(keysym);
            keycode = symbol == 0 ? 0 : X11Native.XKeysymToKeycode(connection, symbol);
            if (keycode == 0)
            {
                throw ScriptException.ValueError($"The key '{keysym}' does not exist on this keyboard");
            }

            grabFailed = false;
            IntPtr previous = X11Native.XSetErrorHandler(Handler());
            Grab(connection, keycode, modifiers, false);
            X11Native.XSync(connection, 0);
            X11Native.XSetErrorHandler(previous);
            if (grabFailed)
            {
                Grab(connection, keycode, modifiers, true);
                throw ScriptException.UnsupportedError("The GlobalHotkeys capability is not available for this combination: another application already uses it", MapValue.Of([new("Capability", "GlobalHotkeys")]));
            }

            lock (gate)
            {
                if (!registrations.TryGetValue((keycode, modifiers), out List<Func<ValueTask>>? list))
                {
                    registrations[(keycode, modifiers)] = list = [];
                }

                list.Add(pressed);
            }
        }, cancellation);
        return new Registration(this, keycode, modifiers, pressed);
    }

    private async ValueTask Release(int keycode, uint modifiers, Func<ValueTask> pressed)
    {
        bool last;
        lock (gate)
        {
            if (!registrations.TryGetValue((keycode, modifiers), out List<Func<ValueTask>>? list))
            {
                return;
            }

            list.Remove(pressed);
            last = list.Count == 0;
            if (last)
            {
                registrations.Remove((keycode, modifiers));
            }
        }

        if (last && !stopping)
        {
            await Execute(connection =>
            {
                Grab(connection, keycode, modifiers, true);
                X11Native.XSync(connection, 0);
            }, CancellationToken.None);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        stopping = true;
        commands.Writer.TryComplete();
        Thread? running;
        lock (gate)
        {
            running = thread;
        }

        if (running is { IsAlive: true })
        {
            await Task.Run(() => running.Join(TimeSpan.FromSeconds(2)));
        }
    }

    private sealed class Registration(X11Hotkeys owner, int keycode, uint modifiers, Func<ValueTask> pressed) : IAsyncDisposable
    {
        private int released;

        /// <inheritdoc />
        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref released, 1) == 0)
            {
                await owner.Release(keycode, modifiers, pressed);
            }
        }
    }
}
