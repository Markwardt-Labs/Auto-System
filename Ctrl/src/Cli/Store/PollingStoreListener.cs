namespace Markwardt.ControlScript;

/// <summary>
/// A change listener for a store that no runtime serves: it compares the entries under a prefix at an interval, because no change feed crosses processes.
/// </summary>
/// <param name="admin">The store admin.</param>
/// <param name="prefix">The key prefix.</param>
/// <param name="interval">The polling interval.</param>
internal sealed class PollingStoreListener(IStoreAdmin admin, string prefix, TimeSpan interval) : IStoreListener
{
    private readonly Queue<StoreChangeEvent> pending = new();
    private Dictionary<string, StoreEntry>? known;

    /// <inheritdoc />
    public async ValueTask<StoreChangeEvent?> Next(CancellationToken cancellation = default)
    {
        try
        {
            while (true)
            {
                if (pending.TryDequeue(out StoreChangeEvent? change))
                {
                    return change;
                }

                Dictionary<string, StoreEntry> current = (await admin.List(prefix, cancellation)).ToDictionary(entry => entry.Key, StringComparer.Ordinal);
                if (known is not null)
                {
                    foreach (StoreEntry entry in current.Values.Where(entry => !known.TryGetValue(entry.Key, out StoreEntry? before) || before.Version != entry.Version || before.Json != entry.Json))
                    {
                        pending.Enqueue(new StoreChangeEvent { Key = entry.Key, Kind = "set", Json = entry.Json, Writer = string.Empty });
                    }

                    foreach (string removed in known.Keys.Where(key => !current.ContainsKey(key)))
                    {
                        pending.Enqueue(new StoreChangeEvent { Key = removed, Kind = "remove", Writer = string.Empty });
                    }
                }

                known = current;
                if (pending.Count == 0)
                {
                    await Task.Delay(interval, cancellation);
                }
            }
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
