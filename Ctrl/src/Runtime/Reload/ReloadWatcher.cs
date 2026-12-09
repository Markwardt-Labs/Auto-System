namespace Markwardt.ControlScript;

/// <summary>
/// Watches the files of an import graph and asks for a reload after a burst of changes settles (editors write a file as several events, often through a temporary file and a rename).
/// </summary>
internal interface IReloadWatcher : IDisposable
{
    /// <summary>
    /// Starts watching exactly these files, replacing the previous set.
    /// </summary>
    /// <param name="files">The absolute paths of the modules.</param>
    void Watch(IEnumerable<string> files);
}

/// <inheritdoc />
/// <param name="reload">Called once after a burst of changes; it must not throw.</param>
/// <param name="debounce">How long the files must stay quiet before the reload is requested.</param>
internal sealed class ReloadWatcher(Func<ValueTask> reload, TimeSpan debounce) : IReloadWatcher
{
    private readonly Lock gate = new();
    private readonly List<FileSystemWatcher> watchers = [];
    private HashSet<string> files = new(StringComparer.Ordinal);
    private CancellationTokenSource? pending;
    private bool disposed;

    /// <inheritdoc />
    public void Watch(IEnumerable<string> paths)
    {
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            foreach (FileSystemWatcher watcher in watchers)
            {
                watcher.Dispose();
            }

            watchers.Clear();
            files = [.. paths];
            foreach (string directory in files.Select(file => Path.GetDirectoryName(file)).OfType<string>().Distinct())
            {
                try
                {
                    FileSystemWatcher watcher = new(directory) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.CreationTime, EnableRaisingEvents = true };
                    watcher.Changed += OnChanged;
                    watcher.Created += OnChanged;
                    watcher.Renamed += OnRenamed;
                    watcher.Deleted += OnChanged;
                    watchers.Add(watcher);
                }
                catch (Exception exception) when (exception is IOException or ArgumentException or UnauthorizedAccessException)
                {
                }
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            pending?.Cancel();
            foreach (FileSystemWatcher watcher in watchers)
            {
                watcher.Dispose();
            }

            watchers.Clear();
        }
    }

    private void OnChanged(object sender, FileSystemEventArgs change)
        => Schedule(change.FullPath);

    private void OnRenamed(object sender, RenamedEventArgs change)
        => Schedule(change.FullPath);

    private void Schedule(string path)
    {
        CancellationTokenSource source;
        lock (gate)
        {
            if (disposed || !files.Contains(path))
            {
                return;
            }

            pending?.Cancel();
            source = new CancellationTokenSource();
            pending = source;
        }

        _ = Settle(source);
    }

    private async Task Settle(CancellationTokenSource source)
    {
        try
        {
            await Task.Delay(debounce, source.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        await reload();
    }
}
