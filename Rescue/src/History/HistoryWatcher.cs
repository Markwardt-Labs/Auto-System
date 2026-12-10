namespace Markwardt.AutoSystem.Rescue;

/// <summary>Saves the scripts whenever they were changed and then left alone for a moment, so that no one has to remember to.</summary>
internal interface IHistoryWatcher
{
    /// <summary>Watches until cancelled.</summary>
    /// <param name="cancellation">Stops the watch.</param>
    Task Run(CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class HistoryWatcher(RescuePaths paths, IScriptHistory history, Action<string> log, TimeSpan quiet, TimeSpan idle) : IHistoryWatcher
{
    private readonly Channel<bool> changes = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    /// <inheritdoc />
    public async Task Run(CancellationToken cancellation = default)
    {
        FileSystemWatcher? watcher = null;
        try
        {
            while (!cancellation.IsCancellationRequested)
            {
                watcher ??= Watch();
                await Record(cancellation);

                // Looking again after a while catches what no event told of, such as a scripts folder that was replaced.
                if (!await Changed(idle, cancellation))
                {
                    watcher?.Dispose();
                    watcher = null;
                    continue;
                }

                // A script that is rewritten without a pause must not keep the others from being saved.
                long started = Stopwatch.GetTimestamp();
                while (Stopwatch.GetElapsedTime(started) < quiet * 12 && await Changed(quiet, cancellation))
                {
                }
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        finally
        {
            watcher?.Dispose();
        }
    }

    private FileSystemWatcher? Watch()
    {
        if (!Directory.Exists(paths.Scripts))
        {
            return null;
        }

        FileSystemWatcher? watcher = null;
        try
        {
            watcher = new(paths.Scripts) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size };
            watcher.Changed += (_, _) => changes.Writer.TryWrite(true);
            watcher.Created += (_, _) => changes.Writer.TryWrite(true);
            watcher.Deleted += (_, _) => changes.Writer.TryWrite(true);
            watcher.Renamed += (_, _) => changes.Writer.TryWrite(true);
            watcher.Error += (_, _) => changes.Writer.TryWrite(true);
            watcher.EnableRaisingEvents = true;
            return watcher;
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or UnauthorizedAccessException)
        {
            watcher?.Dispose();
            log($"The scripts cannot be watched: {exception.Message}");
            return null;
        }
    }

    private async Task<bool> Changed(TimeSpan wait, CancellationToken cancellation = default)
    {
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(wait);
        try
        {
            await changes.Reader.ReadAsync(limit.Token);
            return true;
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            return false;
        }
    }

    private async Task Record(CancellationToken cancellation = default)
    {
        try
        {
            await history.Record(cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            log($"The scripts could not be saved: {exception.Message}");
        }
    }
}
