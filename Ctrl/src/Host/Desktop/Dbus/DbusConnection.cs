namespace Markwardt.ControlScript;

/// <summary>
/// An authenticated connection to a bus that sends calls and delivers signals.
/// </summary>
internal interface IDbusConnection : IAsyncDisposable
{
    /// <summary>
    /// Gets the unique name the bus gave this connection.
    /// </summary>
    string UniqueName { get; }

    /// <summary>
    /// Gets whether the connection is still open.
    /// </summary>
    bool IsConnected { get; }

    /// <summary>
    /// Gets the signals that arrived, in order.
    /// </summary>
    ChannelReader<DbusMessage> Signals { get; }

    /// <summary>
    /// Calls a method and waits for its reply.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The return message.</returns>
    /// <exception cref="DbusException">The service or the bus answered with an error, the reply timed out or the connection closed.</exception>
    ValueTask<DbusMessage> Call(DbusCall call, CancellationToken cancellation = default);
}

/// <summary>
/// The default connection over a byte stream: one reader loop dispatches replies to waiting calls and signals to the channel.
/// </summary>
internal sealed class DbusConnection : IDbusConnection
{
    /// <summary>
    /// Creates a connection over an authenticated stream and starts reading it.
    /// </summary>
    /// <param name="stream">The stream, positioned after the authentication handshake.</param>
    /// <param name="codec">The message codec.</param>
    public DbusConnection(Stream stream, IDbusCodec codec)
    {
        this.stream = stream;
        this.codec = codec;
        reading = Task.Run(Read);
    }

    private int disposed;
    private readonly Stream stream;
    private readonly IDbusCodec codec;
    private readonly Dictionary<uint, TaskCompletionSource<DbusMessage>> pending = [];
    private readonly Channel<DbusMessage> signals = Channel.CreateUnbounded<DbusMessage>();
    private readonly SemaphoreSlim writer = new(1, 1);
    private readonly Lock gate = new();
    private readonly CancellationTokenSource stop = new();
    private readonly Task reading;
    private uint nextSerial;
    private bool closed;

    /// <inheritdoc />
    public string UniqueName { get; private set; } = string.Empty;

    /// <inheritdoc />
    public bool IsConnected
    {
        get
        {
            lock (gate)
            {
                return !closed;
            }
        }
    }

    /// <inheritdoc />
    public ChannelReader<DbusMessage> Signals => signals.Reader;

    private async Task Read()
    {
        try
        {
            byte[] prefix = new byte[16];
            while (!stop.IsCancellationRequested)
            {
                await stream.ReadExactlyAsync(prefix, stop.Token);
                int length = codec.MessageLength(prefix);
                byte[] message = new byte[length];
                prefix.CopyTo(message, 0);
                await stream.ReadExactlyAsync(message.AsMemory(16), stop.Token);
                await Dispatch(codec.Decode(message));
            }
        }
        catch (Exception exception) when (exception is IOException or EndOfStreamException or OperationCanceledException or FormatException or SocketException or ObjectDisposedException)
        {
        }
        finally
        {
            Close("The connection to the bus closed");
        }
    }

    private async ValueTask Dispatch(DbusMessage message)
    {
        switch (message.Kind)
        {
            case DbusMessageKind.MethodReturn or DbusMessageKind.Error when message.ReplySerial is uint serial:
                TaskCompletionSource<DbusMessage>? waiting;
                lock (gate)
                {
                    pending.Remove(serial, out waiting);
                }

                waiting?.TrySetResult(message);
                break;
            case DbusMessageKind.Signal:
                signals.Writer.TryWrite(message);
                break;
            case DbusMessageKind.MethodCall:
                bool ping = message.Interface == "org.freedesktop.DBus.Peer" && message.Member == "Ping";
                DbusMessage reply = ping
                    ? new DbusMessage { Kind = DbusMessageKind.MethodReturn, ReplySerial = message.Serial, Destination = message.Sender }
                    : new DbusMessage { Kind = DbusMessageKind.Error, ReplySerial = message.Serial, Destination = message.Sender, ErrorName = "org.freedesktop.DBus.Error.UnknownMethod", Body = [DbusValue.String("This client does not export objects")] };
                await Send(reply, stop.Token);
                break;
        }
    }

    private void Close(string reason)
    {
        List<TaskCompletionSource<DbusMessage>> waiting;
        lock (gate)
        {
            if (closed)
            {
                return;
            }

            closed = true;
            waiting = [.. pending.Values];
            pending.Clear();
        }

        signals.Writer.TryComplete();
        foreach (TaskCompletionSource<DbusMessage> source in waiting)
        {
            source.TrySetException(new DbusException("org.freedesktop.DBus.Error.Disconnected", reason));
        }
    }

    private async ValueTask Send(DbusMessage message, CancellationToken cancellation = default)
    {
        ReadOnlyMemory<byte> bytes = codec.Encode(message);
        await writer.WaitAsync(cancellation);
        try
        {
            await stream.WriteAsync(bytes, cancellation);
            await stream.FlushAsync(cancellation);
        }
        catch (Exception exception) when (exception is IOException or SocketException or ObjectDisposedException)
        {
            Close("The connection to the bus closed");
            throw new DbusException("org.freedesktop.DBus.Error.Disconnected", "The connection to the bus closed");
        }
        finally
        {
            writer.Release();
        }
    }

    /// <summary>
    /// Registers with the bus and records the unique name.
    /// </summary>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the bus answered.</returns>
    public async ValueTask Hello(CancellationToken cancellation = default)
    {
        DbusMessage reply = await Call(new DbusCall { Destination = "org.freedesktop.DBus", Path = "/org/freedesktop/DBus", Interface = "org.freedesktop.DBus", Member = "Hello" }, cancellation);
        UniqueName = reply.Body.Count > 0 ? (string?)reply.Body[0].Scalar ?? string.Empty : string.Empty;
    }

    /// <inheritdoc />
    public async ValueTask<DbusMessage> Call(DbusCall call, CancellationToken cancellation = default)
    {
        TaskCompletionSource<DbusMessage> source = new(TaskCreationOptions.RunContinuationsAsynchronously);
        uint serial;
        lock (gate)
        {
            if (closed)
            {
                throw new DbusException("org.freedesktop.DBus.Error.Disconnected", "The connection to the bus closed");
            }

            serial = ++nextSerial;
            pending[serial] = source;
        }

        try
        {
            await Send(new DbusMessage { Kind = DbusMessageKind.MethodCall, Serial = serial, Destination = call.Destination, Path = call.Path, Interface = call.Interface, Member = call.Member, Body = call.Arguments }, cancellation);
            using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            timeout.CancelAfter(call.Timeout);
            DbusMessage reply;
            try
            {
                reply = await source.Task.WaitAsync(timeout.Token);
            }
            catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
            {
                throw new DbusException("org.freedesktop.DBus.Error.NoReply", $"No reply from {call.Destination} within {call.Timeout.TotalSeconds:0.#} seconds");
            }

            return reply.Kind == DbusMessageKind.Error
                ? throw new DbusException(reply.ErrorName ?? "org.freedesktop.DBus.Error.Failed", reply.Body.Count > 0 && reply.Body[0].Signature == "s" ? (string?)reply.Body[0].Scalar ?? string.Empty : string.Empty)
                : reply;
        }
        finally
        {
            lock (gate)
            {
                pending.Remove(serial);
            }
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
        {
            return;
        }

        await stop.CancelAsync();
        await stream.DisposeAsync();
        Close("The connection was disposed");
        try
        {
            await reading;
        }
        catch (Exception exception) when (exception is OperationCanceledException)
        {
        }

        stop.Dispose();
        writer.Dispose();
    }
}
