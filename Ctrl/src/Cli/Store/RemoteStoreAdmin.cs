namespace Markwardt.ControlScript;

/// <summary>
/// The store admin of a running runtime, reached over the protocol, so that edits go through the runtime's change feed.
/// </summary>
/// <param name="client">The client of the runtime.</param>
internal sealed class RemoteStoreAdmin(IIpcClient client) : IStoreAdmin
{
    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<StoreEntry>> List(string prefix, CancellationToken cancellation = default)
    {
        JsonNode? result = await client.Call("store", new JsonObject { ["action"] = "list", ["prefix"] = prefix }, cancellation);
        return [.. (result?["entries"]?.AsArray() ?? []).Select(node => new StoreEntry { Key = node!["key"]!.GetValue<string>(), Json = node["value"]?.ToJsonString() ?? "null", Version = node["version"]?.GetValue<long>() ?? 0 })];
    }

    /// <inheritdoc />
    public async ValueTask<StoreEntry?> Get(string key, CancellationToken cancellation = default)
    {
        JsonNode? result = await client.Call("store", new JsonObject { ["action"] = "get", ["key"] = key }, cancellation);
        return result?["found"]?.GetValue<bool>() == true ? new StoreEntry { Key = key, Json = result["value"]?.ToJsonString() ?? "null", Version = 0 } : null;
    }

    /// <inheritdoc />
    public async ValueTask Set(string key, string json, CancellationToken cancellation = default)
    {
        JsonNode? value;
        try
        {
            value = JsonNode.Parse(json);
        }
        catch (JsonException exception)
        {
            throw ScriptException.ValueError($"The value is not valid JSON: {exception.Message}");
        }

        await client.Call("store", new JsonObject { ["action"] = "set", ["key"] = key, ["value"] = value }, cancellation);
    }

    /// <inheritdoc />
    public async ValueTask<bool> Remove(string key, CancellationToken cancellation = default)
        => (await client.Call("store", new JsonObject { ["action"] = "remove", ["key"] = key }, cancellation))?["removed"]?.GetValue<bool>() == true;

    /// <inheritdoc />
    public IStoreListener Watch(string prefix)
        => new RemoteStoreListener(client, prefix);

    /// <inheritdoc />
    public async ValueTask<JsonObject> Export(string prefix, CancellationToken cancellation = default)
        => (await client.Call("store", new JsonObject { ["action"] = "export", ["prefix"] = prefix }, cancellation))?["values"]?.AsObject() ?? [];

    /// <inheritdoc />
    public async ValueTask<int> Import(JsonObject values, CancellationToken cancellation = default)
        => (await client.Call("store", new JsonObject { ["action"] = "import", ["values"] = values.DeepClone() }, cancellation))?["imported"]?.GetValue<int>() ?? 0;

    /// <inheritdoc />
    public async ValueTask<JsonObject> StorageList(string application, CancellationToken cancellation = default)
        => (await Storage("list", application, null, cancellation)).AsObject();

    /// <inheritdoc />
    public async ValueTask<JsonObject> StorageShow(string application, string state, CancellationToken cancellation = default)
        => (await Storage("show", application, state, cancellation)).AsObject();

    /// <inheritdoc />
    public async ValueTask<bool> StorageReset(string application, string state, CancellationToken cancellation = default)
        => (await Storage("reset", application, state, cancellation))["reset"]?.GetValue<bool>() == true;

    /// <inheritdoc />
    public async ValueTask<JsonObject> StorageExport(string application, CancellationToken cancellation = default)
        => (await Storage("export", application, null, cancellation)).AsObject();

    private async ValueTask<JsonNode> Storage(string action, string application, string? state, CancellationToken cancellation = default)
        => await client.Call("storage", new JsonObject { ["application"] = application, ["action"] = action, ["state"] = state }, cancellation) ?? new JsonObject();
}
