namespace Markwardt.ControlScript;

/// <summary>
/// A program on a pseudo-terminal together with the emulator that keeps its screen: a background reader feeds the output into the emulator, and scripts read snapshots and wait for changes.
/// </summary>
internal interface ITerminalSession : IAsyncDisposable
{
    /// <summary>
    /// Gets the number of columns.
    /// </summary>
    int Columns { get; }

    /// <summary>
    /// Gets the number of rows.
    /// </summary>
    int Rows { get; }

    /// <summary>
    /// Gets the window title the program set.
    /// </summary>
    string Title { get; }

    /// <summary>
    /// Gets a value indicating whether the program is still running or has output left to show.
    /// </summary>
    bool IsRunning { get; }

    /// <summary>
    /// Gets the exit code of the program, or <see langword="null" /> while it runs or when it was ended by <see cref="IAsyncDisposable.DisposeAsync"/>.
    /// </summary>
    int? ExitCode { get; }

    /// <summary>
    /// Writes bytes to the program as if typed.
    /// </summary>
    /// <param name="data">The bytes.</param>
    /// <exception cref="ScriptException">The program has not read too much of what was sent before (<c>InputOutputError</c>).</exception>
    void Write(ReadOnlyMemory<byte> data);

    /// <summary>
    /// Sends a key press, encoded for the modes the program set, and scrolls the view back to the bottom.
    /// </summary>
    /// <param name="key">The name of a <c>Key</c> member, or <see langword="null" /> when only text is typed.</param>
    /// <param name="modifiers">The held modifiers.</param>
    /// <param name="text">The text the press produced, or <see langword="null" />.</param>
    /// <exception cref="ScriptException">The program has not read too much of what was sent before (<c>InputOutputError</c>).</exception>
    void SendKey(string? key, TerminalModifiers modifiers, string? text);

    /// <summary>
    /// Sends pasted text, bracketed when the program asked for it, and scrolls the view back to the bottom.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <exception cref="ScriptException">The program has not read too much of what was sent before (<c>InputOutputError</c>).</exception>
    void Paste(string text);

    /// <summary>
    /// Changes the size of the terminal.
    /// </summary>
    /// <param name="columns">The columns.</param>
    /// <param name="rows">The rows.</param>
    void Resize(int columns, int rows);

    /// <summary>
    /// Scrolls the view through the history.
    /// </summary>
    /// <param name="lines">The lines to move back in time, negative to move forward.</param>
    void ScrollBack(int lines);

    /// <summary>
    /// Reads the visible rows.
    /// </summary>
    /// <returns>The snapshot.</returns>
    TerminalSnapshotData Snapshot();

    /// <summary>
    /// Waits until what the snapshot shows has changed since the last wait, or the program ended.
    /// </summary>
    /// <param name="timeout">How long to wait, or <see langword="null" /> without a limit.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns><see langword="true" /> when something changed, <see langword="false" /> on timeout or when the program ended without further change.</returns>
    ValueTask<bool> Wait(TimeSpan? timeout, CancellationToken cancellation = default);

    /// <summary>
    /// Opens sessions.
    /// </summary>
    interface IFactory
    {
        /// <summary>
        /// Starts a program and its emulator.
        /// </summary>
        /// <param name="launch">What to start.</param>
        /// <returns>The session.</returns>
        ITerminalSession Open(TerminalLaunch launch);
    }

    /// <summary>
    /// The default factory, which uses a real pseudo-terminal.
    /// </summary>
    sealed class Factory : IFactory
    {
        /// <inheritdoc />
        public ITerminalSession Open(TerminalLaunch launch)
            => new TerminalSession(new ITerminalProcess.Factory().Start(launch), new TerminalKeyEncoder(), new TerminalSnapshotBuilder(new TerminalPalette()), launch.Columns, launch.Rows);
    }
}

/// <inheritdoc />
internal sealed class TerminalSession : ITerminalSession
{
    /// <summary>
    /// Attaches an emulator to a running program and starts reading its output.
    /// </summary>
    /// <param name="process">The program.</param>
    /// <param name="encoder">Encodes key presses.</param>
    /// <param name="builder">Reads snapshots.</param>
    /// <param name="columns">The initial columns.</param>
    /// <param name="rows">The initial rows.</param>
    /// <param name="scrollback">The number of history lines to keep.</param>
    public TerminalSession(ITerminalProcess process, ITerminalKeyEncoder encoder, ITerminalSnapshotBuilder builder, int columns, int rows, int scrollback = 5000)
    {
        this.process = process;
        this.encoder = encoder;
        this.builder = builder;
        emulator = new EmulatorTerminal(columns, rows, scrollback);
        emulator.Response += (_, response) => responses.Add(response.ToArray());
        emulatorVersion = emulator.Version;
        reader = Task.Run(Read);
        supervisor = Task.Run(Supervise);
    }

    private readonly ITerminalProcess process;
    private readonly ITerminalKeyEncoder encoder;
    private readonly ITerminalSnapshotBuilder builder;
    private readonly EmulatorTerminal emulator;
    private readonly Lock gate = new();
    private readonly List<byte[]> responses = [];
    private readonly Task reader;
    private readonly Task supervisor;
    private readonly CancellationTokenSource stopping = new();
    private TaskCompletionSource changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private long version = 1;
    private long observed;
    private long emulatorVersion;
    private long pushed;
    private int scrollOffset;
    private bool exited;
    private int? exitCode;
    private int disposed;

    /// <inheritdoc />
    public int Columns
    {
        get
        {
            lock (gate)
            {
                return emulator.Columns;
            }
        }
    }

    /// <inheritdoc />
    public int Rows
    {
        get
        {
            lock (gate)
            {
                return emulator.Rows;
            }
        }
    }

    /// <inheritdoc />
    public string Title
    {
        get
        {
            lock (gate)
            {
                return emulator.Title ?? string.Empty;
            }
        }
    }

    /// <inheritdoc />
    public bool IsRunning
    {
        get
        {
            lock (gate)
            {
                return !exited;
            }
        }
    }

    /// <inheritdoc />
    public int? ExitCode
    {
        get
        {
            lock (gate)
            {
                return exitCode;
            }
        }
    }

    /// <inheritdoc />
    public void Write(ReadOnlyMemory<byte> data)
        => Input(data.Span);

    /// <inheritdoc />
    public void SendKey(string? key, TerminalModifiers modifiers, string? text)
    {
        bool applicationCursorKeys;
        lock (gate)
        {
            applicationCursorKeys = emulator.Modes.ApplicationCursorKeys;
            ScrollToBottom();
        }

        Input(encoder.Encode(key, modifiers, text, applicationCursorKeys).Span);
    }

    /// <inheritdoc />
    public void Paste(string text)
    {
        bool bracketed;
        lock (gate)
        {
            bracketed = emulator.Modes.BracketedPaste;
            ScrollToBottom();
        }

        string payload = bracketed
            ? $"\u001b[200~{text.Replace("\u001b[201~", string.Empty, StringComparison.Ordinal)}\u001b[201~"
            : text.Replace("\r\n", "\r", StringComparison.Ordinal).Replace('\n', '\r');
        Input(Encoding.UTF8.GetBytes(payload));
    }

    /// <inheritdoc />
    public void Resize(int columns, int rows)
    {
        lock (gate)
        {
            if (columns == emulator.Columns && rows == emulator.Rows)
            {
                return;
            }

            emulator.Resize(columns, rows, true);
            emulatorVersion = emulator.Version;
            scrollOffset = Math.Min(scrollOffset, emulator.ScrollbackCount);
            Bump();
        }

        process.Resize(columns, rows);
    }

    /// <inheritdoc />
    public void ScrollBack(int lines)
    {
        lock (gate)
        {
            int target = (int)Math.Clamp((long)scrollOffset + lines, 0, emulator.ScrollbackCount);
            if (target != scrollOffset)
            {
                scrollOffset = target;
                Bump();
            }
        }
    }

    /// <inheritdoc />
    public TerminalSnapshotData Snapshot()
    {
        lock (gate)
        {
            return builder.Build(emulator, scrollOffset, version);
        }
    }

    /// <inheritdoc />
    public async ValueTask<bool> Wait(TimeSpan? timeout, CancellationToken cancellation = default)
    {
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation, stopping.Token);
        if (timeout is TimeSpan span)
        {
            limit.CancelAfter(span);
        }

        while (true)
        {
            Task signal;
            lock (gate)
            {
                if (version != observed)
                {
                    observed = version;
                    return true;
                }

                if (exited)
                {
                    return false;
                }

                signal = changed.Task;
            }

            try
            {
                await signal.WaitAsync(limit.Token);
            }
            catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
            {
                return false;
            }
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) == 1)
        {
            return;
        }

        process.Kill();
        await Task.WhenAny(supervisor, Task.Delay(TimeSpan.FromSeconds(2)));
        await stopping.CancelAsync();
        await process.DisposeAsync();
        await Task.WhenAny(reader, Task.Delay(TimeSpan.FromSeconds(2)));
        lock (gate)
        {
            exited = true;
            Wake();
        }
    }

    private void Bump()
    {
        version++;
        Wake();
    }

    private void Wake()
    {
        TaskCompletionSource previous = changed;
        changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        previous.TrySetResult();
    }

    private void ScrollToBottom()
    {
        if (scrollOffset != 0)
        {
            scrollOffset = 0;
            Bump();
        }
    }

    private void Input(ReadOnlySpan<byte> data)
    {
        if (!Send(data))
        {
            throw ScriptException.InputOutputError("The program is not reading its input, so this was not sent");
        }
    }

    private bool Send(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
        {
            return true;
        }

        try
        {
            return process.Write(data);
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            return true;
        }
    }

    private async Task Read()
    {
        byte[] buffer = new byte[16384];
        try
        {
            int read;
            while ((read = await process.Output.ReadAsync(buffer, stopping.Token)) > 0)
            {
                Feed(buffer.AsSpan(0, read));
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or OperationCanceledException)
        {
        }
    }

    private void Feed(ReadOnlySpan<byte> data)
    {
        byte[][] pending;
        lock (gate)
        {
            emulator.Write(data);
            if (emulator.Version != emulatorVersion)
            {
                emulatorVersion = emulator.Version;
                long total = emulator.ScrollbackLinesPushed;
                if (scrollOffset > 0)
                {
                    scrollOffset = (int)Math.Min(scrollOffset + (total - pushed), emulator.ScrollbackCount);
                }

                pushed = total;
                scrollOffset = Math.Min(scrollOffset, emulator.ScrollbackCount);
                Bump();
            }

            pending = [.. responses];
            responses.Clear();
        }

        foreach (byte[] response in pending)
        {
            Send(response);
        }
    }

    private async Task Supervise()
    {
        int? code;
        try
        {
            code = await process.Exit;
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or InvalidOperationException)
        {
            code = null;
        }

        await Task.WhenAny(reader, Task.Delay(TimeSpan.FromMilliseconds(500)));
        lock (gate)
        {
            exitCode = code;
            exited = true;
            Wake();
        }
    }
}
