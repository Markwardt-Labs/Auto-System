namespace Markwardt.ControlScript;

/// <summary>
/// The <c>logs.read</c>, <c>logs.subscribe</c> and <c>logs.unsubscribe</c> methods. A subscription sends <c>log</c> and <c>status</c> notifications until it is removed or the connection closes.
/// </summary>
/// <param name="gateway">The instance gateway.</param>
/// <param name="encoder">The encoder of results.</param>
internal sealed class LogMethods(IInstanceGateway gateway, IIpcEncoder encoder) : IIpcMethodGroup
{
    private readonly ConcurrentDictionary<(int Session, long Subscription), IDisposable> subscriptions = new();
    private long nextSubscription;

    /// <inheritdoc />
    public void Register(IIpcMethodTable table)
    {
        table.Register("logs.read", Read);
        table.Register("logs.subscribe", Subscribe);
        table.Register("logs.unsubscribe", Unsubscribe);
    }

    private async ValueTask<JsonNode?> Read(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
    {
        int count = Math.Clamp(request.Parameters.OptionalInteger("count") ?? 100, 1, 10000);
        IReadOnlyList<LogEntry> entries = await gateway.ReadLogs(request.Parameters.RequiredString("target"), count, cancellation);
        return new JsonObject { ["entries"] = new JsonArray([.. entries.Select(entry => (JsonNode?)encoder.Log(entry))]) };
    }

    private ValueTask<JsonNode?> Subscribe(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
    {
        long id = Interlocked.Increment(ref nextSubscription);
        IDisposable inner = gateway.SubscribeLogs(
            request.Parameters.RequiredString("target"),
            entry => _ = session.Notify("log", new JsonObject { ["subscription"] = id, ["entry"] = encoder.Log(entry) }),
            info => _ = session.Notify("status", new JsonObject { ["subscription"] = id, ["instance"] = encoder.Instance(info) }));
        IDisposable handle = new ActionDisposable(() =>
        {
            subscriptions.TryRemove((session.Number, id), out _);
            inner.Dispose();
        });
        subscriptions[(session.Number, id)] = handle;
        session.Track(handle);
        return ValueTask.FromResult<JsonNode?>(new JsonObject { ["subscription"] = id });
    }

    private ValueTask<JsonNode?> Unsubscribe(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
    {
        long id = request.Parameters["subscription"]?.GetValue<long>() ?? throw new IpcException(IpcErrorCode.InvalidParams, "The parameter 'subscription' is required", "ValueError");
        bool removed = subscriptions.TryGetValue((session.Number, id), out IDisposable? handle);
        handle?.Dispose();
        return ValueTask.FromResult<JsonNode?>(new JsonObject { ["removed"] = removed });
    }
}
