namespace Markwardt.AutoSystem.Service;

/// <summary>Offers the sessions of this program to the other programs of the same user over a socket.</summary>
internal interface IAgentServer : IAsyncDisposable
{
    /// <summary>Raised with a notification for the user when something needs them and no user interface is connected.</summary>
    event Action<string, string>? Unattended;

    /// <summary>Starts listening; connections are served until the server is disposed.</summary>
    /// <exception cref="InvalidOperationException">Another program listens on the socket.</exception>
    void Listen();
}

/// <inheritdoc />
internal sealed class AgentServer(IAgentService service, IQuestionAsker asker, string socketPath) : IAgentServer
{
    private readonly ConcurrentDictionary<Client, bool> clients = new();
    private readonly ConcurrentDictionary<string, bool> working = new();
    private readonly CancellationTokenSource lifetime = new();
    private readonly int queueLimit = 20000;
    private Socket? listener;
    private Task accepting = Task.CompletedTask;
    private int asked;

    /// <inheritdoc />
    public event Action<string, string>? Unattended;

    private bool HasInterface => clients.Keys.Any(client => client.IsInterface);

    /// <inheritdoc />
    public void Listen()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(socketPath))!);
        if (File.Exists(socketPath))
        {
            if (IsTaken())
            {
                throw new InvalidOperationException($"Another agent service listens on {socketPath}.");
            }

            File.Delete(socketPath);
        }

        listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        listener.Bind(new UnixDomainSocketEndPoint(socketPath));
        // Only the account of the shell and its agent gets to the sessions; nobody can connect before listening starts.
        File.SetUnixFileMode(socketPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        listener.Listen(16);
        service.Activity += OnActivity;
        service.SessionChanged += OnSessionChanged;
        service.QuestionsChanged += OnQuestionsChanged;
        accepting = Task.Run(Accept);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await lifetime.CancelAsync();
        service.Activity -= OnActivity;
        service.SessionChanged -= OnSessionChanged;
        service.QuestionsChanged -= OnQuestionsChanged;
        listener?.Dispose();
        await accepting;
        foreach (Client client in clients.Keys)
        {
            client.Close();
        }

        if (listener is not null)
        {
            File.Delete(socketPath);
        }
    }

    private bool IsTaken()
    {
        using Socket probe = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            probe.Connect(new UnixDomainSocketEndPoint(socketPath));
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    private async Task Accept()
    {
        try
        {
            while (!lifetime.IsCancellationRequested)
            {
                Client client = new(await listener!.AcceptAsync(lifetime.Token), queueLimit, lifetime.Token);
                clients[client] = true;
                _ = Task.Run(() => Serve(client));
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException)
        {
        }
    }

    private async Task Serve(Client client)
    {
        try
        {
            while (await client.Read() is JsonObject request)
            {
                if (Text(request, "cmd") == "cancel")
                {
                    client.Cancel(request["target"]?.GetValue<long>() ?? 0);
                }
                else
                {
                    _ = Task.Run(() => Answer(client, request));
                }
            }
        }
        catch (Exception exception) when (exception is IOException or SocketException or ObjectDisposedException or OperationCanceledException or JsonException)
        {
        }
        finally
        {
            clients.TryRemove(client, out _);
            client.Close();
        }
    }

    private async Task Answer(Client client, JsonObject request)
    {
        long id = request["id"]?.GetValue<long>() ?? 0;
        JsonObject response = new() { ["id"] = id };
        try
        {
            response["result"] = await Handle(client, id, request);
            response["ok"] = true;
        }
        catch (AgentServiceException exception)
        {
            response["ok"] = false;
            response["error"] = exception.Message;
            response["kind"] = exception.NotFound ? "notFound" : "failed";
        }
        // Whatever goes wrong with one request, the caller is told and the service goes on.
        catch (Exception exception)
        {
            Console.Error.WriteLine($"{Text(request, "cmd")}: {exception}");
            response["ok"] = false;
            response["error"] = exception.Message;
            response["kind"] = "failed";
        }

        client.Send(response);
    }

    private async Task<JsonNode?> Handle(Client client, long id, JsonObject request)
    {
        CancellationToken cancellation = lifetime.Token;
        switch (Text(request, "cmd"))
        {
            case "hello":
                client.IsInterface = request["interface"]?.GetValue<bool>() == true;
                return new JsonObject { ["version"] = AgentProtocol.Version, ["working"] = Node(working.Keys.Where(service.IsWorking).ToList()) };
            case "list":
                return Node(await service.List(cancellation));
            case "create":
                return await service.Create(Text(request, "agent"), cancellation);
            case "prepare":
                await service.Prepare(cancellation);
                return null;
            case "open":
                return Node(await service.Open(Required(request, "session"), cancellation));
            case "agent":
                return Node(await service.GetAgent(Required(request, "session"), cancellation));
            case "history":
                return Node(await service.History(Required(request, "session"), request["limit"]?.GetValue<int>() ?? 80, cancellation));
            case "conversation":
                return Node(await service.Conversation(Required(request, "session"), request["limit"]?.GetValue<int>() ?? 80, cancellation));
            case "send":
                await service.Send(Required(request, "session"), Required(request, "text"), Text(request, "note"), request["attachments"]?.Deserialize<List<string>>(AgentProtocol.Json), cancellation);
                return null;
            case "retry":
                return await service.Retry(Required(request, "session"), Required(request, "agent"), cancellation);
            case "interrupt":
                await service.Interrupt(Required(request, "session"), cancellation);
                return null;
            case "close":
                await service.Close(Required(request, "session"), cancellation);
                return null;
            case "delete":
                await service.Delete(Required(request, "session"), cancellation);
                return null;
            case "rename":
                await service.Rename(Required(request, "session"), Text(request, "name"), cancellation);
                return null;
            case "complete":
                await service.Complete(Required(request, "session"), cancellation);
                return null;
            case "reopen":
                await service.Reopen(Required(request, "session"), cancellation);
                return null;
            case "expired":
                return Node(await service.Expired(TimeSpan.FromSeconds(request["seconds"]?.GetValue<double>() ?? 0), cancellation));
            case "switch":
                await service.SwitchAgent(Required(request, "session"), Required(request, "agent"), cancellation);
                return null;
            case "questions":
                return Node(await service.Questions(cancellation));
            case "answer":
                return await service.Answer(request["question"]?.GetValue<int>() ?? 0, Required(request, "answer"), cancellation);
            case "ask":
                using (CancellationTokenSource withdrawn = client.Track(id))
                {
                    try
                    {
                        return await asker.Ask(Required(request, "question"), null, withdrawn.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        throw new AgentServiceException("The question was withdrawn.");
                    }
                    finally
                    {
                        client.Forget(id);
                    }
                }

            default:
                throw new AgentServiceException($"The agent service knows no command '{Text(request, "cmd")}'.");
        }
    }

    private JsonNode? Node<TValue>(TValue value)
        => value is null ? null : JsonSerializer.SerializeToNode(value, AgentProtocol.Json);

    private string? Text(JsonObject request, string name)
        => request[name]?.GetValue<string>();

    private string Required(JsonObject request, string name)
        => Text(request, name) ?? throw new AgentServiceException($"The command needs '{name}'.");

    private void Push(string name, JsonNode? data)
    {
        foreach (Client client in clients.Keys)
        {
            client.Send(new JsonObject { ["event"] = name, ["data"] = data?.DeepClone() });
        }
    }

    private void OnActivity(AgentEvent entry)
    {
        if (entry.Kind == "state")
        {
            if (entry.Working)
            {
                working[entry.Session] = true;
            }
            else if (working.TryRemove(entry.Session, out _) && !HasInterface)
            {
                Unattended?.Invoke("The agent finished", "Press Super+Escape to see it.");
            }
        }

        Push("activity", Node(entry));
    }

    private void OnSessionChanged(string id)
        => Push("session", id);

    private void OnQuestionsChanged(IReadOnlyList<PendingQuestion> pending)
    {
        int newest = pending.Count == 0 ? 0 : pending.Max(question => question.Id);
        if (newest > Interlocked.Exchange(ref asked, Math.Max(newest, asked)) && !HasInterface)
        {
            Unattended?.Invoke("The agent asks", $"{pending[^1].Text}\nPress Super+Escape to answer.");
        }

        Push("questions", Node(pending));
    }

    private sealed class Client
    {
        public Client(Socket socket, int queueLimit, CancellationToken lifetime)
        {
            this.lifetime = lifetime;
            stream = new NetworkStream(socket, ownsSocket: true);
            lines = new StreamReader(stream, Encoding.UTF8);
            outgoing = Channel.CreateBounded<string>(new BoundedChannelOptions(queueLimit) { SingleReader = true });
            _ = Task.Run(Write);
        }

        private readonly CancellationToken lifetime;
        private readonly NetworkStream stream;
        private readonly StreamReader lines;
        private readonly Channel<string> outgoing;
        private readonly ConcurrentDictionary<long, CancellationTokenSource> requests = new();
        private int closed;

        public bool IsInterface { get; set; }

        public async Task<JsonObject?> Read()
        {
            while (await lines.ReadLineAsync(lifetime) is string line)
            {
                if (JsonNode.Parse(line) is JsonObject request)
                {
                    return request;
                }
            }

            return null;
        }

        public void Send(JsonObject message)
        {
            // A client that stopped reading is dropped, so that it does not hold on to all that happens.
            if (!outgoing.Writer.TryWrite(message.ToJsonString() + "\n") && closed == 0)
            {
                Close();
            }
        }

        public CancellationTokenSource Track(long id)
        {
            CancellationTokenSource source = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
            requests[id] = source;
            if (closed != 0)
            {
                source.Cancel();
            }

            return source;
        }

        public void Forget(long id)
            => requests.TryRemove(id, out _);

        public void Cancel(long id)
        {
            if (requests.TryGetValue(id, out CancellationTokenSource? source))
            {
                source.Cancel();
            }
        }

        public void Close()
        {
            if (Interlocked.Exchange(ref closed, 1) == 1)
            {
                return;
            }

            outgoing.Writer.TryComplete();
            foreach (CancellationTokenSource source in requests.Values)
            {
                try
                {
                    source.Cancel();
                }
                catch (ObjectDisposedException)
                {
                }
            }

            stream.Dispose();
        }

        private async Task Write()
        {
            try
            {
                await foreach (string line in outgoing.Reader.ReadAllAsync(lifetime))
                {
                    await stream.WriteAsync(Encoding.UTF8.GetBytes(line), lifetime);
                }
            }
            catch (Exception exception) when (exception is IOException or SocketException or ObjectDisposedException or OperationCanceledException)
            {
                Close();
            }
        }
    }
}
