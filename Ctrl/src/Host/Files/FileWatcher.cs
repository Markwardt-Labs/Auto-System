namespace Markwardt.ControlScript;

/// <summary>
/// Watches a folder or file and delivers coalesced changes.
/// </summary>
internal interface IFileWatcher : IAsyncDisposable
{
    /// <summary>
    /// Waits for the next change.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The change, or <see langword="null" /> once the watcher is disposed.</returns>
    ValueTask<FileChangeEvent?> Next(CancellationToken cancellation = default);
}

/// <summary>
/// The default watcher on <see cref="FileSystemWatcher"/>, merging events that arrive within a window into one batch.
/// </summary>
internal sealed class FileWatcher : IFileWatcher
{
    /// <summary>
    /// Starts watching.
    /// </summary>
    /// <param name="path">The absolute path of a folder or file.</param>
    /// <param name="recursive">Whether subfolders are watched too.</param>
    /// <param name="window">The coalescing window.</param>
    public FileWatcher(string path, bool recursive, TimeSpan window)
    {
        this.window = window;
        bool isFile = File.Exists(path);
        watcher = new FileSystemWatcher(isFile ? Path.GetDirectoryName(path)! : path)
        {
            IncludeSubdirectories = recursive && !isFile,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
            InternalBufferSize = 65536,
        };
        if (isFile)
        {
            watcher.Filter = Path.GetFileName(path);
        }

        watcher.Created += (_, change) => Add("Created", change.FullPath);
        watcher.Changed += (_, change) => Add("Changed", change.FullPath);
        watcher.Deleted += (_, change) => Add("Deleted", change.FullPath);
        watcher.Renamed += (_, change) => Add("Renamed", change.FullPath);
        watcher.Error += (_, _) => { };
        watcher.EnableRaisingEvents = true;
        flush = new Timer(_ => Flush());
    }

    private readonly TimeSpan window;
    private readonly FileSystemWatcher watcher;
    private readonly Timer flush;
    private readonly Lock gate = new();
    private readonly List<FileChangeEvent> pending = [];
    private readonly Queue<FileChangeEvent> ready = new();
    private readonly SemaphoreSlim available = new(0);
    private bool scheduled;
    private bool disposed;

    private void Add(string kind, string path)
    {
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            pending.Add(new FileChangeEvent { Kind = kind, Path = path });
            if (!scheduled)
            {
                scheduled = true;
                flush.Change(window, Timeout.InfiniteTimeSpan);
            }
        }
    }

    private void Flush()
    {
        lock (gate)
        {
            scheduled = false;
            HashSet<string> created = [.. pending.Where(change => change.Kind == "Created").Select(change => change.Path)];
            HashSet<(string, string)> seen = [];
            foreach (FileChangeEvent change in pending)
            {
                if (change.Kind == "Changed" && created.Contains(change.Path))
                {
                    continue;
                }

                if (seen.Add((change.Kind, change.Path)))
                {
                    ready.Enqueue(change);
                    available.Release();
                }
            }

            pending.Clear();
        }
    }

    /// <inheritdoc />
    public async ValueTask<FileChangeEvent?> Next(CancellationToken cancellation = default)
    {
        while (true)
        {
            lock (gate)
            {
                if (ready.TryDequeue(out FileChangeEvent? change))
                {
                    return change;
                }

                if (disposed)
                {
                    return null;
                }
            }

            await available.WaitAsync(cancellation);
            lock (gate)
            {
                if (ready.Count == 0 && disposed)
                {
                    return null;
                }
            }
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        lock (gate)
        {
            if (disposed)
            {
                return ValueTask.CompletedTask;
            }

            disposed = true;
        }

        watcher.EnableRaisingEvents = false;
        watcher.Dispose();
        flush.Dispose();
        available.Release();
        return ValueTask.CompletedTask;
    }
}
