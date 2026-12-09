namespace Markwardt.ControlScript;

/// <summary>
/// A change listener that receives <c>store</c> notifications from a runtime, subscribing on the first read.
/// </summary>
/// <param name="client">The client of the runtime.</param>
/// <param name="prefix">The key prefix.</param>
internal sealed class RemoteStoreListener(IIpcClient client, string prefix) : IStoreListener
{
    private readonly Channel<StoreChangeEvent> channel = Channel.CreateUnbounded<StoreChangeEvent>();
    private bool subscribed;
    private long? subscription;

    /// <inheritdoc />
    public async ValueTask<StoreChangeEvent?> Next(CancellationToken cancellation = default)
    {
        if (!subscribed)
        {
            subscribed = true;
            client.Notified += OnNotified;
            JsonNode? result = await client.Call("store", new JsonObject { ["action"] = "watch", ["prefix"] = prefix }, cancellation);
            subscription = result?["subscription"]?.GetValue<long>();
        }

        try
        {
            while (await channel.Reader.WaitToReadAsync(cancellation))
            {
                if (channel.Reader.TryRead(out StoreChangeEvent? change))
                {
                    return change;
                }
            }
        }
        catch (OperationCanceledException)
        {
            return null;
        }

        return null;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        client.Notified -= OnNotified;
        channel.Writer.TryComplete();
    }

    private void OnNotified(string method, JsonObject parameters)
    {
        if (method != "store" || (subscription is { } expected && parameters["subscription"]?.GetValue<long>() != expected))
        {
            return;
        }

        channel.Writer.TryWrite(new StoreChangeEvent
        {
            Key = parameters["key"]?.GetValue<string>() ?? string.Empty,
            Kind = parameters["kind"]?.GetValue<string>() ?? "set",
            Json = parameters["value"]?.ToJsonString(),
            Writer = parameters["writer"]?.GetValue<string>() ?? string.Empty,
        });
    }
}
