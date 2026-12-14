namespace Markwardt.AutoSystem;

/// <summary>The sessions of the agent service that runs on this machine, reached over its socket. A lost connection is taken up again while something listens.</summary>
/// <param name="socketPath">The socket of the service.</param>
/// <param name="isInterface">Whether this program shows the user what the sessions do, so that the service need not notify them.</param>
/// <param name="patience">How long a call waits for a service that is not there, ten seconds when null.</param>
public sealed class RemoteAgentService(string socketPath, bool isInterface = false, TimeSpan? patience = null) : IAgentService, IQuestionAsker
{
    private readonly TimeSpan wait = patience ?? TimeSpan.FromSeconds(10);
    private readonly SemaphoreSlim connecting = new(1, 1);
    private readonly ConcurrentDictionary<string, bool> working = new();
    private readonly CancellationTokenSource lifetime = new();
    private Connection? current;
    private Action<AgentEvent>? activity;
    private Action<string>? sessionChanged;
    private Action<IReadOnlyList<PendingQuestion>>? questionsChanged;
    private int restoring;

    /// <inheritdoc />
    public event Action<AgentEvent>? Activity
    {
        add
        {
            activity += value;
            Restore(false);
        }
        remove => activity -= value;
    }

    /// <inheritdoc />
    public event Action<string>? SessionChanged
    {
        add
        {
            sessionChanged += value;
            Restore(false);
        }
        remove => sessionChanged -= value;
    }

    /// <inheritdoc />
    public event Action<IReadOnlyList<PendingQuestion>>? QuestionsChanged
    {
        add
        {
            questionsChanged += value;
            Restore(false);
        }
        remove => questionsChanged -= value;
    }

    private bool IsListened => activity is not null || sessionChanged is not null || questionsChanged is not null;

    /// <inheritdoc />
    public async Task<IReadOnlyList<SessionSummary>> List(CancellationToken cancellation = default)
        => await Call<List<SessionSummary>>("list", [], cancellation);

    /// <inheritdoc />
    public Task<string> Create(string? agentId = null, CancellationToken cancellation = default)
        => Call<string>("create", new() { ["agent"] = agentId }, cancellation);

    /// <inheritdoc />
    public Task Prepare(CancellationToken cancellation = default)
        => Call("prepare", [], cancellation);

    /// <inheritdoc />
    public Task<AgentEntry?> Open(string id, CancellationToken cancellation = default)
        => CallOptional<AgentEntry>("open", new() { ["session"] = id }, cancellation);

    /// <inheritdoc />
    public Task<AgentEntry?> GetAgent(string id, CancellationToken cancellation = default)
        => CallOptional<AgentEntry>("agent", new() { ["session"] = id }, cancellation);

    /// <inheritdoc />
    public async Task<IReadOnlyList<AgentEvent>> History(string id, int limit, CancellationToken cancellation = default)
        => await Call<List<AgentEvent>>("history", new() { ["session"] = id, ["limit"] = limit }, cancellation);

    /// <inheritdoc />
    public async Task<IReadOnlyList<AgentEvent>> Conversation(string id, int limit, CancellationToken cancellation = default)
        => await Call<List<AgentEvent>>("conversation", new() { ["session"] = id, ["limit"] = limit }, cancellation);

    /// <inheritdoc />
    public Task Send(string id, string text, string? note = null, IReadOnlyList<string>? attachments = null, CancellationToken cancellation = default)
        => Call("send", new() { ["session"] = id, ["text"] = text, ["note"] = note, ["attachments"] = attachments is null ? null : new JsonArray([.. attachments.Select(path => (JsonNode?)JsonValue.Create(path))]) }, cancellation);

    /// <inheritdoc />
    public Task<string> Retry(string id, string agentId, CancellationToken cancellation = default)
        => Call<string>("retry", new() { ["session"] = id, ["agent"] = agentId }, cancellation);

    /// <inheritdoc />
    public Task Interrupt(string id, CancellationToken cancellation = default)
        => Call("interrupt", new() { ["session"] = id }, cancellation);

    /// <inheritdoc />
    public Task Close(string id, CancellationToken cancellation = default)
        => Call("close", new() { ["session"] = id }, cancellation);

    /// <inheritdoc />
    public Task Delete(string id, CancellationToken cancellation = default)
        => Call("delete", new() { ["session"] = id }, cancellation);

    /// <inheritdoc />
    public Task Rename(string id, string? name, CancellationToken cancellation = default)
        => Call("rename", new() { ["session"] = id, ["name"] = name }, cancellation);

    /// <inheritdoc />
    public Task Complete(string id, CancellationToken cancellation = default)
        => Call("complete", new() { ["session"] = id }, cancellation);

    /// <inheritdoc />
    public Task Reopen(string id, CancellationToken cancellation = default)
        => Call("reopen", new() { ["session"] = id }, cancellation);

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> Expired(TimeSpan age, CancellationToken cancellation = default)
        => await Call<List<string>>("expired", new() { ["seconds"] = age.TotalSeconds }, cancellation);

    /// <inheritdoc />
    public Task SwitchAgent(string id, string agentId, CancellationToken cancellation = default)
        => Call("switch", new() { ["session"] = id, ["agent"] = agentId }, cancellation);

    /// <inheritdoc />
    public bool IsWorking(string id)
        => working.ContainsKey(id);

    /// <inheritdoc />
    public async Task<IReadOnlyList<PendingQuestion>> Questions(CancellationToken cancellation = default)
        => await Call<List<PendingQuestion>>("questions", [], cancellation);

    /// <inheritdoc />
    public Task<bool> Answer(int question, string answer, CancellationToken cancellation = default)
        => Call<bool>("answer", new() { ["question"] = question, ["answer"] = answer }, cancellation);

    /// <summary>Asks the user through the service. The question stays with this program, so it is asked again when the service is restarted, and <paramref name="session" /> is not sent.</summary>
    /// <param name="question">The question.</param>
    /// <param name="session">Ignored.</param>
    /// <param name="cancellation">Withdraws the question.</param>
    public async Task<string> Ask(string question, string? session = null, CancellationToken cancellation = default)
    {
        while (true)
        {
            try
            {
                return await Call<string>("ask", new() { ["question"] = question }, cancellation);
            }
            catch (AgentServiceException exception) when (exception.Disconnected && !lifetime.IsCancellationRequested)
            {
                await Task.Delay(500, cancellation);
            }
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await lifetime.CancelAsync();
        if (current is Connection connection)
        {
            await connection.DisposeAsync();
        }
    }

    private async Task Call(string command, JsonObject arguments, CancellationToken cancellation = default)
        => await (await Connected(cancellation)).Request(command, arguments, cancellation);

    private async Task<TResult?> CallOptional<TResult>(string command, JsonObject arguments, CancellationToken cancellation = default)
    {
        JsonNode? result = await (await Connected(cancellation)).Request(command, arguments, cancellation);
        return result is null ? default : result.Deserialize<TResult>(AgentProtocol.Json);
    }

    private async Task<TResult> Call<TResult>(string command, JsonObject arguments, CancellationToken cancellation = default)
        => await CallOptional<TResult>(command, arguments, cancellation) ?? throw new AgentServiceException("The agent service gave no answer.");

    private async Task<Connection> Connected(CancellationToken cancellation = default)
    {
        if (current is { IsOpen: true } open)
        {
            return open;
        }

        await connecting.WaitAsync(cancellation);
        try
        {
            if (current is { IsOpen: true } ready)
            {
                return ready;
            }

            long started = Stopwatch.GetTimestamp();
            while (true)
            {
                ObjectDisposedException.ThrowIf(lifetime.IsCancellationRequested, this);
                Socket socket = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                try
                {
                    await socket.ConnectAsync(new UnixDomainSocketEndPoint(socketPath), cancellation);
                    Connection connection = new(socket, Receive, Lost);
                    try
                    {
                        await Greet(connection, cancellation);
                    }
                    catch (AgentServiceException)
                    {
                        await connection.DisposeAsync();
                        throw;
                    }

                    current = connection;
                    return connection;
                }
                catch (SocketException)
                {
                    socket.Dispose();
                    if (Stopwatch.GetElapsedTime(started) >= wait)
                    {
                        throw new AgentServiceException("The agent service is not running.") { Disconnected = true };
                    }

                    await Task.Delay(100, cancellation);
                }
            }
        }
        finally
        {
            connecting.Release();
        }
    }

    private async Task Greet(Connection connection, CancellationToken cancellation)
    {
        JsonNode? hello = await connection.Request("hello", new() { ["version"] = AgentProtocol.Version, ["interface"] = isInterface }, cancellation);
        int version = hello?["version"]?.GetValue<int>() ?? 0;
        if (version != AgentProtocol.Version)
        {
            throw new AgentServiceException($"The agent service speaks version {version} of its protocol and this program version {AgentProtocol.Version}; restart the computer.");
        }

        working.Clear();
        foreach (string id in hello?["working"].Deserialize<List<string>>(AgentProtocol.Json) ?? [])
        {
            working[id] = true;
        }
    }

    private void Receive(string name, JsonNode? data)
    {
        switch (name)
        {
            case "activity" when data.Deserialize<AgentEvent>(AgentProtocol.Json) is AgentEvent entry:
                if (entry.Kind == "state")
                {
                    if (entry.Working)
                    {
                        working[entry.Session] = true;
                    }
                    else
                    {
                        working.TryRemove(entry.Session, out _);
                    }
                }

                activity?.Invoke(entry);
                break;
            case "session" when data is not null:
                sessionChanged?.Invoke(data.GetValue<string>());
                break;
            case "questions" when data.Deserialize<List<PendingQuestion>>(AgentProtocol.Json) is List<PendingQuestion> pending:
                questionsChanged?.Invoke(pending);
                break;
        }
    }

    private void Lost(Connection connection)
    {
        if (current == connection)
        {
            current = null;
            working.Clear();
            Restore(true);
        }
    }

    // Events only arrive over an open connection, so one is kept while somebody listens.
    private void Restore(bool wasConnected)
    {
        if (lifetime.IsCancellationRequested || current is not null && !wasConnected || Interlocked.Exchange(ref restoring, 1) == 1)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            // What happened while there was no connection has to be read again.
            bool missed = wasConnected;
            try
            {
                while (IsListened && !lifetime.IsCancellationRequested)
                {
                    try
                    {
                        await Connected(lifetime.Token);
                        if (missed)
                        {
                            activity?.Invoke(new() { Session = string.Empty, Kind = "reconnected" });
                            sessionChanged?.Invoke(string.Empty);
                            questionsChanged?.Invoke(await Questions(lifetime.Token));
                        }

                        break;
                    }
                    catch (AgentServiceException)
                    {
                        missed = true;
                        await Task.Delay(500, lifetime.Token);
                    }
                }
            }
            catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException)
            {
            }
            finally
            {
                Interlocked.Exchange(ref restoring, 0);
            }
        });
    }

    private sealed class Connection : IAsyncDisposable
    {
        public Connection(Socket socket, Action<string, JsonNode?> receive, Action<Connection> lost)
        {
            this.socket = socket;
            stream = new NetworkStream(socket, ownsSocket: true);
            reading = Task.Run(() => Read(receive, lost));
        }

        private readonly Socket socket;
        private readonly NetworkStream stream;
        private readonly Task reading;
        private readonly SemaphoreSlim writing = new(1, 1);
        private readonly ConcurrentDictionary<long, TaskCompletionSource<JsonNode?>> pending = new();
        private long nextId;
        private volatile bool closed;

        public bool IsOpen => !closed;

        public async Task<JsonNode?> Request(string command, JsonObject arguments, CancellationToken cancellation = default)
        {
            long id = Interlocked.Increment(ref nextId);
            arguments["cmd"] = command;
            arguments["id"] = id;
            TaskCompletionSource<JsonNode?> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
            pending[id] = completion;
            try
            {
                if (closed)
                {
                    throw Broken();
                }

                await Write(arguments, cancellation);
                return await completion.Task.WaitAsync(cancellation);
            }
            catch (OperationCanceledException)
            {
                try
                {
                    await Write(new() { ["cmd"] = "cancel", ["id"] = Interlocked.Increment(ref nextId), ["target"] = id });
                }
                catch (AgentServiceException)
                {
                }

                throw;
            }
            finally
            {
                pending.TryRemove(id, out _);
            }
        }

        public async ValueTask DisposeAsync()
        {
            closed = true;
            try
            {
                socket.Shutdown(SocketShutdown.Both);
            }
            catch (Exception exception) when (exception is SocketException or ObjectDisposedException)
            {
            }

            await reading;
            await stream.DisposeAsync();
        }

        private AgentServiceException Broken()
            => new("The connection to the agent service closed.") { Disconnected = true };

        private async Task Write(JsonObject message, CancellationToken cancellation = default)
        {
            byte[] line = Encoding.UTF8.GetBytes(message.ToJsonString() + "\n");
            await writing.WaitAsync(cancellation);
            try
            {
                await stream.WriteAsync(line, CancellationToken.None);
            }
            catch (Exception exception) when (exception is IOException or ObjectDisposedException)
            {
                throw Broken();
            }
            finally
            {
                writing.Release();
            }
        }

        private async Task Read(Action<string, JsonNode?> receive, Action<Connection> lost)
        {
            try
            {
                using StreamReader lines = new(stream, Encoding.UTF8, leaveOpen: true);
                while (await lines.ReadLineAsync() is string line)
                {
                    if (JsonNode.Parse(line) is not JsonObject message)
                    {
                        continue;
                    }

                    if (message["event"]?.GetValue<string>() is string name)
                    {
                        receive(name, message["data"]);
                    }
                    else if (message["id"] is JsonNode id && pending.TryGetValue(id.GetValue<long>(), out TaskCompletionSource<JsonNode?>? completion))
                    {
                        if (message["ok"]?.GetValue<bool>() == true)
                        {
                            completion.TrySetResult(message["result"]?.DeepClone());
                        }
                        else
                        {
                            completion.TrySetException(new AgentServiceException(message["error"]?.GetValue<string>() ?? "The agent service refused.") { NotFound = message["kind"]?.GetValue<string>() == "notFound" });
                        }
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or SocketException or ObjectDisposedException or JsonException)
            {
            }

            closed = true;
            foreach (TaskCompletionSource<JsonNode?> waiting in pending.Values)
            {
                waiting.TrySetException(Broken());
            }

            lost(this);
        }
    }
}
