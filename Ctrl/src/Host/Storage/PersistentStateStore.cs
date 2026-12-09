namespace Markwardt.ControlScript;

/// <summary>
/// The persistence provider behind <c>persisted</c> and <c>shared</c> states of one instance, on the machine data store. A persisted state lives at <c>app/&lt;application&gt;/state/&lt;name&gt;</c>, a value that failed to convert at <c>app/&lt;application&gt;/rejected/&lt;name&gt;</c>, and a shared state under its own key. Persisted writes are batched; the store flushes when disposed, which the instance's resource scope does when it stops.
/// </summary>
internal interface IPersistentStateStore : IStateStore, IAsyncDisposable
{
    /// <summary>
    /// Lists the rejected entries of an application, for <c>ctrl storage</c>.
    /// </summary>
    /// <param name="application">The <c>application</c> name.</param>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>A map from state name to a map with <c>Value</c>, <c>Reason</c> and <c>Time</c>.</returns>
    ValueTask<IReadOnlyDictionary<string, ScriptValue>> Rejected(string application, CancellationToken cancellation = default);

    /// <summary>
    /// Removes the saved value and any rejected entry of a persisted state, for <c>ctrl storage reset</c>.
    /// </summary>
    /// <param name="application">The <c>application</c> name.</param>
    /// <param name="name">The state name.</param>
    /// <param name="cancellation">Cancels the removal.</param>
    /// <returns>A task completing when they are removed.</returns>
    ValueTask Reset(string application, string name, CancellationToken cancellation = default);

    /// <summary>
    /// Creates state stores for instances.
    /// </summary>
    interface IFactory
    {
        /// <summary>
        /// Creates the state store of an instance, which checks its permissions for shared states, names it as the writer, and is released with the instance's resources.
        /// </summary>
        /// <param name="context">The instance.</param>
        /// <returns>The store.</returns>
        IPersistentStateStore Create(IInstanceContext context);
    }

    /// <summary>
    /// The default factory.
    /// </summary>
    /// <param name="access">The store access.</param>
    /// <param name="feed">The change feed.</param>
    /// <param name="keys">The key rules.</param>
    /// <param name="clock">The clock, for the time of rejected entries.</param>
    sealed class Factory(IStoreAccess access, IStoreChangeFeed feed, IStoreKeys keys, IClock clock) : IFactory
    {
        /// <inheritdoc />
        public IPersistentStateStore Create(IInstanceContext context)
        {
            PersistentStateStore store = new(context, access, feed, keys, clock, TimeSpan.FromMilliseconds(500));
            context.Resources.Track(store);
            return store;
        }
    }
}

/// <summary>
/// The default state store.
/// </summary>
/// <param name="context">The instance.</param>
/// <param name="access">The store access.</param>
/// <param name="feed">The change feed.</param>
/// <param name="keys">The key rules.</param>
/// <param name="clock">The clock.</param>
/// <param name="batchWindow">How long persisted writes are held back so that rapid changes become one write.</param>
internal sealed class PersistentStateStore(IInstanceContext context, IStoreAccess access, IStoreChangeFeed feed, IStoreKeys keys, IClock clock, TimeSpan batchWindow) : IPersistentStateStore
{
    private readonly Lock gate = new();
    private readonly Dictionary<string, ScriptValue> pending = new(StringComparer.Ordinal);
    private CancellationTokenSource? scheduled;
    private bool disposed;

    private string Application()
        => context.Permissions.Grant.ApplicationName;

    private string StoreKey(StateKey key, string name, string area = "state")
    {
        if (key.Kind == StateStorageKind.Secret)
        {
            throw ScriptException.UnsupportedError($"The secret state '{key.Key}' is never stored");
        }

        string full;
        if (key.Kind == StateStorageKind.Shared)
        {
            full = name;
        }
        else
        {
            string application = Application();
            if (!keys.IsSegment(application) || !keys.IsSegment(name))
            {
                throw ScriptException.ValueError($"The persisted state '{name}' of application '{application}' cannot be stored: names must be letters, digits, '.', '_' or '-'");
            }

            full = $"app/{application}/{area}/{name}";
        }

        keys.ValidateKey(full);
        return full;
    }

    private string Authorize(StateKey key, string name, bool write)
    {
        string full = StoreKey(key, name);
        if (key.Kind == StateStorageKind.Shared)
        {
            context.Permissions.RequireStoreKey(full, write);
        }

        return full;
    }

    private async Task Flush(CancellationToken cancellation = default)
    {
        Dictionary<string, ScriptValue> batch;
        lock (gate)
        {
            batch = new Dictionary<string, ScriptValue>(pending, StringComparer.Ordinal);
            pending.Clear();
            scheduled = null;
        }

        foreach (KeyValuePair<string, ScriptValue> write in batch)
        {
            try
            {
                await access.Set(write.Key, write.Value, context.Name, cancellation);
            }
            catch (ScriptException)
            {
            }
        }
    }

    private async Task Schedule(CancellationTokenSource source)
    {
        try
        {
            await Task.Delay(batchWindow, source.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        await Flush(CancellationToken.None);
    }

    /// <inheritdoc />
    public async ValueTask<ScriptValue?> Load(StateKey key, CancellationToken cancellation = default)
    {
        string primary = Authorize(key, key.Key, false);
        lock (gate)
        {
            if (pending.TryGetValue(primary, out ScriptValue? waiting))
            {
                return waiting;
            }
        }

        if (await access.Get(primary, cancellation) is ScriptValue value)
        {
            return value;
        }

        return key.FormerKey is string former ? await access.Get(Authorize(key, former, false), cancellation) : null;
    }

    /// <inheritdoc />
    public async ValueTask Save(StateKey key, ScriptValue value, CancellationToken cancellation = default)
    {
        string full = Authorize(key, key.Key, true);
        if (key.Kind == StateStorageKind.Shared)
        {
            await access.Set(full, value, context.Name, cancellation);
            return;
        }

        lock (gate)
        {
            if (disposed)
            {
                throw ScriptException.CancelledError("The instance is stopping");
            }

            pending[full] = value;
            if (scheduled is null)
            {
                scheduled = new CancellationTokenSource();
                _ = Schedule(scheduled);
            }
        }
    }

    /// <inheritdoc />
    public async ValueTask Reject(StateKey key, ScriptValue value, string reason, CancellationToken cancellation = default)
    {
        if (key.Kind != StateStorageKind.Persisted)
        {
            return;
        }

        MapValue entry = MapValue.Of([new("Value", value), new("Reason", new StringValue(reason)), new("Time", new IntegerValue(clock.Now.ToUnixTimeMilliseconds()))]);
        await access.Set(StoreKey(key, key.Key, "rejected"), entry, context.Name, cancellation);
    }

    /// <inheritdoc />
    public IDisposable Watch(StateKey key, Action<ScriptValue> changed)
    {
        string full = Authorize(key, key.Key, false);
        return feed.Subscribe(full, change =>
        {
            if (change.Key == full && change.Json is not null)
            {
                changed(access.Parse(change.Json));
            }
        });
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyDictionary<string, ScriptValue>> Rejected(string application, CancellationToken cancellation = default)
    {
        string prefix = $"app/{application}/rejected/";
        return (await access.Entries(prefix, false, cancellation)).ToDictionary(entry => entry.Key[prefix.Length..], entry => entry.Value, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public async ValueTask Reset(string application, string name, CancellationToken cancellation = default)
    {
        if (!keys.IsSegment(application) || !keys.IsSegment(name))
        {
            throw ScriptException.ValueError($"'{application}/{name}' is not a stored state");
        }

        lock (gate)
        {
            pending.Remove($"app/{application}/state/{name}");
        }

        await access.Remove($"app/{application}/state/{name}", context.Name, cancellation);
        await access.Remove($"app/{application}/rejected/{name}", context.Name, cancellation);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        CancellationTokenSource? source;
        lock (gate)
        {
            disposed = true;
            source = scheduled;
        }

        source?.Cancel();
        await Flush(CancellationToken.None);
    }
}
