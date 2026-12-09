namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class ReloadWatcherTests : IDisposable
{
    private readonly TemporaryFolder folder = new();

    public void Dispose()
        => folder.Dispose();

    private async Task WaitFor(Func<bool> condition)
    {
        DateTime end = DateTime.UtcNow.AddSeconds(10);
        while (!condition() && DateTime.UtcNow < end)
        {
            await Task.Delay(20);
        }
    }

    [Fact]
    public async Task AChangeToAWatchedFileRequestsOneReload()
    {
        int reloads = 0;
        string file = folder.Write("a.ctrl", "1");
        using ReloadWatcher watcher = new(() =>
        {
            Interlocked.Increment(ref reloads);
            return ValueTask.CompletedTask;
        }, TimeSpan.FromMilliseconds(100));
        watcher.Watch([file]);
        await File.WriteAllTextAsync(file, "2");
        await WaitFor(() => reloads > 0);
        await Task.Delay(300);
        Assert.Equal(1, reloads);
    }

    [Fact]
    public async Task ABurstOfChangesIsOneReload()
    {
        int reloads = 0;
        string file = folder.Write("a.ctrl", "1");
        using ReloadWatcher watcher = new(() =>
        {
            Interlocked.Increment(ref reloads);
            return ValueTask.CompletedTask;
        }, TimeSpan.FromMilliseconds(600));
        watcher.Watch([file]);
        for (int index = 0; index < 5; index++)
        {
            File.WriteAllText(file, index.ToString(CultureInfo.InvariantCulture));
        }

        await WaitFor(() => reloads > 0);
        await Task.Delay(900);
        Assert.Equal(1, reloads);
    }

    [Fact]
    public async Task FilesThatAreNotWatchedAreIgnored()
    {
        int reloads = 0;
        string file = folder.Write("a.ctrl", "1");
        string other = folder.Write("b.ctrl", "1");
        using ReloadWatcher watcher = new(() =>
        {
            Interlocked.Increment(ref reloads);
            return ValueTask.CompletedTask;
        }, TimeSpan.FromMilliseconds(50));
        watcher.Watch([file]);
        await File.WriteAllTextAsync(other, "2");
        await Task.Delay(400);
        Assert.Equal(0, reloads);
    }

    [Fact]
    public async Task ARenameOntoAWatchedFileCounts()
    {
        int reloads = 0;
        string file = folder.Write("a.ctrl", "1");
        string temporary = folder.Write("a.ctrl.tmp", "2");
        using ReloadWatcher watcher = new(() =>
        {
            Interlocked.Increment(ref reloads);
            return ValueTask.CompletedTask;
        }, TimeSpan.FromMilliseconds(50));
        watcher.Watch([file]);
        File.Move(temporary, file, true);
        await WaitFor(() => reloads > 0);
        Assert.True(reloads >= 1);
    }

    [Fact]
    public async Task WatchingANewSetReplacesTheOldOne()
    {
        int reloads = 0;
        string first = folder.Write("a.ctrl", "1");
        string second = folder.Write("b.ctrl", "1");
        using ReloadWatcher watcher = new(() =>
        {
            Interlocked.Increment(ref reloads);
            return ValueTask.CompletedTask;
        }, TimeSpan.FromMilliseconds(50));
        watcher.Watch([first]);
        watcher.Watch([second]);
        await File.WriteAllTextAsync(first, "2");
        await Task.Delay(300);
        Assert.Equal(0, reloads);
        await File.WriteAllTextAsync(second, "2");
        await WaitFor(() => reloads > 0);
        Assert.True(reloads >= 1);
    }

    [Fact]
    public async Task DisposeStopsWatching()
    {
        int reloads = 0;
        string file = folder.Write("a.ctrl", "1");
        ReloadWatcher watcher = new(() =>
        {
            Interlocked.Increment(ref reloads);
            return ValueTask.CompletedTask;
        }, TimeSpan.FromMilliseconds(50));
        watcher.Watch([file]);
        watcher.Dispose();
        await File.WriteAllTextAsync(file, "2");
        await Task.Delay(300);
        Assert.Equal(0, reloads);
        watcher.Watch([file]);
        await File.WriteAllTextAsync(file, "3");
        await Task.Delay(300);
        Assert.Equal(0, reloads);
    }

    [Fact]
    public async Task ADisposeDuringTheDebounceCancelsTheReload()
    {
        int reloads = 0;
        string file = folder.Write("a.ctrl", "1");
        ReloadWatcher watcher = new(() =>
        {
            Interlocked.Increment(ref reloads);
            return ValueTask.CompletedTask;
        }, TimeSpan.FromMilliseconds(400));
        watcher.Watch([file]);
        await File.WriteAllTextAsync(file, "2");
        await Task.Delay(100);
        watcher.Dispose();
        await Task.Delay(600);
        Assert.Equal(0, reloads);
    }
}
