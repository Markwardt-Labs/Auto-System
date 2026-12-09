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
    /// Writes bytes to the program as if typed.
    /// </summary>
    /// <param name="data">The bytes.</param>
    void Write(ReadOnlySpan<byte> data);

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
internal sealed class TerminalProcess(IPtyConnection connection) : ITerminalProcess
{
    private readonly Lock gate = new();
    private int disposed;

    /// <inheritdoc />
    public Stream Output => connection.Output;

    /// <inheritdoc />
    public Task<int> Exit { get; } = connection.WaitForExitAsync(CancellationToken.None);

    /// <inheritdoc />
    public void Write(ReadOnlySpan<byte> data)
    {
        lock (gate)
        {
            connection.Write(data);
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
}
