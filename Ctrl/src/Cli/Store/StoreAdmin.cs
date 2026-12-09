namespace Markwardt.ControlScript;

/// <summary>
/// Reads and edits the machine data store and the saved data of applications from outside any script, on whichever store engine it is given.
/// </summary>
internal interface IStoreAdmin
{
    /// <summary>
    /// Lists the entries under a prefix.
    /// </summary>
    /// <param name="prefix">The key prefix, empty for all.</param>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>The entries ordered by key.</returns>
    ValueTask<IReadOnlyList<StoreEntry>> List(string prefix, CancellationToken cancellation = default);

    /// <summary>
    /// Reads one entry.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>The entry, or null.</returns>
    ValueTask<StoreEntry?> Get(string key, CancellationToken cancellation = default);

    /// <summary>
    /// Writes a value given as JSON text.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="json">The JSON text.</param>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>A task that completes when the value was stored.</returns>
    /// <exception cref="ScriptException">The key or value is invalid.</exception>
    ValueTask Set(string key, string json, CancellationToken cancellation = default);

    /// <summary>
    /// Removes a key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>Whether the key existed.</returns>
    ValueTask<bool> Remove(string key, CancellationToken cancellation = default);

    /// <summary>
    /// Starts listening for changes under a prefix.
    /// </summary>
    /// <param name="prefix">The key prefix.</param>
    /// <returns>The listener.</returns>
    IStoreListener Watch(string prefix);

    /// <summary>
    /// Exports the entries under a prefix as one JSON object of key to value.
    /// </summary>
    /// <param name="prefix">The key prefix.</param>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>The object.</returns>
    ValueTask<JsonObject> Export(string prefix, CancellationToken cancellation = default);

    /// <summary>
    /// Imports a JSON object of key to value.
    /// </summary>
    /// <param name="values">The object.</param>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>The number of keys written.</returns>
    ValueTask<int> Import(JsonObject values, CancellationToken cancellation = default);

    /// <summary>
    /// Lists what an application has saved.
    /// </summary>
    /// <param name="application">The application name.</param>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>An object with the names under <c>states</c>, <c>rejected</c> and <c>storage</c>.</returns>
    ValueTask<JsonObject> StorageList(string application, CancellationToken cancellation = default);

    /// <summary>
    /// Shows the saved value of one persisted state and any value kept under <c>rejected</c>.
    /// </summary>
    /// <param name="application">The application name.</param>
    /// <param name="state">The state name.</param>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>An object with <c>found</c>, <c>value</c> and <c>rejected</c>.</returns>
    ValueTask<JsonObject> StorageShow(string application, string state, CancellationToken cancellation = default);

    /// <summary>
    /// Removes the saved value and the rejected value of a persisted state.
    /// </summary>
    /// <param name="application">The application name.</param>
    /// <param name="state">The state name.</param>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>Whether anything was removed.</returns>
    ValueTask<bool> StorageReset(string application, string state, CancellationToken cancellation = default);

    /// <summary>
    /// Exports everything an application has saved.
    /// </summary>
    /// <param name="application">The application name.</param>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>An object with <c>states</c>, <c>rejected</c> and <c>storage</c> maps.</returns>
    ValueTask<JsonObject> StorageExport(string application, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class StoreAdmin(IDataStore store, IStoreAccess access, IStoreKeys keys) : IStoreAdmin
{
    private readonly string writer = "ctrl";
    private readonly string[] areas = ["state", "rejected", "storage"];

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<StoreEntry>> List(string prefix, CancellationToken cancellation = default)
    {
        keys.ValidatePrefix(prefix);
        return await store.List(prefix, false, cancellation);
    }

    /// <inheritdoc />
    public ValueTask<StoreEntry?> Get(string key, CancellationToken cancellation = default)
    {
        keys.ValidateKey(key);
        return store.Get(key, cancellation);
    }

    /// <inheritdoc />
    public async ValueTask Set(string key, string json, CancellationToken cancellation = default)
    {
        keys.ValidateKey(key);
        ScriptValue value;
        try
        {
            value = access.Parse(json);
        }
        catch (ScriptException exception)
        {
            throw ScriptException.ValueError($"The value is not valid JSON: {exception.Message}");
        }

        await access.Set(key, value, writer, cancellation);
    }

    /// <inheritdoc />
    public ValueTask<bool> Remove(string key, CancellationToken cancellation = default)
    {
        keys.ValidateKey(key);
        return access.Remove(key, writer, cancellation);
    }

    /// <inheritdoc />
    public IStoreListener Watch(string prefix)
    {
        keys.ValidatePrefix(prefix);
        return access.Listen(prefix);
    }

    /// <inheritdoc />
    public async ValueTask<JsonObject> Export(string prefix, CancellationToken cancellation = default)
    {
        JsonObject result = [];
        foreach (StoreEntry entry in await List(prefix, cancellation))
        {
            result[entry.Key] = JsonNode.Parse(entry.Json);
        }

        return result;
    }

    /// <inheritdoc />
    public async ValueTask<int> Import(JsonObject values, CancellationToken cancellation = default)
    {
        foreach (KeyValuePair<string, JsonNode?> pair in values)
        {
            keys.ValidateKey(pair.Key);
        }

        foreach (KeyValuePair<string, JsonNode?> pair in values)
        {
            await Set(pair.Key, pair.Value?.ToJsonString() ?? "null", cancellation);
        }

        return values.Count;
    }

    /// <inheritdoc />
    public async ValueTask<JsonObject> StorageList(string application, CancellationToken cancellation = default)
    {
        Segment(application);
        JsonObject result = new() { ["application"] = application };
        foreach (string area in areas)
        {
            string prefix = $"app/{application}/{area}/";
            result[area == "state" ? "states" : area] = new JsonArray([.. (await store.List(prefix, false, cancellation)).Select(entry => (JsonNode?)JsonValue.Create(entry.Key[prefix.Length..]))]);
        }

        return result;
    }

    /// <inheritdoc />
    public async ValueTask<JsonObject> StorageShow(string application, string state, CancellationToken cancellation = default)
    {
        Segment(application);
        Segment(state);
        StoreEntry? saved = await store.Get($"app/{application}/state/{state}", cancellation);
        StoreEntry? rejected = await store.Get($"app/{application}/rejected/{state}", cancellation);
        return new()
        {
            ["application"] = application,
            ["state"] = state,
            ["found"] = saved is not null,
            ["value"] = saved is null ? null : JsonNode.Parse(saved.Json),
            ["rejected"] = rejected is null ? null : JsonNode.Parse(rejected.Json),
        };
    }

    /// <inheritdoc />
    public async ValueTask<bool> StorageReset(string application, string state, CancellationToken cancellation = default)
    {
        Segment(application);
        Segment(state);
        bool removedState = await access.Remove($"app/{application}/state/{state}", writer, cancellation);
        bool removedRejected = await access.Remove($"app/{application}/rejected/{state}", writer, cancellation);
        return removedState || removedRejected;
    }

    /// <inheritdoc />
    public async ValueTask<JsonObject> StorageExport(string application, CancellationToken cancellation = default)
    {
        Segment(application);
        JsonObject result = new() { ["application"] = application };
        foreach (string area in areas)
        {
            string prefix = $"app/{application}/{area}/";
            JsonObject values = [];
            foreach (StoreEntry entry in await store.List(prefix, false, cancellation))
            {
                values[entry.Key[prefix.Length..]] = JsonNode.Parse(entry.Json);
            }

            result[area == "state" ? "states" : area] = values;
        }

        return result;
    }

    private void Segment(string value)
    {
        if (!keys.IsSegment(value))
        {
            throw ScriptException.ValueError($"'{value}' is not a valid application or state name: use letters, digits, '.', '_' and '-'");
        }
    }
}
