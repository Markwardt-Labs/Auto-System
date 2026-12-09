namespace Markwardt.ControlScript;

/// <summary>
/// Reads and writes the data store with script values: Json conversion, key and size rules, atomic updates and transactions, and the change feed. It performs no permission checks; the libraries that use it do.
/// </summary>
internal interface IStoreAccess
{
    /// <summary>
    /// Reads a value.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>The value, or <see langword="null" /> when the key has none.</returns>
    ValueTask<ScriptValue?> Get(string key, CancellationToken cancellation = default);

    /// <summary>
    /// Stores a value; the last writer wins.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">A Json compatible value of at most 1 MiB.</param>
    /// <param name="writer">The writing instance.</param>
    /// <param name="cancellation">Cancels the write.</param>
    /// <returns>A task completing when the value is durable.</returns>
    ValueTask Set(string key, ScriptValue value, string writer, CancellationToken cancellation = default);

    /// <summary>
    /// Removes a key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="writer">The writing instance.</param>
    /// <param name="cancellation">Cancels the write.</param>
    /// <returns>Whether the key existed.</returns>
    ValueTask<bool> Remove(string key, string writer, CancellationToken cancellation = default);

    /// <summary>
    /// Tells whether a key has a value.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>Whether it exists.</returns>
    ValueTask<bool> Exists(string key, CancellationToken cancellation = default);

    /// <summary>
    /// Lists the keys that start with a prefix, sorted.
    /// </summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>The keys.</returns>
    ValueTask<IReadOnlyList<string>> Keys(string prefix, CancellationToken cancellation = default);

    /// <summary>
    /// Lists keys with their values.
    /// </summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="insertionOrder">Whether to order by when the keys were first added instead of by key.</param>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>The pairs.</returns>
    ValueTask<IReadOnlyList<KeyValuePair<string, ScriptValue>>> Entries(string prefix, bool insertionOrder = false, CancellationToken cancellation = default);

    /// <summary>
    /// Atomically replaces a value with the result of a function of it, retrying when another writer changed the key in between.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="transform">Computes the new value from the current one, which may be called more than once.</param>
    /// <param name="fallback">The current value of a key that has none.</param>
    /// <param name="writer">The writing instance.</param>
    /// <param name="cancellation">Cancels the update.</param>
    /// <returns>The new value.</returns>
    ValueTask<ScriptValue> Update(string key, Func<ScriptValue, ValueTask<ScriptValue>> transform, ScriptValue fallback, string writer, CancellationToken cancellation = default);

    /// <summary>
    /// Runs an action whose store reads and writes, made through this access in the same flow of execution, are applied together or not at all. The action is run again when another writer changed something it read.
    /// </summary>
    /// <param name="action">The action.</param>
    /// <param name="writer">The writing instance.</param>
    /// <param name="cancellation">Cancels the transaction.</param>
    /// <returns>What the action returned.</returns>
    ValueTask<ScriptValue> Transaction(Func<ValueTask<ScriptValue>> action, string writer, CancellationToken cancellation = default);

    /// <summary>
    /// Starts queueing the changes under a prefix.
    /// </summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="filter">Further limits the keys, or <see langword="null" />.</param>
    /// <returns>The listener.</returns>
    IStoreListener Listen(string prefix, Func<string, bool>? filter = null);

    /// <summary>
    /// Converts the Json text of a change to a script value.
    /// </summary>
    /// <param name="json">The Json text.</param>
    /// <returns>The value.</returns>
    ScriptValue Parse(string json);
}

/// <summary>
/// The default store access.
/// </summary>
/// <param name="store">The store engine.</param>
/// <param name="feed">The change feed.</param>
/// <param name="json">The Json format.</param>
/// <param name="keys">The key rules.</param>
internal sealed class StoreAccess(IDataStore store, IStoreChangeFeed feed, IJsonFormat json, IStoreKeys keys) : IStoreAccess
{
    private readonly AsyncLocal<StoreTransaction?> current = new();
    private readonly int maximumAttempts = 1000;

    private string Serialize(ScriptValue value)
    {
        string text = json.Serialize(value);
        int bytes = Encoding.UTF8.GetByteCount(text);
        return bytes > keys.MaximumValueBytes ? throw ScriptException.ValueError($"The value is {bytes} bytes of Json, more than the maximum of {keys.MaximumValueBytes}") : text;
    }

    private async ValueTask<StoreEntry?> Read(string key, CancellationToken cancellation = default)
    {
        StoreTransaction? transaction = current.Value;
        if (transaction is null)
        {
            return await store.Get(key, cancellation);
        }

        if (transaction.Writes.TryGetValue(key, out string? written))
        {
            return written is null ? null : new StoreEntry { Key = key, Json = written, Version = -1 };
        }

        StoreEntry? entry = await store.Get(key, cancellation);
        transaction.Reads.TryAdd(key, entry?.Version);
        return entry;
    }

    private async ValueTask<StoreCommitResult> Write(string key, string? text, string writer, CancellationToken cancellation = default)
    {
        StoreTransaction? transaction = current.Value;
        if (transaction is null)
        {
            return await store.Commit(new StoreCommit { Writes = [new StoreWrite(key, text)] }, writer, cancellation);
        }

        transaction.Writes[key] = text;
        return new StoreCommitResult(true, []);
    }

    private IReadOnlyList<StoreEntry> Overlay(IReadOnlyList<StoreEntry> stored, string prefix)
    {
        StoreTransaction? transaction = current.Value;
        if (transaction is null || transaction.Writes.Count == 0)
        {
            return stored;
        }

        List<StoreEntry> merged = [.. stored.Where(entry => !transaction.Writes.ContainsKey(entry.Key) || transaction.Writes[entry.Key] is not null)];
        for (int index = 0; index < merged.Count; index++)
        {
            if (transaction.Writes.TryGetValue(merged[index].Key, out string? replaced) && replaced is not null)
            {
                merged[index] = merged[index] with { Json = replaced };
            }
        }

        HashSet<string> known = [.. merged.Select(entry => entry.Key)];
        foreach ((string key, string? text) in transaction.Writes)
        {
            if (text is not null && key.StartsWith(prefix, StringComparison.Ordinal) && !known.Contains(key))
            {
                merged.Add(new StoreEntry { Key = key, Json = text, Version = -1 });
            }
        }

        return merged;
    }

    /// <inheritdoc />
    public ScriptValue Parse(string text)
        => json.Parse(text);

    /// <inheritdoc />
    public async ValueTask<ScriptValue?> Get(string key, CancellationToken cancellation = default)
    {
        keys.ValidateKey(key);
        StoreEntry? entry = await Read(key, cancellation);
        return entry is null ? null : Parse(entry.Json);
    }

    /// <inheritdoc />
    public async ValueTask Set(string key, ScriptValue value, string writer, CancellationToken cancellation = default)
    {
        keys.ValidateKey(key);
        await Write(key, Serialize(value), writer, cancellation);
    }

    /// <inheritdoc />
    public async ValueTask<bool> Remove(string key, string writer, CancellationToken cancellation = default)
    {
        keys.ValidateKey(key);
        if (current.Value is not null)
        {
            bool existed = await Read(key, cancellation) is not null;
            await Write(key, null, writer, cancellation);
            return existed;
        }

        return (await Write(key, null, writer, cancellation)).Changes.Count > 0;
    }

    /// <inheritdoc />
    public async ValueTask<bool> Exists(string key, CancellationToken cancellation = default)
    {
        keys.ValidateKey(key);
        return await Read(key, cancellation) is not null;
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<string>> Keys(string prefix, CancellationToken cancellation = default)
    {
        keys.ValidatePrefix(prefix);
        return [.. Overlay(await store.List(prefix, false, cancellation), prefix).Select(entry => entry.Key).Order(StringComparer.Ordinal)];
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<KeyValuePair<string, ScriptValue>>> Entries(string prefix, bool insertionOrder = false, CancellationToken cancellation = default)
    {
        keys.ValidatePrefix(prefix);
        return [.. Overlay(await store.List(prefix, insertionOrder, cancellation), prefix).Select(entry => new KeyValuePair<string, ScriptValue>(entry.Key, Parse(entry.Json)))];
    }

    /// <inheritdoc />
    public async ValueTask<ScriptValue> Update(string key, Func<ScriptValue, ValueTask<ScriptValue>> transform, ScriptValue fallback, string writer, CancellationToken cancellation = default)
    {
        keys.ValidateKey(key);
        for (int attempt = 0; attempt < maximumAttempts; attempt++)
        {
            StoreEntry? entry = await Read(key, cancellation);
            ScriptValue updated = await transform(entry is null ? fallback : Parse(entry.Json));
            string text = Serialize(updated);
            if (current.Value is not null)
            {
                await Write(key, text, writer, cancellation);
                return updated;
            }

            StoreCommitResult result = await store.Commit(new StoreCommit { Reads = [new StoreRead(key, entry?.Version)], Writes = [new StoreWrite(key, text)] }, writer, cancellation);
            if (result.Committed)
            {
                return updated;
            }

            await Task.Yield();
        }

        throw ScriptException.DatabaseError($"The key '{key}' could not be updated because other scripts keep changing it");
    }

    /// <inheritdoc />
    public async ValueTask<ScriptValue> Transaction(Func<ValueTask<ScriptValue>> action, string writer, CancellationToken cancellation = default)
    {
        if (current.Value is not null)
        {
            return await action();
        }

        for (int attempt = 0; attempt < maximumAttempts; attempt++)
        {
            StoreTransaction transaction = new();
            current.Value = transaction;
            ScriptValue result;
            try
            {
                result = await action();
            }
            finally
            {
                current.Value = null;
            }

            StoreCommit commit = new() { Reads = [.. transaction.Reads.Select(read => new StoreRead(read.Key, read.Value))], Writes = [.. transaction.Writes.Select(write => new StoreWrite(write.Key, write.Value))] };
            if (commit.Writes.Count == 0 || (await store.Commit(commit, writer, cancellation)).Committed)
            {
                return result;
            }

            await Task.Yield();
        }

        throw ScriptException.DatabaseError("The transaction could not be committed because other scripts keep changing the keys it reads");
    }

    /// <inheritdoc />
    public IStoreListener Listen(string prefix, Func<string, bool>? filter = null)
    {
        keys.ValidatePrefix(prefix);
        return feed.Listen(prefix, filter);
    }
}
