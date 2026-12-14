namespace Markwardt.ControlScript;

/// <summary>
/// A program running behind a pseudo-terminal.
/// </summary>
internal interface ITerminalProcess : IAsyncDisposable
{
    /// <summary>
    /// Gets the stream of what the program writes to its terminal.
    /// </summary>
    Stream Output { get; }

    /// <summary>
    /// Gets a task that completes with the exit code when the program ends.
    /// </summary>
    Task<int> Exit { get; }

    /// <summary>
    /// Queues bytes for the program as if typed, without waiting for it to read them: a program that reads nothing would otherwise hold the caller.
    /// </summary>
    /// <param name="data">The bytes.</param>
    /// <returns><see langword="false" /> when too much is already waiting to be read, and the bytes were dropped.</returns>
    bool Write(ReadOnlySpan<byte> data);

    /// <summary>
    /// Tells the terminal its new size.
    /// </summary>
    /// <param name="columns">The columns.</param>
    /// <param name="rows">The rows.</param>
    void Resize(int columns, int rows);

    /// <summary>
    /// Ends the program and the processes it started.
    /// </summary>
    void Kill();

    /// <summary>
    /// Starts programs behind pseudo-terminals.
    /// </summary>
    interface IFactory
    {
        /// <summary>
        /// Starts a program.
        /// </summary>
        /// <param name="launch">What to start.</param>
        /// <returns>The running program.</returns>
        ITerminalProcess Start(TerminalLaunch launch);
    }

    /// <summary>
    /// The default factory, which uses a real pseudo-terminal.
    /// </summary>
    sealed class Factory : IFactory
    {
        /// <inheritdoc />
        public ITerminalProcess Start(TerminalLaunch launch)
        {
            PtyOptions options = new()
            {
                Command = launch.Program,
                Arguments = launch.Arguments,
                Environment = launch.Environment,
                Columns = launch.Columns,
                Rows = launch.Rows,
            };
            if (launch.WorkingDirectory is not null)
            {
                options = options with { WorkingDirectory = launch.WorkingDirectory };
            }

            return new TerminalProcess(PtyConnection.Start(options));
        }
    }
}

/// <inheritdoc />
/// <param name="connection">The pseudo-terminal.</param>
/// <param name="maximumPending">The most bytes that wait for the program to read them; one larger write is still taken when nothing waits.</param>
internal sealed class TerminalProcess(IPtyConnection connection, int maximumPending = 4 * 1024 * 1024) : ITerminalProcess
{
    private readonly Lock gate = new();
    private readonly object input = new();
    private readonly Queue<byte[]> pending = new();
    private long pendingBytes;
    private Thread? writer;
    private bool closed;
    private int disposed;

    /// <inheritdoc />
    public Stream Output => connection.Output;

    /// <inheritdoc />
    public Task<int> Exit { get; } = connection.WaitForExitAsync(CancellationToken.None);

    /// <inheritdoc />
    public bool Write(ReadOnlySpan<byte> data)
    {
        lock (input)
        {
            if (closed)
            {
                return true;
            }

            if (pendingBytes > 0 && pendingBytes + data.Length > maximumPending)
            {
                return false;
            }

            pending.Enqueue(data.ToArray());
            pendingBytes += data.Length;
            if (writer is null)
            {
                writer = new Thread(Drain) { Name = "ctrl-terminal-input", IsBackground = true };
                writer.Start();
            }

            Monitor.Pulse(input);
            return true;
        }
    }

    /// <inheritdoc />
    public void Resize(int columns, int rows)
    {
        lock (gate)
        {
            connection.Resize(columns, rows);
        }
    }

    /// <inheritdoc />
    public void Kill()
    {
        if (Exit.IsCompleted)
        {
            return;
        }

        try
        {
            using Process process = Process.GetProcessById(connection.ProcessId);
            process.Kill(entireProcessTree: true);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) == 1)
        {
            return;
        }

        lock (input)
        {
            closed = true;
            pending.Clear();
            Monitor.Pulse(input);
        }

        Kill();
        switch (connection)
        {
            case IAsyncDisposable asynchronous:
                await asynchronous.DisposeAsync();
                break;
            case IDisposable synchronous:
                synchronous.Dispose();
                break;
        }
    }

    // The only caller of the connection's write, which blocks while the program does not read. It holds no lock then, so resizing and disposing go on.
    private void Drain()
    {
        while (true)
        {
            byte[] data;
            lock (input)
            {
                while (pending.Count == 0 && !closed)
                {
                    Monitor.Wait(input);
                }

                if (closed)
                {
                    return;
                }

                data = pending.Dequeue();
            }

            try
            {
                connection.Write(data);
            }
            catch (Exception exception) when (exception is IOException or ObjectDisposedException or InvalidOperationException)
            {
            }

            lock (input)
            {
                pendingBytes = Math.Max(0, pendingBytes - data.Length);
            }
        }
    }
}
