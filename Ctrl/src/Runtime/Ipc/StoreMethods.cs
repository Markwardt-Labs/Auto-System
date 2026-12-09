namespace Markwardt.ControlScript;

/// <summary>
/// The <c>store</c> and <c>storage</c> methods on the machine data store, including the change stream of <c>store watch</c>.
/// </summary>
/// <param name="admin">The store admin.</param>
internal sealed class StoreMethods(IStoreAdmin admin) : IIpcMethodGroup
{
    private readonly ConcurrentDictionary<(int Session, long Subscription), IDisposable> watches = new();
    private long nextWatch;

    /// <inheritdoc />
    public void Register(IIpcMethodTable table)
    {
        table.Register("store", Store);
        table.Register("store.unwatch", Unwatch);
        table.Register("storage", Storage);
    }

    private async ValueTask<JsonNode?> Store(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
    {
        string action = request.Parameters.RequiredString("action");
        string prefix = request.Parameters.OptionalString("prefix") ?? string.Empty;
        switch (action)
        {
            case "list":
                return new JsonObject { ["entries"] = new JsonArray([.. (await admin.List(prefix, cancellation)).Select(entry => (JsonNode?)Entry(entry))]) };
            case "get":
                string key = request.Parameters.RequiredString("key");
                StoreEntry? found = await admin.Get(key, cancellation);
                return new JsonObject { ["key"] = key, ["found"] = found is not null, ["value"] = found is null ? null : JsonNode.Parse(found.Json) };
            case "set":
                await admin.Set(request.Parameters.RequiredString("key"), request.Parameters["value"]?.ToJsonString() ?? "null", cancellation);
                return new JsonObject { ["ok"] = true };
            case "remove":
                return new JsonObject { ["removed"] = await admin.Remove(request.Parameters.RequiredString("key"), cancellation) };
            case "export":
                return new JsonObject { ["values"] = await admin.Export(prefix, cancellation) };
            case "import":
                return new JsonObject { ["imported"] = await admin.Import(request.Parameters["values"] as JsonObject ?? throw new IpcException(IpcErrorCode.InvalidParams, "The parameter 'values' must be an object", "ValueError"), cancellation) };
            case "watch":
                return Watch(prefix, session);
            default:
                throw new IpcException(IpcErrorCode.InvalidParams, $"Unknown store action '{action}'. Actions: list, get, set, remove, watch, export, import", "ValueError");
        }
    }

    private JsonObject Entry(StoreEntry entry)
        => new() { ["key"] = entry.Key, ["value"] = JsonNode.Parse(entry.Json), ["version"] = entry.Version };

    private JsonObject Watch(string prefix, IIpcSession session)
    {
        long id = Interlocked.Increment(ref nextWatch);
        IStoreListener listener = admin.Watch(prefix);
        CancellationTokenSource stopped = CancellationTokenSource.CreateLinkedTokenSource(session.Closed);
        IDisposable handle = new ActionDisposable(() =>
        {
            watches.TryRemove((session.Number, id), out _);
            stopped.Cancel();
            listener.Dispose();
        });
        watches[(session.Number, id)] = handle;
        session.Track(handle);
        _ = Pump(listener, id, session, stopped.Token);
        return new() { ["subscription"] = id };
    }

    private async Task Pump(IStoreListener listener, long id, IIpcSession session, CancellationToken cancellation = default)
    {
        try
        {
            while (await listener.Next(cancellation) is { } change)
            {
                await session.Notify("store", new JsonObject
                {
                    ["subscription"] = id,
                    ["key"] = change.Key,
                    ["kind"] = change.Kind,
                    ["value"] = change.Json is null ? null : JsonNode.Parse(change.Json),
                    ["writer"] = change.Writer,
                }, cancellation);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private ValueTask<JsonNode?> Unwatch(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
    {
        long id = request.Parameters["subscription"]?.GetValue<long>() ?? throw new IpcException(IpcErrorCode.InvalidParams, "The parameter 'subscription' is required", "ValueError");
        bool removed = watches.TryGetValue((session.Number, id), out IDisposable? handle);
        handle?.Dispose();
        return ValueTask.FromResult<JsonNode?>(new JsonObject { ["removed"] = removed });
    }

    private async ValueTask<JsonNode?> Storage(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
    {
        string application = request.Parameters.RequiredString("application");
        string action = request.Parameters.OptionalString("action") ?? "list";
        switch (action)
        {
            case "list":
                return await admin.StorageList(application, cancellation);
            case "show":
                return await admin.StorageShow(application, request.Parameters.RequiredString("state"), cancellation);
            case "reset":
                return new JsonObject { ["reset"] = await admin.StorageReset(application, request.Parameters.RequiredString("state"), cancellation) };
            case "export":
                return await admin.StorageExport(application, cancellation);
            default:
                throw new IpcException(IpcErrorCode.InvalidParams, $"Unknown storage action '{action}'. Actions: list, show, reset, export", "ValueError");
        }
    }
}
