namespace Markwardt.ControlScript;

/// <summary>
/// Sends what is written to a pair of writers to one client as <c>output</c> notifications, in the order written, and its requests for input between them.
/// </summary>
/// <remarks>
/// Writing never blocks: the writers are used while the runtime's log is locked, so waiting for a slow client would hold up every instance. A client that falls too far behind is given up on instead.
/// </remarks>
internal interface IOutputRelay : IAsyncDisposable
{
    /// <summary>
    /// Gets the writer of standard output.
    /// </summary>
    TextWriter Output { get; }

    /// <summary>
    /// Gets the writer of standard error.
    /// </summary>
    TextWriter Error { get; }

    /// <summary>
    /// Asks the client for the next piece of standard input with an <c>exec.read</c> notification, after what was written before, so that a prompt is seen before the read waits.
    /// </summary>
    void RequestInput();
}

/// <inheritdoc />
internal sealed class OutputRelay : IOutputRelay
{
    /// <summary>
    /// Creates a relay.
    /// </summary>
    /// <param name="session">The client.</param>
    /// <param name="overflow">Called once when more output is waiting than a client may fall behind by.</param>
    /// <param name="maximumWaiting">How many characters may wait to be sent.</param>
    public OutputRelay(IIpcSession session, Action overflow, int maximumWaiting = 16 * 1024 * 1024)
    {
        this.session = session;
        this.overflow = overflow;
        this.maximumWaiting = maximumWaiting;
        Output = new RelayWriter(text => Enqueue("out", text));
        Error = new RelayWriter(text => Enqueue("error", text));
        pump = Task.Run(Pump);
    }

    private readonly IIpcSession session;
    private readonly Action overflow;
    private readonly int maximumWaiting;
    private readonly Channel<(string? Stream, string Text)> queue = Channel.CreateUnbounded<(string?, string)>();
    private readonly Task pump;
    private int waiting;
    private bool overflowed;

    /// <inheritdoc />
    public TextWriter Output { get; }

    /// <inheritdoc />
    public TextWriter Error { get; }

    /// <inheritdoc />
    public void RequestInput()
        => queue.Writer.TryWrite((null, string.Empty));

    /// <summary>
    /// Waits until everything written has been sent.
    /// </summary>
    /// <returns>A task that completes when nothing is waiting.</returns>
    public async ValueTask DisposeAsync()
    {
        queue.Writer.TryComplete();
        await pump;
    }

    private void Enqueue(string stream, string text)
    {
        if (overflowed)
        {
            return;
        }

        if (Interlocked.Add(ref waiting, text.Length) > maximumWaiting)
        {
            overflowed = true;
            overflow();
            return;
        }

        queue.Writer.TryWrite((stream, text));
    }

    private async Task Pump()
    {
        await foreach ((string? stream, string text) in queue.Reader.ReadAllAsync())
        {
            if (stream is null)
            {
                await session.Notify("exec.read", new JsonObject());
                continue;
            }

            await session.Notify("output", new JsonObject { ["stream"] = stream, ["text"] = text });
            Interlocked.Add(ref waiting, -text.Length);
        }
    }
}
